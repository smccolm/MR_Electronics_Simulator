using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Workshop.Instruments;
using CaptureRun=Workshop.Instruments.Run;

namespace Workshop;

public partial class PanelView
{
    internal static string[] RackChanges(CaptureRun before,CaptureRun after)
    {
        var a=before.Setup;var b=after.Setup;
        var lines=new List<string>();
        void Diff(string name,object? x,object? y)
        {
            if(!Equals(x,y))lines.Add($"{name}  {x??"—"} → {y??"—"}");
        }
        Diff("Target",ShortFixture(a.Target),ShortFixture(b.Target));
        Diff("Revision",before.Revision,after.Revision);
        Diff("Probe A",before.ChannelA,after.ChannelA);Diff("Probe B",before.ChannelB,after.ChannelB);
        Diff("Reference",before.Reference,after.Reference);
        Diff("Fault",FaultName(a.Fault),FaultName(b.Fault));
        var x=a.Drive!;var y=b.Drive!;
        Diff("Output on",x.Enabled,y.Enabled);Diff("Shape",x.Shape,y.Shape);Diff("Hz",x.Hz,y.Hz);
        Diff("Supply V",x.Supply,y.Supply);Diff("Peak V",x.Peak,y.Peak);Diff("Offset V",x.Offset,y.Offset);
        Diff("Limit mA",x.LimitMa,y.LimitMa);Diff("Duty %",x.Duty,y.Duty);Diff("Phase °",x.Phase,y.Phase);
        Diff("Source Ω",x.Ohms,y.Ohms);Diff("Resistance Ω",a.Ohms,b.Ohms);Diff("Capacitance µF",a.Microfarads,b.Microfarads);
        Diff("Load Ω",a.LoadOhms,b.LoadOhms);Diff("Step load Ω",a.StepLoadOhms,b.StepLoadOhms);
        Diff("Samples/s",a.Rate,b.Rate);Diff("Samples",a.Count,b.Count);
        var l=a.Scope!;var r=b.Scope!;
        Diff("Time ms/div",l.MsDiv,r.MsDiv);Diff("Trigger",l.Trigger,r.Trigger);Diff("Falling",l.Falling,r.Falling);
        Diff("Threshold V",l.Level,r.Level);Diff("Pre-trigger %",l.PrePercent,r.PrePercent);
        void CompareChannel(string label,Vertical left,Vertical right)
        {
            Diff(label+" visibility",left.Visible?"Visible":"Hidden",right.Visible?"Visible":"Hidden");
            Diff(label+" probe",left.Probe+"×",right.Probe+"×");
            Diff(label+" input V/div",left.Volts,right.Volts);
            Diff(label+" center at tip V",left.Offset,right.Offset);
        }
        CompareChannel("A",l.A!,r.A!);CompareChannel("B",l.B!,r.B!);
        Diff("Analyze",l.Analyze,r.Analyze);Diff("Window",l.Window,r.Window);Diff("Gate ms",l.GateMs,r.GateMs);
        Diff("Meter",a.Meter,b.Meter);Diff("Device",a.Device,b.Device);
        Diff("Part",a.Part,b.Part);Diff("Scale",a.Scale,b.Scale);Diff("Tolerance",a.Tolerance,b.Tolerance);
        Diff("Seed",a.Seed,b.Seed);Diff("Hypothesis",a.Hypothesis,b.Hypothesis);
        return lines.Count==0?["Same settings"]:lines.ToArray();
    }

    private void DrawStationPlot()
    {
        Box(24,149,938,473,Face,12,Rule);
        int x=43;
        foreach(var name in new[]{"Trace","Spectrum","I–V","Sweep"})
        {
            int w=name switch {"Spectrum"=>108,"I–V"=>63,_=>81};
            Button(x,164,w,name,"chart/"+name,chart==name,name!="Sweep" || points!=null,32);
            x+=w+7;
        }
        Button(414,164,122,baseline==null?"Compare":"Ref   r"+baseline.Revision,"overlay",showOverlay,
            baseline!=null && chart=="Trace",32);
        bool heldShot=Shot!=null && (!tracking || !ValidReading(Shot.Revision) || Shot.Setup!=config);
        var state=Busy?"Acquiring":Shot==null?"No trace":heldShot?"Held":"Captured";
        Dot(572,180,4,Busy || heldShot?Amber:Teal);
        Text(587,185,state+(Shot==null?"":"   r"+Shot.Revision),14,heldShot?Amber:Teal);
        var setup=Shot?.Setup??config;
        LabelText(703,185,243,RackSignal(setup),14,Ice);
        Box(43,209,899,359,RackInk,7,"304851");
        if(Shot==null)
        {
            if(Busy){Center(75,383,854,"Acquiring samples…",19,Muted);return;}
            Center(75,337,854,"No trace from this "+ShortFixture(config.Target).ToLowerInvariant(),22,Ink);
            Center(75,375,854,FitTip(stationNote,830,16),16,Amber);
            if(BoardDc)Button(200,406,266,"Return and measure board","measureBoard",true,height:42);
            else Button(263,406,203,"Return to project","returnProject",true,height:42);
            Button(482,406,235,"Try RC filter example","tryFilter",height:42);
            return;
        }
        var rect=GraphArea;
        for(int i=0;i<=10;i++)
        {
            float px=rect.Position.X+i*rect.Size.X/10;
            Line(px,232,px,535,i==5?"31505b":"1c3540");
        }
        for(int j=0;j<=8;j++)
        {
            float py=232+j*rect.Size.Y/8;
            Line(75,py,929,py,j==4?"365460":"1c3540");
            if(chart=="Trace" && j%2==0)Text(51,py+4,(4-j).ToString(),12,Muted,true);
        }
        if(chart=="Sweep" && points!=null){DrawSweep();return;}
        if(chart=="Spectrum"){DrawSpectrum(Shot);return;}
        if(chart=="I–V"){DrawCurve(Shot);return;}
        float X(double t)=>75+(float)((t-PlotStart)/SpanMs)*854;
        for(int i=0;i<=10;i+=2)
        {
            double delta=PlotStart+i*Scope.MsDiv;
            Center(75+85.4f*i-42-(i==10?16:0),554,84,Number(delta)+(i==10?" ms":""),12,Muted);
        }
        if(Shot.TriggerMs is double edge)
        {
            float xx=X(edge);
            DrawDashedLine(new(xx,232),new(xx,535),new Color(Ice),1.3f,6);
            DrawColoredPolygon([new(xx-6,228),new(xx+6,228),new(xx,237)],new Color(Ice));
            Text(xx-3,224,"T",12,Ice,true);
        }
        bool clipped=false;
        void Plot(CaptureRun run,bool first,bool reference)
        {
            var vertical=first?Scope.A!:Scope.B!;
            if(!vertical.Visible)return;
            var samples=first?run.Raw.A:run.Raw.B;
            double delta=reference?(run.TriggerMs??0)-(Shot.TriggerMs??0):0;
            string color=reference?(first?"b18e56":"509f9d"):first?Amber:Teal;
            float Y(double value)
            {
                double divisions=(value-vertical.Offset)/(vertical.Volts*vertical.Probe);
                if(Math.Abs(divisions)>4 && !reference)clipped=true;
                return 383.5f-(float)Math.Clamp(divisions,-4,4)*(303f/8);
            }
            var strip=new List<Vector2>();
            foreach(var c in Acquisition.Envelope(samples,run.Setup.Rate,PlotStart+delta,SpanMs,854))
            {
                float px=75+c.X;var pos=new Vector2(px,Y(c.First));
                if(reference && strip.Count>0 && (!dashedReference || c.X%12<7))
                    DrawLine(strip[^1],pos,new Color(color),1.6f,true);
                strip.Add(pos);
                float lo=Y(c.Low),hi=Y(c.High);
                if(lo-hi>1 && (!reference || (!dashedReference || c.X%12<7)))Line(px,lo,px,hi,color,1.6f);
            }
            if(!reference && strip.Count>1)DrawPolyline(strip.ToArray(),new Color(color),2.15f,true);
            foreach(double time in new[]{xTime,yTime})
            {
                float px=X(time);
                if(!reference && px>=75 && px<=929 && Acquisition.At(samples,run.Setup.Rate,time) is double v)
                {
                    if(first)Dot(px,Y(v),4.2f,color);
                    else DrawRect(new Rect2(px-4,Y(v)-4,8,8),new Color(color));
                }
            }
        }
        if(showOverlay && baseline!=null){Plot(baseline,true,true);Plot(baseline,false,true);}
        foreach(var (name,t) in new[]{("T1",xTime),("T2",yTime)})
        {
            float px=X(t);
            if(px<75 || px>929)continue;
            Line(px,232,px,535,"7a8e9a",1.2f);Text(Math.Min(px-6,920),225,name,12,Muted,true);
        }
        Plot(Shot,true,false);Plot(Shot,false,false);
        string Cursor(string label,double t)
        {
            string Read(double[] values)=>Number(Acquisition.At(values,setup.Rate,t));
            return label+" "+CaptureTime(t)+"   A "+Read(Shot.Raw.A)+"   B "+Read(Shot.Raw.B);
        }
        LabelText(47,600,341,Cursor("T1",xTime),14,Ink);
        LabelText(381,600,340,Cursor("T2",yTime),14,Ink);
        LabelText(716,600,213,clipped?"Display clipped":showOverlay && baseline!=null?
            "ΔB end   "+Number(Shot.Raw.B[^1]-baseline.Raw.B[^1]," V"):"Δt   "+Number(Math.Abs(yTime-xTime)," ms"),15,clipped?Amber:Ice);
        Text(77,251,"● A "+Number(Scope.A!.Volts*Scope.A.Probe," V/div"),13,Amber,true);
        Text(210,251,"■ B "+Number(Scope.B!.Volts*Scope.B.Probe," V/div"),13,Teal,true);
        if(showOverlay && baseline!=null)
        {
            var differences=RackChanges(baseline,Shot);
            string summary=string.Join(" · ",differences);
            Button(377,238,118,dashedReference?"Ref · dashed":"Ref · solid","refStyle",height:28);
            Button(502,238,416,FitTip("Ref → now · "+summary,385,15)+" ›","refDiff",height:28);
        }
    }

    private void DrawSpectrum(CaptureRun run)
    {
        var f=run.Spectrum;
        double top=Math.Max(.001,f.Dominant.Volts*1.15);
        int bins=f.Volts.Length;
        // Peak-pool bins on the linear axis so even a single bin stays visible.
        var columns=new double[854];
        for(int i=0;i<bins;i++)
        {
            int pixel=(int)Math.Round(853.0*i/(bins-1));
            columns[pixel]=Math.Max(columns[pixel],f.Volts[i]);
        }
        for(int i=0;i<854;i++)
            if(columns[i]>0)Line(75+i,535,75+i,535-(float)(columns[i]/top*303),Teal,1.85f);
        for(int i=0;i<=5;i++)
            Text(75+170.8f*i-(i==5?52:4),555,Number(f.NyquistHz*i/5000," kHz"),12,Muted);
        Text(88,253,Number(top," V pk"),14,Muted);
        Text(377,277,"Peak   "+Number(f.Dominant.Hz," Hz")+"   /   "+Number(f.Dominant.Volts," V pk"),19,Teal);
        Text(48,599,$"Channel {run.Setup.Scope!.Analyze}    /    {run.Setup.Scope.Window}     ·     Δf  {Number(f.BinHz)} Hz     ·     Nyquist  {Number(f.NyquistHz)} Hz     ·     Linear peak volts",15,Ice);
    }

    private void DrawCurve(CaptureRun run)
    {
        double lo=Math.Min(0,run.B.Min),hi=Math.Max(.001,run.B.Max);
        double max=Math.Max(.001,run.PeakMa);
        double min=Math.Min(0,run.Raw.Ma.Min());
        float X(double v)=>75+(float)((v-lo)/(hi-lo))*852;
        float Y(double v)=>535-(float)((v-min)/(max-min))*298;
        var curve=run.Raw.B.Select((v,i)=>new Vector2(X(v),Y(run.Raw.Ma[i]))).ToArray();
        DrawPolyline(curve,new Color(Teal),2.5f,true);
        Dot(curve[^1].X,curve[^1].Y,4,Amber);
        Text(87,256,Number(max," mA"),14,Muted);
        Text(87,523,Number(min," mA"),14,Muted);
        for(int i=0;i<=5;i++)
            Text(75+170.8f*i-(i==5?49:4),555,Number(lo+(hi-lo)*i/5," V"),12,Muted);
        Text(48,600,"X    B relative to Ref    /    V          Y    Source current    /    mA          "+(run.Setup.Target==Fixture.Curve?"DC sweep":"Sample order"),15,Ice);
    }

    private void DrawSweep()
    {
        var data=points!;
        double peak=Math.Max(.001,data.Max(p=>Math.Max(p.Vpp,Math.Abs(p.Output))));
        bool useEnd=data.All(p=>p.Vpp<1e-8);
        Vector2? last=null;
        for(int i=0;i<data.Length;i++)
        {
            float px=95+810f*i/(data.Length-1);
            double v=useEnd?Math.Abs(data[i].Output):data[i].Vpp;
            float py=535-(float)(v/peak*245);
            if(last is Vector2 prev)Line(prev.X,prev.Y,px,py,Teal,2);
            Dot(px,py,4,Teal);
            if(data.Length<=10 || i%4==0)
            {
                Center(px-33,py-15,66,Number(v),13,Teal);
                Center(px-33,555,66,Number(data[i].Setting),13,Muted);
            }
            last=new(px,py);
        }
        Text(48,599,$"{axis}    /    {data.Length} settings in sweep order     ·     B {(useEnd?"final magnitude":"peak to peak")} in volts",15,Ice);
    }
}
