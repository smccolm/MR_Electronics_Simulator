using System;
using Godot;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class Lab
{
    private int osStage=-1;
    private void SystemImage(string name)
    {
        if(!Has("--capture"))return;
        string path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("system.png",StringComparison.Ordinal))throw new Exception("Expected system.png");
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.SavePng(path[..^10]+name+".png")!=Error.Ok)throw new Exception("OS capture failed");
    }

    private void TestSystem()
    {
        if(frames<6)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        var page=Session.View.Circuit!.Computer;
        void Press(Key key)=>_Input(new InputEventKey{Pressed=true,Keycode=key});
        Cpu.Capture Read()=>Cpu.Computer.Inspect(page!);
        switch(osStage++)
        {
            case -1:ClickControl("menu/Tools");break;
            case 0:
                if(Session.Persistent && (Session.Title!="System lab" || Session.Current.Revision!=0))
                    throw new Exception("Use a new system trial project");
                ClickControl("computer");break;
            case 1:Press(Key.F5);break;
            case 2:ClickControl("boot");break;
            case 3:
                if(Read().System?.Prompt!=true || page!.Suspended?.Live.Edge!=16)throw new Exception("Boot");
                ClickControl("launch/Echo");break;
            case 4:ClickControl("key/Z");break;
            case 5:
                if(Read().Current.Ram[224]!=90 || Read().System?.Prompt!=true)throw new Exception("Echo");
                ClickControl("launch/Byte");break;
            case 6:
                if(!Read().Current.Display.Contains("01234567") || Read().Current.Registers.Leds!=7)
                    throw new Exception("Byte client");
                SystemImage("system");
                ClickControl("edge/"+Read().System!.Events[^3].Edge);break;
            case 7:
                if(Read().Cursor.Edge>=Read().Current.Edge)throw new Exception("Service history");
                ClickControl("tab/ASM");break;
            case 8:
                if(panel.CpuEditor.Editable || !panel.CpuEditor.Text.Contains("dispatch:"))throw new Exception("OS listing");
                ClickControl("tab/Client");break;
            case 9:
                if(!panel.CpuEditor.Text.Contains("while n"))throw new Exception("Byte listing");
                panel.CpuEditor.Deselect();panel.CpuEditor.SetCaretLine(4);panel.CpuEditor.SetCaretColumn(10);
                Press(Key.F1);break;
            case 10:
                if(Read().System?.Source?.Role!="add")throw new Exception("Linked source seek");
                ClickControl("tab/Desk");break;
            case 11:ClickControl("liveCpu");break;
            case 12:ClickControl("launch/Landing");break;
            case 13:ClickControl("key/A");break;
            case 14:ClickControl("key/A");break;
            case 15:
                if(Read().System?.Program!="Landing" || Read().Current.Registers.Leds!=4)throw new Exception("Game input");
                SystemImage("os-landing");ClickControl("storeCpu");break;
            case 16:ClickControl("key/A");break;
            case 17:ClickControl("key/A");break;
            case 18:
                if(!Read().Current.Display.StartsWith("4+",StringComparison.Ordinal) || Read().System?.Prompt!=true)
                    throw new Exception("Return from Landing");
                ClickControl("launch/Overflow");break;
            case 19:
                if(Read().Stop!="STACK_OVERFLOW" || Read().System?.Frames.Length!=8)throw new Exception("Overflow");
                SystemImage("os-fault");ClickControl("reboot");break;
            case 20:ClickControl("launch/Underflow");break;
            case 21:
                if(Read().Stop!="STACK_UNDERFLOW")throw new Exception("Underflow");
                ClickControl("recover");break;
            case 22:
                if(Read().System!=null || Read().Current.Edge!=16 || Read().Current.Registers.Leds!=16)
                    throw new Exception("Suspended CPU");
                ClickControl("recallCpu");break;
            case 23:Press(Key.F12);break;
            case 24:Press(Key.F12);break;
            case 25:
                if(!panel.ComputerOpen || Read().System?.Program!="Landing" || Read().Current.Registers.Leds!=4)
                    throw new Exception("Recall");
                GD.Print("OS_INPUT_OK");GetTree().Quit();break;
        }
    }
}
