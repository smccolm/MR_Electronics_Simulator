using System;
using Godot;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class Lab
{
    private int cpuStage=-1;
    private void ComputerImage(string name)
    {
        if(!Has("--capture"))return;
        string path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("computer.png",StringComparison.Ordinal))throw new Exception("Expected computer.png");
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.SavePng(path[..^12]+name+".png")!=Error.Ok)throw new Exception("Computer capture failed");
    }

    private void TestComputer()
    {
        if(frames<6)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        var page=Session.View.Circuit!.Computer;
        void Press(Key key)=>_Input(new InputEventKey{Pressed=true,Keycode=key});
        Cpu.Capture Read()=>Cpu.Computer.Inspect(page!);
        switch(cpuStage++)
        {
            case -1:ClickControl("menu/Tools");break;
            case 0:
                if(Session.Persistent && (Session.Title!="Computer lab" || Session.Current.Revision!=0))
                    throw new Exception("Use a new computer trial project");
                ClickControl("computer");break;
            case 1:Press(Key.F4);break;
            case 2:Press(Key.F2);break;
            case 3:
                if(Read().Current.Clock!=1)throw new Exception("Clock low");
                Press(Key.F3);break;
            case 4:
                if(Read().Current.Ir!=0x010f)throw new Exception("Fetch failed");
                Press(Key.F6);break;
            case 5:ClickControl("step");break;
            case 6:
                if(Read().Current.Registers.A!=16 || Read().Current.Slice!.Cin!=1)throw new Exception("Carry");
                Press(Key.F5);break;
            case 7:
                if(Read().Current.Registers.Leds!=16 || Read().Stop!="HALT")throw new Exception("OUT");
                ClickControl("tab/Trace");break;
            case 8:ClickControl("edge/8");break;
            case 9:ClickControl("tab/Source");break;
            case 10:ClickControl("bit/3");break;
            case 11:ClickControl("register/A");ClickControl("gatePrev");break;
            case 12:
                if(Read().Cursor.Registers.Leds!=0 || Read().Cursor.Registers.A!=16)throw new Exception("Cursor");
                ComputerImage("computer");ClickControl("bit/4");break;
            case 13:ClickControl("storeCpu");break;
            case 14:
                ClickControl("storeCpu");
                if(!panel.AwaitingChoice)throw new Exception("Store replaced an occupied slot");
                panel.ResolveChoice(0);
                ClickControl("wire");break;
            case 15:Press(Key.F5);break;
            case 16:
                if(Read().Comparison.Mismatch!="A" || Read().Current.Retired!=2)throw new Exception("Missing mismatch");
                ComputerImage("carry-fault");ClickControl("wire");break;
            case 17:ClickControl("cell");break;
            case 18:ClickControl("program/Monitor");break;
            case 19:ClickControl("run");break;
            case 20:
                if(Read().Stop!="WAIT_KEY")throw new Exception("Monitor");
                ClickControl("key/W");break;
            case 21:ClickControl("key/A");break;
            case 22:ClickControl("key/>");break;
            case 23:ClickControl("key/W");break;
            case 24:ClickControl("key/B");break;
            case 25:ClickControl("key/<");break;
            case 26:ClickControl("key/P");break;
            case 27:ClickControl("key/?");break;
            case 28:ClickControl("tab/Trace");break;
            case 29:
                if(!Read().Current.Display.StartsWith(">ABA",StringComparison.Ordinal) || Read().Current.Ram[1]!=66)
                    throw new Exception("Monitor RAM");
                ComputerImage("monitor");ClickControl("program/Landing");break;
            case 30:case 31:case 32:ClickControl("key/A");break;
            case 33:_Input(new InputEventKey{Keycode=Key.A,Unicode=97,Pressed=true});break;
            case 34:
                if(Read().Current.Display.Trim()!="4+" || Read().Current.Registers.Leds!=16)
                    throw new Exception("Landing");
                panel.CpuEditor.SetCaretLine(0);panel.CpuEditor.SetCaretColumn(0);
                panel.CpuEditor.InsertTextAtCaret("BADOP ");break;
            case 35:Press(Key.F4);break;
            case 36:
                if(page?.Error?.Code!="OPCODE" || Read().Current.Display.Trim()!="4+")throw new Exception("ROM recovery");
                ClickControl("recallCpu");break;
            case 37:ClickControl("nextCpu");break;
            case 38:ClickControl("nextCpu");break;
            case 39:ClickControl("nextCpu");break;
            case 40:
                if(Read().Cursor.Latch is not {Selected:1,Q:0,Enable:1})throw new Exception("Before OUT");
                ClickControl("nextCpu");break;
            case 41:
                if(Read().Cursor.Latch is not {Selected:1,Q:1})throw new Exception("After OUT");
                ComputerImage("output-latch");ClickControl("prevCpu");break;
            case 42:Press(Key.F12);break;
            case 43:Press(Key.F12);break;
            case 44:
                if(!panel.ComputerOpen || page!.Live.Board.Hardware.Adder.Name!="Full" ||
                   Read().Cursor.Edge!=11 || Read().Outputs[0].Edge!=12 || Read().Comparison.Mismatch!=null)
                    throw new Exception("Recall");
                GD.Print("COMPUTER_INPUT_OK "+page.Live.Board.Program.Hash+" "+Read().Current.Registers.Leds);
                GetTree().Quit();break;
        }
    }
}
