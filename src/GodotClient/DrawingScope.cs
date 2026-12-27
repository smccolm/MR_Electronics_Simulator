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
    private static readonly double[] Times=[5,2,1,.5,.2,.1];
    private static readonly double[] Volts=[1,2,5,10,20,.2,.5];
    private int timeIndex,voltIndex;
    private double? trigger;
    private double cursorX=5,cursorY=10;
    internal double ScopeCursorMs=>cursorX;
    private bool cursorDrag,second,held;
    private Measurement? trace,otherTrace;
    private bool Physical=>Board.IsWorkbench && !Drawing;
    private Network CircuitUnderTest=>Physical?Report.Actual:Net;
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
        if(!Dock.Hidden)Dock.Tab="Oscilloscope";
        if(CircuitUnderTest.Issues.Length>0)
        {
            var i=CircuitUnderTest.Issues[0];
            message=i.Target+"   /   "+i.Advice;return;
        }
        stop=new();
        message=spice?"Running independent ngspice check…":"Solving DC and transient…";
        runRevision=State.Revision;
        running=Analysis.RunAsync(Desk.View.ProjectId!.Value,State.Revision,Design,spice,trigger,stop.Token,Physical);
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
        try {Readings.Save(Desk.File,trace); message="Saved raw trace and both SPICE decks next to this project.";}
        catch(Exception e){message="Capture failed   /   "+e.Message;}
    }

    private void RecallTrace()
    {
        if(Desk.File==null)return;
        try
        {
            trace=Readings.Latest(Desk.File,Desk.View.ProjectId!.Value,Physical?"assembly":"drawing");
            held=true;message="Recalled a saved capture. Run again to return to live results.";
        }
        catch(Exception e){message="Recall   /   "+e.Message;}
    }

    private void DrawTrace(bool first)
    {
        var raw=trace!.Raw;
        var color=new Color(first?Amber:Teal);
        var plot=PlotLocal;
        // Preserve extrema inside a display column. Cursors still interpolate
        // the original irregular sample times, even on a reduced display.
        var points=new List<Vector2>();
        var values=first?raw.A:raw.B;
        float Y(double v)=>Math.Clamp(plot.End.Y-(1+(float)(v/Volts[voltIndex]))*plot.Size.Y/8,plot.Position.Y,plot.End.Y);
        int i=0;
        double dt=Duration/plot.Size.X;
        while(i<raw.Ms.Length && raw.Ms[i]<OriginMs)i++;
        for(int x=0;x<plot.Size.X;x++)
        {
            double t=OriginMs+x*dt;
            if(t>raw.Ms[^1])break;
            double v=raw.At(t,first),low=v,high=v;
            while(i<raw.Ms.Length && raw.Ms[i]<t+dt)
            {
                low=Math.Min(low,values[i]);high=Math.Max(high,values[i]);i++;
            }
            var p=new Vector2(plot.Position.X+x,Y(v));
            points.Add(p);
            if(Y(low)-Y(high)>1) Line(p.X,Y(low),p.X,Y(high),first?Amber:Teal,1.7f);
        }
        if(points.Count>=2)DrawPolyline(points.ToArray(),color,2.35f,true);
        foreach(double mark in new[]{cursorX,cursorY})
            if(mark<=Duration && mark+OriginMs<=raw.Ms[^1])Dot(Pos(mark),Y(raw.At(mark+OriginMs,first)),3.8f,first?Amber:Teal);
    }

    private void DrawInstruments()
    {
        DrawAt(ScopeOffset);
        var plot=PlotLocal;
        Box(988,149,428+ScopeExtra,505+2*Workspace.Offset.Y,Face,12,Rule);
        Text(1009,184,"Oscilloscope",20,Ink);
        if(Board.IsWorkbench)Button(1142,161,96,"Rack   F7","rack",true,true,32);
        string status=running!=null?"Running":trace==null?"Idle":
            (!CurrentReading ? "Held  " : "")+trace.Engine+"  r"+trace.Revision;
        Text(1250,182,status,14,trace!=null && !CurrentReading?Amber:Muted,true);
        string Pin(string? value) => value==null?"—":value.Length>10?value[..9]+"…":value;
        Text(1010,219,"A  "+Pin(trace!=null?trace.ChannelA:Physical?Built.Clips.GetValueOrDefault("A"):Page.ChannelA),14,Amber,true);
        Text(1130,219,"B  "+Pin(trace!=null?trace.ChannelB:Physical?Built.Clips.GetValueOrDefault("B"):Page.ChannelB),14,Teal,true);
        Text(1250,219,"Ref  "+Pin(trace!=null?trace.Reference:Physical?Built.Clips.GetValueOrDefault("Ref"):Page.Reference),14,Muted,true);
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
            Center(1034,plot.GetCenter().Y-7,plot.Size.X,"Run a wired circuit to capture both channels",14,Muted);
            Center(1034,plot.GetCenter().Y+18,plot.Size.X,"F5    /    Run circuit",14,Teal);
        }
        else
        {
            foreach(double t in new[]{cursorX,cursorY})if(t<=Duration)Line(Pos(t),250,Pos(t),plot.End.Y,"839da2",1.3f);
            DrawTrace(true);DrawTrace(false);
        }
        var lower=Workspace.BottomRight+new Vector2(10-ScopeExtra,0);
        DrawAt(lower);
        Box(988,668,428+ScopeExtra,208,Face,12,Rule);
        DrawAt(lower+new Vector2(ScopeExtra/2,0));
        Button(1007,478,106,Times[timeIndex]+" ms/div","time");
        Button(1121,478,104,Volts[voltIndex]+" V/div","volts");
        Button(1233,478,164,$"Rise   {(trigger??trace?.Threshold??2.5):0.###} V","gate");
        string Value(double t,bool first)=>trace==null || t+OriginMs>trace.Raw.Ms[^1]?"—":trace.Raw.At(t+OriginMs,first).ToString("0.000")+" V";
        Text(1009,539,$"X  {cursorX,5:0.00} ms",14,Muted,true);
        Text(1144,539,Value(cursorX,true),14,Amber,true);
        Text(1261,539,Value(cursorX,false),14,Teal,true);
        Text(1009,565,$"Y  {cursorY,5:0.00} ms",14,Muted,true);
        Text(1144,565,Value(cursorY,true),14,Amber,true);
        Text(1261,565,Value(cursorY,false),14,Teal,true);
        Line(1008,579,1397,579);
        Text(1009,606,$"Δt  {Math.Abs(cursorX-cursorY):0.00} ms",14,Ink,true);
        Text(1191,606,trace?.T63Ms is double tau?$"t63  {tau:0.000} ms":"t63  —",14,Ink,true);
        Button(1008,615,180,"Save capture","record",false,trace!=null && Desk.Persistent,29);
        Button(1196,615,201,"Recall latest","recall",false,Desk.Persistent,29);
        Text(1008,702,"DC voltmeter",20);
        Text(1260,700,trace==null?"Idle":$"r{trace.Revision}  /  DC",14,Muted,true);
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
