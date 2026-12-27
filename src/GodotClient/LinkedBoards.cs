using System;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private bool boardsOpen;
    private string visibleBoard="Main",linkTab="Boards",linkProbe="A",linkField="",linkValue="",linkPort="";
    private string? cableStart,pickedCable;
    private int mapPage,portPage,kitPage,cablePage,linkTint;
    private static readonly string[] CableTints=["ffbc58","619fe2","ff796c","68ebd3","cf9bff","e8eff0"];
    private BoardSet SetOfBoards=>Design.Boards??BoardSet.Empty;
    private string[] MapOrder()=>SetOfBoards.All(Design).Keys.OrderBy(x=>x=="Main"?0:1).ToArray();
    private string[] ModuleKeys()=>SetOfBoards.Modules.Keys.Reverse().Concat(BoardKits.Library.Keys).ToArray();

    private void OpenBoards()
    {
        if(Drawing)ToggleSheet();
        StopMeasurement();DropLiveScope();CancelTool();ClosePlan();
        overview=false;boardsOpen=true;linkField="";cableStart=null;
        mapPage=Array.IndexOf(MapOrder(),SetOfBoards.Active)/4;portPage=0;
        QueueRedraw();
    }

    private void ExitBoards(bool scope=false)
    {
        focusAfterDraw="boards";boardsOpen=false;linkField="";cableStart=null;message="";
        if(scope){Dock.Hidden=false;Dock.Tab="Oscilloscope";}
        OwnerLab.ResizeWorkspace();
    }

    private bool LinkEdit(AssemblyStep step)
    {
        if(!Send(new Edit(Change.Assembly,"boards",Assembly:step)))return false;
        linkField="";linkValue="";cableStart=null;
        if(step.Action is "new" or "select" or "remove" or "demo")
        {
            mapPage=Array.IndexOf(MapOrder(),SetOfBoards.Active)/4;
            portPage=0;
        }
        if(step.Action=="place")mapPage=Array.FindIndex(MapOrder(),x=>x.Split('.')[0]==step.Id)/4;
        if(step.Action is "save" or "saveGroup"){kitPage=0;linkTab="Boards";}
        if(step.Action=="demo"){linkTab="Cables";pickedCable="K3";cablePage=0;}
        if(step.Action=="connect")
        {
            pickedCable=step.Id;
            cablePage=Array.IndexOf(SetOfBoards.Cables.Keys.ToArray(),pickedCable!)/6;
        }
        return true;
    }

    private void LinkedRun()
    {
        if(!Linked && !LinkEdit(new("linked")))return;
        BeginRun(false);
    }

    private void CommitBoardField()
    {
        if(linkField=="port")
        {
            try{linkPort=Circuit.Key(linkValue);}
            catch(DomainError){message="Start with a letter. Use letters, numbers, _ or -.";return;}
            if(SetOfBoards.BoardInfo.Ports.ContainsKey(linkPort)){message="That port already exists.";return;}
            linkField="socket";linkValue="";message="";return;
        }
        if(linkField=="socket")LinkEdit(new("port",linkPort,linkValue.ToUpperInvariant()));
        else if(linkField=="remove")
        {
            if(linkValue!=SetOfBoards.Active){message="Type the exact board name to confirm.";return;}
            LinkEdit(new("remove",linkValue));
        }
        else if(linkField.StartsWith("place/"))LinkEdit(new("place",linkValue,Module:linkField[6..]));
        else LinkEdit(new(linkField,linkValue));
    }

    private void BoardsInput(InputEvent e)
    {
        if(e is InputEventMouseMotion){QueueRedraw();return;}
        if(e is InputEventKey {Pressed:true} key)
        {
            if(key.Keycode==Key.Escape)
            {
                if(linkField!="" || cableStart!=null){linkField="";cableStart=null;message="";}
                else ExitBoards();
            }
            else if(linkField!="")
            {
                if(key.Keycode is Key.Enter or Key.KpEnter)CommitBoardField();
                else if(key.Keycode==Key.Backspace && linkValue.Length>0)linkValue=linkValue[..^1];
                else if(key.Unicode is >=32 and <127 && linkValue.Length<192)linkValue+=(char)key.Unicode;
            }
            else if(!key.Echo)
            {
                if(key.CtrlPressed && key.Keycode==Key.M && Desk.Persistent)OpenModules();
                if(key.Keycode==Key.F5)LinkedRun();
                if(key.CtrlPressed && key.Keycode is Key.Z or Key.Y or Key.S)
                    Act(key.Keycode==Key.S?"save":key.Keycode==Key.Y?"redo":"undo");
                if(key.CtrlPressed && key.Keycode==Key.N){ExitBoards();ShowProjects(false,true);}
            }
            QueueRedraw();return;
        }
        if(e is not InputEventMouseButton {Pressed:true} click)return;
        if(click.ButtonIndex==MouseButton.Right){linkField="";cableStart=null;QueueRedraw();return;}
        if(click.ButtonIndex!=MouseButton.Left)return;
        var cmd=Buttons.FirstOrDefault(b=>b.Zone.HasPoint(click.Position)).Command;
        if(cmd!=null)BoardMapCommand(cmd);
    }

    private void BoardMapCommand(string cmd)
    {
        message="";
        var w=SetOfBoards;
        var arg=cmd[(cmd.IndexOf('/')+1)..];
        switch(cmd.Split('/')[0])
        {
            case "modules":OpenModules();break;
            case "mapExit":ExitBoards();break;
            case "mapScope":ExitBoards(true);break;
            case "mapMeasure":LinkedRun();break;
            case "undo":case "redo":case "save":cableStart=null;Act(cmd);break;
            case "linkTab":linkTab=arg;cableStart=null;break;
            case "mapPage":mapPage=int.Parse(arg);break;
            case "portPage":portPage=int.Parse(arg);break;
            case "kitPage":kitPage=int.Parse(arg);break;
            case "cablePage":cablePage=int.Parse(arg);break;
            case "openPlaced":
                if(placedBoard!=null && LinkEdit(new("select",placedBoard)))ExitBoards();
                break;
            case "mapCopy":ExitBoards();ShowProjects(true);break;
            case "linkEdit":
                if(arg is "save" or "saveGroup")
                {
                    var units=w.All(Design).Where(p=>arg=="saveGroup" || p.Key==w.Active).ToArray();
                    if(units.All(p=>p.Value.Content.Board.Seats.Count==0)){message="Place a part first, or save the project.";break;}
                    if(units.All(p=>p.Value.BoardInfo.Ports.Count==0))
                    {linkTab="Ports";arg="port";message="Name a connection before saving a module.";}
                }
                linkField=arg;linkValue="";break;
            case "linkCancel":linkField="";cableStart=null;break;
            case "linkEnter":CommitBoardField();break;
            case "mapPick":if(arg!=w.Active)LinkEdit(new("select",arg));break;
            case "mapPort":
                if(linkTab=="Probes")LinkEdit(new("tap",linkProbe,arg));
                else
                {
                    linkTab="Cables";
                    if(cableStart==null)cableStart=arg;
                    else if(cableStart==arg)cableStart=null;
                    else
                    {
                        int next=1;
                        while(w.Cables.ContainsKey("K"+next))next++;
                        LinkEdit(new("connect","K"+next,cableStart,arg,Color:CableTints[linkTint]));
                    }
                }
                break;
            case "delPort":LinkEdit(new("removePort",arg));break;
            case "linkProbe":linkProbe=arg;break;
            case "detachProbe":LinkEdit(new("tap",arg));break;
            case "linkTint":linkTint=int.Parse(arg);break;
            case "pickWire":pickedCable=arg;break;
            case "toggleWire":
                if(w.Cables.TryGetValue(arg,out var cable))LinkEdit(new(cable.Open?"close":"open",arg));
                break;
            case "dropWire":LinkEdit(new("removeCable",arg));break;
            case "linkMode":LinkEdit(new(Linked?"local":"linked"));break;
            case "mapDemo":LinkEdit(new("demo"));break;
        }
        QueueRedraw();
    }
}
