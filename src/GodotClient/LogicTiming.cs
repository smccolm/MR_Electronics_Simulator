using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Workshop.Core;
using Workshop.Instruments;

namespace Workshop;

public partial class PanelView
{
    private static string TickLabel(double ns)=>ns>=1e6?Number(ns*1e-6," ms"):ns>=1e3?Number(ns*.001," µs"):Number(ns," ns");
    private bool fullTime;
    private string CaptureTime(double ms)=>ms.ToString(fullTime?"0.000000":"0.000",Invariant)+" ms";
    private string LogicTime(double ms)=>analogMode?CaptureTime(ms):TickLabel(ms*1e6);
    private static string StateName(char value)=>value switch
    {
        'X'=>"X · Unknown",'Z'=>"Z · High impedance",'0'=>"0 · Low",_=>"1 · High"
    };
    private float TraceX(double ns)=>159+789*(float)(ns/LastNs);

    private void DrawAnalyser()
    {
        var rows=new List<string>();
        bool grouped=!analogMode && program.Module is "Counter" or "Register";
        if(analogMode)rows.Add("ADC");
        else if(grouped)
        {
            rows.AddRange(["CLK","EN"]);
            if(program.Module=="Register")rows.Add("D[3:0]");
            rows.AddRange(["Q[3:0]","Q3","Q2","Q1","Q0"]);
            rows.AddRange(schema.Nets.Except(schema.Ports));
        }
        else if(program.Module=="Xor")rows.AddRange(["A","B","P","Q","R","Y"]);
        else rows.AddRange(schema.Ports.Concat(schema.Nets.Except(schema.Ports)));
        if(!analogMode && rows.IndexOf(PinNet)>=6){rows.Remove(PinNet);rows.Insert(0,PinNet);}
        signalOffset=analogMode?0:Math.Clamp(signalOffset,0,(rows.Count-1)/6*6);
        var shown=rows.Skip(signalOffset).Take(6).ToArray();
        Text(46,605,"Logic analyser",20);
        Text(216,604,analogMode?"Thresholds":program.Timed?"Timed":"Ideal",15,Muted);
        Text(329,604,"T1 "+LogicTime(MarkerX),14,Amber,true);
        Text(505,604,"T2 "+LogicTime(MarkerY),14,Violet,true);
        Text(681,604,"Δ "+LogicTime(Math.Abs(MarkerY-MarkerX)),14,Ice,true);
        if(rows.Count>6)
        {
            Button(863,583,37,"‹","signals:-6",false,signalOffset>0,30);
            Button(908,583,37,"›","signals:6",false,signalOffset+6<rows.Count,30);
        }
        Box(44,623,906,210,RackInk,6);
        for(int k=0;k<=8;k++)
        {
            float x=159+789*k/8f;Line(x,629,x,830,"1e333e");
            if(k%2==0)Center(x-58-(k==8?24:0),857,116,analogMode?Number(LastNs*k/8.0e6," ms"):TickLabel(LastNs*k/8.0),14,Muted);
        }
        if(!analogMode)foreach(var v in Pattern){float x=TraceX(v.Ns);Line(x,625,x,632,Ice,2);}
        float height=201f/shown.Length;
        var history=analogMode?Boundary!.Events:HistoryTrace.Events;
        for(int i=0;i<shown.Length;i++)
        {
            string name=shown[i];
            float y=629+height*(i+.5f),amplitude=Math.Min(38,height*.29f);
            if(i>0)Line(52,y-height/2,948,y-height/2,"182930");
            bool bus=grouped && name.EndsWith("[3:0]");
            bool active=!analogMode && name==PinNet;
            LabelText(56,y+5,95,name.Length>10?"…"+name[^9..]:name,15,active?Amber:Ink);
            if(bus)
            {
                char[] bits=['X','X','X','X'];
                float left=159;
                void DrawWord(float right)
                {
                    if(right<=left)return;
                    float gap=Math.Min((right-left)*.35f,4);
                    foreach(int side in new[]{-1,1})
                    {
                        float h=y+side*amplitude;
                        Line(left,y,left+gap,h,Ice,1.6f);
                        Line(left+gap,h,right-gap,h,Ice,1.6f);
                        Line(right-gap,h,right,y,Ice,1.6f);
                    }
                    if(right-left>22)
                    {
                        string label=bits.Any(b=>b is 'X' or 'Z')?"?":Convert.ToInt32(new string(bits),2).ToString("X");
                        Center(left,y+5,right-left,label,14,Ice);
                    }
                    left=right;
                }
                foreach(var group in history.Where(e=>e.Net.Length==2 && e.Net[0]==name[0] && e.Net[1] is >= '0' and <= '3').GroupBy(e=>e.Ns))
                {
                    DrawWord(TraceX(group.Key));
                    foreach(var e in group)bits[3-(e.Net[1]-'0')]=e.Value;
                }
                DrawWord(948);continue;
            }
            if(!analogMode)Zone(45,y-height/2,111,height,"probe:"+name);
            float previous=159;
            char value='Z';
            float Level(char bit)=>bit=='1'?y-amplitude:bit=='0'?y+amplitude:y;
            void Segment(float right)
            {
                float v=Level(value);
                if(value=='X' && right>previous)Box(previous,y-amplitude,right-previous,2*amplitude,"462c2a");
                string color=value is 'X' or 'Z'?BitColor(value):active?Amber:analogMode || name=="CLK"?Ice:Teal;
                if(value=='Z')
                {
                    for(float x=previous;x<right;x+=9)Line(x,v,Math.Min(x+5,right),v,color,2);
                }
                else if(right>previous)Line(previous,v,right,v,color,2);
                previous=right;
            }
            foreach(var edge in history)
            {
                if(edge.Net!=name)continue;
                float x=TraceX(edge.Ns);Segment(x);
                if(edge.Ns!=0)Line(x,Level(value),x,Level(edge.Value),active?Amber:Ice,1.7f);
                value=edge.Value;
            }
            Segment(948);
        }
        foreach(var (ms,color) in new[]{(MarkerX,Amber),(MarkerY,Violet)})
        {
            float x=TraceX(ms*1e6);
            if(x>=159 && x<=948){Line(x,629,x,830,color,1.4f);Dot(x,629,4,color);}
        }
    }

    private void DrawAnalogLogic()
    {
        var run=Shot!;var trace=Boundary!;
        var raw=analogChannel==Channel.A?run.Raw.A:run.Raw.B;
        Text(47,185,"Analog to digital",21);
        Text(294,184,"Linear interpolation    /    raw samples",15,Muted);
        Button(796,163,153,"Channel   "+analogChannel,"adcInput");
        Box(42,211,910,322,RackInk,8,Rule);
        double min=Math.Min(raw.Min(),lowV),max=Math.Max(raw.Max(),highV);
        float Y(double v)=>490-(float)((v-min)/(max-min))*242;
        for(int i=0;i<=8;i++)Line(159+789*i/8f,222,159+789*i/8f,514,"20353e");
        for(int i=0;i<=4;i++)Line(159,248+60.5f*i,948,248+60.5f*i,"20353e");
        var strip=new List<Vector2>();
        foreach(var c in Acquisition.Envelope(raw,run.Setup.Rate,0,LastNs*1e-6,789))
        {
            strip.Add(new(159+c.X,Y(c.First)));
            if(Y(c.Low)-Y(c.High)>1)Line(159+c.X,Y(c.Low),159+c.X,Y(c.High),Teal,1.5f);
        }
        if(strip.Count>1)DrawPolyline(strip.ToArray(),new Color(Teal),2,true);
        foreach(var (v,color) in new[]{(highV,Ice),(lowV,Unknown)})
        {
            float y=Y(v);
            Text(55,y+5+(v==lowV && Y(lowV)-Y(highV)<20?16:0),Number(v," V"),14,color,true);
            for(float x=159;x<948;x+=12)Line(x,y,Math.Min(948,x+7),y,color,1.5f);
        }
        foreach(var (ms,color) in new[]{(MarkerX,Amber),(MarkerY,Violet)})
        {
            float x=TraceX(ms*1e6);
            if(x>=159 && x<=948)
            {
                Line(x,222,x,514,color,1.5f);
                Text(Math.Min(x+4,922),239,color==Amber?"T1":"T2",13,color,true);
            }
        }
        Text(1008,185,"Threshold crossings",21);
        Button(1316,161,37,"‹","edges:-8",false,edgeOffset>0,31);
        Button(1361,161,37,"›","edges:8",false,edgeOffset+8<trace.Events.Length,31);
        Text(1024,227,"Capture time",15,Muted);Text(1215,227,"State · click for T2",15,Muted);
        for(int i=0;i<Math.Min(8,trace.Events.Length-edgeOffset);i++)
        {
            var edge=trace.Events[edgeOffset+i];int y=239+32*i;
            int index=edgeOffset+i;
            long n2=(long)Math.Round(MarkerY*1e6);
            bool current=n2>=edge.Ns && n2<=LastNs && (index+1==trace.Events.Length || trace.Events[index+1].Ns>n2);
            Box(1008,y,387,30,current?"273b4c":i%2==0?"0e2028":"12222a",4,current?Violet:"");
            Zone(1008,y,387,30,"cross:"+index);
            Text(1017,y+21,CaptureTime(edge.Ns*1e-6),15,Ink,true);
            if(current)Text(1162,y+21,"T2",14,Violet,true);
            Text(1215,y+21,StateName(edge.Value),15,BitColor(edge.Value));
        }
        Text(1009,526,$"{edgeOffset+1}–{Math.Min(trace.Events.Length,edgeOffset+8)} of {trace.Events.Length} states    /    Initial level at 0 ms",15,Muted);
        DrawAnalyser();
        Text(1008,605,"Scope cursors",20);
        Button(1230,583,165,fullTime?"6 decimals":"Full precision","precision",fullTime,height:32);
        Text(1008,647,$"Channel {analogChannel}    /    Capture r{run.Revision}    /    Delay {bridgeNs} ns",16,Ice);
        Text(1008,685,"0   ≤   "+Number(lowV," V")+ "     X · Unknown     1 ≥ "+Number(highV," V"),17);
        Line(1008,703,1394,703);
        int row=0;
        foreach(var (label,ms,color) in new[]{("T1",MarkerX,Amber),("T2",MarkerY,Violet)})
        {
            long n=(long)Math.Round(ms*1e6);
            string s=n>=0 && n<=LastNs?CaptureTime(ms)+"   "+StateName(trace.At(n)):"Outside capture";
            Text(1009,742+36*row++,label+"   "+s,15,color,true);
        }
        Text(1009,817,"Drag either plot. Shift selects T2.",15,Muted);
        LabelText(1009,848,381,digitalNote!=""?digitalNote:"Return to the scope to inspect the same times.",14,digitalNote!=""?Amber:Muted);
    }
}
