using Godot;
using System;
using System.Threading;
using System.Threading.Tasks;
using Workshop.Core;
using Workshop.Projects;
using Workshop.Ngspice;

namespace Workshop;

public partial class Lab : Node3D
{
    internal Inspector Session { get; private set; } = null!;
    internal Breadboard Board { get; private set; } = null!;
    internal Capture? Measurement { get; private set; }
    internal string SolverState { get; private set; } = "Analytical model";
    internal string? Failure { get; private set; }
    internal bool Running => job is { IsCompleted: false };
    internal double CursorMs { get; private set; } = 5;
    internal bool Compare { get; private set; } = true;
    internal Vector2 Mouse { get; private set; } = new(-1,-1);
    internal void SetPointer(Vector2 value)=>Mouse=value;
    private PanelView panel = null!;
    private Task<Capture>? job;
    private CancellationTokenSource? cancel;
    private bool orbit, slider, cursor;
    private int frames;
    private double observed;
    private readonly string[] args = OS.GetCmdlineUserArgs();
    private bool Has(string flag) => Array.IndexOf(args, flag) >= 0;

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit=false;
        if (Has("--benchmark"))
        {
            AddChild(new RenderTrial());
            SetProcess(false);
            SetProcessInput(false);
            return;
        }
        try
        {
            int at=Array.IndexOf(args,"--lab-file");
            bool temporary=Has("--system-test") || Has("--compiler-test") || Has("--computer-test") || Has("--firmware-test") || Has("--library-test") || Has("--pcb-test") || Has("--logic-test") || Has("--rack-test") || Has("--assembly-test") || Has("--draw-test") || Has("--capture") || Has("--smoke") || Has("--fault");
            if (at>=0 && (at+1>=args.Length || Has("--smoke") || Has("--fault") || !System.IO.Path.IsPathFullyQualified(args[at+1])))
                throw new DomainError("INVALID_LAB_FILE");
            if ((Has("--system-test")||Has("--compiler-test")||Has("--computer-test")||Has("--firmware-test")||Has("--library-test")||Has("--draw-test")||Has("--assembly-test")||Has("--pcb-test")||Has("--logic-test")||Has("--rack-test")) && at>=0 && !Has("--test-project")) throw new DomainError("TEST_FILE_REQUIRED");
            if ((Has("--resume-test") || Has("--project-test")) && (at<0 || !Has("--test-project"))) throw new DomainError("TEST_FILE_REQUIRED");
            if (Has("--session-test") && at<0) throw new DomainError("TEST_FILE_REQUIRED");
            if(at>=0 && Has("--offline-test"))throw new DomainError("INVALID_LAB_FILE");
            if(at>=0)Session=new Inspector(startupFile=args[at+1],false);
            else if(temporary)Session=new Inspector(null,false);
            else
            {
                var folder=Has("--offline-test")?System.IO.Directory.CreateTempSubdirectory("mrlab-home-").FullName:ProjectFolder;
                Profile=new HomeProfile(folder);
                startupFile=Profile.Resume;
                if(Has("--offline-test") || Has("--home-capture") ||
                    startupFile==null && !Has("--bench") && !Has("--assembly") && !Has("--draw") && !Has("--legacy") && !Has("--spice"))
                {ShowHome();return;}
                Session=startupFile!=null?new Inspector(startupFile,false):
                    new Inspector(startupFile=System.IO.Path.Combine(folder,"LabA.mrlab"),true);
                RememberProject();
            }
            UpdateProjectTitle();
        }
        catch (Exception e)
        {
            GD.PrintErr("Project open failed: "+e.Message);
            RecoverStartup(e);
            SetProcess(false);
            SetProcessInput(false);
            if (Has("--project-test") || Has("--system-test") || Has("--compiler-test") || Has("--computer-test") || Has("--firmware-test") || Has("--library-test") || Has("--session-test") || Has("--draw-test") || Has("--assembly-test") || Has("--offline-test") || Has("--resume-test") || Has("--pcb-test") || Has("--logic-test") || Has("--rack-test") || Has("--capture")) GetTree().Quit(1);
            return;
        }
        StartWorkshop();
    }

    private void StartWorkshop()
    {
        model=new Node3D();AddChild(model);
        Board = new Breadboard(model);
        bool reference=Has("--legacy") || Has("--fault") || Has("--session-test") || Has("--smoke") ||
            (Has("--capture") && !Has("--project-test") && !Has("--system-test") && !Has("--compiler-test") && !Has("--computer-test") && !Has("--firmware-test") && !Has("--library-test") && !Has("--pcb-test") && !Has("--logic-test") && !Has("--rack-test") && !Has("--assembly") && !Has("--assembly-test") && !Has("--draw-test") && !Has("--draw"));
        if(!reference)Board.EnableWorkbench(model,Session.View.Camera,Session.View.Circuit!.Board.Layout);
        panel = new PanelView { OwnerLab = this, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(panel);panel.CheckDraftFiles();
        GetViewport().SizeChanged+=ResizeWorkspace;
        GetWindow().MouseExited+=ClearHover;
        ResizeWorkspace();
        if (Has("--fault")) SetLead(Socket.B11);
        else Changed();
        if (Has("--draw") || Has("--draw-test") ||
            (!panel.ResumeUnplacedLab() && !Has("--bench") && !Has("--assembly") && !Has("--assembly-test") &&
                Session.View.Circuit!.Drawing.Symbols.Count>0 && Session.View.Circuit.Board.Seats.Count==0)) panel.ToggleSheet();
        int at=Array.IndexOf(args,"--live-tick");
        if (Has("--assembly") && Has("--capture") && at>=0)
        {
            if(at+1>=args.Length || !int.TryParse(args[at+1],out int ticks) || ticks is <1 or >20000 ||
                !panel.CaptureLive(ticks))
            {
                GD.PrintErr("Invalid live capture or circuit");
                GetTree().Quit(1);
                return;
            }
        }
        if (Has("--capture-back")) Board.SetView(14, -43, 1);
        if (Has("--spice")) Simulate();
    }

    private void ClearHover()
    {
        Mouse=new(-100000,-100000);
        panel.QueueRedraw();
    }

    internal readonly BuildPanel Dock = new();
    internal void ResizeWorkspace()
    {
        var size=GetViewport().GetVisibleRect().Size;
        var layout=new WorkspaceLayout(size,panel.Reviewing?WorkspaceLayout.ClampDock(size,680):
            Dock.Hidden?0:WorkspaceLayout.ClampDock(size,Dock.Width));
        panel.AlignDrawing(Board.Layout,layout);
        panel.Position=layout.Offset;
        panel.Size=WorkspaceLayout.Reference;
        Board.Resize(layout);
        panel.ArrangeTools();
        panel.ResizePcb();
        panel.QueueRedraw();
    }

    internal void SetLead(Socket to)
    {
        if (Session.Current.Lead == to) return;
        Session.Send(Operation.Apply,new Edit(Change.Move,"J1",Member:"J1.1",Text:to.ToString()));
        Changed();
    }

    internal void Changed()
    {
        UpdateProjectTitle();
        cancel?.Cancel();
        Measurement = null;
        Failure = null;
        SolverState = "Analytical model";
        if (Board.IsWorkbench)
        {
            Board.BuildPhysical(Session.View.Circuit!);
            Board.Frame(Session.View.Camera??Board.InitialView);
            panel.SyncBoard();
        }
        else
        {
            Board.SetLead(Session.Current.Lead);
            Board.SetValues(Session.Current);
        }
        panel.RefreshDrawing();
        panel.QueueRedraw();
    }

    private void Simulate()
    {
        if (job != null) return;
        cancel = new();
        SolverState = "Running ngspice…";
        Failure = null;
        var snapshot = Session.Current;
        var token = cancel.Token;
        job = Task.Run(() => Transient.RunAsync(snapshot, TimeSpan.FromSeconds(10), token), token);
        panel.QueueRedraw();
    }

    private void PollSolver()
    {
        if (job is not { IsCompleted: true }) return;
        try
        {
            var result = job.GetAwaiter().GetResult();
            if (result.Revision == Session.Current.Revision)
            {
                Measurement = result;
                SolverState = "ngspice points";
                if (!result.Matches(Session.Current)) Failure = "ngspice outside tolerance · check log";
                GD.Print($"SPICE_MATCH {result.Matches(Session.Current)} {result.Log}");
            }
        }
        catch (OperationCanceledException) { SolverState = "Analytical model"; }
        catch (Exception ex)
        {
            if (cancel?.IsCancellationRequested != true)
            {
                Failure = ex is System.ComponentModel.Win32Exception ? "ngspice not found on PATH" : "Solver failed · see log";
                SolverState = "Analytical model";
                GD.PrintErr(ex.Message);
            }
        }
        finally
        {
            cancel?.Dispose();
            cancel = null;
            job = null;
            panel.QueueRedraw();
        }
    }

    private void Command(string action)
    {
        switch (action)
        {
            case "editor": panel.ToggleSheet(); break;
            case "fault": SetLead(Socket.B11); break;
            case "repair": SetLead(Socket.B10); break;
            case "undo": if (Session.CanUndo) { Session.Send(Operation.Undo); Changed(); } break;
            case "redo": if (Session.CanRedo) { Session.Send(Operation.Redo); Changed(); } break;
            case "R1": case "R2": case "C1": Session.Cycle(action); Changed(); break;
            case "save": Session.Send(Operation.Save); break;
            case "orbit": Board.SetView(-12,53, Board.Separation); break;
            case "reset": Board.SetView(-12,53,0); break;
            case "plan": Board.SetView(0,90,Board.Separation); break;
            case "flip": Board.SetView(Board.Yaw,-Board.Tilt,Board.Separation); break;
            case "turn": Board.SetView(Board.Yaw+90,Board.Tilt,Board.Separation); break;
            case "layers": Board.SetView(-12,34,Board.Separation > 0 ? 0 : 1); break;
            case "spice": Simulate(); break;
            case "compare": Compare = !Compare; break;
        }
        panel.QueueRedraw();
    }

    private void Drag(Vector2 pos)
    {
        if (slider)
        {
            var t = Math.Clamp((pos.X-PanelView.Track.Position.X)/PanelView.Track.Size.X,0,1);
            Board.SetView(Board.Yaw, Math.Abs(Board.Tilt)>65 ? 38 * Math.Sign(Board.Tilt) : Board.Tilt,t);
        }
        if (cursor) CursorMs = Math.Clamp((pos.X-PanelView.Plot.Position.X)/PanelView.Plot.Size.X*50,0,50);
    }

    public override void _Input(InputEvent e)
    {
        if(panel==null || panel.AwaitingChoice)return;
        if(Session.Persistent && !panel.ProjectDialog && e is InputEventKey
            {Pressed:true,Echo:false,CtrlPressed:true,Keycode:Key.W})
        {
            GetViewport().SetInputAsHandled();CloseProject();return;
        }
        if(e is InputEventMouse && panel.Position!=Vector2.Zero)
            e=panel.MakeInputLocal(e);
        if(panel.SearchInput(e) || panel.ReadingInput(e) || panel.ModuleInput(e))return;
        if(panel.AccessInput(e))return;
        if(panel.ProjectDialog)
        {
            if(e is InputEventMouse pointer)Mouse=pointer.Position;
            panel.ProjectInput(e);
            return;
        }
        if((Board.IsWorkbench || panel.Drawing) && panel.OnWorkspace)
        {
            if(e is InputEventMouse pointer)Mouse=pointer.Position;
            if(panel.WorkspaceInput(e))return;
        }
        if(Board.IsWorkbench && panel.ComputerOpen)
        {
            if(e is InputEventMouse cm)Mouse=cm.Position;
            panel.ComputerInput(e);return;
        }
        if(Board.IsWorkbench && !panel.LibraryOpen && !panel.FirmwareOpen && panel.CanOpenLibrary &&
           e is InputEventKey {Pressed:true,Echo:false,Keycode:Key.F12})
        {panel.ToggleComputer();return;}
        if(Board.IsWorkbench && panel.FirmwareOpen)
        {
            if(e is InputEventMouse fm)Mouse=fm.Position;
            panel.FirmwareInput(e);return;
        }
        if(Board.IsWorkbench && !panel.LibraryOpen && panel.CanOpenLibrary &&
           e is InputEventKey {Pressed:true,Echo:false,Keycode:Key.F11})
        {panel.ToggleFirmware();return;}
        if(Board.IsWorkbench && panel.LibraryOpen)
        {
            if(e is InputEventMouse pointer)Mouse=pointer.Position;
            panel.LibraryInput(e);return;
        }
        if(Board.IsWorkbench && panel.CanOpenLibrary && e is InputEventKey {Pressed:true,Echo:false,Keycode:Key.F10})
        {panel.ToggleLibrary();return;}
        if(Board.IsWorkbench && panel.PcbOpen)
        {
            if(e is InputEventMouse mouse)Mouse=mouse.Position;
            panel.PcbInput(e);return;
        }
        if(Board.IsWorkbench && panel.CanOpenPcb && e is InputEventKey {Pressed:true,Echo:false,Keycode:Key.F9})
        {panel.TogglePcb();return;}
        if(Board.IsWorkbench && panel.DigitalOpen)
        {
            if(e is InputEventMouse digital)Mouse=digital.Position;
            panel.LogicInput(e);return;
        }
        if(Board.IsWorkbench && panel.CanOpenLogic && e is InputEventKey {Pressed:true,Echo:false,Keycode:Key.F8})
        {panel.ToggleLogic();return;}
        if(Board.IsWorkbench && panel.StationOpen)
        {
            if(e is InputEventMouse pos)Mouse=pos.Position;
            panel.StationInput(e);return;
        }
        if(Board.IsWorkbench && !panel.EditingField && e is InputEventKey {Pressed:true,Echo:false,Keycode:Key.F7})
        {panel.ToggleStation();return;}
        if (!Board.IsWorkbench && e is InputEventKey { Pressed:true,Echo:false,Keycode:Key.Tab } && !panel.EditingField)
        { panel.ToggleSheet(); return; }
        if (!panel.Drawing && Board.IsWorkbench)
        {
            if(e is InputEventMouse pointer) Mouse=pointer.Position;
            panel.HandleBoard(e);
            return;
        }
        if (panel.Drawing)
        {
            if (e is InputEventMouse motion) Mouse=motion.Position;
            panel.HandleDrawing(e);
            return;
        }
        if (e is InputEventKey { Pressed:true, Echo:false } key)
        {
            if (key.Keycode is Key.Left or Key.Right)
                CursorMs = Math.Clamp(CursorMs+(key.Keycode==Key.Left?-.5:.5),0,50);
            Command(key.Keycode switch
            {
                Key.J => Session.Current.Connected ? "fault" : "repair",
                Key.Z when key.CtrlPressed => key.ShiftPressed ? "redo" : "undo",
                Key.Y when key.CtrlPressed => "redo", Key.F => "flip", Key.R => "turn", Key.L => "layers",
                Key.P => "plan", Key.Home => "reset", Key.S => key.CtrlPressed ? "save" : "spice",
                Key.Key1 => "R1", Key.Key2 => "R2", Key.Key3 => "C1", Key.C => "compare", _ => ""
            });
        }
        if (e is InputEventMouseMotion m)
        {
            Mouse = m.Position;
            if (orbit) Board.SetView(Board.Yaw-m.Relative.X*.36f,Board.Tilt+m.Relative.Y*.35f,Board.Separation);
            Drag(Mouse);
            panel.QueueRedraw();
        }
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b) return;
        Mouse = b.Position;
        if (!b.Pressed) { orbit = slider = cursor = false; return; }
        foreach (var (zone, name) in panel.Buttons)
            if (zone.HasPoint(Mouse)) { Command(name); return; }
        slider = PanelView.Track.Grow(10).HasPoint(Mouse);
        cursor = PanelView.Plot.HasPoint(Mouse);
        Drag(Mouse);
        if (!slider && !cursor && PanelView.BenchArea.HasPoint(Mouse))
        {
            var pick = Board.Pick(Mouse);
            if (pick.HasValue && Board.Tilt > 0) SetLead(pick.Value);
            else orbit = true;
        }
        panel.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if(home!=null){if(Has("--offline-test") || Has("--home-capture"))HomeTrial();return;}
        panel.ArrangeTools();
        panel.PollModules();
        if (!panel.ModuleBusy && Session.Refresh()) Changed();
        PollSolver();
        panel.PollMeasurement();
        panel.TickScope(delta);
        panel.PollStation();
        if(panel.PcbOpen)panel.SyncPcb();
        if(panel.FirmwareOpen)panel.SyncFirmware();
        if(panel.ComputerOpen)panel.SyncComputer();
        panel.Pulse(delta);
        frames++;
        if(Has("--offline-test")){HomeTrial();return;}
        if(Has("--project-test"))
        {
            try{TestProjects();}
            catch(Exception e){GD.PrintErr("Project stage "+projectStage+": "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--system-test"))
        {
            try{TestSystem();}
            catch(Exception e){GD.PrintErr("System stage "+osStage+": "+panel.CpuNote+" / "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--compiler-test"))
        {
            try{TestCompiler();}
            catch(Exception e){GD.PrintErr("Byte stage "+byteStage+": "+panel.CpuNote+" / "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--computer-test"))
        {
            try{TestComputer();}
            catch(Exception e){GD.PrintErr("Computer stage "+cpuStage+": "+panel.CpuNote+" / "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--firmware-test"))
        {
            try{TestFirmware();}
            catch(Exception e){GD.PrintErr("Firmware stage "+fwStage+": "+panel.FirmwareNote+" / "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--library-test"))
        {
            try {TestLibrary();}
            catch(Exception e){GD.PrintErr("Library stage "+shelfStage+": "+panel.LibraryNotice+" / "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--pcb-test"))
        {
            try {TestPcb();}
            catch(Exception e){GD.PrintErr("PCB stage "+boardStage+": "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--logic-test"))
        {
            try {TestLogic();}
            catch(Exception e){GD.PrintErr("Logic stage "+logicStage+": "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--rack-test"))
        {
            try {TestRack();}
            catch(Exception e){GD.PrintErr("Instrument stage "+rackStage+": "+panel.StationNotice+" / "+e);GetTree().Quit(1);}
            return;
        }
        if(Has("--assembly-test") || Has("--resume-test"))
        {
            try {TestAssembly();}
            catch(Exception e){GD.PrintErr("Assembly stage "+assemblyStage+": "+e);GetTree().Quit(1);}
            return;
        }
        if (Has("--draw-test"))
        {
            try { TestDrawing(); }
            catch (Exception e) { GD.PrintErr(e);GetTree().Quit(1); }
            return;
        }
        if (Has("--session-test"))
        {
            if (frames==6)
            {
                if (Session.Title!="Lab A   /   RC response" || Session.Current!=new Build(0,Socket.B10))
                { GetTree().Quit(1); return; }
                _Input(new InputEventKey { Keycode=Key.Key1, Pressed=true });
                if (Session.Current.R1Ohm!=1500 || Session.Current.Revision!=1)
                { GetTree().Quit(1); return; }
                GD.Print("INSPECTOR_EDIT_OK");
            }
            if (frames>6 && Session.Current.Revision>=2 && (observed+=delta)>.4)
            {
                if (Session.Current==new Build(2,Socket.B10) && Session.CanRedo)
                { GD.Print("INSPECTOR_UNDO_OK"); GetTree().Quit(); }
                else GetTree().Quit(1);
            }
        }
        if (frames == 6 && Has("--smoke"))
        {
            try
            {
                var original = Session.Current;
                foreach (int angle in new[] {0,90,180,270})
                foreach (int tilt in new[] {90,53,-53})
                foreach (float gap in new[] {0f,1f})
                {
                    Board.SetView(angle,tilt,gap);
                    foreach (var socket in new[] {Socket.B10,Socket.B11})
                        if (Board.Pick(Board.Screen(socket.ToString())) != socket)
                            throw new Exception("Picking drifted at " + angle);
                }
                if (Session.Current != original) throw new Exception("View edit changed circuit");
                Command("reset");
                var hole = Board.Screen("B11");
                ClickAt(hole);
                if (Session.Current.Connected) throw new Exception("Missing fault");
                Command("undo");
                if (!Session.Current.Connected) throw new Exception("Undo failed");
                _Input(new InputEventKey { Keycode = Key.J, Pressed = true });
                if (Session.Current.Connected) throw new Exception("J shortcut did not move the lead");
                _Input(new InputEventKey { Keycode = Key.Z, CtrlPressed=true, Pressed = true });
                if (!Session.Current.Connected) throw new Exception("Z shortcut did not repair the circuit");
                GD.Print("BENCH_SMOKE_OK");
                GetTree().Quit();
            }
            catch (Exception error) { GD.PrintErr(error); GetTree().Quit(1); }
        }
        if (frames > 8 && Has("--capture") && job == null && !Has("--draw-test"))
        {
            using var image = GetViewport().GetTexture().GetImage();
            var path = OS.GetEnvironment("BENCH_SCREENSHOT");
            var status = image.SavePng(path);
            GD.Print($"BENCH_CAPTURE {path} {status}");
            GetTree().Quit(status == Error.Ok && (!Has("--spice") || Measurement?.Matches(Session.Current) == true) ? 0 : 1);
        }
    }

    public override void _ExitTree()
    {
        if(panel!=null)
        {
            GetViewport().SizeChanged-=ResizeWorkspace;
            GetWindow().MouseExited-=ClearHover;
        }
        cancel?.Cancel();
        panel?.EndProject();
        Session?.Dispose();
    }
}
