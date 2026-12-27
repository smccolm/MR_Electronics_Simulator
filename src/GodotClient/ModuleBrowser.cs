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
    private string moduleText="";
    private bool selectModuleText;
    private int resultPage,moduleRow,unitPage,detailPage;
    private long moduleRevision;
    private ModuleCard[] moduleHits=[];
    private int moduleTotal,moduleSkipped;
    private ModuleView? moduleView;
    private ModuleCard? Highlighted=>moduleHits.ElementAtOrDefault(moduleRow);

    private void OpenModules()
    {
        if(!Desk.Persistent || ModuleBusy)return;
        modulesOpen=true;moduleField="";moduleQuery="";moduleScope="all";resultPage=0;
        SearchModules();
    }

    private void FetchModules(ModuleQuery request)
    {
        var desk=Desk;
        var id=desk.View.ProjectId!.Value;
        long revision=desk.View.Revision;
        moduleJob=Task.Run(()=>desk.QueryModules(request,id,revision));
        moduleNotice="";moduleView=null;QueueRedraw();
    }

    private void SearchModules()
    {
        moduleRow=0;moduleField="";moduleHits=[];moduleTotal=moduleSkipped=0;
        FetchModules(new(Query:moduleQuery,Scope:moduleScope,Limit:ResultsPerPage,Offset:resultPage*ResultsPerPage));
    }

    private void InspectModule(int index,bool reset=true)
    {
        moduleRow=index;
        if(reset){unitPage=detailPage=0;moduleTab="Preview";moduleAlias=moduleInstance=null;}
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
        if(!r.Ok || r.Modules==null){moduleNotice=ModuleProblem(r.Code);return;}
        if(r.Modules.Preview is { } preview)
        {
            moduleRevision=r.Revision;moduleView=preview;
            if(preview.Boards.All(b=>b.SchematicOnly))moduleTab="Connections";
            return;
        }
        moduleHits=r.Modules.Items;moduleTotal=r.Modules.Total;moduleSkipped=r.Modules.Skipped;
        if(moduleHits.Length>0)InspectModule(0);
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
        modulesOpen=false;linkTab="Boards";kitPage=Math.Max(0,Array.IndexOf(ModuleKeys(),view.LocalKey)/5);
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

    private void BeginModuleField(string field)
    {
        moduleField=field;
        moduleText=field switch
        {
            "search"=>moduleQuery,"alias"=>moduleView!.LocalKey.Split('@')[0],_=>moduleView!.Instance
        };
        selectModuleText=true;moduleNotice="";
    }

    private void ApplyModuleField()
    {
        var value=moduleText.Trim();
        if(moduleField=="search")
        {
            moduleQuery=value;resultPage=0;SearchModules();return;
        }
        if(value!="")
        {
            try{Core.Circuit.Key(value);}
            catch(Core.DomainError){moduleNotice=ModuleProblem("INVALID_ID");return;}
        }
        if(moduleField=="alias")moduleAlias=value==""?null:value;
        else moduleInstance=value==""?null:value;
        moduleField="";InspectModule(moduleRow,false);
    }

    private void ModulesInput(InputEvent e)
    {
        QueueRedraw();
        if(e is InputEventKey {Pressed:true,Keycode:Key.Escape})
        {
            if(moduleField!=""){moduleField="";moduleNotice="";}
            else modulesOpen=false;
            return;
        }
        if(ModuleBusy)return;
        if(e is InputEventKey {Pressed:true} k)
        {
            if(moduleField!="")
            {
                if(k.Keycode is Key.Enter or Key.KpEnter){ApplyModuleField();return;}
                if(k.CtrlPressed && k.Keycode==Key.A){selectModuleText=true;return;}
                if(k.Keycode==Key.Backspace)
                    moduleText=selectModuleText || moduleText.Length==0?"":moduleText[..^1];
                else if(k.Unicode is >=32 and <65535 && !k.CtrlPressed)
                {
                    if(selectModuleText)moduleText="";
                    if(moduleText.Length<(moduleField=="search"?100:48))moduleText+=(char)k.Unicode;
                }
                else return;
                selectModuleText=false;return;
            }
            if(k.CtrlPressed && k.Keycode==Key.F)BeginModuleField("search");
            else if(k.Keycode==Key.Down && moduleRow+1<moduleHits.Length)InspectModule(moduleRow+1);
            else if(k.Keycode==Key.Up && moduleRow>0)InspectModule(moduleRow-1);
            else if(k.Keycode==Key.F5)SearchModules();
            return;
        }
        if(e is not InputEventMouseButton {Pressed:true} click)return;
        if(click.ButtonIndex==MouseButton.Right){moduleField="";return;}
        if(click.ButtonIndex!=MouseButton.Left)return;
        var cmd=Buttons.FirstOrDefault(b=>b.Zone.HasPoint(click.Position)).Command;
        if(cmd==null)return;
        if(moduleField!="" && cmd is not ("modSearch" or "modBack" or "modClear" or "modConfirm") && !cmd.StartsWith("modEdit/"))
        {ApplyModuleField();return;}
        var arg=cmd[(cmd.IndexOf('/')+1)..];
        switch(cmd.Split('/')[0])
        {
            case "modBack":modulesOpen=false;moduleField="";break;
            case "modRefresh":SearchModules();break;
            case "modReset":moduleScope="all";goto case "modClear";
            case "modClear":moduleQuery="";resultPage=0;SearchModules();break;
            case "modSearch":if(moduleField=="search")ApplyModuleField();else BeginModuleField("search");break;
            case "modConfirm":ApplyModuleField();break;
            case "modEdit":BeginModuleField(arg);break;
            case "modScope":moduleScope=arg;resultPage=0;SearchModules();break;
            case "modResult":InspectModule(int.Parse(arg));break;
            case "modPage":resultPage=int.Parse(arg);SearchModules();break;
            case "modUnit":unitPage=int.Parse(arg);detailPage=0;break;
            case "modDetail":detailPage=int.Parse(arg);break;
            case "modTab":moduleTab=arg;detailPage=0;break;
            case "modImport":SaveModuleCopy(false);break;
            case "modPlace":SaveModuleCopy(true);break;
        }
    }
}
