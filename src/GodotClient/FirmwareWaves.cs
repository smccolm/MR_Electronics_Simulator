using Godot;
using System;
using System.Linq;
using Fw=Workshop.Firmware;

namespace Workshop;

public partial class PanelView
{
    private void DrawFirmwareWaves()
    {
        Box(24,642,1392,235,"12232e",9,"324a57");
        Text(42,674,"PIN CAPTURE",14,CodeBlue,true);
        if(fwTrace==null)
        {
            Center(24,763,1392,"Run or step the first instruction to capture the board.",18,Muted);
            if(FirmwareNote!="")LabelText(54,851,1280,FirmwareNote,15,Amber);
            return;
        }
        var live=fwTrace.Current;var at=fwTrace.Cursor;
        int bound=Math.Max(1,live.Tick);
        float X(int t)=>WaveX+WaveW*(float)t/bound;
        var edge=fwTrace.Events.FirstOrDefault(e=>e.Tick==at.Tick && e.Signal is "GPIO19" or "GPIO2" or "TX" or "MTIP");
        var previous=fwTrace.Listing.FirstOrDefault(i=>i.Pc==at.Previous);
        string owner=previous==null?"Reset":$"{previous.Source.File}:{previous.Source.Line}   ·   {previous.Pc:X8}   {previous.Mnemonic}";
        if(edge!=null)owner+="   →   "+edge.Signal+" = "+edge.Value;
        if(edge is {Pc:null})owner="External stimulus   →   "+edge.Signal+" = "+edge.Value;
        Text(179,674,$"{at.Ns/1000d:0.###} µs",17,Amber,true);
        LabelText(321,674,564,owner,16,Ink);
        Button(914,653,133,"‹  Prev edge","prevFw",false,at.Tick>0,29);
        Button(1056,653,128,"Next edge  ›","nextFw",false,at.Tick<live.Tick,29);
        Button(1194,653,203,at.Tick==live.Tick?"Live · "+live.Tick+" instructions":"Return to live · "+live.Tick,"nowFw",at.Tick==live.Tick,true,29);
        Box(WaveX-8,695,WaveW+16,149,CodeBg,5);
        for(int i=0;i<=8;i++)
        {
            float x=WaveX+i*WaveW/8f;
            Line(x,696,x,843,"233e4a");
            Center(x-37,711,74,$"{live.Ns*i/8000d:0.###}",12,Muted);
        }
        string[] channels=["GPIO19","GPIO2","GPIO3","MTIP","TX"];
        string[] tones=[Teal,CodeBlue,"c3a9fc",Amber,"ef9d83"];
        int[] initial=[1,0,fwPage.Control.Truth[2]-'0',0,0];
        for(int lane=0;lane<channels.Length;lane++)
        {
            int y=731+lane*25;
            string name=channels[lane],tone=tones[lane];
            Text(44,y+2,name,14,tone,true);
            Text(118,y+2,lane switch {0=>at.Pins.Gpio19.ToString(),1=>at.Pins.Button.ToString(),
                2=>at.Pins.Feedback.ToString(),3=>at.Pins.Irq.ToString(),_=>at.Serial.Length.ToString()},14,Ink,true);
            float x=WaveX,v=y-initial[lane]*11;
            foreach(var mark in fwTrace.Events.Where(e=>e.Signal==name))
            {
                float right=X(mark.Tick);
                Line(x,v,right,v,tone,1.8f);
                if(name=="TX")
                {
                    Dot(right,y-5,4,tone);
                    if(live.Serial.Length<12)Text(Math.Min(right+9,WaveX+WaveW-41),y-2,mark.Value.ToString("X2"),13,tone,true);
                }
                else
                {
                    float next=y-mark.Value*11;
                    Line(right,v,right,next,tone,1.8f);v=next;
                }
                x=right;
            }
            if(!fwTrace.Truncated)Line(x,v,WaveX+WaveW,v,tone,1.8f);
        }
        float cursorX=X(at.Tick);Line(cursorX,694,cursorX,844,Amber,2);Dot(cursorX,694,4,Amber);
        string note=fwTrace.Truncated?"Capture limit reached. Reset for a new trace.":
            "Click to inspect an earlier time    ·    Registers and board follow the cursor    ·    Ideal instruction timing, µs";
        LabelText(43,866,1325,FirmwareNote!=""?FirmwareNote:note,14,FirmwareNote!="" || fwTrace.Truncated?Amber:Muted);
    }
}
