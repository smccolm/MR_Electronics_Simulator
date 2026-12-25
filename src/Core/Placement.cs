using System.Collections.Immutable;

namespace Workshop.Core;

public sealed record Hole(string Id,int X,int Z2,string Strip)
{
    public long Xnm => X*2540000L;
    public long Znm => Z2*1270000L;
    public double Distance(Hole other) => Math.Sqrt(Math.Pow(X-other.X,2)+Math.Pow((Z2-other.Z2)*.5,2));
}

public static class BoardMap
{
    public const string Banks="PNABCDEFGHIJQS";
    public const int Rows=30;
    private static readonly int[] Z2=[-17,-15,-11,-9,-7,-5,-3,3,5,7,9,11,15,17];
    public static readonly ImmutableArray<Hole> Holes=Make();
    private static readonly Dictionary<string,Hole> ById=Holes.ToDictionary(h=>h.Id,StringComparer.Ordinal);

    private static ImmutableArray<Hole> Make()
    {
        var list=new List<Hole>();
        for(int i=0;i<Banks.Length;i++)
        for(int row=1;row<=Rows;row++)
        {
            char c=Banks[i];
            string strip=c switch
            {
                >= 'A' and <= 'E'=>"AE"+row,
                >= 'F' and <= 'J'=>"FJ"+row,
                _=>c+(row<=15?"L":"R")
            };
            list.Add(new(c.ToString()+row,row,Z2[i],strip));
        }
        return [..list];
    }
    public static Hole Get(string? id)=>id!=null && ById.TryGetValue(id,out var h)?h:throw new DomainError("INVALID_SOCKET",id);
    public static string? Shift(string id,int dx,int dz2)
    {
        var h=Get(id);
        return Holes.FirstOrDefault(p=>p.X==h.X+dx && p.Z2==h.Z2+dz2)?.Id;
    }
    public static string? Rotate(string pivot,string tip)
    {
        var a=Get(pivot); var b=Get(tip);
        return Shift(pivot,(a.Z2-b.Z2)/2,2*(b.X-a.X));
    }
}

public sealed record Seat(string First,string Second,string Model);
public sealed record SavedBuild(Sheet Drawing,Placement Board);
public sealed record Placement(ImmutableSortedDictionary<string,Seat> Seats,
    ImmutableSortedDictionary<string,string> Clips,ImmutableSortedSet<string> Locked)
{
    public static readonly Placement Empty=new(
        ImmutableSortedDictionary.Create<string,Seat>(StringComparer.Ordinal),
        ImmutableSortedDictionary.Create<string,string>(StringComparer.Ordinal),
        ImmutableSortedSet.Create<string>(StringComparer.Ordinal));

    public string? Occupant(string socket) => Seats.FirstOrDefault(p=>p.Value.First==socket || p.Value.Second==socket).Key;
    public static string? Model(Shape shape) => shape switch
    {
        Shape.Step=>"step",Shape.Resistor=>"resistor",Shape.Capacitor=>"capacitor",_=>null
    };
    public static string? Model(Sheet sheet,string id) => sheet.Symbols.TryGetValue(id,out var s)?Model(s.Shape):null;

    public Placement Insert(string id,Seat seat)
    {
        if(Locked.Contains(id)) throw new DomainError("LOCKED",id);
        var a=BoardMap.Get(seat.First); var b=BoardMap.Get(seat.Second);
        if(a==b) throw new DomainError("SAME_SOCKET",a.Id);
        if(Seats.TryGetValue(id,out var old) && old.Model!=seat.Model)throw new DomainError("PACKAGE_MISMATCH",id);
        foreach(var (key,p) in Seats)
        {
            if(key==id)continue;
            if(p.First==a.Id || p.Second==a.Id)throw new DomainError("OCCUPIED",a.Id+" / "+key);
            if(p.First==b.Id || p.Second==b.Id)throw new DomainError("OCCUPIED",b.Id+" / "+key);
            if(seat.Model is "resistor" or "capacitor" && p.Model is "resistor" or "capacitor")
            {
                var u=BoardMap.Get(p.First);var v=BoardMap.Get(p.Second);
                double dx=(a.X+b.X-u.X-v.X)*.5,dz=(a.Z2+b.Z2-u.Z2-v.Z2)*.25;
                // Keep the conservative body envelopes clear. Leads are flexible.
                if(dx*dx+dz*dz<4)throw new DomainError("BODY_CLEARANCE",key);
            }
        }
        double span=a.Distance(b);
        if(seat.Model=="resistor" && span is <3 or >11 || seat.Model=="capacitor" && span is <1 or >9)
            throw new DomainError("LEAD_SPAN",id+" / "+(seat.Model=="resistor"?"3–11 pitches":"1–9 pitches"));
        return this with { Seats=Seats.SetItem(id,seat) };
    }

    public static Circuit Apply(Circuit c,Edit e)
    {
        var id=e.Target;
        var board=c.Board;
        if(e.Kind==Change.KeepBuild)return c with { ExerciseCopy=new(c.Drawing,c.Board) };
        if(e.Kind==Change.RecallBuild)
        {
            var saved=c.ExerciseCopy ?? throw new DomainError("NO_EXERCISE");
            foreach(var locked in board.Locked)
                if(board.Seats[locked]!=saved.Board.Seats.GetValueOrDefault(locked))throw new DomainError("LOCKED",locked);
            foreach(var locked in c.Drawing.Locked)
                if(c.Drawing.Symbols.GetValueOrDefault(locked)!=saved.Drawing.Symbols.GetValueOrDefault(locked)
                   || c.Drawing.Links.GetValueOrDefault(locked)!=saved.Drawing.Links.GetValueOrDefault(locked))
                    throw new DomainError("LOCKED",locked);
            return c with { Drawing=saved.Drawing with { Locked=saved.Drawing.Locked.Union(c.Drawing.Locked) },
                Board=saved.Board with { Locked=saved.Board.Locked.Union(board.Locked) } };
        }
        if(e.Kind==Change.Clip)
        {
            if(id is not ("A" or "B" or "Ref"))throw new DomainError("INVALID_PROBE",id);
            // High impedance clip contacts are taps, not additional component leads.
            return c with {Board=board with { Clips=e.First==null ? board.Clips.Remove(id)
                : board.Clips.SetItem(id,BoardMap.Get(e.First).Id) }};
        }
        if(e.Kind==Change.Unclamp && board.Locked.Contains(id))
            return c with {Board=board with {Locked=board.Locked.Remove(id)}};
        if(board.Locked.Contains(id))throw new DomainError("LOCKED",id);
        if(e.Kind is Change.Fit or Change.Jumper)
        {
            var model=Model(c.Drawing,id);
            if(e.Kind==Change.Jumper)
            {
                if(model!=null)throw new DomainError("ID_TAKEN",id);
                model="jumper";
            }
            if(model==null)throw new DomainError("NO_PACKAGE",id);
            return c with {Board=board.Insert(id,new(BoardMap.Get(e.First).Id,BoardMap.Get(e.Second).Id,model))};
        }
        if(!board.Seats.ContainsKey(id))throw new DomainError("NOT_PLACED",id);
        return e.Kind switch
        {
            Change.Unseat=>c with {Board=board with {Seats=board.Seats.Remove(id)}},
            Change.Clamp=>c with {Board=board with {Locked=board.Locked.Add(id)}},
            _=>throw new DomainError("INVALID_EDIT")
        };
    }
}
