using Godot;
using System;
using System.Threading;
using System.Threading.Tasks;
using Workshop.Core;
using Workshop.Ngspice;

namespace Workshop;

public partial class Lab : Node3D
{
    internal readonly Bench Session = new();
    internal Breadboard Board { get; private set; } = null!;
    internal Capture? Measurement { get; private set; }
    internal string SolverState { get; private set; } = "Analytical model";
    internal string? Failure { get; private set; }
    internal bool Running => job is { IsCompleted: false };
    internal double CursorMs { get; private set; } = 5;
    internal bool Compare { get; private set; } = true;
    internal Vector2 Mouse { get; private set; } = new(-1,-1);
    private PanelView panel = null!;
    private Task<Capture>? job;
    private CancellationTokenSource? cancel;
    private bool orbit, slider, cursor;
    private int frames;
    private readonly string[] args = OS.GetCmdlineUserArgs();
    private bool Has(string flag) => Array.IndexOf(args, flag) >= 0;

    public override void _Ready()
    {
        if (Has("--benchmark"))
        {
            AddChild(new RenderTrial());
            SetProcess(false);
            SetProcessInput(false);
            return;
        }
        Board = new Breadboard(this);
        panel = new PanelView { OwnerLab = this, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (Has("--fault")) Session.Apply(new(0, Socket.B11));
        Board.SetLead(Session.Current.Lead);
        if (Has("--capture-back")) Board.SetView(14, -43, 1);
        if (Has("--spice")) Simulate();
    }

    internal void SetLead(Socket to)
    {
        if (Session.Current.Lead == to) return;
        Session.Apply(new(Session.Current.Revision,to));
        Changed();
    }

    private void Changed()
    {
        cancel?.Cancel();
        Measurement = null;
        Failure = null;
        SolverState = "Analytical model";
        Board.SetLead(Session.Current.Lead);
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
            case "fault": SetLead(Socket.B11); break;
            case "repair": SetLead(Socket.B10); break;
            case "undo": if (Session.CanUndo) { Session.Undo(); Changed(); } break;
            case "redo": if (Session.CanRedo) { Session.Redo(); Changed(); } break;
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
        if (e is InputEventKey { Pressed:true, Echo:false } key)
        {
            if (key.Keycode is Key.Left or Key.Right)
                CursorMs = Math.Clamp(CursorMs+(key.Keycode==Key.Left?-.5:.5),0,50);
            Command(key.Keycode switch
            {
                Key.J => Session.Current.Connected ? "fault" : "repair",
                Key.Z => key.ShiftPressed ? "redo" : "undo",
                Key.Y => "redo", Key.F => "flip", Key.R => "turn", Key.L => "layers",
                Key.P => "plan", Key.Home => "reset", Key.S => "spice", Key.C => "compare", _ => ""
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
        PollSolver();
        frames++;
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
                _Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = hole, Pressed = true });
                _Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = hole, Pressed = false });
                if (Session.Current.Connected) throw new Exception("Missing fault");
                Command("undo");
                if (!Session.Current.Connected) throw new Exception("Undo failed");
                _Input(new InputEventKey { Keycode = Key.J, Pressed = true });
                if (Session.Current.Connected) throw new Exception("J shortcut did not move the lead");
                _Input(new InputEventKey { Keycode = Key.Z, Pressed = true });
                if (!Session.Current.Connected) throw new Exception("Z shortcut did not repair the circuit");
                GD.Print("BENCH_SMOKE_OK");
                GetTree().Quit();
            }
            catch (Exception error) { GD.PrintErr(error); GetTree().Quit(1); }
        }
        if (frames > 8 && Has("--capture") && job == null)
        {
            using var image = GetViewport().GetTexture().GetImage();
            var path = OS.GetEnvironment("BENCH_SCREENSHOT");
            var status = image.SavePng(path);
            GD.Print($"BENCH_CAPTURE {path} {status}");
            GetTree().Quit(status == Error.Ok && (!Has("--spice") || Measurement?.Matches(Session.Current) == true) ? 0 : 1);
        }
    }

    public override void _ExitTree() => cancel?.Cancel();
}
