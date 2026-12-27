using System;
using System.Linq;
using Godot;

namespace Workshop;

// Session chrome belongs to the window. Opening another project replaces the
// inspector and all transient editing tools, but leaves the panel in place.
internal sealed class BuildPanel
{
    internal float Width=460;
    internal bool Hidden;
    internal string WireColor=Workshop.Core.Seat.Orange;
    internal string Tab="Components";
}

public partial class PanelView
{
    internal bool OnWorkspace=>!(ComputerOpen || FirmwareOpen || LibraryOpen || PcbOpen || DigitalOpen || StationOpen);
    private BuildPanel Dock=>OwnerLab.Dock;
    private static readonly string[] Menus=["Build","Edit","Find","View","Tools","Learn"];
    private static readonly string[] Tabs=["Power","Components","Jumpers","Oscilloscope"];
    private string menu="";
    private bool resizing,guided;
    private float grabOffset;
    private Rect2 Grip=>new(Workspace.Dock.Position-new Vector2(4,0),new Vector2(11,Workspace.Dock.Size.Y));
    private bool ScopeVisible=>!Dock.Hidden && Dock.Tab=="Oscilloscope";
    private bool ShowInspector=>guided || selected.Count>0;

    internal void AlignDrawing(WorkspaceLayout before,WorkspaceLayout after)
    {
        origin+=after.Canvas.GetCenter()-before.Canvas.GetCenter();
    }

    private void DrawWorkspaceHeader()
    {
        DrawAt(Workspace.TopLeft);
        float width=Workspace.Size.X;
        Box(0,0,width,48,"10212a");
        Line(0,47,width,47);
        for(int i=0;i<Menus.Length;i++)
        {
            float x=9+i*58;
            string title=Menus[i];
            var zone=new Rect2(groupOffset+new Vector2(x,7),new Vector2(57,34));
            RegisterAction(zone,"menu/"+title,title,menu==title);
            if(menu==title || zone.HasPoint(OwnerLab.Mouse))Box(x,7,57,34,"23424b",6);
            Center(x,29,57,title,16,i==0?Teal:Ink);
        }
        Line(362,13,362,35);
        Button(371,7,78,"Boards","boards",Linked,Board.IsWorkbench);
        var label=(Design.Boards is { } w?w.Active+" / ":"")+Desk.Title;
        if(Desk.Persistent)label=Desk.Identity+"  "+label;
        if(PendingDraft!="")label=PendingDraft;
        else if(Desk.ExternalSummary!=null)label="External · "+label;
        if(Dock.Hidden && revealRun && CurrentReading && running==null)
            Button(457,7,width/2-589,width>=1580?"Run complete · Show trace":"Done · Show trace","scope/dock",true);
        else LabelText(462,30,width/2-600,FitTip(label,(int)(width/2-602),16),16,Muted);
        Button(width/2-125,7,123,"Breadboard","bench",!Drawing);
        Button(width/2+2,7,123,"Schematic","sheet",Drawing);
        if(Board.IsWorkbench)
            Button(width/2+136,7,Math.Min(164,width/2-557),Drawing && Built.Seats.Count==0?"Generate board":"Synchronize","sync",false,!EmptyBench);
        Button(width-414,7,70,"Undo","undo",false,Desk.CanUndo);
        Button(width-338,7,70,"Redo","redo",false,Desk.CanRedo);
        Button(width-258,7,142,running!=null?"Stop":Drawing?"▶   Run circuit   F5":"▶   Run build   F5","run",true);
        Button(width-106,7,94,Dock.Hidden?"‹  Panel":"Panel  ›","dock");
    }

    private void DrawMenu()
    {
        if(menu=="")return;
        // Only the menu and its headings can receive a click until dismissed.
        Buttons.RemoveAll(b=>!b.Command.StartsWith("menu/"));
        accessActions.RemoveAll(b=>!b.Command.StartsWith("menu/"));
        DrawAt(Workspace.TopLeft+new Vector2(9+Array.IndexOf(Menus,menu)*58,44));
        var rows=new System.Collections.Generic.List<(string Title,string Cmd,string Key,bool Enabled)>();
        void Add(string title,string cmd,string key="",bool enabled=true)=>rows.Add((title,cmd,key,enabled));
        switch(menu)
        {
            case "Build":
                Add("New build…","newBuild","Ctrl+N",Desk.Persistent);
                Add("Open project…","openProject","Ctrl+O",Desk.Persistent);
                Add("Save project","save","Ctrl+S",Desk.Persistent);
                Add("Save As…","saveAs","Ctrl+Shift+S",Desk.Persistent);
                Add(Desk.ExternalSummary!=null?"Records · external change…":"Project records…","records","",Desk.Persistent);
                Add("Module library…","modules","Ctrl+M",Board.IsWorkbench && Desk.Persistent);
                Add("Linked boards…","boards","",Board.IsWorkbench);
                Add("Generate breadboard…","generateBoard","",Board.IsWorkbench && Page.Symbols.Count>0);
                Add("Synchronize…","sync","",Board.IsWorkbench && !EmptyBench);
                Add("Generate schematic","generate","",Physical && Built.Seats.Count>0);
                break;
            case "Edit":
                Add("Undo "+Desk.History.Undo,"undo","Ctrl+Z",Desk.CanUndo);
                Add("Redo "+Desk.History.Redo,"redo","Ctrl+Y",Desk.CanRedo);
                if(Drawing)
                {
                    Add("Copy","copy","Ctrl+C",selected.Count>0);
                    Add("Cut","cut","Ctrl+X",selected.Count>0);
                    Add("Paste","paste","Ctrl+V",copied.Count>0);
                    Add("Delete","delete","Del",selected.Count>0);
                }
                else
                {
                    Add("Add jumper","jumper","W");
                    Add(Fixed?"Unlock":"Lock","fix","K",Item!=null);
                    Add("Remove","unseat","Del",Item!=null && !Fixed);
                }
                break;
            case "Find":
                Add("Parts to place","findParts");
                Add("Saved boards and modules","modules","",Board.IsWorkbench && Desk.Persistent);
                Add("Circuit blueprints","library","F10",Board.IsWorkbench);
                break;
            case "View":
                Add("Breadboard","bench",Drawing?"Ctrl+Tab":"",Drawing);
                Add("Schematic","sheet",Drawing?"":"Ctrl+Tab",!Drawing);
                Add(Drawing?"Nets and readings…":"Sockets and readings…","connections","Ctrl+L");
                Add(Dock.Hidden?"Show panel":"Hide panel","dock");
                Add(pinned?"Stop keeping scope visible":"Keep scope visible","scope/pin");
                Add(scopeWindow==null?"Detach scope":"Close detached scope","scope/detach");
                if(Drawing)Add("Recenter","home","Home");
                else
                {
                    Add("Fit board","fitBoard","0");
                    Add("Top view","topView","P");
                    Add("Orbit","orbitView","Home");
                    Add("Pan tool","panTool","Space + drag");
                    Add("Side view","sideView","V");
                    Add("Flip","invert","F");
                    Add("Turn 90°","quarter","T");
                    Add("Toggle contacts","explode","L");
                }
                if(Board.IsWorkbench)Add("Lab B · XOR PCB","pcb","F9");
                break;
            case "Tools":
                Add("Verify with ngspice","spice","F6",running==null);
                if(Board.IsWorkbench)
                {
                    Add("Instrument rack","rack","F7");
                    Add("Logic lab","logic","F8");
                    Add("Lab B · XOR PCB","pcb","F9");
                    Add("Blueprint library","library","F10");
                    Add("Firmware","firmware","F11");
                    Add("Computer","computer","F12");
                }
                break;
            case "Learn":
                Add("Controls…","controls","F1");
                Add("Power and signals…","powerHelp");
                if(Drawing)
                {
                    Add("Load RC example","example","",Page.Symbols.Count==0);
                    Add(guided?"Hide lesson":"Show Lab A lesson","lesson");
                }
                else
                {
                    Add("Start Lab A","lab","",EmptyBench);
                    Add(overview?"Resume exercise":"Back to overview",overview?"resume":"overview","",!EmptyBench);
                    Add("Save exercise","keep","",!EmptyBench);
                    Add("Restore exercise","restore","",Design.ExerciseCopy!=null);
                    Add("Lab A lesson","lesson");
                }
                break;
        }
        float height=rows.Count*36+12;
        Box(2,5,286,height,"050c11aa",8);
        Box(0,0,286,height,Face,8,"38505c");
        float y=6;
        foreach(var row in rows)
        {
            var zone=new Rect2(groupOffset+new Vector2(6,y),new Vector2(274,36));
            if(row.Enabled)
            {
                RegisterAction(zone,row.Cmd,row.Title);
                if(zone.HasPoint(OwnerLab.Mouse))Box(6,y,274,36,"254550",5);
            }
            Text(18,y+23,FitTip(row.Title,row.Key==""?248:174,16),16,row.Enabled?Ink:"708690");
            DrawString(font,new(167,y+23),row.Key,HorizontalAlignment.Right,100,14,new Color(row.Enabled?Muted:"708690"));
            y+=36;
        }
    }

    private void ControlsSheet()=>ReadDetails("Workbench controls","BREADBOARD\n"+
        "Choose a part, then click sockets. No dragging from the list.\n"+
        "Ideal resistor · click A3 then A8. A3 through E3 share one metal strip.\n"+
        "Capacitor or source · positive first. A real package needs only pin 1.\n"+
        "R rotates a package. E changes an ideal value. Esc cancels placement.\n"+
        "Click a part to inspect. Delete removes it. Ctrl+Z undoes the last edit.\n\n"+
        "CAMERA AND INPUT\n"+
        "Drag empty space to orbit. Wheel or + / − zooms. Shift + wheel is finer.\n"+
        "Pan with middle drag, Space + drag, the Pan tool or arrow keys.\n"+
        "Touchpad · use a one-finger drag and the on-screen zoom and Pan controls.\n"+
        "P for top view, V for side, 0 to fit. Ctrl+L accepts socket addresses.\n"+
        "Tab or Shift+Tab moves focus. Space or Enter activates. Ctrl+Tab swaps views.\n\n"+
        "FIND AND MEASURE\n"+
        "Find opens parts, saved boards or schematic blueprints. W starts wiring.\n"+
        "Check existing jumpers to recolor them together. Esc ends wiring.\n"+
        "Oscilloscope · place A, B and reference. F5 measures once. Live repeats.");

    private void WorkspaceAction(string command)
    {
        if(command.StartsWith("menu/"))
        {
            menu=menu==command[5..]?"":command[5..];
            return;
        }
        menu="";
        if(command=="controls"){ControlsSheet();return;}
        if(command=="powerHelp"){PowerGuide();return;}
        if(command=="findParts")
        {
            if(Drawing){Mode("Select");browseSymbols=true;}
            else {CancelTool();browseParts=true;overview=false;}
            Dock.Hidden=false;Dock.Tab="Components";shelf=0;
            OwnerLab.ResizeWorkspace();return;
        }
        if(command=="records"){ProjectRecords();return;}
        if(command=="connections"){OpenConnections();return;}
        if(command=="modules"){OpenModules();return;}
        if(command=="boards"){OpenBoards();return;}
        if(command is "sync" or "generateBoard"){StartSync();return;}
        if(command=="generate"){ReviewBoard();return;}
        if(command.StartsWith("scope/")){ScopeAction(command);return;}
        if(command=="newBuild"){ShowProjects(false,true);return;}
        if(Drawing && PartsCommand(command))return;
        if(Physical && FreeBuildAction(command))return;
        if(command.StartsWith("tab/"))
        {
            if(Physical && Dock.Tab!=command[4..] && (placing || clip!=null))CancelTool();
            if(command!="tab/Jumpers")paintSelection.Clear();
            Dock.Tab=command[4..];
            shelf=0;
            return;
        }
        if(command.StartsWith("inspect/"))
        {
            Mode("Select");selected.Clear();selected.Add(command[8..]);
            if(Page.Symbols.TryGetValue(command[8..],out var symbol))
                origin=Canvas.GetCenter()-new Vector2(symbol.At.X,symbol.At.Y)*pitch;
            return;
        }
        switch(command)
        {
            case "dock":Dock.Hidden=!Dock.Hidden;OwnerLab.ResizeWorkspace();break;
            case "bench":case "sheet":if(Drawing!=(command=="sheet"))ToggleSheet();break;
            case "lesson":
                if(!Drawing){ToggleSheet();guided=true;}else guided=!guided;
                Mode("Select");selected.Clear();break;
            case "copy":Copy();break;
            case "cut":Copy();DeleteSelected();break;
            case "paste":Paste();break;
            case "sourceRack":section="Source";ToggleStation();break;
            case "rack":section="Scope";ToggleStation();break;
            case "moreParts":shelf++;break;
            case "prevParts":shelf--;break;
            default:if(Drawing)Act(command);else BoardAction(command);break;
        }
    }

    internal bool WorkspaceInput(InputEvent e)
    {
        if(modulesOpen){ModulesInput(e);return true;}
        if(boardsOpen){BoardsInput(e);return true;}
        if(Review!=null)return SyncInput(e);
        if(Reviewing)return ReviewInput(e);
        if(EditingField)return false;
        if(e is InputEventKey {Pressed:true,Echo:false,Keycode:Key.F1})
        {menu="";ControlsSheet();GetViewport().SetInputAsHandled();return true;}
        if(Board.IsWorkbench && Desk.Persistent && e is InputEventKey {Pressed:true,Echo:false,CtrlPressed:true,Keycode:Key.M})
        {menu="";OpenModules();return true;}
        if(menu=="" && !resizing && HandlePin(e))return true;
        if(resizing)
        {
            if(e is InputEventMouseMotion move)
            {
                Dock.Width=WorkspaceLayout.ClampDock(Workspace.Size,Workspace.Bounds.End.X-move.Position.X+grabOffset);
                OwnerLab.ResizeWorkspace();
            }
            if(e is InputEventMouseButton {ButtonIndex:MouseButton.Left,Pressed:false} ||
               e is InputEventKey {Keycode:Key.Escape,Pressed:true})resizing=false;
            QueueRedraw();
            return true;
        }
        if(e is InputEventKey {Pressed:true,Echo:false,CtrlPressed:true,Keycode:Key.N})
        {menu="";ShowProjects(false,true);return true;}
        if(menu!="" && e is InputEventKey {Pressed:true} key)
        {
            menu="";QueueRedraw();
            return key.Keycode==Key.Escape;
        }
        if(e is InputEventMouseButton {Pressed:true} click)
        {
            if(click.ButtonIndex==MouseButton.Left)
            {
                var hit=Buttons.FirstOrDefault(b=>b.Zone.HasPoint(click.Position));
                if(hit.Command!=null)
                {
                    WorkspaceAction(hit.Command);QueueRedraw();
                    return true;
                }
                if(menu=="" && !Dock.Hidden && Grip.HasPoint(click.Position))
                {
                    grabOffset=click.Position.X-Workspace.Dock.Position.X;
                    resizing=true;QueueRedraw();
                    return true;
                }
            }
            if(menu!=""){menu="";QueueRedraw();return true;}
        }
        if(menu!=""){QueueRedraw();return true;}
        return false;
    }
}
