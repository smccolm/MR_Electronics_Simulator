using System;
using System.Linq;
using Godot;
using Workshop.Projects;
using Fw=Workshop.Firmware;

namespace Workshop;

public partial class Lab
{
    private int fwStage=-1;
    private string workingImage="";
    private void FirmwareImage(string name)
    {
        if(!Has("--capture"))return;
        string path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("firmware.png",StringComparison.Ordinal))throw new Exception("Expected firmware.png");
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.SavePng(path[..^12]+name+".png")!=Error.Ok)throw new Exception("Image capture failed");
    }

    private void TestFirmware()
    {
        if(frames<6)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        var page=Session.View.Circuit!.Firmware;
        void Press(Key key)=>_Input(new InputEventKey{Pressed=true,Keycode=key});
        switch(fwStage++)
        {
            case -1:ClickControl("menu/Tools");break;
            case 0:
                if(Session.Persistent && (Session.Title!="Firmware lab" || Session.Current.Revision!=0))
                    throw new Exception("Use a new firmware trial project");
                ClickControl("firmware");break;
            case 1:Press(Key.F4);break;
            case 2:
                panel.SourceEditor.EmitSignal(CodeEdit.SignalName.BreakpointToggled,5);
                break;
            case 3:ClickControl("runFw");break;
            case 4:
                if(page!.Control.Tick!=3 || page.Control.Stop!="BREAKPOINT")throw new Exception("Instruction stop");
                Press(Key.F6);break;
            case 5:
                if(Fw.Debugger.Inspect(page!).Current.Pins.Gpio19!=1)throw new Exception("Step");
                ClickControl("addr/"+(Fw.Assembler.Flash+12));break;
            case 6:Press(Key.F5);break;
            case 7:ClickControl("prevFw");break;
            case 8:ClickControl("prevFw");break;
            case 9:
                if(page!.Control.Cursor>=page.Control.Tick)throw new Exception("Cursor");
                FirmwareImage("firmware");ClickControl("demo/Button");break;
            case 10:ClickControl("runFw");break;
            case 11:ClickControl("buttonFw");break;
            case 12:ClickControl("runFw");break;
            case 13:
                if(Fw.Debugger.Inspect(page!).Current.Pins.Led!=1)throw new Exception("Button");
                ClickControl("demo/Timer");break;
            case 14:Press(Key.F5);break;
            case 15:ClickControl("cpu/CSRs");break;
            case 16:ClickControl("prevFw");break;
            case 17:
                if(Fw.Debugger.Inspect(page!).Current.X[10]!=0x80000007)throw new Exception("Timer");
                FirmwareImage("interrupt");ClickControl("demo/Serial");break;
            case 18:ClickControl("runFw");break;
            case 19:
                if(Fw.Debugger.Inspect(page!).Current.Serial!="A")throw new Exception("UART");
                workingImage=page!.ActiveHash!;
                ClickControl("cpu/RAM");break;
            case 20:
                panel.SourceEditor.SetCaretLine(1);panel.SourceEditor.SetCaretColumn(0);
                panel.SourceEditor.InsertTextAtCaret("badop ");
                break;
            case 21:
                ClickControl("reloadFw");
                if(!panel.AwaitingChoice)throw new Exception("Unguarded reload");
                panel.ResolveChoice(0);
                if(!panel.SourceEditor.Text.Contains("badop"))throw new Exception("Canceled reload lost draft");
                ClickControl("buildFw");break;
            case 22:
                if(page?.Failed?.Error?.At!=new Fw.Location("main.s",2,1) || page.ActiveHash!=workingImage || page.Control.Tick!=128)
                    throw new Exception("Lost previous image");
                FirmwareImage("diagnostics");ClickControl("activeSource");break;
            case 23:
                if(panel.SourceEditor.Editable || panel.SourceEditor.Text.Contains("badop"))throw new Exception("Running source");
                Press(Key.F6);break;
            case 24:Press(Key.F11);break;
            case 25:Press(Key.F11);break;
            case 26:
                if(!panel.FirmwareOpen || page!.Control.Tick!=129 || !panel.SourceEditor.Text.Contains("badop"))
                    throw new Exception("Source and current image");
                GD.Print("FIRMWARE_INPUT_OK "+workingImage+" "+page.Control.Tick);GetTree().Quit();break;
        }
    }
}
