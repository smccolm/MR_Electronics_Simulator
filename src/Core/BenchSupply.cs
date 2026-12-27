namespace Workshop.Core;

// One independent Extech 382260 output. Range is the nominal voltage ceiling.
// The voltage limit belongs to the instrument and survives a range change.
public sealed record BenchSupply(int Range=16,decimal Volts=5,decimal Amps=1,decimal Uvl=36,
    bool Enabled=false,bool Alarm=false)
{
    public static decimal MaxCurrent(int range)=>range switch
    {
        16=>5m,27=>3m,36=>2.2m,
        _=>throw new DomainError("POWER_RANGE","Select 16, 27 or 36 V.")
    };

    public BenchSupply Validate()
    {
        decimal max=MaxCurrent(Range);
        if(Volts<0 || Volts>Range)throw new DomainError("POWER_VOLTAGE",$"Set 0 to {Range} V.");
        if(Amps<0 || Amps>max)throw new DomainError("POWER_CURRENT",$"Set 0 to {max} A.");
        if(Uvl is <0 or >36)throw new DomainError("POWER_UVL","Set the upper limit between 0 and 36 V.");
        if(Enabled && Alarm)throw new DomainError("POWER_ALARM","Reset the alarm before enabling output.");
        return this;
    }

    public BenchSupply Adjust(string? key,decimal? value)
    {
        decimal Number()=>value??throw new DomainError("POWER_VALUE","Enter a number.");
        BenchSupply RangeChange(decimal range)
        {
            if(range is not (16 or 27 or 36))throw new DomainError("POWER_RANGE","Select 16, 27 or 36 V.");
            if(range==Range)return this;
            return this with {Range=(int)range,Volts=Math.Min(Volts,range),
                Amps=Math.Min(Amps,MaxCurrent((int)range)),Enabled=false};
        }
        return (key switch
        {
            "range"=>RangeChange(Number()),
            "volts"=>this with {Volts=Number()},
            "amps"=>this with {Amps=Number()},
            "uvl"=>this with {Uvl=Number()},
            "on"=>this with {Enabled=true},
            "off"=>this with {Enabled=false},
            "reset"=>this with {Enabled=false,Alarm=false},
            _=>throw new DomainError("POWER_CONTROL","Use range, volts, amps, uvl, on, off or reset.")
        }).Validate();
    }

    // Protection is part of the edit, including changes to the load. Undo,
    // preview and replay see the same latched result without running the UI.
    internal static Circuit Protect(Circuit c)
    {
        if(c.Boards is {Linked:true} w)return LinkedCircuit.Protect(c,w);
        while(c.Board.Seats.Values.Any(s=>s.Supply is {Enabled:true} p && p.Volts>p.Uvl))
        {
            var outputs=Continuity.Inspect(c).Actual.Power;
            if(outputs==null)break;
            var seats=c.Board.Seats;
            foreach(var read in outputs)
            {
                var seat=seats[read.Id];
                if(seat.Supply is not {Enabled:true} p || read.Volts<=(double)p.Uvl+1e-8)continue;
                seats=seats.SetItem(read.Id,seat with {Supply=p with {Enabled=false,Alarm=true}});
            }
            if(c.Board.Seats==seats)break;
            c=c with {Board=c.Board with {Seats=seats}};
        }
        return c;
    }
}

public sealed record OutputReading(string Id,string Mode,double Volts,double Amps)
{
    public double Watts=>Volts*Amps;
}
