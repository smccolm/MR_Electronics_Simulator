using Workshop.Core;

namespace Workshop.Instruments;

// The isolated sockets have a known series resistance. A two-segment LED
// model is intentionally separate from the project's linear circuit grammar.
internal static class TestBench
{
    public static (double Volts,double Amps,bool Limited) Point(Specimen kind,double set,double series,
        double load,double limitMa)
    {
        double g=load>0?1/load:0;
        double v=set/(1+series*g);
        bool led=kind==Specimen.Led && v>1.8;
        if(led)v=(set+series*.18)/(1+series*(g+.1));
        double amps=v*g+(led?(v-1.8)*.1:0);
        if(Math.Abs(amps)<=limitMa*.001)return(v,amps,false);
        amps=Math.CopySign(limitMa*.001,amps);
        v=kind==Specimen.Led && amps>1.8*g?(amps+.18)/(g+.1):amps/g;
        return(v,amps,true);
    }

    public static TestResult Acquire(Setup cfg,double r,double c,Samples samples,out int limited)
    {
        limited=0;
        var d=cfg.Drive!;
        double series=(cfg.Device==Specimen.Capacitor?1000:100)+d.Ohms;
        double last=0,charge=0;
        for(int i=0;i<cfg.Count;i++)
        {
            double vin=d.Supply*(cfg.Target==Fixture.Curve?(double)i/(cfg.Count-1):i<cfg.Count/4?0:1);
            double amps,volts;
            if(cfg.Device==Specimen.Capacitor)
            {
                double g=c*1e-6*cfg.Rate;
                amps=(vin-last)/(series+1/g);
                if(amps>d.LimitMa*.001){amps=d.LimitMa*.001;limited++;}
                volts=last+amps/g;
                charge+=amps/cfg.Rate;
            }
            else
            {
                var p=Point(cfg.Device,vin,series,cfg.Device==Specimen.Resistor?r:0,d.LimitMa);
                volts=p.Volts;amps=p.Amps;
                if(p.Limited)limited++;
            }
            last=volts;
            samples.A[i]=vin;samples.B[i]=volts;samples.Ma[i]=amps*1000;
            samples.Terminal[i]=volts+series*amps;
        }
        var ma=samples.Ma[^1];
        return cfg.Device switch
        {
            Specimen.Resistor=>new("Resistor",ma>0?last*1000/ma:null,"Ω","Terminal voltage / test current"),
            Specimen.Capacitor=>new("Capacitor",last>0?1e6*charge/last:null,"µF","Integrated charge / voltage rise"),
            _=>new("LED",ma>0?last:null,"V",$"Forward drop at {ma:0.###} mA")
        };
    }
}

internal static class Evidence
{
    // Only measured values, connections and nominal settings inform the
    // diagnosis. The injected fault selector is deliberately never consulted.
    public static Diagnosis Explain(Setup cfg,Samples raw,Statistics a,Statistics b,int limited,
        TestResult? test,Inspection board)
    {
        var d=cfg.Drive!;
        if(test!=null)return new(test.Value==null?"No response":"Isolated "+test.Kind,test.Method,
            ["Check the units on both axes.","Compare the device voltage with the drive.","Change the test supply and compare the inferred value."]);
        if(cfg.Target==Fixture.Assembly && board.Differences.FirstOrDefault(i=>i.Code=="OPEN") is { } open)
            return new("Open connection",open.Advice,["Compare the return paths.","Trace each lead on the shared node.",open.Advice]);
        if(!d.Enabled)return new("Supply off","Passive test with the source disconnected.",
            ["Inspect the return strip.","Check both meter terminals.","Read B relative to Ref."]);
        if(limited>0)return new("Source in current limit",$"{limited} samples at the limit. Peak {raw.Ma.Max(v=>Math.Abs(v)):0.###} mA.",
            ["Compare requested and terminal voltage.","Look for a path with little resistance.","Check the series resistor and the load."]);
        if(cfg.Target==Fixture.Amplifier)
        {
            int flat=raw.B.Count(v=>v<=.200001 || v>=d.Supply-.000001);
            return new(flat>0?"Collector clipping":"Active region",$"{flat} rail samples. Collector spans {b.Min:0.###} to {b.Max:0.###} V.",
                ["Inspect the crests and troughs.","Compare the collector with its supply rails.","Reduce input peak or shift the base bias."]);
        }
        if(cfg.Target==Fixture.Led)
        {
            double inferred=raw.Ma[^1]>0?(raw.A[^1]-raw.B[^1])*1000/raw.Ma[^1]:0;
            return new(raw.Ma[^1]<=0?"LED off":inferred<1?"Series path bypassed":"LED conducting",
                $"Vf {raw.B[^1]:0.###} V at {raw.Ma[^1]:0.###} mA.",
                ["Find the drop across the resistor.","Use the measured series current.","Divide the resistor drop by the current."]);
        }
        if(a.Hz is double f && d.Shape!=ShapeKind.Dc && Math.Abs(f-d.Hz)>.05*d.Hz)
            return new("Unexpected frequency",$"Counted {f:0.###} Hz. Requested {d.Hz:0.###} Hz.",
                ["Check the counter gate.","Inspect the spacing between rising edges.","Increase sample rate and verify generator frequency."]);
        if(cfg.Target==Fixture.Filter && a.Vpp>1e-6)
        {
            double gain=b.Vpp/a.Vpp;
            bool equal=raw.A.Zip(raw.B,(x,y)=>Math.Abs(x-y)).Max()<1e-7;
            return new(equal?"No filtering detected":"Filter response",$"Measured B/A span ratio {gain:0.####}.",
                ["Compare A and B at the same time.","Look for a phase lag.","Check for a missing capacitor at the output."]);
        }
        if(cfg.Target is Fixture.Drawing or Fixture.Assembly && Math.Abs(raw.A[^1])>.001 &&
            Math.Abs(raw.B[^1]/raw.A[^1]-1)<.01 && d.Shape is ShapeKind.Step or ShapeKind.Dc)
            return new("Output near supply","B ends within 1% of A. Check for an unloaded output.",
                ["Compare the final values.","Identify what draws current from the output.","Check the load and its return lead."]);
        return new("Observed response",$"B spans {b.Vpp:0.###} V. Source ends at {raw.Ma[^1]:0.###} mA.",
            ["Read both channels.","Compare their amplitudes.","Save a baseline and change just one setting."]);
    }
}
