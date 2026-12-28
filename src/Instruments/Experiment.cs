using Workshop.Core;
using Workshop.Projects;

namespace Workshop.Instruments;

public record Samples(double[] A,double[] B,double[] Ma,double[] Terminal);
public record MeterReading(string Mode,string Binding,double? Value,string Unit,string State);
public record Diagnosis(string Finding,string Evidence,string[] Hints);
public record TestResult(string Kind,double? Value,string Unit,string Method);
public record Run(Guid ProjectId,long Revision,Setup Setup,string ChannelA,string ChannelB,string Reference,
    double? TriggerMs,Statistics A,Statistics B,Spectrum Spectrum,MeterReading Meter,TestResult? Test,
    double PeakMa,double FinalVolts,int LimitedSamples,double? EquivalentOhms,
    SortedDictionary<string,double> Values,string[] Warnings,Diagnosis Diagnosis,Samples Raw)
{
    public object Summary()=>new {ProjectId,Revision,Setup,ChannelA,ChannelB,Reference,TriggerMs,A,B,
        spectrum=new {Spectrum.BinHz,Spectrum.NyquistHz,Spectrum.Dominant,unit="V peak"},
        Meter,Test,PeakMa,FinalVolts,LimitedSamples,EquivalentOhms,Values,Warnings,Diagnosis};
}

public static class Experiment
{
    // Setup and capture must use the same circuit, even when a different board
    // in the group contains the step source.
    private static Network ProjectNetwork(Reply view,Fixture target) =>
        target==Fixture.Drawing ? view.Schematic! :
        view.Circuit!.Boards?.Linked==true ? view.Linked!.Network : view.Assembly!.Actual;

    public static Setup ResolveSetup(Reply view,Setup request)
    {
        if(request.Drive==null && request.Target is Fixture.Assembly or Fixture.Drawing &&
            ProjectNetwork(view,request.Target).Devices.FirstOrDefault(d=>d.Model=="step") is { } supply)
        {
            var preset=Setup.Preset(request.Target);
            var volts=(double)supply.Value;
            request=request with {Drive=preset.Drive! with {Supply=volts},
                Scope=request.Scope??(preset.Scope! with {Level=volts/2})};
        }
        return request.Resolve();
    }

    private static double Stimulus(Source d,int i,int count,int rate)
    {
        if(!d.Enabled)return 0;
        double phase=i*d.Hz/rate+d.Phase/360;
        phase-=Math.Floor(phase);
        return d.Shape switch
        {
            ShapeKind.Step=>i<count/4?0:d.Supply,ShapeKind.Dc=>d.Supply,
            ShapeKind.Sine=>d.Offset+d.Peak*Math.Sin(Math.Tau*phase),
            ShapeKind.Square=>d.Offset+(phase<d.Duty/100?d.Peak:-d.Peak),
            _=>d.Offset+d.Peak*(1-4*Math.Abs(phase-.5))
        };
    }

    private static Network Filter(double r,double c)
    {
        List<Device> parts=[new("V1","step","in","0",5),new("R1","resistor","in","out",(decimal)r)];
        if(c>0)parts.Add(new("C1","capacitor","out","0",(decimal)c));
        return new(new(),[..parts],[],"0","in","out","0");
    }

    public static Run Capture(Reply view,Setup request,CancellationToken token=default)
    {
        if(!view.Ok || view.Circuit==null || view.ProjectId==null)throw new DomainError(view.Code);
        var cfg=ResolveSetup(view,request);
        var d=cfg.Drive!;
        var s=cfg.Scope!;
        if(cfg.Fault==Fault.DoubleFrequency)d=d with {Hz=2*d.Hz};
        if(cfg.Fault==Fault.Overdrive)d=d with {Peak=6*d.Peak};
        int n=cfg.Count,rate=cfg.Rate;
        var raw=new Samples(new double[n],new double[n],new double[n],new double[n]);
        var warnings=new List<string>();int limiting=0;
        var values=new SortedDictionary<string,double>(StringComparer.Ordinal);
        uint random=unchecked((uint)cfg.Seed);
        double Vary(string id,double nominal)
        {
            random=unchecked(1664525u*random+1013904223u);
            return values[id]=nominal*(1+cfg.Tolerance*.01*(random/2147483648.0-1));
        }
        string a="VIN",b="OUT",reference="0 V";
        double? equivalent=null;
        TestResult? test=null;
        var target=cfg.Target;
        bool project=target is Fixture.Drawing or Fixture.Assembly;
        double r=cfg.Ohms,c=cfg.Microfarads;
        if(!project)
        {
            if(target is Fixture.Filter or Fixture.Led || target is Fixture.Tester or Fixture.Curve && cfg.Device==Specimen.Resistor)
                r=Vary("R1",r);
            if(target==Fixture.Filter || target==Fixture.Tester && cfg.Device==Specimen.Capacitor)c=Vary("C1",c);
        }
        if(target is Fixture.Filter or Fixture.Drawing or Fixture.Assembly)
        {
            Network net;
            if(project)
            {
                bool physical=target==Fixture.Assembly;
                net=ProjectNetwork(view,target);
                if(net.Issues.Length!=0)throw new DomainError(net.Issues[0].Code,net.Issues[0].Advice);
                if(net.Signal("A")==null || net.Signal("B")==null)
                    throw new DomainError("RACK_PROBES","The two-input rack needs A and B. Use the oscilloscope for individual channels.");
                if(net.Devices.Any(d=>d.Model=="supply"))
                    throw new DomainError("DC_SUPPLY","Use Run build for regulated DC. The rack drives a single step port.");
                if(physical?net.Devices.Any(p=>p.Model is not ("step" or "resistor" or "capacitor")):
                    view.Circuit.Drawing.Symbols.Values.Any(s=>s.Shape is Shape.Nand or Shape.And or Shape.Or or Shape.Xor or Shape.Diode))
                    throw new DomainError("STEP_ONLY","Use Run build (F5) for diode and logic circuits.");
                var sheet=view.Circuit.Drawing;
                var clips=view.Circuit.Boards is {Linked:true} w?w.Probes:view.Circuit.Board.Clips;
                a=physical?clips["A"]:sheet.ChannelA!;b=physical?clips["B"]:sheet.ChannelB!;
                reference=physical?clips["Ref"]:sheet.Reference!;
                string part=cfg.Part??(cfg.Fault==Fault.OpenLoad?"R2":"R1");
                if((cfg.Scale!=1 || cfg.Fault!=Fault.None || cfg.Part!=null) &&
                    !net.Devices.Any(p=>p.Model!="step" && p.Id==part))throw new DomainError("PART_MISSING",part);
                var changed=new List<Device>();
                foreach(var device in net.Devices.OrderBy(p=>p.Id,StringComparer.Ordinal))
                {
                    if(device.Model=="step"){changed.Add(device);continue;}
                    double k=device.Id==part ? cfg.Scale*(cfg.Fault==Fault.DoubleValue?2:1) : 1;
                    double value=Vary(device.Id,(double)device.Value*k);
                    if(cfg.Fault==Fault.OpenLoad && device.Id==part)
                    {
                        if(device.Model!="resistor")throw new DomainError("NEEDS_RESISTOR",part);
                        continue;
                    }
                    changed.Add(device with {Value=(decimal)value});
                }
                net=net with {Devices=[..changed]};
            }
            else
            {
                if(cfg.Fault==Fault.MissingCap)c=values["C1"]=0;
                net=Filter(r,c);
            }
            var normal=new DrivenNetwork(net,rate,cfg.LoadOhms);
            var stepped=cfg.StepLoadOhms>0?new DrivenNetwork(net,rate,cfg.StepLoadOhms):normal;
            if(!d.Enabled)equivalent=stepped.Equivalent();
            var prev=new double[normal.Size];var next=new double[normal.Size];
            for(int i=0;i<n;i++)
            {
                token.ThrowIfCancellationRequested();
                var output=(i<n/2?normal:stepped).Advance(Stimulus(d,i,n,rate),d,prev,next);
                raw.A[i]=output.A;raw.B[i]=output.B;raw.Ma[i]=output.Ma;raw.Terminal[i]=output.Terminal;
                if(output.Limited)limiting++;
                (prev,next)=(next,prev);
            }
        }
        else if(target is Fixture.Curve or Fixture.Tester)
        {
            test=TestBench.Acquire(cfg,r,c,raw,out limiting);
            a="Drive";b="DUT";
        }
        else if(target==Fixture.Signal)
        {
            a="Generator";b="Load";
            for(int i=0;i<n;i++)
            {
                double load=i>=n/2 && cfg.StepLoadOhms>0?cfg.StepLoadOhms:cfg.LoadOhms;
                double open=Stimulus(d,i,n,rate);
                double demand=load>0?open/(d.Ohms+load):0;
                double amps=Math.Clamp(demand,-d.LimitMa*.001,d.LimitMa*.001);
                if(amps!=demand)limiting++;
                raw.A[i]=open;raw.Ma[i]=amps*1000;
                raw.B[i]=raw.Terminal[i]=load>0?amps*load:open;
            }
        }
        else if(target==Fixture.Led)
        {
            a="Supply";b="LED";
            if(cfg.Fault==Fault.BypassedResistor)r=values["R1"]=0;
            for(int i=0;i<n;i++)
            {
                double shunt=i>=n/2 && cfg.StepLoadOhms>0?cfg.StepLoadOhms:cfg.LoadOhms;
                double drive=Stimulus(d,i,n,rate);
                var state=TestBench.Point(Specimen.Led,drive,d.Ohms+r,shunt,d.LimitMa);
                if(state.Limited)limiting++;
                raw.Ma[i]=state.Amps*1000;raw.B[i]=state.Volts;
                raw.A[i]=raw.Terminal[i]=state.Volts+r*state.Amps;
            }
        }
        else
        {
            // Grounded emitter, beta model with a hard collector saturation floor.
            a="Base drive";b="Collector";
            double rb=Vary("RB",10000),rc=Vary("RC",cfg.Ohms);
            double supply=d.Enabled?d.Supply:0;
            for(int i=0;i<n;i++)
            {
                double load=i>=n/2 && cfg.StepLoadOhms>0?cfg.StepLoadOhms:cfg.LoadOhms;
                double input=Stimulus(d,i,n,rate);
                double ib=Math.Max(0,input-.7)/(rb+d.Ohms);
                double sink=100*ib;
                double g=load==0?0:1/load;
                double max=Math.Min(supply/rc,d.LimitMa*.001);
                double current=Math.Min(max,(sink+g*supply)/(1+rc*g));
                double v=Math.Min(supply,Math.Max(.2,supply-current*rc));
                if((supply-v)/rc+1e-12>=max && max>0)
                {
                    limiting++;
                    v=Math.Min(v,g>0?Math.Max(0,(max-sink)/g):.2);
                }
                raw.A[i]=input-ib*d.Ohms;raw.B[i]=v;
                raw.Ma[i]=Math.Min(max,(supply-v)/rc)*1000;
                raw.Terminal[i]=v+rc*(raw.Ma[i]*.001);
            }
        }
        if(raw.A.Concat(raw.B).Concat(raw.Ma).Concat(raw.Terminal).Any(v=>!double.IsFinite(v)))
            throw new DomainError("NON_FINITE");
        if(limiting>0)warnings.Add("CURRENT_LIMIT");
        if(d.Enabled && target is not (Fixture.Tester or Fixture.Curve) && d.Shape is not (ShapeKind.Dc or ShapeKind.Step))
        {
            if(2*d.Hz>=rate)warnings.Add("ALIASED_FUNDAMENTAL");
            else if(10*d.Hz>rate)warnings.Add("LOW_SAMPLES_PER_CYCLE");
            if(d.Shape is ShapeKind.Square or ShapeKind.Triangle)warnings.Add("HARMONICS_MAY_ALIAS");
        }
        var statsA=Acquisition.Measure(raw.A,rate,s);var statsB=Acquisition.Measure(raw.B,rate,s);
        var fft=Acquisition.Transform(s.Analyze==Channel.A?raw.A:raw.B,rate,s.Window);
        double span=s.MsDiv*10,pre=span*s.PrePercent/100;
        var edges=Acquisition.Crossings(s.Trigger==Channel.A?raw.A:raw.B,rate,s.Level,s.Falling).ToArray();
        double? edge=edges.Where(t=>t>=pre && t+span-pre<=(n-1)*1000.0/rate).Cast<double?>().FirstOrDefault();
        if(edge==null && edges.Length!=0){edge=edges[0];warnings.Add("PARTIAL_WINDOW");}
        if(edge==null)warnings.Add("NO_TRIGGER");
        if(s.GateMs>(n-1)*1000.0/rate)warnings.Add("GATE_TRUNCATED");
        var meter=cfg.Meter switch
        {
            MeterMode.Current=>new MeterReading("Current","Source series",raw.Ma[^1],"mA","Final sample"),
            MeterMode.Resistance=>new MeterReading("Resistance",b+" – "+reference,equivalent,"Ω",equivalent==null?"Open":"Isolated"),
            MeterMode.Continuity=>new MeterReading("Continuity",b+" – "+reference,equivalent,"Ω",equivalent<=30?"Closed":"Open"),
            _=>new MeterReading("Voltage",b+" – "+reference,raw.B[^1],"V","Final sample")
        };
        var diagnostic=Evidence.Explain(cfg,raw,statsA,statsB,limiting,test,view.Assembly!);
        return new(view.ProjectId.Value,view.Revision,cfg,a,b,reference,edge,statsA,statsB,fft,meter,test,
            raw.Ma.Max(v=>Math.Abs(v)),raw.Terminal[^1],limiting,equivalent,values,[..warnings],diagnostic,raw);
    }
}
