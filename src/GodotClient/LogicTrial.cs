using Godot;
using System;
using System.Linq;
using Workshop.Projects;

namespace Workshop;

public partial class Lab
{
    private int logicStage=-1;
    private double sharedCursor;

    private void LogicImage(string name)
    {
        if(!Has("--capture"))return;
        string path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("logic.png",StringComparison.Ordinal))throw new Exception("Expected logic.png");
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.SavePng(path[..^9]+name+".png")!=Error.Ok)throw new Exception("Image capture failed");
    }

    private void TestLogic()
    {
        if(frames<5 || panel.StationBusy)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        void KeyPress(Key code)=>_Input(new InputEventKey{Pressed=true,Keycode=code});
        void Enter(string value)
        {
            foreach(char c in value)_Input(new InputEventKey{Pressed=true,Unicode=c});
            KeyPress(Key.Enter);
        }
        var trace=panel.HistoryTrace;
        var page=Session.View.Circuit!.Digital;
        switch(logicStage++)
        {
            case -1:ClickControl("menu/Tools");break;
            case 0:
                if(Session.Persistent && (Session.Title!="Logic lab" || Session.Current.Revision!=0))
                    throw new Exception("Requires blank logic test project.");
                ClickControl("logic");break;
            case 1:
                if(!panel.DigitalOpen)throw new Exception("Missing logic workspace");
                ActivateWithKeys("Inspect row 3");break;
            case 2:
                if(Session.Current.Revision!=0)throw new Exception("Inspecting a truth row edited the project");
                ClickControl("applyRow");ClickControl("probe:P");break;
            case 3:
                if(page?.Probe!="P" || trace.Final["P"]!='1' || trace.Final["Y"]!='1')throw new Exception("XOR row or internal probe");
                LogicImage("logic");ClickControl("mode");break;
            case 4:
                if(page!.Timed || !trace.Events.Any(e=>e.Delta>0))throw new Exception("Ideal mode");
                ClickControl("kit:Full");break;
            case 5:ClickControl("view:Gates");break;
            case 6:ClickControl("probe:H1/X/P");break;
            case 7:
                if(page!.Probe!="H1/X/P" || !trace.Final.ContainsKey("H2/X/P"))throw new Exception("Nested instance");
                LogicImage("gates");ClickControl("kit:Counter");break;
            case 8:
                if(trace.Samples[^1].Outputs!="1000")throw new Exception("Counter demo");
                KeyPress(Key.Space);break;
            case 9:
                if(trace.Samples[^1].Outputs!="1001" || panel.SelectedLogicRow!=17)throw new Exception("Clock step or active state");
                GD.Print("LOGIC_HISTORY "+Wire.Encode(trace.Events));
                LogicImage("counter");
                var original=Wire.Encode(page);
                ClickControl("row:0");
                if(Wire.Encode(Session.View.Circuit!.Digital)!=original)throw new Exception("Row inspection replaced the sequence");
                KeyPress(Key.Enter);
                if(Wire.Encode(Session.View.Circuit!.Digital)==original)throw new Exception("Transition did not start");
                ClickControl("undo");
                if(Wire.Encode(Session.View.Circuit!.Digital)!=original)throw new Exception("Counter history lost");
                ClickControl("kit:Drivers");break;
            case 10:
                if(!trace.Diagnostics.Any(a=>a.Code=="CONTENTION"))throw new Exception("Bus conflict");
                ClickControl("kit:Floating");break;
            case 11:
                if(trace.Final["Loose"]!='Z')throw new Exception("Undriven net");
                ClickControl("kit:Loop");break;
            case 12:
                if(trace.Complete)throw new Exception("Feedback guard");
                ClickControl("formula");Enter("Parity = A ^ B ^ C");break;
            case 13:
                if(page!.Module!="Parity")throw new Exception("Expression");
                ClickControl("view:Vectors");break;
            case 14:ClickControl("add");Enter("350 010 1");break;
            case 15:
                if(trace.Samples[^1].Passed!=true)throw new Exception("Expected output");
                KeyPress(Key.F8);break;
            case 16:KeyPress(Key.F7);break;
            case 17:ClickControl("lab/Filter");break;
            case 18:ClickControl("logic");break;
            case 19:ClickControl("threshold");Enter("-0.3 0.3 1");break;
            case 20:
                if(panel.Boundary?.At(1953125)!='1')throw new Exception("Threshold conversion");
                Pointer(new InputEventMouseButton{Position=new(704,695),ButtonIndex=MouseButton.Right,Pressed=true});
                PressAt(new(704,695),false);
                sharedCursor=panel.CursorY;
                if(Math.Abs(sharedCursor-panel.Boundary.EndNs*545.0/789*1e-6)>.000002)
                    throw new Exception("Digital cursor");
                break;
            case 21:
                LogicImage("thresholds");ClickControl("cross:1");sharedCursor=panel.CursorY;
                if(Math.Abs(sharedCursor-panel.Boundary!.Events[1].Ns*1e-6)>1e-10)throw new Exception("Crossing time");
                ClickControl("precision");break;
            case 22:LogicImage("crossing");ClickControl("edges:8");break;
            case 23:ClickControl("edges:-8");ClickControl("kit:Counter");break;
            case 24:ClickControl("undo");break;
            case 25:ClickControl("analog");break;
            case 26:ClickControl("return");break;
            case 27:
                if(panel.DigitalOpen || !panel.StationOpen || panel.CursorY!=sharedCursor)
                    throw new Exception("Scope cursor synchronization");
                GD.Print("LOGIC_INPUT_OK");GetTree().Quit();break;
        }
    }
}
