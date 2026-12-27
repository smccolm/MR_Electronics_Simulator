using System.Numerics;
using Workshop.Core;

namespace Workshop.Instruments;

public enum Fixture { Filter, Signal, Led, Amplifier, Drawing, Assembly, Tester, Curve }
public enum ShapeKind { Sine, Square, Triangle, Dc, Step }
public enum MeterMode { Voltage, Current, Resistance, Continuity }
public enum WindowKind { Hann, Rectangular }
public enum Channel { A, B }
public enum Fault { None, OpenLoad, MissingCap, Overdrive, BypassedResistor, DoubleFrequency, DoubleValue }
public enum Specimen { Resistor, Capacitor, Led }
public enum SweepAxis { Frequency, Supply, Amplitude, Resistance, Capacitance, Load, Part }
public record Source(ShapeKind Shape=ShapeKind.Sine,double Hz=128,double Peak=1,double Offset=0,
    double Duty=50,double Phase=0,double Ohms=0,double Supply=5,double LimitMa=20,bool Enabled=true);
public record Vertical(double Volts=0.5,double Offset=0,int Probe=1,bool Visible=true);
public record ScopeSetup(Channel Trigger=Channel.A,bool Falling=false,double Level=0,double PrePercent=20,
    double MsDiv=2,Vertical? A=null,Vertical? B=null,Channel Analyze=Channel.A,
    WindowKind Window=WindowKind.Hann,double GateMs=50);
public record Setup([property:System.Text.Json.Serialization.JsonRequired] Fixture Target=Fixture.Filter,Source? Drive=null,ScopeSetup? Scope=null,
    MeterMode Meter=MeterMode.Voltage,Specimen Device=Specimen.Resistor,
    double Ohms=1000,double Microfarads=1,double LoadOhms=0,double StepLoadOhms=0,
    int Rate=32768,int Count=2048,Fault Fault=Fault.None,string? Part=null,double Scale=1,
    double Tolerance=0,int Seed=1,string Hypothesis="")
{
    public static Setup Preset(Fixture target) => target switch
    {
        Fixture.Drawing or Fixture.Assembly=>new(target,new(ShapeKind.Step),new(Level:2.5,MsDiv:5,A:new(1,2),B:new(1,2))),
        Fixture.Led=>new(target,new(ShapeKind.Dc),new(Level:2.5,MsDiv:5,A:new(1,2),B:new(.5,1)),
            MeterMode.Current,Ohms:330),
        Fixture.Amplifier=>new(target,new(Peak:.1,Offset:.95),new(Level:.95,A:new(.2,.95),B:new(1,2.5))),
        Fixture.Tester or Fixture.Curve=>new(target,new(ShapeKind.Step),new(Level:.5,MsDiv:5,A:new(1,2),B:new(1,2)),
            Device:target==Fixture.Curve?Specimen.Led:Specimen.Resistor),
        _=>new(target,new(),new())
    };

    public Setup Resolve()
    {
        var p=Preset(Target);
        var d=Drive ?? p.Drive!;
        var s=Scope ?? p.Scope!;
        s=s with { A=s.A ?? p.Scope!.A ?? new(), B=s.B ?? p.Scope!.B ?? new() };
        static void Range(double value,double low,double high,string field)
        {
            if(!double.IsFinite(value) || value<low || value>high)throw new DomainError("INVALID_SETTING",field);
        }
        if(Count is <512 or >16384 || !BitOperations.IsPow2(Count))throw new DomainError("RECORD_LENGTH");
        Range(Rate,1024,1048576,nameof(Rate));
        Range(d.Hz,.1,1000000,"Hz");Range(d.Peak,0,50,"Peak");Range(d.Offset,-50,50,"Offset");
        Range(d.Supply,0,100,"Supply");Range(d.Ohms,0,100000,"Source resistance");
        Range(d.Phase,-360,360,"Phase");Range(d.LimitMa,.001,10000,"Current limit");
        Range(d.Duty,1,99,"Duty");Range(s.PrePercent,0,90,"Pre-trigger");
        Range(s.Level,-100,100,"Trigger");Range(s.MsDiv,.001,1000,"Timebase");
        Range(s.GateMs,.001,20000,"Counter gate");
        foreach(var v in new[]{s.A,s.B})
        {
            Range(v.Volts,.001,100,"Channel scale");Range(v.Offset,-100,100,"Channel offset");
            if(v.Probe is not (1 or 10 or 100))throw new DomainError("INVALID_PROBE");
        }
        Range(Ohms,1,1e7,"Resistance");Range(Microfarads,.001,10000,"Capacitance");
        foreach(double r in new[]{LoadOhms,StepLoadOhms})if(r!=0)Range(r,1,1e7,"Load");
        Range(Scale,.01,100,"Part multiplier");Range(Tolerance,0,90,"Tolerance");
        if(Hypothesis==null || Hypothesis.Length>280 || Hypothesis.Any(char.IsControl))throw new DomainError("INVALID_HYPOTHESIS");
        bool fixture=Target is Fixture.Tester or Fixture.Curve;
        if(fixture && (!d.Enabled || LoadOhms!=0 || StepLoadOhms!=0 || Meter is MeterMode.Continuity or MeterMode.Resistance))
            throw new DomainError("ISOLATE_TESTER","Use the tester's own stimulus without an external load.");
        if(Target==Fixture.Curve && Device==Specimen.Capacitor)throw new DomainError("NO_DC_CURVE","Select LED or resistor.");
        if(Meter is MeterMode.Resistance or MeterMode.Continuity && d.Enabled)
            throw new DomainError("POWERED_METER","Disable the source before measuring resistance.");
        if(Meter is MeterMode.Resistance or MeterMode.Continuity && Target is not (Fixture.Filter or Fixture.Drawing or Fixture.Assembly))
            throw new DomainError("OHMS_NEEDS_RC","Use an unpowered RC network or the isolated tester.");
        bool supported=Fault switch
        {
            Fault.None=>true,Fault.OpenLoad=>Target is Fixture.Assembly or Fixture.Drawing,
            Fault.MissingCap=>Target==Fixture.Filter,Fault.Overdrive=>Target==Fixture.Amplifier,
            Fault.BypassedResistor=>Target==Fixture.Led,Fault.DoubleFrequency=>Target is Fixture.Signal or Fixture.Filter,
            Fault.DoubleValue=>Target is Fixture.Drawing or Fixture.Assembly,_=>false
        };
        if(!supported)throw new DomainError("UNSUPPORTED_FAULT",Target.ToString());
        return this with {Drive=d,Scope=s};
    }
}

public record Peak(double Hz,double Volts);
public record Spectrum(double BinHz,double NyquistHz,double[] Volts,Peak Dominant);
public record Statistics(double Min,double Max,double Mean,double Rms,int Edges,double? Hz,double? PeriodMs,double GateMs)
{
    public double Vpp=>Max-Min;
}
public readonly record struct Column(int X,double First,double Low,double High);
public static class Acquisition
{
    public static IEnumerable<double> Crossings(double[] a,int rate,double level,bool falling)
    {
        for(int i=1;i<a.Length;i++)
        {
            if(falling ? a[i-1]>level && a[i]<=level : a[i-1]<level && a[i]>=level)
                yield return (i-1+(level-a[i-1])/(a[i]-a[i-1]))*1000/rate;
        }
    }

    public static Statistics Measure(double[] a,int rate,ScopeSetup scope)
    {
        double gate=Math.Min(scope.GateMs,(a.Length-1)*1000.0/rate);
        var edges=Crossings(a,rate,scope.Level,scope.Falling).TakeWhile(t=>t<=gate).ToArray();
        double? period=edges.Length>=2?(edges[^1]-edges[0])/(edges.Length-1):null;
        return new(a.Min(),a.Max(),a.Average(),Math.Sqrt(a.Average(v=>v*v)),edges.Length,1000/period,period,gate);
    }

    // One-sided peak volts. DC and Nyquist are their own mirror bins.
    public static Spectrum Transform(double[] input,int rate,WindowKind window)
    {
        int n=input.Length;
        if(n<2 || !BitOperations.IsPow2(n))throw new DomainError("RECORD_LENGTH");
        var x=new Complex[n];
        double gain=0;
        for(int i=0;i<n;i++)
        {
            double w=window==WindowKind.Hann ? .5-.5*Math.Cos(Math.Tau*i/n) : 1;
            x[i]=new(input[i]*w,0);gain+=w;
        }
        for(int i=1,j=0;i<n;i++)
        {
            int bit=n>>1;
            while((j&bit)!=0){j^=bit;bit>>=1;}
            j^=bit;
            if(i<j)(x[i],x[j])=(x[j],x[i]);
        }
        for(int width=2;width<=n;width*=2)
        {
            var rotation=Complex.FromPolarCoordinates(1,-Math.Tau/width);
            for(int start=0;start<n;start+=width)
            {
                var phase=Complex.One;
                for(int j=start;j<start+width/2;j++)
                {
                    var left=x[j];var right=x[j+width/2]*phase;
                    x[j]=left+right;x[j+width/2]=left-right;phase*=rotation;
                }
            }
        }
        var peak=new double[n/2+1];int best=0;
        for(int k=0;k<peak.Length;k++)
        {
            peak[k]=x[k].Magnitude*(k==0||k==n/2?1:2)/gain;
            if(peak[k]>peak[best])best=k;
        }
        double bin=(double)rate/n;
        return new(bin,rate*.5,peak,new(best*bin,peak[best]));
    }

    public static double? At(double[] v,int rate,double ms)
    {
        double x=ms*rate/1000;
        if(!double.IsFinite(x) || x<0 || x>v.Length-1)return null;
        int i=(int)x;
        return i==v.Length-1?v[i]:v[i]+(x-i)*(v[i+1]-v[i]);
    }

    // Preserve each raw extreme. At high zoom interpolate inside the record only.
    public static IEnumerable<Column> Envelope(double[] raw,int rate,double startMs,double spanMs,int width)
    {
        if(width is <1 or >8192 || !double.IsFinite(startMs) || !double.IsFinite(spanMs) || spanMs<=0)
            throw new DomainError("INVALID_VIEW");
        double step=spanMs/width;
        int i=(int)Math.Clamp(Math.Ceiling(startMs*rate/1000),0,raw.Length);
        for(int x=0;x<width;x++)
        {
            double t=startMs+step*x;
            double? sample=At(raw,rate,t);
            double low=sample??double.PositiveInfinity,high=sample??double.NegativeInfinity;
            while(i<raw.Length && i*1000.0/rate<startMs+(x+1)*step)
            {
                low=Math.Min(low,raw[i]);high=Math.Max(high,raw[i]);i++;
            }
            if(low<=high)yield return new(x,sample??low,low,high);
        }
    }
}
