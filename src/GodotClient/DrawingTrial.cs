using System;
using Godot;
using Workshop.Core;
using Workshop.Projects;
using Workshop.Instruments;

namespace Workshop;

public partial class Lab
{
    private int drawFinish;
    private void TestDrawing()
    {
        var sheet=Session.View.Circuit!.Drawing;
        void Stroke(Key k,bool ctrl=false,uint c=0) =>
            _Input(new InputEventKey{Keycode=k,Pressed=true,CtrlPressed=ctrl,Unicode=c});
        void Click(int x,int y)
        {
            var p=new Vector2(498+23*x,397+23*y);
            _Input(new InputEventMouseButton{Position=p,ButtonIndex=MouseButton.Left,Pressed=true});
            _Input(new InputEventMouseButton{Position=p,ButtonIndex=MouseButton.Left,Pressed=false});
        }
        if(frames==6)
        {
            if(sheet.Symbols.Count!=0 || (Session.Persistent && Session.Title!="Lab A   /   RC response"))
                throw new Exception("The input test requires a fresh drawing");
            var initial=Session.Current;
            Stroke(Key.Tab);
            if(panel.Drawing)throw new Exception("Tab did not return to the bench");
            Stroke(Key.Tab);
            if(!panel.Drawing || initial!=Session.Current)throw new Exception("Workspace switch changed the project");
            Stroke(Key.Key1);Click(-14,0);
            Stroke(Key.Key2);Click(-7,-6);
            Stroke(Key.Key3);Click(0,0);
            Stroke(Key.Key2);Stroke(Key.R);Click(13,0);
            Stroke(Key.Key4);Click(0,6);
            Stroke(Key.Key5);Click(0,-6);
            Stroke(Key.W);
            Click(-10,-6);Click(-14,-3);
            Click(-4,-6);Click(0,-6);
            Click(0,-6);Click(0,-3);
            Click(0,-6);Click(13,-3);
            Click(0,6);Click(13,3);
            Click(0,6);Click(0,3);
            Click(0,6);Click(-14,3);
            Stroke(Key.A);Click(-14,-3);
            Stroke(Key.B);Click(0,-3);
            Stroke(Key.G);Click(0,6);
            var network=Session.View.Schematic!;
            if(network.Issues.Length!=0 || network.Devices.Length!=4)
                throw new Exception("Invalid drawing: "+Wire.Encode(network));
            Stroke(Key.Escape); Click(-7,-6); Stroke(Key.E);
            Stroke(Key.Tab);
            if(!panel.Drawing || !panel.EditingField)throw new Exception("Tab left an active value entry");
            GD.Print("WORKSPACE_SWITCH_OK");
            foreach(char digit in "1500") Stroke(Key.None,false,digit);
            Stroke(Key.Enter);
            if(Session.View.Circuit!.Drawing.Symbols["R1"].Value!=1500) throw new Exception("Value entry failed");
            Stroke(Key.Z);
            if(Session.View.Circuit!.Drawing.Symbols["R1"].Value!=1000) throw new Exception("Undo failed");
            // A drag around R1 and V1 includes their shared wire. Verify that
            // copy, cut and undo do not silently change any probe binding.
            Stroke(Key.Escape);
            _Input(new InputEventMouseButton{Position=new(141,222),ButtonIndex=MouseButton.Left,Pressed=true});
            _Input(new InputEventMouseMotion{Position=new(388,455)});
            _Input(new InputEventMouseButton{Position=new(388,455),ButtonIndex=MouseButton.Left,Pressed=false});
            Stroke(Key.C,true);Stroke(Key.V,true);
            if(Session.View.Circuit!.Drawing.Symbols.Count!=8 || Session.View.Circuit.Drawing.Links.Count!=8)
                throw new Exception("Box copy lost a symbol or link");
            Stroke(Key.X,true);
            if(Session.View.Circuit!.Drawing.Symbols.Count!=6) throw new Exception("Cut did not remove copies");
            Stroke(Key.Z);Stroke(Key.Z);
            Stroke(Key.Escape);Click(0,0);Stroke(Key.Delete);
            if(Session.View.Circuit!.Drawing.ChannelB!="C1.1" || Session.View.Schematic!.B!=null)
                throw new Exception("Probe rebound to another part after deletion");
            Stroke(Key.Z);Stroke(Key.Escape);
            if(Session.View.Schematic!.Issues.Length!=0)throw new Exception("Undo lost connectivity");
            Stroke(Key.F5);
            GD.Print("HAND_DRAW_OK");
        }
        if(frames<=6 || panel.Measuring)return;
        var result=panel.Displayed ?? throw new Exception("Solver: "+panel.Notice);
        if(drawFinish==0)
        {
            if(Math.Abs(result.Raw.At(5)-1.580301)>.005 || Math.Abs(result.Raw.DcB-2.5)>.00001 ||
                result.T63Ms==null || Math.Abs(result.T63Ms.Value-5)>.05)
                throw new Exception("Incorrect step response");
            if(Session.File!=null)
            {
                Readings.Save(Session.File,result);
                var restored=Readings.Latest(Session.File,result.ProjectId);
                if(Wire.Encode(restored)!=Wire.Encode(result))throw new Exception("Capture mismatch");
            }
            GD.Print($"DRAW_SCOPE_OK revision={result.Revision} dc={result.Raw.DcB} t63={result.T63Ms}");
            drawFinish=frames+5;
        }
        if(frames<drawFinish)return;
        if(Has("--capture"))
        {
            using var image=GetViewport().GetTexture().GetImage();
            if(image.SavePng(OS.GetEnvironment("BENCH_SCREENSHOT"))!=Error.Ok) throw new Exception("Screenshot failed");
        }
        GetTree().Quit();
    }
}
