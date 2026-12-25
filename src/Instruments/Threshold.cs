using Workshop.Core;

namespace Workshop.Instruments;

public record VoltagePoint(long Ns,double Volts);
public record ThresholdTrace(double Low,double High,int DelayNs,long EndNs,LogicEdge[] Events)
{
    public char At(long ns)=>Events.LastOrDefault(e=>e.Ns<=ns)?.Value??'X';
}

// A one-way boundary. Use the raw samples, not the display envelope. Crossings
// inside a segment use linear interpolation on the integer nanosecond grid.
public static class Threshold
{
    public static VoltagePoint[] SamplesOf(Run shot,Channel channel)
    {
        var v=channel==Channel.A?shot.Raw.A:shot.Raw.B;
        return v.Select((value,i)=>new VoltagePoint((long)Math.Round(i*1e9/shot.Setup.Rate),value)).ToArray();
    }
    public static ThresholdTrace Convert(VoltagePoint[]? points,double low=.8,double high=2,int delayNs=1)
    {
        if(points is not {Length:>=2 and <=16384} || points[0]?.Ns!=0 || delayNs is <0 or >100000 ||
           !double.IsFinite(low) || !double.IsFinite(high) || low>=high || low< -100 || high>100)
            throw new DomainError("INVALID_THRESHOLDS");
        long previous=-1;
        foreach(var p in points)
        {
            if(p==null || p.Ns<=previous || p.Ns>1000000000000 || !double.IsFinite(p.Volts) || Math.Abs(p.Volts)>1e6)
                throw new DomainError("INVALID_ANALOG_POINTS");
            previous=p.Ns;
        }
        char Read(double v)=>v<=low?'0':v>=high?'1':'X';
        var changes=new List<LogicEdge>{new(0,0,"ADC",Read(points[0].Volts))};
        for(int i=1;i<points.Length;i++)
        {
            var a=points[i-1];var b=points[i];
            if(Read(a.Volts)==Read(b.Volts))continue;
            void Cross(double level,bool strict,char next)
            {
                double offset=(level-a.Volts)/(b.Volts-a.Volts)*(b.Ns-a.Ns);
                // Snap calculation noise at exact integer crossings before applying inclusivity.
                if(Math.Abs(Math.Round(offset)-offset)<1e-7)offset=Math.Round(offset);
                long tick=a.Ns+(long)(strict?Math.Floor(offset)+1:Math.Ceiling(offset));
                tick=Math.Clamp(tick,a.Ns+1,b.Ns)+delayNs;
                if(changes[^1].Ns==tick)changes.RemoveAt(changes.Count-1);
                if(changes[^1].Value!=next)changes.Add(new(tick,0,"ADC",next));
            }
            if(a.Volts<=low && b.Volts>low)Cross(low,true,'X');
            if(a.Volts<high && b.Volts>=high)Cross(high,false,'1');
            if(a.Volts>=high && b.Volts<high)Cross(high,true,'X');
            if(a.Volts>low && b.Volts<=low)Cross(low,false,'0');
        }
        return new(low,high,delayNs,points[^1].Ns+delayNs,[..changes]);
    }
}
