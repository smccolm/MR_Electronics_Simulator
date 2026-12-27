using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Workshop.Core;
using Workshop.Instruments;
using Workshop.Ngspice;

namespace Workshop;

public partial class PanelView
{
    private float ScopeExtra=>Workspace.DockWidth-456;
    private Vector2 ScopeOffset=>Workspace.TopRight+new Vector2(10-ScopeExtra,0);
    private Rect2 PlotLocal => new(1034,250,351+ScopeExtra,184+2*Workspace.Offset.Y);
    internal Rect2 ScopePlot => ScopeVisible ? new(PlotLocal.Position+ScopeOffset,PlotLocal.Size) : default;
    private static readonly double[] Times=[5,10,.1,.2,.5,1,2];
    private static readonly double[] Volts=[1,2,5,10,20,.2,.5];
    private int timeIndex,voltIndex;
    private double? trigger;
    private double cursorX=5,cursorY=10;
    internal double ScopeCursorMs=>cursorX;
    private bool cursorDrag,second,held;
    private Measurement? trace,otherTrace;
    private bool Physical=>Board.IsWorkbench && !Drawing;
    private bool Linked=>Design.Boards?.Linked==true;
    private Network Mounted=>Linked?Desk.View.Linked!.Network:Report.Actual;
    private Network CircuitUnderTest=>Physical?Mounted:Net;
    internal Measurement? Displayed => trace;
    internal bool Measuring => running!=null;
    internal string Notice => message;
    private Task<Measurement>? running;
    private CancellationTokenSource? stop;

    private bool ValidReading(long revision)=>revision>=Desk.View.ElectricalRevision && revision<=State.Revision;
    internal bool CurrentReading=>trace!=null && !held && ValidReading(trace.Revision);
    private long runRevision;
    private double Duration=>Times[timeIndex]*10;
    private double OriginMs=>trace?.TriggerMs??0;
    private float Pos(double t) => PlotLocal.Position.X+(float)(t/Duration)*PlotLocal.Size.X;

    private void StartCursor(Vector2 p,bool shift)
    {
        cursorDrag=true;
        float x=p.X-ScopeOffset.X;
        second=shift || Math.Abs(x-Pos(cursorY))<Math.Abs(x-Pos(cursorX));
        SetCursor(p);
    }

    private void SetCursor(Vector2 p)
    {
        var t=Math.Clamp((p.X-ScopePlot.Position.X)/ScopePlot.Size.X,0,1)*Duration;
        if(second)cursorY=t;else cursorX=t;
    }

    internal void StopMeasurement() => stop?.Cancel();

    private void BeginRun(bool spice)
    {
        if(running!=null) return;
        int verifyHz=spice && live!=null?live.Hertz:0;
        DropLiveScope();
        if(!Dock.Hidden)Dock.Tab="Oscilloscope";
        if(CircuitUnderTest.Issues.Length>0)
        {
            var i=CircuitUnderTest.Issues[0];
            message=i.Target+"   /   "+i.Advice;return;
        }
        stop=new();
        message=spice?"Running independent ngspice check…":"Solving DC and transient…";
        runRevision=State.Revision;
        running=Analysis.RunAsync(Desk.View.ProjectId!.Value,State.Revision,Design,spice,trigger,stop.Token,Physical,verifyHz);
    }

    internal void PollMeasurement()
    {
        if(running is not {IsCompleted:true})return;
        try
        {
            var result=running.GetAwaiter().GetResult();
            if(!ValidReading(result.Revision) || stop!.IsCancellationRequested) message="Run cancelled";
            else
            {
                trace=result;held=false;
                message=result.Engine=="DC"?"Steady DC    ·    Add a step in Power for a rising edge.":result.TriggerMs==null?"No rising edge at this level. Showing the free-running trace.":"";
                if (!Physical && lesson<3) lesson=3;
            }
        }
        catch(OperationCanceledException){message="Run cancelled";}
        catch(DomainError e){message=e.Code+"   /   "+e.Message;}
        catch(Exception e){message="Measurement failed. Check solver log.";GD.PrintErr(e);}
        finally
        {
            stop?.Dispose();stop=null;running=null;
            QueueRedraw();
        }
    }

    private void SaveTrace()
    {
        if(trace==null || Desk.File==null)return;
        try
        {
            var record=trace.Frame is { } f?trace with {Frame=f with {X=cursorX,Y=cursorY,ViewMsDiv=Duration/10,VoltsDiv=Volts[voltIndex]}}:trace;
            Readings.Save(Desk.File,record);
            scopeNote=message=$"Saved {record.Target} capture   ·   r{record.Revision}";
        }
        catch(Exception e){scopeNote=message="Capture failed   /   "+e.Message;}
    }

    private void RecallTrace()
    {
        if(Desk.File==null)return;
        try
        {
            var saved=Readings.Latest(Desk.File,Desk.View.ProjectId!.Value,Physical?"assembly":"drawing");
            DropLiveScope();comparison=null;trace=saved;
            if(saved.Frame is { } frame)
            {
                timeIndex=Math.Max(0,Array.IndexOf(Times,frame.ViewMsDiv??frame.MsDiv));
                voltIndex=Math.Max(0,Array.IndexOf(Volts,frame.VoltsDiv));
                cursorX=frame.X;cursorY=frame.Y;
                edgeIndex=Array.IndexOf(Edges,frame.Edge);
                frequencyIndex=Array.IndexOf(Frequencies,frame.Hertz);
                trigger=saved.Threshold;
            }
            held=true;scopeNote=message=$"Recalled r{saved.Revision}   ·   Live starts a new run.";
        }
        catch(Exception e){scopeNote=message="Recall   /   "+e.Message;}
    }

    private void DrawWaveforms(CanvasItem surface,Rect2 plot)
    {
        void Wave(Measurement capture,bool first,bool ghost=false)
        {
            var raw=capture.Raw;
            var color=new Color(ghost?Violet:first?Amber:Teal);
            double origin=capture.TriggerMs??0;
            // Preserve the extrema in each pixel column, even at slow timebases.
            var points=new List<Vector2>();
            var values=first?raw.A:raw.B;
            float Y(double v)=>Math.Clamp(plot.End.Y-(1+(float)(v/Volts[voltIndex]))*plot.Size.Y/8,plot.Position.Y,plot.End.Y);
            int i=0;
            double dt=Duration/plot.Size.X;
            while(i<raw.Ms.Length && raw.Ms[i]<origin)i++;
            for(int x=0;x<plot.Size.X;x++)
            {
                double t=origin+x*dt;
                if(t>raw.Ms[^1])break;
                double v=raw.At(t,first),low=v,high=v;
                while(i<raw.Ms.Length && raw.Ms[i]<t+dt)
                {
                    low=Math.Min(low,values[i]);high=Math.Max(high,values[i]);i++;
                }
                var p=new Vector2(plot.Position.X+x,Y(v));
                points.Add(p);
                if(Y(low)-Y(high)>1)surface.DrawLine(new(p.X,Y(low)),new(p.X,Y(high)),color,1.7f,true);
            }
            if(points.Count>=2)surface.DrawPolyline(points.ToArray(),color,ghost?3.8f:2.15f,true);
        }
        if(comparison!=null)Wave(comparison,false,true);
        if(trace==null)return;
        Wave(trace,true);Wave(trace,false);
        foreach(double t in new[]{cursorX,cursorY})
        {
            if(t>Duration)continue;
            float x=plot.Position.X+(float)(t/Duration)*plot.Size.X;
            surface.DrawLine(new(x,plot.Position.Y),new(x,plot.End.Y),new Color("839da2"),1.2f,true);
            if(t+OriginMs>trace.Raw.Ms[^1])continue;
            foreach(bool first in new[]{true,false})
            {
                var v=trace.Raw.At(t+OriginMs,first);
                float y=plot.End.Y-(1+(float)(v/Volts[voltIndex]))*plot.Size.Y/8;
                if(y>=plot.Position.Y && y<=plot.End.Y)
                    surface.DrawCircle(new(x,y),3.8f,new Color(first?Amber:Teal),true,-1,true);
            }
        }
    }

    private string CursorValue(double t,bool first)=>trace==null || t+OriginMs>trace.Raw.Ms[^1]?"—":
        trace.Raw.At(t+OriginMs,first).ToString("0.000")+" V";

    private void DrawInstruments()
    {
        DrawAt(ScopeOffset);
        var plot=PlotLocal;
        Box(988,149,428+ScopeExtra,505+2*Workspace.Offset.Y,Face,12,Rule);
        Text(1007,180,"Oscilloscope",19,Ink);
        if(Board.IsWorkbench)Button(1140,155,80,"Rack  F7","rack",height:32);
        Button(1228,155,71,pinned?"Unpin":"Pin","scope/pin",pinned,height:32);
        Button(1307,155,93,scopeWindow!=null?"Close":"Detach","scope/detach",scopeWindow!=null,height:32);
        LabelText(1010,207,380+ScopeExtra,(Physical?Linked?"Linked":"Board":"Drawing")+"   /   "+ScopeState,14,held || trace!=null && !CurrentReading?Amber:Teal);
        string Pin(string? value) => value==null?"—":value.Length>10?value[..9]+"…":value;
        Text(1010,228,"A  "+Pin(trace!=null?trace.ChannelA:Physical?LinkedCircuit.Label(Design,"A"):Page.ChannelA),14,Amber,true);
        Text(1130,228,"B  "+Pin(trace!=null?trace.ChannelB:Physical?LinkedCircuit.Label(Design,"B"):Page.ChannelB),14,Teal,true);
        Text(1250,228,"Ref  "+Pin(trace!=null?trace.Reference:Physical?LinkedCircuit.Label(Design,"Ref"):Page.Reference),14,Muted,true);
        Box(1004,234,396+ScopeExtra,plot.Size.Y+48,"09151b",7,"334952");
        for(int i=0;i<=10;i++)
        {
            float x=1034+i*plot.Size.X/10;
            Line(x,250,x,plot.End.Y,"223941");
            if(i%2==0)Text(x-6,plot.End.Y+19,(i*Times[timeIndex]).ToString("0.#"),12,Muted,true);
        }
        for(int i=-1;i<=7;i++)
        {
            float y=plot.End.Y-(i+1)*plot.Size.Y/8;
            Line(1034,y,plot.End.X,y,i==0?"55717a":"223941");
            if(i is 0 or 5)Text(1009,y+4,(i*Volts[voltIndex]).ToString("0.#"),11,Muted,true);
        }
        if(trace==null)
        {
            Center(1034,plot.GetCenter().Y-7,plot.Size.X,"Connect A, B and reference",16,Ink);
            Center(1034,plot.GetCenter().Y+18,plot.Size.X,"Live for cycles    ·    F5 for a single step",14,Teal);
        }
        else DrawWaveforms(this,plot);
        var lower=Workspace.BottomRight+new Vector2(10-ScopeExtra,0);
        DrawAt(lower);
        Box(988,668,428+ScopeExtra,208,Face,12,Rule);
        DrawAt(lower+new Vector2(ScopeExtra/2,0));
        Button(1007,468,103,Times[timeIndex]+" ms/div","time",height:31);
        Button(1117,468,91,Volts[voltIndex]+" V/div","volts",height:31);
        Button(1215,468,83,EdgeTitles[edgeIndex],"scope/edge",edgeIndex!=0,height:31);
        Button(1305,468,95,$"{(trigger??trace?.Threshold??2.5):0.###} V","gate",height:31);
        Button(1007,507,103,RunLabel,"scope/live",live is {Held:false},running==null,34);
        Button(1117,507,91,"Single","scope/single",live?.Single==true,running==null,34);
        Button(1215,507,83,"Restart","scope/reset",false,running==null,34);
        int hz=Frequencies[frequencyIndex];
        Button(1305,507,95,!HasStimulus?"DC":hz==0?"Step":hz+" Hz","scope/hz",false,HasStimulus && running==null,34);
        foreach(bool first in new[]{true,false})
        {
            var t=first?cursorX:cursorY;
            int y=first?563:585;
            Text(1009,y,$"{(first?"X":"Y")}  {t,5:0.00} ms",14,Muted,true);
            Text(1144,y,CursorValue(t,true),14,Amber,true);
            Text(1261,y,CursorValue(t,false),14,Teal,true);
        }
        Text(1009,608,$"Δt  {Math.Abs(cursorX-cursorY):0.00} ms",14,Ink,true);
        Text(1191,608,trace?.T63Ms is double tau?$"t63  {tau:0.000} ms":trace?.Frame!=null?"10 µs / sample":"t63  —",14,Muted,true);
        Button(1007,618,137,"Save capture","record",false,trace!=null && Desk.Persistent,29);
        Button(1151,618,129,"Recall latest","recall",false,Desk.Persistent && running==null,29);
        Button(1287,618,113,comparison==null?"Compare":"Clear ref","scope/compare",comparison!=null,Desk.Persistent,29);
        LabelText(1009,688,390,FitTip(ScopeDetail(),388,14),14,comparison!=null?Violet:Muted);
        Text(1008,716,trace?.Frame is {Hertz:>0}?"High-state DC":"DC voltmeter",20);
        Text(1260,715,trace==null?"Idle":$"r{trace.Revision}  /  DC",14,Muted,true);
        Text(1009,746,"A",16,Amber,true);Text(1030,748,trace==null?"—":$"{trace.Raw.DcA:0.000} V",22,Amber,true);
        Text(1210,746,"B",16,Teal,true);Text(1231,748,trace==null?"—":$"{trace.Raw.DcB:0.000} V",22,Teal,true);
        Line(1009,768,1397,768);
        if(Physical){DrawDifference();return;}
        if(Page.Symbols.Count==0)
        {
            Text(1009,800,"Start with a step source and a ground.",16,Teal);
            Text(1009,831,"Press 1 for the source and 4 for ground.",14,Muted);
            Text(1009,856,"Place them on the grid and connect with W.",14,Muted);
            return;
        }
        var issue=Net.Issues.Length>0 ? Net.Issues[0] : null;
        Dot(1015,795,4,issue==null?Teal:Amber);
        LabelText(1028,801,359,issue==null?"Drawing ready":issue.Code+"   /   "+issue.Target,16,issue==null?Teal:Amber);
        var detail=issue?.Advice ?? (trace?.TriggerMs!=null ? "Triggered on A   ·   readings relative to Ref" : "Probe A, B and Ref by clicking terminals.");
        LabelText(1009,831,380,detail,14,Muted);
        LabelText(1009,856,381,Net.Issues.Length>1?$"{Net.Issues.Length} checks remaining":"Drag a cursor    ·    Shift sets Y",14,Muted);
    }
}
