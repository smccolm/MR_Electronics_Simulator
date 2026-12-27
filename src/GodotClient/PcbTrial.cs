using System;
using System.Linq;
using Godot;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class PanelView
{
    internal void CheckPcbPixels()
    {
        var window=PcbStage.Window;
        var expected=window.Size*((Vector2)GetWindow().Size/Workspace.Size);
        var pixels=stage!.Surface.Size;
        if(((Vector2)pixels).DistanceTo(expected)>.75f)
            throw new Exception($"PCB resolution {pixels} does not match {expected}");
        var trace=copper.Tracks.First(t=>t.Net==Lens.Net && t.Layer==1);
        var midpoint=(stage.CopperPoint(trace.Start,1)+stage.CopperPoint(trace.End,1))*.5f;
        if(stage.TrackAt(midpoint)!=Lens.Net)throw new Exception("PCB track picking drifted");
        GD.Print($"PCB_NATIVE_OK pixels={pixels} pick={Lens.Net}");
    }
}

public partial class Lab
{
    private int boardStage=-1;
    private long boardRevision;
    private string boardOriginal="";

    private void PcbImage(string name)
    {
        if(!Has("--capture"))return;
        string path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("pcb.png",StringComparison.Ordinal))throw new Exception("Expected pcb.png");
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.SavePng(path[..^7]+name+".png")!=Error.Ok)throw new Exception("Image capture failed");
    }

    private void TestPcb()
    {
        if(frames<6)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        var layout=Session.View.Circuit!.Layout;
        var lens=Session.View.Views?.Current??new PcbView();
        void Press(Key code)=>_Input(new InputEventKey{Pressed=true,Keycode=code});
        void Same()
        {
            if(Session.Current.Revision!=boardRevision || Wire.Encode(Pcb.Build(layout))!=boardOriginal)
                throw new Exception("View changed stored board");
        }
        switch(boardStage++)
        {
            case -1:ClickControl("menu/Tools");break;
            case 0:
                if(Session.Persistent && (Session.Title!="Board lab" || Session.Current.Revision!=0))
                    throw new Exception("Use a fresh board trial project");
                ClickControl("logic");break;
            case 1:ClickControl("probe:P");break;
            case 2:ClickControl("pcb");break;
            case 3:
                if(!panel.PcbOpen || lens.Net!="P" || !panel.CheckBoard.Ok)throw new Exception("Cross-probe from logic");
                boardRevision=Session.Current.Revision;boardOriginal=Wire.Encode(Pcb.Build(layout));
                ClickControl("mode:Package");break;
            case 4:PcbImage("pdip");ClickControl("net:Y");break;
            case 5:ClickControl("home");break;
            case 6:ClickControl("page:Layers");break;
            case 7:PcbImage("pcb");ClickControl("store:A");break;
            case 8:ClickControl("show:1");break;
            case 9:ClickControl("opacity:3:-10");break;
            case 10:ClickControl("gap:17");break;
            case 11:ClickControl("gap:17");break;
            case 12:Press(Key.F);break;
            case 13:Press(Key.R);break;
            case 14:Press(Key.R);break;
            case 15:
                PcbImage("underside");Same();
                if(!lens.Back || lens.Net!="Y" || lens.Gap!=100 || lens.Turns!=2 || lens.Alpha(1)!=0 || lens.Alpha(3)!=90)
                    throw new Exception("Wrong exploded stack");
                ClickControl("store:B");break;
            case 16:ClickControl("flip");break;
            case 17:ClickControl("turn");break;
            case 18:ClickControl("turn");break;
            case 19:
                Same();
                if(lens.Back || lens.Turns!=0)throw new Exception("Turn or flip drift");
                ClickControl("recall:A");break;
            case 20:
                if(lens.Gap!=66 || lens.Alpha(1)!=100)throw new Exception("Recall view");
                ClickControl("mode:Plan");break;
            case 21:ClickControl("parts");break;
            case 22:
                if(Has("--capture"))panel.CheckPcbPixels();
                PcbImage("tracks");ClickControl("depth:1");break;
            case 23:ClickControl("solo:2");break;
            case 24:
                if(lens.Solo!=2 || lens.Alpha(1)!=0)throw new Exception("Layer isolation");
                ClickControl("home");break;
            case 25:ClickControl("lock:2");break;
            case 26:
                if(!Pcb.Locked(layout,2))throw new Exception("Plane lock");
                ClickControl("lock:2");break;
            case 27:ClickControl("mode:Section");break;
            case 28:PcbImage("section");ClickControl("show:2");break;
            case 29:ClickControl("page:Build");break;
            case 30:ClickControl("fault:Ground");break;
            case 31:
                if(lens.Alpha(2)!=0 || !panel.CheckBoard.Issues.Any(i=>i.Code=="PLANE_SHORT"))
                    throw new Exception("Hidden short");
                PcbImage("short");ActivateWithKeys("L2 hidden");
                if(Session.View.Views!.Current.Alpha(2)==0 || Session.View.Circuit!.Layout.Fault!="Ground")
                    throw new Exception("Reveal should change visibility only");
                ClickControl("undo");break;
            case 32:
                if(!panel.CheckBoard.Ok)throw new Exception("Undo short");
                ClickControl("mode:Package");break;
            case 33:ClickControl("sku:PW");break;
            case 34:
                if(panel.CheckBoard.Placed || layout.Footprint!="N")throw new Exception("Footprint silently changed");
                PcbImage("package");ClickControl("place");break;
            case 35:
                if(!panel.CheckBoard.Ok || layout.Footprint!="PW")throw new Exception("Refit failed");
                ClickControl("undo");break;
            case 36:
                if(panel.CheckBoard.Placed)throw new Exception("Undo refit");
                ClickControl("redo");break;
            case 37:ClickControl("home");break;
            case 38:ClickControl("page:Routes");break;
            case 39:ClickControl("select:Compact");break;
            case 40:
                if(layout.Route!="Back")throw new Exception("Preview applied");
                PcbImage("routes");ClickControl("accept");break;
            case 41:
                if(layout.Route!="Compact" || !panel.CheckBoard.Ok)throw new Exception("Proposal not accepted");
                Press(Key.F9);break;
            case 42:
                if(!panel.DigitalOpen || panel.LogicProbe!="Y" || Session.View.Circuit!.Digital?.Probe!="P")throw new Exception("Return probe");
                Press(Key.F8);break;
            case 43:Press(Key.F8);break;
            case 44:ClickControl("kit:Counter");break;
            case 45:boardRevision=Session.Current.Revision;Press(Key.F9);break;
            case 46:Press(Key.F8);break;
            case 47:
                if(Session.Current.Revision!=boardRevision || Session.View.Circuit!.Digital?.Module!="Counter")
                    throw new Exception("Inspecting PCB overwrote logic");
                ClickControl("useXor");panel.ResolveChoice(0);break;
            case 48:
                if(Session.Current.Revision!=boardRevision)throw new Exception("Canceled XOR");
                ClickControl("useXor");panel.ResolveChoice(1);break;
            case 49:
                if(Session.View.Circuit!.Digital?.Module!="Xor")throw new Exception("Adopt XOR");
                ClickControl("undo");break;
            case 50:
                if(Session.View.Circuit!.Digital?.Module!="Counter")throw new Exception("Restore logic");
                GD.Print("PCB_INPUT_OK "+Session.Current.Revision);GetTree().Quit();break;
        }
    }
}
