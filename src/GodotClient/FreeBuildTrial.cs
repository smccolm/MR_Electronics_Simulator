using Godot;
using System;
using Workshop.Core;

namespace Workshop;

public partial class Lab
{
    private int freeStage;
    private long firstReading;
    private Guid dividerId;

    // Runs only inside the disposable --project-test after testing the old lab.
    private void TestFreeBuild()
    {
        void Hit(Key code,bool ctrl=false,bool shift=false)=>
            _Input(new InputEventKey{Keycode=code,Pressed=true,CtrlPressed=ctrl,ShiftPressed=shift});
        void TextEntry(string value)
        {
            foreach(char c in value)_Input(new InputEventKey{Pressed=true,Unicode=c});
            Hit(Key.Enter);
        }
        void SocketClick(string socket)=>ClickAt(Board.ProjectSocket(socket));
        void Pair(string a,string b){SocketClick(a);SocketClick(b);}
        void Measure()
        {
            if(!panel.CurrentReading || panel.Displayed is not {Target:"assembly"} result ||
               Math.Abs(result.Raw.DcA-5)>.00001 || Math.Abs(result.Raw.DcB-2.5)>.00001)
                throw new Exception("Expected a 5 V / 2.5 V divider. "+panel.Notice);
        }
        var view=Session.View;
        var circuit=view.Circuit!;
        var seats=circuit.Board.Seats;
        switch(freeStage++)
        {
            case 0:ClickControl("menu/Build");break;
            case 1:ClickControl("newBuild");break;
            case 2:panel.ProjectField!.Text="Free divider";Hit(Key.Enter);break;
            case 3:
                if(panel.Drawing || seats.Count!=0 || circuit.Drawing.Symbols.Count!=0 || view.Revision!=0 ||
                    view.Title!="Free divider")throw new Exception("New build reused the old project");
                dividerId=view.ProjectId!.Value;
                ClickControl("topView");ClickControl("tab/Power");break;
            case 4:ClickControl("add/step");Pair("P1","N1");break;
            case 5:ClickControl("tab/Components");break;
            case 6:ClickControl("add/resistor");Hit(Key.E);TextEntry("1500");Pair("A3","A8");break;
            case 7:
                if(seats["R1"].Value!=1500)throw new Exception("Pre-placement rating");
                ClickControl("boardValue");TextEntry("1000");break;
            case 8:ClickControl("add/resistor");Pair("D9","D14");break;
            case 9:ClickControl("tab/Jumpers");break;
            case 10:ClickControl("color/e84836");Hit(Key.W);Pair("P3","B3");break;
            case 11:ClickControl("color/297ada");SocketClick("B8");HoverAt(Board.ProjectSocket("B9"));break;
            case 12:CaptureAssembly("wire-preview");SocketClick("B9");break;
            case 13:ClickControl("color/191f28");Pair("B14","N14");Hit(Key.Escape);break;
            case 14:
                if(seats["J1"].Color!="e84836" || seats["J2"].Color!="297ada" || seats["J3"].Color!="191f28")
                    throw new Exception("Sticky wires lost colors");
                CaptureAssembly("wire-palette");ClickControl("tab/Oscilloscope");break;
            case 15:
                ClickControl("clipA");SocketClick("P2");
                ClickControl("clipB");SocketClick("C8");
                ClickControl("clipRef");SocketClick("N2");
                ClickControl("run");break;
            case 16:
                Measure();firstReading=view.Revision;
                if(view.Assembly!.HasDrawing || circuit.Drawing.Symbols.Count!=0)throw new Exception("Invented drawing");
                CaptureAssembly("free-divider");ClickControl("tab/Jumpers");break;
            case 17:ClickControl("check/J1");ClickControl("check/J2");break;
            case 18:ClickControl("wireCustom");TextEntry("#F034AB");break;
            case 19:ClickControl("paint");break;
            case 20:
                Measure();
                if(seats["J1"].Color!="f034ab" || seats["J2"].Color!="f034ab" ||
                   view.ElectricalRevision!=firstReading || view.Revision!=firstReading+1)
                    throw new Exception("Batch color changed measurement or history");
                ClickControl("undo");break;
            case 21:
                Measure();
                if(seats["J1"].Color!="e84836" || seats["J2"].Color!="297ada")throw new Exception("Color undo");
                ClickControl("part:J2");break;
            case 22:ClickControl("color/9556d8");ClickControl("paint");break;
            case 23:
                Measure();
                ClickControl("again");Pair("B8","C9");break;
            case 24:
                if(seats["J2"].Color!="9556d8" || seats["J2"].Second!="C9" || panel.CurrentReading)
                    throw new Exception("Reroute should preserve color and invalidate the reading");
                Hit(Key.S,true,true);break;
            case 25:panel.ProjectField!.Text="Divider copy";Hit(Key.Enter);break;
            case 26:
                if(view.ProjectId==dividerId || view.Title!="Divider copy" || seats["J2"].Color!="9556d8")
                    throw new Exception("Board copy did not retain jumper colors");
                ClickControl("run");break;
            case 27:Measure();Hit(Key.O,true);break;
            case 28:panel.ProjectField!.Text="Free divider";Hit(Key.Enter);break;
            case 29:
                if(view.ProjectId!=dividerId || seats["J2"].Second!="C9")throw new Exception("Open lost build");
                ClickControl("run");break;
            case 30:
                Measure();GD.Print("FREE_BUILD_OK   5.000 V / 2.500 V   independent reload");
                GetTree().Quit();break;
        }
    }
}
