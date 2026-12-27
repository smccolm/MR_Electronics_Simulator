using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Workshop.Core;
using Workshop.Projects;
using Workshop.Catalogue;

namespace Workshop;

public partial class PanelView
{
    internal bool LibraryOpen {get;private set;}
    internal bool CanOpenLibrary=>!StationOpen && !DigitalOpen && !PcbOpen && CanOpenLogic;
    internal string LibraryNotice=>shelfNote;
    private Shelf libraryStore=null!;
    private System.IO.DirectoryInfo? scratchShelf;
    private Card[] cards=[];
    private Mark[][] sketches=[];
    private InspectionReport? info;
    private Manifest? entry;
    private Difference? delta;
    private Behavior? measured;
    private Review? review;
    private bool hasMore;
    private string searchText="",category="",detail="Overview",shelfNote="",fieldName="",upgradeTarget="";
    private string draftId="",draftValue="",draftMember="",draftSource="",draftMode="",draftText="";
    private int libraryOffset,pinStart;
    private bool replaceField;
    private const string SampleSpice="* Loaded divider\n.subckt stage IN OUT GND\nR1 IN OUT 1k\nR2 OUT GND 1k\nC1 OUT GND 10u\n.ends stage";
    private const string SampleFault="* Source under review\n.subckt filter IN OUT GND\nR1 IN OUT 2.2k\nC1 OUT GND 10u\nD1 OUT GND DMODEL\n.include models.lib\n.ends filter";
    internal void CloseScratchShelf()
    {
        try{scratchShelf?.Delete(true);}catch(System.IO.IOException){}
        scratchShelf=null;
    }

    internal void ToggleLibrary()
    {
        if(!LibraryOpen && !CanOpenLibrary)return;
        LibraryOpen=!LibraryOpen;
        fieldName="";review=null;draftMode="";shelfNote="";QueueRedraw();
        if(!LibraryOpen)return;
        StopMeasurement();CancelGesture();CancelBoardDrag();
        LibraryTry(()=>{
            libraryStore??=Desk.File!=null?LibraryTools.Open(Desk.File):
                new Shelf((scratchShelf??=System.IO.Directory.CreateTempSubdirectory("mr-trial-")).FullName);
            ListCards(entry?.Key);
        });
    }

    private void LibraryTry(Action job)
    {
        try{job();}
        catch(DomainError error){shelfNote=error.Code+"   "+(error.Code==error.Message?"":error.Message);}
        catch(Exception error) when(error is System.IO.IOException or UnauthorizedAccessException or
            Microsoft.Data.Sqlite.SqliteException or System.Text.Json.JsonException or OverflowException)
        {shelfNote="Library unavailable   /   "+error.GetType().Name;}
    }

    private Filter LibraryFilter()
    {
        var query=new Filter(Kind:category==""?null:category,Offset:libraryOffset,Limit:7);
        var words=new List<string>();
        foreach(var word in searchText.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            var pair=word.Split(':',2);
            if(pair.Length==1 || pair[1]==""){words.Add(pair[0]);continue;}
            var s=pair[1];
            switch(pair[0].ToLowerInvariant())
            {
                case "fn":query=query with {Function=s};break;
                case "tag":query=query with {Tag=s};break;
                case "part":query=query with {Component=s};break;
                case "pkg":query=query with {Package=s};break;
                case "truth":query=query with {Truth=s};break;
                case "from":query=query with {Origin=s};break;
                case "v":
                    var range=s.Split('-',2);
                    if(!decimal.TryParse(range[0],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var lo) ||
                       !decimal.TryParse(range[^1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var hi))
                        throw new DomainError("Try v:3.3 or v:1-5");
                    query=query with {MinV=lo,MaxV=hi};break;
                default:words.Add(s);break;
            }
        }
        return query with {Text=string.Join(" ",words)};
    }

    private void ListCards(string? pin=null)
    {
        cards=[];sketches=[];entry=null;info=null;delta=null;measured=null;hasMore=false;
        var found=libraryStore.Search(LibraryFilter());
        hasMore=found.Length>6;
        var visible=found.Take(6).ToArray();
        sketches=visible.Select(c=>Preview.Draw(libraryStore.Get(c.Key))).ToArray();
        cards=visible;
        if(pin!=null || cards.Length>0)SelectCard(pin??cards[0].Key);
    }

    private void SelectCard(string key)
    {
        var next=libraryStore.Get(key);
        var report=libraryStore.Inspect(next);
        entry=next;info=report;detail="Overview";delta=null;upgradeTarget="";
        measured=Plans.Measure(next);
        var other=report.Versions.FirstOrDefault(v=>v.Key!=key)?.Key??next.Info.Parent;
        if(other!=null)
        {
            try{delta=Plans.Compare(libraryStore.Get(other),next);}
            catch(DomainError e){shelfNote=e.Code+" / "+other;}
        }
    }

    private void ChoosePin(string id)
    {
        var symbol=Page.Symbols[id];
        var current=libraryStore.Get(symbol.Name!);
        var higher=libraryStore.Search(new(Family:current.Info.Id,Limit:100))
            .Select(c=>libraryStore.Get(c.Key)).Where(m=>m.Info.Version>current.Info.Version)
            .OrderBy(m=>m.Info.Version).FirstOrDefault();
        if(higher==null){SelectCard(current.Key);shelfNote=id+"   /   No newer version";return;}
        SelectCard(higher.Key);
        delta=Plans.Compare(current,higher);detail="Compare";upgradeTarget=id;
    }

    private void UseEntry(bool upgrade)
    {
        if(entry==null)return;
        if(entry.Model.Experiment is {} study)
        {
            ToggleLibrary();StationOpen=true;section="Scope";LoadExperiment(study.Resolve());return;
        }
        var plan=Plans.Propose(libraryStore,Design,entry,upgrade?upgradeTarget:null,upgrade:upgrade);
        if(!Send(plan.Edits))throw new DomainError(Desk.Status??"EDIT_FAILED");
        if(entry.Kind=="logic"){ToggleLibrary();ToggleLogic();return;}
        if(entry.Kind=="layout"){ToggleLibrary();if(Drawing)ToggleSheet();return;}
        var id=plan.Edits[^1].Target;
        pinStart=Page.Symbols.Where(p=>p.Value.Shape==Shape.Block).Select(p=>p.Key).TakeWhile(k=>k!=id).Count()/4*4;
        shelfNote=(upgrade?"Updated ":"Placed ")+id+"   /   "+entry.Key;
        upgradeTarget="";
        Mode("Select");selected.Clear();selected.Add(id);
        origin=Canvas.GetCenter()-new Vector2(Page.Symbols[id].At.X,Page.Symbols[id].At.Y)*pitch;
    }

    private void DraftCard(string mode,string sourceText="")
    {
        creditAuthor=creditLicence=creditRevision=creditDate=creditText="";
        draftMode=mode;draftId="Local"+Guid.NewGuid().ToString("N")[..5];draftSource="";
        draftText=mode=="spice" && sourceText==""?SampleSpice:sourceText;
        var item=entry?.Model.Devices?.FirstOrDefault();
        draftMember=item?.Id??"R1";
        draftValue=item is {Model:"resistor",Value:1000}?"2200":item?.Value.ToString(CultureInfo.InvariantCulture)??"";
        CheckDraft();
    }

    private string creditAuthor="",creditLicence="",creditRevision="",creditDate="",creditText="";

    private void EditCredit()
    {
        var dialog=new Godot.AcceptDialog {Title="Local attribution · keep original permissions",Exclusive=true};
        Lab.AttachDialog(this,dialog);
        var box=new Godot.VBoxContainer();dialog.AddChild(box);
        Godot.LineEdit Add(string title,string value)
        {
            box.AddChild(new Godot.Label {Text=title});
            var field=new Godot.LineEdit {Text=value,AccessibilityName=title,MaxLength=1024,CustomMinimumSize=new(640,40)};
            box.AddChild(field);return field;
        }
        var author=Add("Author",creditAuthor);
        var source=Add("Source or citation",draftSource);
        var revision=Add("Source revision",creditRevision);
        var date=Add("Retrieved (YYYY-MM-DD)",creditDate);
        var licence=Add("Licence",creditLicence);
        var credit=Add("Attribution",creditText);
        dialog.Confirmed+=()=>{
            creditAuthor=author.Text;draftSource=source.Text;creditLicence=licence.Text;
            creditRevision=revision.Text;creditDate=date.Text;creditText=credit.Text;
            dialog.QueueFree();LibraryTry(CheckDraft);QueueRedraw();
        };
        dialog.AddCancelButton("Cancel");
        dialog.Canceled+=dialog.QueueFree;
        dialog.PopupCentered();author.GrabFocus();
    }

    private void CheckDraft()
    {
        review=null;
        bool fork=draftMode=="fork";
        if(fork && entry==null)throw new DomainError("NO_PARENT");
        decimal? value=null;
        if(fork)value=decimal.TryParse(draftValue,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)
            ?n:throw new DomainError("Enter a numeric value");
        var credit=new Credit(fork?"adapted":draftMode is "layout" or "experiment" or "drawing"?"original":"third-party",
            Author:creditAuthor,Licence:creditLicence,Revision:creditRevision,Retrieved:creditDate,Attribution:creditText,
            Source:fork?entry!.Key:draftSource,Changes:fork?draftMember+" = "+draftValue:null);
        var desc=new Description(draftId,draftId,Function:fork?entry!.Info.Function:draftMode,Tags:["local"],Credit:credit);
        var request=new LibraryRequest(Format:draftMode,Info:desc,Document:draftText,Key:entry?.Key,
            Target:fork?draftMember:null,Value:value,Experiment:config);
        review=LibraryTools.Draft(libraryStore,Design,request);
    }

    private void LibraryAction(string command)
    {
        shelfNote="";fieldName="";replaceField=false;
        if(command.StartsWith("edit/")){fieldName=command[5..];replaceField=fieldName!="query";return;}
        if(command.StartsWith("card/")){SelectCard(command[5..]);return;}
        if(command.StartsWith("pins/")){ChoosePin(command[5..]);return;}
        if(command.StartsWith("detail/")){detail=command[7..];return;}
        if(command.StartsWith("category/")){category=command[9..];libraryOffset=0;ListCards();return;}
        if(command.StartsWith("draft/")){DraftCard(command[6..]);return;}
        switch(command)
        {
            case "modules":OpenModules();break;
            case "exit":ToggleLibrary();break;
            case "sheet":ToggleLibrary();if(!Drawing)ToggleSheet();break;
            case "clear":category="";searchText="";libraryOffset=0;ListCards();break;
            case "previous":case "next":libraryOffset+=command=="next"?6:-6;ListCards();break;
            case "reindex":
                var result=libraryStore.Reindex();libraryOffset=0;ListCards();
                shelfNote=$"Indexed {result.Indexed}   /   {result.Damaged.Length} damaged";break;
            case "pinsPrev":pinStart-=4;break;
            case "pinsNext":pinStart+=4;break;
            case "use":UseEntry(false);break;
            case "upgrade":UseEntry(true);break;
            case "undo":case "redo":Act(command);upgradeTarget="";shelfNote=Desk.Status??"History updated";break;
            case "cancelDraft":draftMode="";review=null;break;
            case "review":CheckDraft();break;
            case "editCredit":EditCredit();break;
            case "importDetails" when review!=null:
                var manifest=review.Manifest;
                ReadDetails("Review source and omissions","Electrical omissions\n"+string.Join("\n",manifest.Gaps??[])+
                    "\n\nCredit and usage\n"+string.Join("\n",manifest.Warnings().Except(manifest.Gaps??[]))+
                    "\n\nRetained model\n"+Workshop.Projects.Wire.Encode(manifest.Model)+"\n\nOriginal for comparison · this review only\n"+draftText);
                break;
            case "gaps":DraftCard("spice",SampleFault);break;
            case "paste":
                string input=DisplayServer.ClipboardGet();
                if(string.IsNullOrWhiteSpace(input))throw new DomainError("EMPTY_CLIPBOARD");
                DraftCard(input.TrimStart().StartsWith("(kicad_pcb")?"kicad":input.TrimStart().StartsWith("[")?"circuit-json":"spice",input);
                break;
            case "keep":
                var item=review??throw new DomainError("REVIEW_REQUIRED");
                libraryStore.Save(item.Manifest,item.Digest);
                draftMode="";review=null;searchText="tag:local";libraryOffset=0;category="";
                ListCards(item.Manifest.Key);shelfNote="Saved locally   /   "+item.Manifest.Key;break;
        }
    }

    private void LibraryKey(InputEventKey k)
    {
        if(k.Keycode==Key.F10){ToggleLibrary();return;}
        if(fieldName=="")
        {
            if(k.Keycode==Key.Escape)LibraryAction(draftMode==""?"exit":"cancelDraft");
            if(k.Keycode==Key.Slash && draftMode=="")LibraryAction("edit/query");
            return;
        }
        if(k.Keycode==Key.Escape){fieldName="";return;}
        if(k.Keycode is Key.Enter or Key.KpEnter)
        {fieldName="";if(draftMode!="")CheckDraft();return;}
        if(k.CtrlPressed && k.Keycode==Key.A){replaceField=true;return;}
        string value=replaceField?"":fieldName switch
        {
            "query"=>searchText,"id"=>draftId,"member"=>draftMember,"value"=>draftValue,_=>draftSource
        };
        if(k.Keycode==Key.Backspace)value=value.Length==0?"":value[..^1];
        else if(k.Unicode is >=32 and <65535 && !k.CtrlPressed && value.Length<140)value+=(char)k.Unicode;
        else return;
        replaceField=false;shelfNote="";
        if(fieldName=="query"){libraryOffset=0;searchText=value;ListCards();return;}
        review=null;
        switch(fieldName)
        {
            case "id":draftId=value;break;
            case "member":draftMember=value;break;
            case "value":draftValue=value;break;
            case "source":draftSource=value;break;
        }
    }

    internal void LibraryInput(InputEvent e)
    {
        QueueRedraw();
        LibraryTry(()=>{
            if(e is InputEventKey {Pressed:true} k)LibraryKey(k);
            if(e is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} mouse)
            {
                var hit=Buttons.FirstOrDefault(b=>b.Zone.HasPoint(mouse.Position)).Command;
                if(hit!=null)LibraryAction(hit);
                else fieldName="";
            }
        });
    }
}
