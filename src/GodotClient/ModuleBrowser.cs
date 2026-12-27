using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Workshop.Projects;

namespace Workshop;

public partial class PanelView
{
    private const int ResultsPerPage=6;
    private bool modulesOpen;
    private Task<Reply>? moduleJob;
    internal bool ModuleBusy=>moduleJob!=null;
    private string moduleQuery="",moduleScope="all",moduleTab="Preview",moduleNotice="",moduleField="";
    private string? moduleAlias,moduleInstance;
    private readonly System.Collections.Generic.Dictionary<string,LineEdit> moduleEditors=new();
    private string? moduleFolder;
    private bool namesEdited,focusSearch;
    private int nextRow;
    private string? placedBoard;
    private string ReturnSurface=>LibraryOpen?"Library":boardsOpen?"Boards":Drawing?"Schematic":"Bench";
    private int resultPage,moduleRow,unitPage,detailPage;
    private long moduleRevision;
    private ModuleCard[] moduleHits=[];
    private int moduleTotal,moduleSkipped;
    private ModuleView? moduleView;
    private ModuleCard? Highlighted=>moduleHits.ElementAtOrDefault(moduleRow);

    private void OpenModules()
    {
        if(!Desk.Persistent || ModuleBusy)return;
        modulesOpen=true;focusSearch=true;moduleField="";moduleQuery="";moduleScope="all";resultPage=0;
        SearchModules();
    }

    private void FetchModules(ModuleQuery request)
    {
        var desk=Desk;
        var id=desk.View.ProjectId!.Value;
        long revision=desk.View.Revision;
        moduleJob=Task.Run(()=>desk.QueryModules(request,id,revision));
        moduleNotice="";QueueRedraw();
    }

    private void SearchModules()
    {
        ClearNames();moduleView=null;
        moduleRow=0;moduleHits=[];moduleTotal=moduleSkipped=0;
        FetchModules(new(Query:moduleQuery,Scope:moduleScope,Limit:ResultsPerPage,Offset:resultPage*ResultsPerPage));
    }

    private void InspectModule(int index,bool reset=true)
    {
        if(reset)ClearNames();
        moduleRow=index;
        if(reset){moduleView=null;unitPage=detailPage=0;moduleTab="Preview";moduleAlias=moduleInstance=null;}
        if(Highlighted is { } card)
            FetchModules(new("preview",Token:card.Token,Alias:moduleAlias,Instance:moduleInstance));
    }

    internal void PollModules()
    {
        if(moduleJob is not {IsCompleted:true} done)return;
        moduleJob=null;QueueRedraw();
        if(!modulesOpen)return;
        if(done.IsFaulted || done.IsCanceled)
        {
            moduleNotice="Unable to read the module. Refresh and try again.";
            if(done.Exception!=null)GD.PushWarning(done.Exception.GetBaseException().Message);
            return;
        }
        var r=done.Result;
        if(!r.Ok || r.Modules==null){if(moduleView!=null)namesEdited=true;moduleNotice=ModuleProblem(r.Code);return;}
        if(r.Modules.Preview is { } preview)
        {
            moduleRevision=r.Revision;moduleView=preview;
            if(preview.Boards.All(b=>b.SchematicOnly))moduleTab="Connections";
            return;
        }
        moduleHits=r.Modules.Items;moduleTotal=r.Modules.Total;moduleSkipped=r.Modules.Skipped;
        if(moduleHits.Length>0)InspectModule(Math.Min(nextRow,moduleHits.Length-1));
        nextRow=0;
    }

    private static string ModuleProblem(string code)=>code switch
    {
        "MODULE_CHANGED" or "REVISION_CONFLICT"=>"Project changed. Refresh and check the preview again.",
        "INVALID_ID"=>"Start with a letter. Use letters, digits, _ or -.",
        "ID_TAKEN"=>"That name is taken. Choose a different one.",
        "BOARD_LIMIT"=>"This copy would exceed eight boards. Import it for later.",
        "MODULE_LIMIT"=>"This project already has 16 saved versions.",
        "MODULE_REPLAY_MISMATCH"=>"This board depends on another board. Try the whole assembly.",
        _=>code.Replace('_',' ')
    };

    private void SaveModuleCopy(bool place)
    {
        if(Highlighted is not { } hit || moduleView is not { } view)return;
        var result=Desk.ImportModule(new(place?"place":"import",Token:hit.Token,Alias:moduleAlias,
            Instance:place?view.Instance:null),moduleRevision);
        if(!result.Ok){moduleNotice=ModuleProblem(result.Code);return;}
        CloseModules();
        if(LibraryOpen)ToggleLibrary();
        if(!boardsOpen)OpenBoards();
        placedBoard=place?view.Destinations[0]:null;
        linkTab="Boards";kitPage=Math.Max(0,Array.IndexOf(ModuleKeys(),view.LocalKey)/5);
        cableStart=null;
        if(place)
        {
            mapPage=Math.Max(0,Array.IndexOf(MapOrder(),view.Destinations[0])/4);
            portPage=0;
        }
        OwnerLab.Changed();
        message=place?"Placed "+view.Instance+"   ·   Select its header to edit.":"Imported "+view.LocalKey+" into this project.";
        QueueRedraw();
    }

    // Session drafts belong to a particular source revision, never its row number.
    private readonly System.Collections.Generic.Dictionary<string,(string? Alias,string? Instance)> nameDrafts=new();
    private void ClearNames()
    {
        if(Highlighted is { } card && moduleEditors.TryGetValue("instance",out var instance))
            nameDrafts[card.Token]=(moduleEditors.TryGetValue("alias",out var alias)?alias.Text:null,instance.Text);
        foreach(var key in new[]{"alias","instance"})
            if(moduleEditors.Remove(key,out var field)){field.Hide();field.QueueFree();}
        namesEdited=false;
    }

    private void CloseModules()
    {
        modulesOpen=false;moduleField="";nameDrafts.Clear();
        foreach(var field in moduleEditors.Values){field.Hide();field.QueueFree();}
        moduleEditors.Clear();Buttons.Clear();QueueRedraw();
    }

    private void SearchFromField()
    {
        moduleQuery=moduleEditors["search"].Text.Trim();resultPage=0;
        SearchModules();
    }

    private void ApplyModuleField()
    {
        if(ModuleBusy)return;
        if(moduleField=="search"){SearchFromField();return;}
        string? Validate(string field)
        {
            if(!moduleEditors.TryGetValue(field,out var editor))return null;
            var name=editor.Text.Trim();
            return name==""?null:Core.Circuit.Key(name);
        }
        try
        {
            var alias=Validate("alias");var id=Validate("instance");
            moduleAlias=alias;moduleInstance=id;
        }
        catch(Core.DomainError){moduleNotice=ModuleProblem("INVALID_ID");QueueRedraw();return;}
        namesEdited=false;
        if(Highlighted is { } card)nameDrafts.Remove(card.Token);
        foreach(var editor in moduleEditors.Values)editor.ReleaseFocus();
        moduleField="";InspectModule(moduleRow,false);
    }

    private void MoveResult(int step)
    {
        int next=resultPage*ResultsPerPage+moduleRow+step;
        if(next<0 || next>=moduleTotal)return;
        if(next/ResultsPerPage==resultPage){InspectModule(next%ResultsPerPage);return;}
        resultPage=next/ResultsPerPage;nextRow=next%ResultsPerPage;SearchModules();
    }

    internal bool ModuleInput(InputEvent e)
    {
        if(!modulesOpen)return false;
        if(e is InputEventMouse mouse)OwnerLab.SetPointer(mouse.Position);
        ModulesInput(e);return true;
    }

    private void ModulesInput(InputEvent e)
    {
        QueueRedraw();
        if(e is InputEventKey {Pressed:true,Keycode:Key.Escape})
        {
            if(moduleField is "alias" or "instance")
            {moduleEditors[moduleField].ReleaseFocus();moduleField="";}
            else CloseModules();
            GetViewport().SetInputAsHandled();return;
        }
        if(e is InputEventKey {Pressed:true} k)
        {
            if(k.CtrlPressed && k.Keycode==Key.F)moduleEditors["search"].GrabFocus();
            else if(k.Keycode is Key.Down or Key.Up)
            {
                if(moduleField is not ("alias" or "instance") && !ModuleBusy)MoveResult(k.Keycode==Key.Down?1:-1);
            }
            else if(k.Keycode==Key.F5 && !ModuleBusy)SearchFromField();
            else return;
            GetViewport().SetInputAsHandled();return;
        }
        if(e is not InputEventMouseButton {Pressed:true} click)return;
        if(click.ButtonIndex==MouseButton.Right){CloseModules();return;}
        if(click.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp && !ModuleBusy)
        {MoveResult(click.ButtonIndex==MouseButton.WheelDown?1:-1);return;}
        if(click.ButtonIndex!=MouseButton.Left)return;
        var cmd=Buttons.FirstOrDefault(b=>b.Zone.HasPoint(click.Position)).Command;
        if(cmd!=null)ModuleCommand(cmd);
    }

    private void ModuleCommand(string cmd)
    {
        if(cmd=="modBack"){CloseModules();return;}
        if(ModuleBusy)return;
        var arg=cmd[(cmd.IndexOf('/')+1)..];
        switch(cmd.Split('/')[0])
        {
            case "modFolder":
                var dialog=new FileDialog {FileMode=FileDialog.FileModeEnum.OpenDir,Access=FileDialog.AccessEnum.Filesystem,
                    Title="Search module folder",CurrentDir=moduleFolder??Desk.ModuleDirectory,Exclusive=true};
                Lab.AttachDialog(this,dialog);
                dialog.DirSelected+=folder=>{
                    dialog.QueueFree();moduleFolder=folder;Desk.BrowseModules(folder);
                    moduleScope="all";SearchFromField();
                };
                dialog.Canceled+=dialog.QueueFree;
                dialog.PopupCenteredRatio(.75f);
                break;
            case "modRefresh":case "modSearch":SearchFromField();break;
            case "modReset":moduleScope="all";goto case "modClear";
            case "modClear":moduleEditors["search"].Clear();SearchFromField();break;
            case "modConfirm":ApplyModuleField();break;
            case "modEdit":moduleEditors[arg].GrabFocus();moduleEditors[arg].SelectAll();break;
            case "modScope":moduleScope=arg;SearchFromField();break;
            case "modResult":InspectModule(int.Parse(arg));break;
            case "modPage":resultPage=int.Parse(arg);SearchModules();break;
            case "modUnit":unitPage=int.Parse(arg);detailPage=0;break;
            case "modDetail":detailPage=int.Parse(arg);break;
            case "modTab":moduleTab=arg;detailPage=0;break;
            case "modImport":if(!namesEdited)SaveModuleCopy(false);break;
            case "modPlace":if(!namesEdited)SaveModuleCopy(true);break;
        }
        QueueRedraw();
    }

    internal void TrialModuleText(string field,string value,bool submit=true)
    {
        var editor=moduleEditors[field];editor.Text=value;editor.EmitSignal(LineEdit.SignalName.TextChanged,value);
        if(submit)editor.EmitSignal(LineEdit.SignalName.TextSubmitted,value);
    }
}
