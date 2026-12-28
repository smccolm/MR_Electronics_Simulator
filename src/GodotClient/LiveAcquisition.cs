using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using Workshop.Core;
using Workshop.Instruments;
using Workshop.Ngspice;

namespace Workshop;

public partial class PanelView
{
    private LiveScope? live;
    private Measurement? comparison;
    private int edgeIndex,frequencyIndex;
    private static readonly string[] Edges=["roll","A+","A-","B+","B-","C+","C-"];
    private static readonly string[] EdgeTitles=["Roll","A rise","A fall","B rise","B fall","C rise","C fall"];
    private static readonly int[] Frequencies=[20,50,100,0,5,10];
    private double scopeTime,fraction;
    private string scopeNote="";
    private bool HasStimulus=>CircuitUnderTest.Devices.Any(d=>d.Model=="step");
    private bool NewStimulus=>live is {Held:true} && HasStimulus && live.Hertz!=Frequencies[frequencyIndex];
    private string RunLabel=>live==null || NewStimulus?"▶  Live":live.Held?"Resume":"Ⅱ  Hold";
    internal long ScopeTick=>live?.Tick??0;
    internal bool Comparing=>comparison!=null;
    internal bool PreviousResult=>trace!=null && !ValidReading(trace.Revision);
    private static string SignalColor(string id)=>id switch {"A"=>Amber,"B"=>Teal,"C"=>"ff8bbd",_=>Muted};
    private static readonly string[] SignalNames=Network.Channels.ToArray();
    private string? CompareChannel=>comparison==null?null:
        new[]{"B","A","C"}.FirstOrDefault(ch=>comparison.Raw.Values(ch).Length>0 && (trace==null || trace.Raw.Values(ch).Length>0));
    private string? CurrentPin(string id)=>Physical?LinkedCircuit.Label(Design,id):
        id=="Ref"?Page.Reference:id=="A"?Page.ChannelA:id=="B"?Page.ChannelB:Page.ChannelC;
    private string CurrentPins=>$"Now   A {CurrentPin("A")??"—"}   B {CurrentPin("B")??"—"}   C {CurrentPin("C")??"—"}   Ref {CurrentPin("Ref")??"—"}";
    private string ReadingChange=>CurrentPin("Ref")==null?"Ref missing":
        Network.Channels.All(ch=>CurrentPin(ch)==null)?"No signal clips":ProbesMoved()?"Probes changed":"Circuit changed";
    private static string? NoSignal(string? code)=>code switch
    {
        "PROBE_FLOATING"=>"No signal · floating probe",
        "ISOLATED_PROBE"=>"No signal · isolated probe",
        "MISSING_POWER" or "OUTPUT_OFF"=>"No signal · power off",
        "PROBE_UNBOUND"=>"Waiting for probes",
        _=>null
    };
    internal string ScopeState
    {
        get
        {
            if(trace==null)return running!=null?"Measuring…":live==null?NoSignal(CircuitUnderTest.Issues is [var first,..]?first.Code:null)??"Ready":"Acquiring…";
            if(PreviousResult)return $"Previous result r{trace.Revision} · {ReadingChange} · now r{State.Revision}";
            var target=trace.Target=="drawing"?"Drawing":trace.LinkedBoards==true?"Linked":trace.LinkedBoards==null?"Assembly":"Board";
            var mode=live!=null && !live.Held && CurrentReading?live.Single?"Single":"Live":"Held";
            var volts=trace.StepVolts is decimal v?$"{v:0.###} V ":"";
            var signal=trace.Engine=="Timer" || trace.Frame is {Timed:true,Hertz:0}?"Internal clock":
                trace.Frame is {Hertz:>0} f?$"{f.Hertz} Hz square wave":
                trace.Engine.Contains(" Hz")?trace.Engine+" square wave":
                trace.Engine=="DC" || trace is {Engine:"Live",StepVolts:null,LinkedBoards:not null}?"steady DC":"one "+volts+"step";
            return $"{target} · {mode} · {signal} · r{trace.Revision}";
        }
    }

    private void DropLiveScope()
    {
        if(live!=null)
        {
            held=true;
            if(Physical)Board.ShowLeds();
        }
        live=null;scopeNote="";
    }

    private void StartSweep(bool single)
    {
        if(running!=null)return;
        try
        {
            live=new LiveScope(Desk.View.ProjectId!.Value,State.Revision,Design,Physical,Frequencies[frequencyIndex]);
            if(single)live.Arm(Duration/10,Edges[edgeIndex],trigger);
            if(Physical)Board.ShowLeds(live.Head.Leds);
            fraction=0;scopeTime=1;
            trace=null;held=false;scopeNote=message="";
        }
        catch(DomainError e)
        {
            DropLiveScope();
            if(NoSignal(e.Code)!=null)trace=comparison=null;
            scopeNote=message=e.Message;
        }
    }

    private void CheckScopeRevision()
    {
        if(live==null)return;
        if(ValidReading(live.Revision))
        {
            // Rebuilt meshes must match the displayed frame, even on Hold.
            if(Physical)Board.ShowLeds(trace?.Frame?.Head?.Leds??live.Head.Leds);
            return;
        }
        // Probe edits change the project revision but leave the MNA system intact.
        // Only a running acquisition can follow them. A held record is immutable.
        if(!live.Held && ProbesMoved() && live.Rebind(State.Revision,Design))
        {
            if(Physical)Board.ShowLeds(live.Head.Leds);
            trace=null;scopeTime=1;
            scopeNote="Probes updated   ·   charge preserved";
        }
        else
        {
            DropLiveScope();
            scopeNote="Circuit changed   ·   Live starts a new run.";
        }
    }

    private bool ProbesMoved()=>trace!=null && (CurrentPin("Ref")!=trace.Reference ||
        SignalNames.Any(ch=>(CurrentPin(ch)??"")!=(trace.Label(ch)??"")));
    private void RefreshSweep()
    {
        if(live==null || live.Available<1)return;
        trace=live.Snapshot(Duration/10,Edges[edgeIndex],trigger);
        if(Physical)Board.ShowLeds(trace.Frame!.Head!.Leds);
        held=live.Held;
        scopeTime=0;
        QueueRedraw();
    }

    // Deterministic GPU regression captures use the regular acquisition,
    // Hold and rendering path without depending on desktop frame timing.
    internal bool CaptureLive(int ticks)
    {
        Dock.Hidden=false;Dock.Tab="Oscilloscope";OwnerLab.ResizeWorkspace();
        StartSweep(false);
        if(live==null)return false;
        while(live.Tick<ticks)live.Advance((int)Math.Min(LiveScope.MaxBatch,ticks-live.Tick));
        live.Held=true;
        RefreshSweep();
        GD.Print($"BENCH_LIVE {live.Tick} "+string.Join(", ",live.Head.Leds.Select(l=>$"{l.Id}={l.Amps:G6} A")));
        return true;
    }

    internal void TickScope(double delta)
    {
        if(!OnWorkspace || modulesOpen || ProjectDialog)return;
        if(live==null)
        {
            if(Physical)Board.TickTimers(delta);
            return;
        }
        if(live.Held)return;
        try
        {
            // 50 ms simulated per second. Drop wall-time debt on slow frames,
            // never skip an electrical step or accumulate a queue of jobs.
            fraction+=Math.Min(.1,delta)*5000;
            int due=(int)fraction;
            fraction-=due;
            var start=Stopwatch.GetTimestamp();
            while(due>0)
            {
                int batch=Math.Min(16,due);
                live.Advance(batch);
                if(live.Held)break;
                due-=batch;
                if(Stopwatch.GetElapsedTime(start).TotalMilliseconds>=2)break;
            }
            scopeTime+=delta;
            if(live.Held || scopeTime>=1d/30)RefreshSweep();
        }
        catch(DomainError e)
        {
            DropLiveScope();
            if(NoSignal(e.Code)!=null)trace=comparison=null;
            scopeNote=message=e.Message;QueueRedraw();
        }
    }

    internal void ScopeAction(string command)
    {
        if(ProjectDialog || EditingField || !OnWorkspace || Reviewing)return;
        switch(command)
        {
            case "scope/live":
                if(live==null || NewStimulus)StartSweep(false);
                else
                {
                    live.Held=!live.Held;
                    held=live.Held;
                    scopeNote="";
                    RefreshSweep();
                }
                break;
            case "scope/single":StartSweep(true);break;
            case "scope/reset":StartSweep(false);break;
            case "scope/hz":
                frequencyIndex=(frequencyIndex+1)%Frequencies.Length;
                if(live is {Held:false})StartSweep(false);
                else if(live!=null)scopeNote=NewStimulus?"Trace and LEDs held. Live starts the new stimulus.":"";
                break;
            case "scope/edge":
                edgeIndex=(edgeIndex+1)%Edges.Length;
                RefreshSweep();break;
            case "scope/compare":
                if(comparison!=null){comparison=null;scopeNote="";break;}
                if(Desk.File==null)break;
                try
                {
                    comparison=Readings.Latest(Desk.File,Desk.View.ProjectId!.Value,Physical?"assembly":"drawing");
                    scopeNote="";
                }
                catch(Exception e){scopeNote=message="Compare   /   "+e.Message;}
                break;
            case "scope/style":dashedReference=!dashedReference;break;
            case "scope/diff":if(trace!=null && comparison!=null)ReadDetails("Reference → display",ScopeChanges(comparison,trace));break;
            case "scope/pin":
                pinned=!pinned;
                if(pinned)CloseScopeWindow();
                break;
            case "scope/detach":
                if(scopeWindow!=null)CloseScopeWindow();
                else OpenScopeWindow();
                break;
            case "scope/dock":
                revealRun=false;CloseScopeWindow();pinned=false;
                Dock.Hidden=false;Dock.Tab="Oscilloscope";OwnerLab.ResizeWorkspace();
                break;
            case "scope/time":Act("time");break;
            case "scope/volts":Act("volts");break;
            case "scope/save":SaveTrace();break;
        }
        QueueRedraw();
    }

    private string ScopeDetail()
    {
        if(scopeNote!="")return scopeNote;
        if(trace!=null && comparison!=null)
        {
            if(CompareChannel is not {} ch)return "No common channel";
            var diff=ScopeTools.Difference(trace,comparison,cursorX,ch);
            return "Δ"+ch+" at T1  "+
                (diff==null?"—":$"{diff:+0.000;-0.000;0.000} V");
        }
        if(trace is {Frame:{ } f})
        {
            var sync=f.Edge=="roll"?"Rolling":trace.TriggerMs!=null?"Triggered":"No edge · rolling";
            if(live!=null)return $"{sync}   ·   {f.HeadTick/100d:0.00} ms now"+(live.Held?"":"   ·   1/20 speed");
            return $"{sync}   ·   "+(f.Hertz==0?"DC / step":$"0 → high   ·   {f.Hertz} Hz square")+
                $"   ·   {f.StartTick/100d:0.00} ms start";
        }
        return "Drag a cursor   ·   Shift sets T2";
    }
}
