using System;
using Godot;
using Workshop.Core;
using Workshop.Projects;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class Lab
{
    private int byteStage=-1;
    private void ByteImage(string name)
    {
        if(!Has("--capture"))return;
        string path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("compiler.png",StringComparison.Ordinal))throw new Exception("Expected compiler.png");
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.SavePng(path[..^12]+name+".png")!=Error.Ok)throw new Exception("Byte capture failed");
    }

    private void TestCompiler()
    {
        if(frames<6)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        var page=Session.View.Circuit!.Computer;
        void Press(Key key)=>_Input(new InputEventKey{Pressed=true,Keycode=key});
        Cpu.Capture Read()=>Cpu.Computer.Inspect(page!);
        switch(byteStage++)
        {
            case -1:ClickControl("menu/Tools");break;
            case 0:
                if(Session.Persistent && (Session.Title!="Byte lab" || Session.Current.Revision!=0))
                    throw new Exception("Use a new Byte trial project");
                ClickControl("computer");break;
            case 1:ClickControl("language/byte");break;
            case 2:
                if(page!.Language!="byte" || page.Live.Board.Compiled?.Map.Length!=4)throw new Exception("Byte mode");
                Press(Key.F5);break;
            case 3:
                if(Read().Current.Registers.Leds!=16 || Read().Stop!="HALT")throw new Exception("Byte run");
                panel.CpuEditor.Deselect();panel.CpuEditor.SetCaretLine(0);panel.CpuEditor.SetCaretColumn(7);
                Press(Key.F1);break;
            case 4:
                if(Read().Cursor.Edge!=8 || Read().Current.Edge!=16 || Read().Cursor.Registers.A!=16 ||
                    panel.CpuEditor.GetSelectedText()!="+")throw new Exception("Source trace");
                ClickControl("bit/3");break;
            case 5:ClickControl("gatePrev");break;
            case 6:ClickControl("byteCheck");break;
            case 7:
                if(!panel.CpuNote.Contains("agree"))throw new Exception("Evaluator");
                ByteImage("compiler");ClickControl("storeCpu");break;
            case 8:ClickControl("tab/ASM");break;
            case 9:
                if(panel.CpuEditor.Editable || !panel.CpuEditor.Text.Contains("ADDI"))throw new Exception("Generated listing");
                ClickControl("tab/Source");break;
            case 10:ClickControl("profile");break;
            case 11:
                if(page!.Profile!="compact" || page.Live.Board.Program.Words.Length!=3)throw new Exception("Folding");
                ClickControl("profile");break;
            case 12:ClickControl("program/Counter");break;
            case 13:ClickControl("run");break;
            case 14:
                if(!Read().Current.Display.StartsWith("01234567",StringComparison.Ordinal) ||
                    Read().Current.Ram[0]!=8 || Read().Stop!="HALT")throw new Exception("Counter");
                ClickControl("byteCheck");break;
            case 15:ByteImage("byte-counter");ClickControl("program/Echo");break;
            case 16:ClickControl("run");break;
            case 17:ClickControl("key/A");break;
            case 18:
                if(Read().Stop!="WAIT_KEY" || Read().Current.Display[0]!='A')throw new Exception("Echo");
                ClickControl("key/\n");break;
            case 19:
                if(Read().Stop!="HALT")throw new Exception("End of line");
                ClickControl("recallCpu");break;
            case 20:
                panel.CpuEditor.SelectAll();panel.CpuEditor.InsertTextAtCaret("out(256)");break;
            case 21:Press(Key.F4);break;
            case 22:
                if(page!.Error?.Code!="BYTE_RANGE" || !page.Dirty || Read().Current.Edge!=16 ||
                    panel.CpuEditor.GetSelectedText()!="256")throw new Exception("Bad draft replaced ROM");
                var revision=Session.Current.Revision;
                Press(Key.F5);
                if(Session.Current.Revision!=revision)throw new Exception("Ran a hidden ROM");
                ByteImage("compiler-error");ClickControl("recallCpu");break;
            case 23:
                panel.CpuEditor.SelectAll();panel.CpuEditor.InsertTextAtCaret("out(42)");break;
            case 24:
                Session.Send(Operation.Apply,new Edit(Change.Computer,"workspace",Cpu:new("example",Name:"Monitor")));
                break;
            case 25:
                if(page!.Language!="asm" || panel.CpuEditor.Text!="out(42)")throw new Exception("Draft lost to another editor");
                ClickControl("saveCpu");
                if(!panel.AwaitingChoice)throw new Exception("Missing source conflict comparison");
                panel.ResolveChoice(1);break;
            case 26:
                if(page!.Language!="byte" || page.Source!="out(42)" || !page.Dirty ||
                    page.Live.Board.Compiled!=null)throw new Exception("Draft lost language or replaced ROM");
                ClickControl("recallCpu");break;
            case 27:Press(Key.F12);break;
            case 28:Press(Key.F12);break;
            case 29:
                if(!panel.ComputerOpen || page!.Dirty || page.Language!="byte" || Read().Cursor.Edge!=8 ||
                    panel.CpuEditor.Text!="out(15 + 1)")throw new Exception("Restore");
                GD.Print("BYTE_INPUT_OK");GetTree().Quit();break;
        }
    }
}
