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
    private static readonly string[] Menus=["File","Edit","Find","View","Tools","Learn"];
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
        var label=Desk.Title+(Design.Boards is { } w?" / "+w.Active:"");
        if(PendingDraft!="")label=PendingDraft;
        else if(Desk.ExternalSummary!=null)label="External · "+label;
        var titleWidth=width/2-589;
        Button(457,7,titleWidth,FitTip(label,(int)titleWidth-14,15),"records",false,Desk.Persistent);
        Button(width/2-125,7,123,"Breadboard","bench",!Drawing);
        Button(width/2+2,7,123,"Schematic","sheet",Drawing);
        if(Board.IsWorkbench)
            Button(width/2+136,7,Math.Min(164,width/2-557),Drawing && Built.Seats.Count==0?"Generate board":"Synchronize","sync",false,!EmptyBench);
        Button(width-414,7,70,"Undo","undo",false,Desk.CanUndo);
        Button(width-338,7,70,"Redo","redo",false,Desk.CanRedo);
        Button(width-258,7,142,running!=null?"Stop":Drawing?"▶   Run circuit   F5":"▶   Run board   F5","run",true);
        if(Dock.Hidden && revealRun && CurrentReading && running==null)
            Button(width-106,7,94,"Show trace","scope/dock",true);
        else Button(width-106,7,94,Dock.Hidden?"‹  Panel":"Panel  ›","dock");
    }

    private string[] RecentPaths()=>OwnerLab.Profile?.Recent.Where(p=>!HomeProfile.Paths.Equals(p,Desk.File)).ToArray()??[];

    private void DrawMenu()
    {
        if(menu=="")return;
        // Only the menu and its headings can receive a click until dismissed.
        Buttons.RemoveAll(b=>!b.Command.StartsWith("menu/"));
        accessActions.RemoveAll(b=>!b.Command.StartsWith("menu/"));
        DrawAt(Workspace.TopLeft+new Vector2(9+Math.Max(0,Array.IndexOf(Menus,menu))*58,44));
        var rows=new System.Collections.Generic.List<(string Title,string Cmd,string Key,bool Enabled)>();
        void Add(string title,string cmd,string key="",bool enabled=true)=>rows.Add((title,cmd,key,enabled));
        switch(menu)
        {
            case "File":
                Add("New Project…","newProject","Ctrl+N",Desk.Persistent);
                Add("Open Project…","openProject","Ctrl+O",Desk.Persistent);
                Add("Open Recent   ›","recent","",RecentPaths().Length>0);
                Add("Close Project","closeProject","Ctrl+W",Desk.Persistent);
                Add("","","",false);
                Add("Save","save","Ctrl+S",Desk.Persistent);
                Add("Save As…","saveAs","Ctrl+Shift+S",Desk.Persistent);
                Add("","","",false);
                Add("Project Properties…","records","",Desk.Persistent);
                Add("","","",false);
                Add("Exit","exit","Alt+F4");
                break;
            case "Recent":
                Add("‹   File","backFile");
                var recent=RecentPaths();
                for(int i=0;i<recent.Length;i++)
                {
                    var p=recent[i];
                    string name=System.IO.Path.GetFileNameWithoutExtension(p);
                    if(recent.Count(r=>HomeProfile.Paths.Equals(System.IO.Path.GetFileNameWithoutExtension(r),name))>1)
                        name+="   ·   "+System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(p));
                    Add(name,"recent/"+i);
                }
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
                    Add("Focus selection","focusSelection","F",SelectedPoint()!=null);
                    Add("Fit board","fitBoard","0");
                    Add("Top view","topView","P");
                    Add("Orbit","orbitView","Home");
                    Add("Pan tool","panTool","Space + drag");
                    Add("Side view","sideView","V");
                    Add("Flip","invert","Shift+F");
                    Add("Turn 90°","quarter","T");
                    Add("Toggle contacts","explode","L");
                }
                if(Board.IsWorkbench)Add("Lab B · XOR PCB","pcb","F9");
                break;
            case "Tools":
                Add("Module library…","modules","Ctrl+M",Board.IsWorkbench && Desk.Persistent);
                Add("Linked boards…","boards","",Board.IsWorkbench);
                Add("Generate breadboard…","generateBoard","",Board.IsWorkbench && Page.Symbols.Count>0);
                Add("Synchronize…","sync","",Board.IsWorkbench && !EmptyBench);
                Add("Generate schematic","generate","",Physical && Built.Seats.Count>0);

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
        float height=rows.Sum(r=>r.Cmd==""?11:36)+12;
        Box(2,5,286,height,"050c11aa",8);
        Box(0,0,286,height,Face,8,"38505c");
        float y=6;
        foreach(var row in rows)
        {
            if(row.Cmd==""){Line(14,y+5,272,y+5);y+=11;continue;}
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
        (StationBoard?"A3-1 means A3 on section 1. A3-1 through E3-1 share one strip.\n"+
            "P and N run 1–50 on each rail pair. P1-5 is the first positive socket on pair 5.\n"+
            "Pairs 6 and 7 run across the top. Use a jumper to connect different rails.\n"+
            "VA, VB, VC and GND connect to their matching -L lugs. Add a source to power them.\n":
            "Ideal resistor · click A3 then A8. A3 through E3 share one metal strip.\n")+
        "Capacitor or source · positive first. A real package needs only pin 1.\n"+
        "R rotates a package. E changes an ideal value. Esc cancels placement.\n"+
        "Click a part to inspect. Delete removes it. Ctrl+Z undoes the last edit.\n\n"+
        "CAMERA AND INPUT\n"+
        "Drag empty space to orbit. Wheel or + / − zooms. Shift + wheel is finer.\n"+
        "Pan with middle drag, Space + drag, the Pan tool or arrow keys.\n"+
        "Touchpad · use a one-finger drag and the on-screen zoom and Pan controls.\n"+
        "F centers the selected part or wire and orbits around it. Shift+F flips.\n"+
        "P for top view, V for side, 0 to fit. Ctrl+L accepts socket addresses.\n"+
        "Tab moves focus. Enter activates. Ctrl+Tab swaps views or focuses code.\n\n"+
        "FIND AND MEASURE\n"+
        "Find opens parts, saved boards or schematic blueprints. W starts wiring.\n"+
        "Check existing jumpers to recolor them together. Esc ends wiring.\n"+
        "Oscilloscope · place a reference and any of A, B or C. F5 measures once. Live repeats.");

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
        if(command=="backFile"){menu="File";return;}
        if(command=="recent"){menu="Recent";return;}
        if(command.StartsWith("recent/"))
        {
            var path=RecentPaths()[int.Parse(command[7..])];
            try{OwnerLab.SwitchProject(new Inspector(path,false),false);}
            catch(Exception e){ReadDetails("Could not open project",path+"\n\n"+HomeScreen.Explain(e));}
            return;
        }
        if(command=="closeProject"){OwnerLab.CloseProject();return;}
        if(command=="exit"){OwnerLab.ExitApplication();return;}
        if(command=="newProject"){ShowProjects(false,true);return;}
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
