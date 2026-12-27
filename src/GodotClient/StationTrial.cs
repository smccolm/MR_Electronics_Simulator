using Godot;
using System;
using System.Linq;
using Workshop.Instruments;
using Workshop.Projects;

namespace Workshop;

public partial class Lab
{
    private int rackStage=-4;

    private void RackImage(string name)
    {
        if(!Has("--capture"))return;
        string path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("rack.png",StringComparison.Ordinal))throw new Exception("Expected rack.png");
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.SavePng(path[..^8]+name+".png")!=Error.Ok)throw new Exception("Image capture failed");
    }

    private void RackEntry(string name,string value)
    {
        ClickControl(panel.Buttons.First(p=>p.Command.StartsWith("edit/"+name+"/")).Command);
        foreach(char c in value)_Input(new InputEventKey{Pressed=true,Unicode=c});
        _Input(new InputEventKey{Pressed=true,Keycode=Key.Enter});
    }

    private void TestRack()
    {
        if(frames<5 || panel.StationBusy)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        var run=panel.Shot;
        switch(rackStage++)
        {
            case -4:
                _Input(new InputEventKey{Pressed=true,Keycode=Key.Tab});
                if(GetViewport().GuiGetFocusOwner()?.AccessibilityName!="Build")
                    throw new Exception("Tab must reach Build");
                _Input(new InputEventKey{Pressed=true,Keycode=Key.Enter});break;
            case -3:
                _Input(new InputEventKey{Pressed=true,Keycode=Key.Down});
                if(GetViewport().GuiGetFocusOwner()?.AccessibilityName=="Build")
                    throw new Exception("Menu did not receive focus");
                _Input(new InputEventKey{Pressed=true,Keycode=Key.Escape});break;
            case -2:ClickControl("menu/Tools");break;
            case -1:
                if(Session.Persistent && (Session.Title!="Signal lab" || Session.Current.Revision!=0))
                    throw new Exception("Requires blank instrument test project.");
                ClickControl("rack");break;
            case 0:
                if(!panel.StationOpen || run!=null || panel.StationNotice=="")
                    throw new Exception("An unconnected project must not produce a trace");
                GD.Print("RACK_EMPTY_OK");RackImage("empty-rack");ClickControl("tryFilter");break;
            case 1:
                if(!panel.StationOpen || run?.Setup.Target!=Fixture.Filter || Math.Abs(run.A.Hz!.Value-128)>.001)
                    throw new Exception("Filter launch failed");
                GD.Print("RACK_FILTER "+Wire.Encode(new{run.A.Hz,run.B.Vpp,run.TriggerMs,run.Spectrum.Dominant}));
                RackImage("rack");ClickControl("slope");break;
            case 2:
                if(Math.Abs(run!.TriggerMs!.Value-11.71875)>.001)throw new Exception("Falling trigger");
                ClickControl("source");break;
            case 3:
                if(run!.Setup.Scope!.Trigger!=Channel.B)throw new Exception("Trigger input");
                ClickAt(new Vector2(352,288));
                ClickControl("sect/Study");break;
            case 4:RackEntry("idea","Without C1 the output follows the input.");break;
            case 5:ClickControl("pin");break;
            case 6:ClickControl("fault");break;
            case 7:
                if(run!.Diagnosis.Finding!="No filtering detected" || run.Setup.Hypothesis.Length<20)
                    throw new Exception("Fault or prediction missing");
                ClickControl("hint");break;
            case 8:ClickControl("answer");break;
            case 9:
                RackImage("compare");ClickControl("refStyle");ClickControl("refStyle");
                if(Session.Persistent)ClickControl("export");break;
            case 10:if(Session.Persistent)ClickControl("history");break;
            case 11:
                if(Session.Persistent && !panel.StationNotice.StartsWith("History"))throw new Exception("Archive recall failed");
                ClickControl("lab/Amplifier");break;
            case 12:ClickControl("fault");break;
            case 13:
                if(run!.Diagnosis.Finding!="Collector clipping")throw new Exception("No clipping");
                ClickControl("answer");break;
            case 14:RackImage("clipping");ClickControl("lab/Signal");break;
            case 15:ClickControl("sect/Source");break;
            case 16:RackEntry("hz","4096");break;
            case 17:ClickControl("shape");break;
            case 18:ClickControl("chart/Spectrum");break;
            case 19:
                if(run!.Setup.Drive!.Shape!=ShapeKind.Square || run.Spectrum.Dominant.Hz!=4096)
                    throw new Exception("Generator or FFT mismatch");
                RackImage("spectrum");ClickControl("lab/Curve");break;
            case 20:
                if(Math.Abs((run!.Test?.Value??0)-2)>1e-6)throw new Exception("Curve tracer mismatch");
                ClickControl("sect/Meter");break;
            case 21:RackImage("curve");ClickControl("lab/Led");break;
            case 22:ClickControl("hold");break;
            case 23:ClickControl("sect/Source");break;
            case 24:RackEntry("ohm","1000");break;
            case 25:
                if(run!.Setup.Ohms!=330)throw new Exception("Hold changed samples");
                ClickControl("single");break;
            case 26:
                if(Math.Abs(run!.PeakMa-3200.0/1010)>.001)throw new Exception("Single failed");
                ClickControl("lab/Filter");break;
            case 27:ClickControl("sect/Study");break;
            case 28:ClickControl("sweep");break;
            case 29:
                if(!panel.StationNotice.StartsWith("Sweep"))throw new Exception("No sweep");
                ClickControl("closeRack");break;
            case 30:
                if(panel.StationOpen || Session.Current.Revision!=0)throw new Exception("Study edited the circuit");
                _Input(new InputEventKey{Pressed=true,Keycode=Key.F7});break;
            case 31:
                if(panel.Shot!=null || panel.StationNotice=="")throw new Exception("Demo leaked into project");
                GD.Print("RACK_INPUT_OK");GetTree().Quit();break;
        }
    }
}
