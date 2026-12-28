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

// A value belongs to a physical-only part. A linked part always reads its
// rating from the sheet. Wire insulation never participates in connectivity.
public sealed record Seat(string First,string Second,string Model,decimal? Value=null,string? Color=null,PackagePin? Package=null,BenchSupply? Supply=null)
{
    public const string Orange="fc8e25";

    public static string WireColor(string? text)
    {
        var hex=text?.StartsWith('#')==true?text[1..]:text;
        if(hex==null || hex.Length!=6 || !hex.All(char.IsAsciiHexDigit))
            throw new DomainError("INVALID_WIRE_COLOR","Use six hex digits, for example #FC8E25.");
        return hex.ToLowerInvariant();
    }

    public StockPart? Stock()=>Package is { } p?PartCatalogue.Resolve(p.Number,p.Version):null;
    public string[] Sockets()=>Stock() is {AcrossGap:true} p?p.Sockets(First,Package!.Turns):[First,Second];

    public Symbol? Part() => Value==null || Package!=null || Supply!=null ? null : Model switch
    {
        "resistor"=>new(Shape.Resistor,default,Value:Value.Value,Unit:"ohm"),
        "capacitor"=>new(Shape.Capacitor,default,Value:Value.Value,Unit:"uF"),
        "step"=>new(Shape.Step,default,Value:Value.Value,Unit:"V"),
        _=>throw new DomainError("NO_PACKAGE",Model)
    };
}
public sealed record SavedBuild(Sheet Drawing,Placement Board);
public sealed record Placement(ImmutableSortedDictionary<string,Seat> Seats,
    ImmutableSortedDictionary<string,string> Clips,ImmutableSortedSet<string> Locked)
{
    public static readonly Placement Empty=new(
        ImmutableSortedDictionary.Create<string,Seat>(StringComparer.Ordinal),
        ImmutableSortedDictionary.Create<string,string>(StringComparer.Ordinal),
        ImmutableSortedSet.Create<string>(StringComparer.Ordinal));

    public string? Occupant(string socket) => Seats.FirstOrDefault(p=>p.Value.Sockets().Contains(socket)).Key;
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
        var sockets=seat.Sockets();
        if(seat.Stock() is { } part && seat!=part.Place(seat.First,seat.Package!.Turns,seat.Package.Pressed,part.AcrossGap?null:seat.Second))
            throw new DomainError("PACKAGE_MISMATCH",id);
        foreach(var (key,p) in Seats)
        {
            if(key==id)continue;
            if(seat.Package!=null || p.Package!=null)
            {
                var occupied=p.Sockets();
                var clash=sockets.Intersect(occupied).FirstOrDefault();
                if(clash!=null)throw new DomainError("OCCUPIED",clash+" already holds "+key+". Choose another socket.");
                if(Keepout.Body(seat).Any(body=>Keepout.Body(p).Any(body.Hits)))
                    throw new DomainError("BODY_CLEARANCE","Body overlaps "+key+". Leave more space or rotate.");
                continue;
            }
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
        if(seat.Package==null && (seat.Model=="resistor" && span is <3 or >11 || seat.Model=="capacitor" && span is <1 or >9))
            throw new DomainError("LEAD_SPAN",id+" / "+(seat.Model=="resistor"?"3–11 pitches":"1–9 pitches"));
        return this with { Seats=Seats.SetItem(id,seat) };
    }

    public static Circuit Apply(Circuit c,Edit e)
    {
        var id=e.Target;
        var board=c.Board;
        if(e.Color!=null && e.Kind is not (Change.Recolor or Change.Jumper))throw new DomainError("COLOR_REQUIRES_JUMPER",id);
        if(e.Kind==Change.Recolor)
        {
            var color=Seat.WireColor(e.Color);
            var targets=e.Selection??[id];
            if(targets.Length is 0 or >210 || targets.Distinct().Count()!=targets.Length ||
               e.Selection!=null && id!="board")throw new DomainError("INVALID_SELECTION");
            var seats=board.Seats;
            foreach(var key in targets)
            {
                Circuit.Key(key);
                if(board.Locked.Contains(key))throw new DomainError("LOCKED",key);
                if(seats.GetValueOrDefault(key) is not {Model:"jumper"} wire)
                    throw new DomainError("COLOR_REQUIRES_JUMPER",key);
                seats=seats.SetItem(key,wire with {Color=color==Seat.Orange?null:color});
            }
            return c with {Board=board with {Seats=seats}};
        }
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
            if(id is not ("A" or "B" or "C" or "Ref"))throw new DomainError("INVALID_PROBE",id);
            // High impedance clip contacts are taps, not additional component leads.
            return c with {Board=board with { Clips=e.First==null ? board.Clips.Remove(id)
                : board.Clips.SetItem(id,BoardMap.Get(e.First).Id) }};
        }
        if(e.Kind==Change.Unclamp && board.Locked.Contains(id))
            return c with {Board=board with {Locked=board.Locked.Remove(id)}};
        if(board.Locked.Contains(id))throw new DomainError("LOCKED",id);
        var old=board.Seats.GetValueOrDefault(id);
        if(e.Kind==Change.AddSupply)
        {
            if(old!=null || c.Drawing.Symbols.ContainsKey(id) || c.Drawing.Links.ContainsKey(id))
                throw new DomainError("ID_TAKEN",id);
            if(e.Value!=null || e.Unit!=null)throw new DomainError("POWER_CONTROL","Use the supply settings.");
            var source=(e.Supply??new BenchSupply()).Validate();
            var terminals=new Seat(BoardMap.Get(e.First).Id,BoardMap.Get(e.Second).Id,"supply",source.Volts,Supply:source);
            return c with {Board=board.Insert(id,terminals)};
        }
        if(e.Kind==Change.Power)
        {
            if(old?.Supply==null)throw new DomainError("NOT_SUPPLY",id);
            var source=old.Supply.Adjust(e.Member,e.Value);
            return c with {Board=board.Insert(id,old with {Value=source.Volts,Supply=source})};
        }
        if(old?.Supply!=null && e.Kind==Change.BoardRate)
            throw new DomainError("POWER_CONTROL","Use the Power tab to change this supply.");
        if(e.Kind==Change.MountPart)
        {
            var part=PartCatalogue.Resolve(e.Definition,e.Version);
            if(old!=null && (old.Package?.Number!=part.Number || old.Package.Version!=part.Version)
                || c.Drawing.Symbols.TryGetValue(id,out var drawn) && drawn.Package?.Number!=part.Number || c.Drawing.Links.ContainsKey(id))
                throw new DomainError("ID_TAKEN",id);
            if(e.Value!=null || e.Unit!=null)throw new DomainError("FIXED_PACKAGE",id);
            var mounted=part.Place(BoardMap.Get(e.First).Id,e.Turns,old?.Package?.Pressed??false,e.Second);
            return c with {Board=board.Insert(id,mounted)};
        }
        if(e.Kind==Change.Actuate)
        {
            if(old is not {Model:"switch",Package:{ } pin} || e.Text is not ("press" or "release"))
                throw new DomainError("SWITCH_ACTION","Select a pushbutton and press or release it.");
            return c with {Board=board.Insert(id,old with {Package=pin with {Pressed=e.Text=="press"}})};
        }
        if(old?.Package!=null && e.Kind is Change.BoardRate or Change.Fit or Change.Jumper)
            throw new DomainError("FIXED_PACKAGE","Use mountPart to move a catalogue part. Its rating and pin spacing are fixed.");
        if(e.Kind is Change.AddPart or Change.BoardRate)
        {
            Seat seat;
            if(e.Kind==Change.BoardRate)
            {
                if(old?.Value==null)throw new DomainError("NOT_BOARD_PART",id);
                seat=old with {Value=e.Value};
            }
            else
            {
                if(old!=null || c.Drawing.Symbols.ContainsKey(id) || c.Drawing.Links.ContainsKey(id))
                    throw new DomainError("ID_TAKEN",id);
                seat=new(BoardMap.Get(e.First).Id,BoardMap.Get(e.Second).Id,e.Member??"",e.Value);
            }
            var part=seat.Part()??throw new DomainError("INVALID_RATING",id);
            if(part.Unit!=e.Unit)throw new DomainError("UNIT_MISMATCH",part.Unit);
            part.Validate(c.Library);
            return c with {Board=board.Insert(id,seat)};
        }
        if(e.Kind is Change.Fit or Change.Jumper)
        {
            if(e.Kind==Change.Fit && old?.Value!=null)
                return c with {Board=board.Insert(id,old with {First=BoardMap.Get(e.First).Id,Second=BoardMap.Get(e.Second).Id})};
            if(c.Drawing.Symbols.TryGetValue(id,out var fixedSymbol) && (fixedSymbol.Package!=null || fixedSymbol.Supply!=null))
                throw new DomainError("FIXED_PACKAGE","Place the matching catalogue part or supply.");
            var model=Model(c.Drawing,id);
            if(e.Kind==Change.Jumper)
            {
                if(model!=null)throw new DomainError("ID_TAKEN",id);
                model="jumper";
            }
            if(model==null)throw new DomainError("NO_PACKAGE",id);
            var color=e.Color==null?old?.Color:Seat.WireColor(e.Color);
            return c with {Board=board.Insert(id,new(BoardMap.Get(e.First).Id,BoardMap.Get(e.Second).Id,model,
                Color:color==Seat.Orange?null:color))};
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
