using System.Collections.Immutable;

namespace Workshop.Core;

// Grid units only describe the drawing. Links reference terminal identities.
public readonly record struct Grid(int X,int Y)
{
    public static Grid operator +(Grid a,Grid b) => new(a.X+b.X,a.Y+b.Y);
    public static Grid operator -(Grid a,Grid b) => new(a.X-b.X,a.Y-b.Y);
    public bool InBounds() => X is >= -1000000 and <= 1000000 && Y is >= -1000000 and <= 1000000;
}

public enum Shape { Resistor, Capacitor, Step, Ground, Dot, Label, Bus, Block, Missing, Supply, Diode, Switch, Nand, And, Or, Xor, Opamp, Opto, Slot, Scr, Logic, Bjt, Mosfet, Driver, Regulator, Timer, Comparator, Sequence, Layout, Display }

public sealed record Symbol(Shape Shape, Grid At, int Turns=0, bool Mirror=false,
    decimal Value=0, string Unit="", string? Name=null, int Width=2,
    PackagePin? Package=null,BenchSupply? Supply=null)
{
    // A functional 555 symbol uses the same numbered terminals as its DIP.
    // Absent on legacy sheets, whose pin positions must survive journal replay.
    public bool? TimerBlock {get;init;}
    public bool? SegmentBlock {get;init;}

    public StockPart? Stock()=>Package is { } p?PartCatalogue.Resolve(p.Number,p.Version):null;

    public Grid Transform(Grid offset)
    {
        int x=Mirror ? -offset.X : offset.X, y=offset.Y;
        return At + (Turns switch
        {
            0=>new Grid(x,y), 1=>new Grid(-y,x), 2=>new Grid(-x,-y), 3=>new Grid(y,-x),
            _=>throw new DomainError("INVALID_ROTATION")
        });
    }

    public Symbol Validate(IReadOnlyDictionary<string,Blueprint> library)
    {
        if (!At.InBounds() || Turns is <0 or >3) throw new DomainError("INVALID_LAYOUT");
        if(TimerBlock==true && (Shape!=Shape.Timer || Stock()?.Pins.Length!=8))
            throw new DomainError("INVALID_LAYOUT");
        if(SegmentBlock==true && !(Stock() is { Group:"Displays" } device &&
            (Shape==Shape.Sequence && device.Model=="sequence" || Shape==Shape.Display && device.SingleDigit)))
            throw new DomainError("INVALID_LAYOUT");
        if((Shape==Shape.Supply)!=(Supply!=null) || Supply!=null && (Supply.Validate().Volts!=Value || Unit!="V"))
            throw new DomainError("POWER_CONTROL");
        if(Stock() is { } part)
        {
            // Previously released decoder pin maps were saved as Layout symbols.
            bool legacy=Shape==Shape.Layout && part.Group=="Displays" && part.Model=="sequence";
            if(!legacy && Shape.ToString().ToLowerInvariant()!=part.Model || Value!=part.Value ||
                Package!.Pressed && Shape is not (Shape.Switch or Shape.Slot))throw new DomainError("PACKAGE_MISMATCH");
        }
        else if(Shape is Shape.Bjt or Shape.Mosfet or Shape.Driver or Shape.Regulator or Shape.Logic or Shape.Comparator or Shape.Sequence or Shape.Display or Shape.Layout or Shape.Timer or Shape.Opamp or Shape.Opto or Shape.Slot or Shape.Scr or Shape.Diode or Shape.Nand or Shape.And or Shape.Or or Shape.Xor or Shape.Switch)throw new DomainError("PART_VERSION");
        switch (Shape)
        {
            case Shape.Resistor when Unit!="ohm" || Value is <1 or >10000000:
            case Shape.Capacitor when Unit!="uF" || Value<(Stock()?.Ceramic==true?.000001m:.001m) || Value>10000:
            case Shape.Step when Unit!="V" || Value is <0.01m or >100:
                throw new DomainError("INVALID_RATING");
            case Shape.Bus:
                if (Width is <2 or >16) throw new DomainError("BUS_WIDTH");
                goto case Shape.Label;
            case Shape.Label: Circuit.Key(Name); break;
            case Shape.Block:
                if (!library.TryGetValue(Name ?? "",out var def)) throw new DomainError("DEFINITION_MISSING");
                if (def.Ports.Count is <1 or >16) throw new DomainError("PORT_MISMATCH");
                break;
        }
        return this;
    }

    public Dictionary<string,Grid> Pins(string id,IReadOnlyDictionary<string,Blueprint> library)
    {
        var pins=new Dictionary<string,Grid>(StringComparer.Ordinal);
        void Add(string pin,int x=0,int y=0) => pins.Add(id+"."+pin,Transform(new(x,y)));
        switch (Shape)
        {
            case Shape.Bjt: case Shape.Mosfet: case Shape.Regulator:
                var part=Stock()!;
                int side=part.Polarity is "P" or "PNP"?-1:1;
                for(int i=0;i<3;i++)
                {
                    string pin=(i+1).ToString();
                    switch(part.Pins[i].Name)
                    {
                        case "B": case "G": case "IN": Add(pin,-3);break;
                        case "OUT": Add(pin,3);break;
                        case "ADJ": case "GND": Add(pin,0,3);break;
                        case "S": case "E": Add(pin,2,3*side);break;
                        case "C": case "D": Add(pin,2,-3*side);break;
                        default:throw new DomainError("PACKAGE_MISMATCH");
                    }
                }
                break;
            case Shape.Scr:
                Add("1",3);Add("2",-3,2);Add("3",-3);break;
            case Shape.Timer when TimerBlock==true:
                Add("1",0,8);Add("2",-7,6);Add("3",7,-4);Add("4",3,-8);
                Add("5",7,3);Add("6",-7,4);Add("7",-7,-4);Add("8",-3,-8);
                break;
            case Shape.Sequence or Shape.Display when SegmentBlock==true:
                // Signal order is independent of the order of the package legs.
                bool driver=Shape==Shape.Sequence;
                var pads=Stock()!.Pins;
                int extra=0;
                for(int i=0;i<pads.Length;i++)
                {
                    string name=pads[i].Name;
                    int row=name.Length==1?"abcdefg".IndexOf(name[0]):-1;
                    if(row>=0)Add((i+1).ToString(),driver?6:-6,(row-3)*6);
                    else Add((i+1).ToString(),driver?-6:6,driver?(extra++-4)*4:(extra++-1)*14);
                }
                break;
            case Shape.Driver: case Shape.Logic: case Shape.Comparator: case Shape.Sequence: case Shape.Display: case Shape.Layout: case Shape.Timer: case Shape.Opamp: case Shape.Opto: case Shape.Slot:
            case Shape.And: case Shape.Or: case Shape.Xor: case Shape.Nand: case Shape.Switch:
                int half=Stock()!.Pins.Length/2;
                for(int i=0;i<half;i++)
                {
                    Add((i+1).ToString(),-5,2*i-half+1);
                    Add((half*2-i).ToString(),5,2*i-half+1);
                }
                break;
            case Shape.Supply: case Shape.Diode:
            case Shape.Step: case Shape.Capacitor: case Shape.Resistor: case Shape.Missing:
                Add("1",-3); Add("2",3); break;
            case Shape.Bus:
                for(int i=0;i<Width;i++) Add(i.ToString(),1,2*i);
                break;
            case Shape.Block:
                int n=0;
                foreach(var port in library[Name!].Ports.Keys) Add(port,-3,2*n++);
                break;
            default: Add("1"); break;
        }
        return pins;
    }
}

public sealed record Link(string A,string B,bool VerticalFirst=false)
{
    public Grid Corner(Grid a,Grid b) => VerticalFirst ? new(a.X,b.Y) : new(b.X,a.Y);
    public bool Contains(Grid point,Grid a,Grid b)
    {
        static bool Between(int t,int x,int y) => t>=Math.Min(x,y) && t<=Math.Max(x,y);
        var corner=Corner(a,b);
        return Between(point.X,a.X,b.X) && Between(point.Y,a.Y,b.Y) &&
               (point.X==corner.X || point.Y==corner.Y);
    }
}

public sealed record Sheet(ImmutableSortedDictionary<string,Symbol> Symbols,
    ImmutableSortedDictionary<string,Link> Links, ImmutableSortedSet<string> Locked,
    string? ChannelA=null,string? ChannelB=null,string? Reference=null,string? Focus=null,
    string? Prediction=null,string? Explanation=null)
{
    public string? ChannelC {get;init;}
    public int? GeneratedVersion {get;init;}
    public static readonly Sheet Empty=new(
        ImmutableSortedDictionary.Create<string,Symbol>(StringComparer.Ordinal),
        ImmutableSortedDictionary.Create<string,Link>(StringComparer.Ordinal),
        ImmutableSortedSet.Create<string>(StringComparer.Ordinal));

    public Dictionary<string,Grid> Pins(IReadOnlyDictionary<string,Blueprint> library) =>
        Symbols.SelectMany(p=>p.Value.Pins(p.Key,library)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);

    public Sheet Apply(Edit e,IReadOnlyDictionary<string,Blueprint> library)
    {
        string id=e.Target;
        if (e.Kind==Change.Note)
            return id switch
            {
                "Prediction"=>this with {Prediction=Editing.Label(e.Text)},
                "Explanation"=>this with {Explanation=Editing.Label(e.Text)},
                _=>throw new DomainError("INVALID_NOTE")
            };
        var symbol=Symbols.GetValueOrDefault(id);
        bool exists=symbol!=null || Links.ContainsKey(id);
        void Check(string pin)
        {
            if (string.IsNullOrWhiteSpace(pin) || !Symbols.TryGetValue(pin.Split('.')[0],out var owner)
                || !owner.Pins(pin.Split('.')[0],library).ContainsKey(pin)) throw new DomainError("PIN_MISSING",pin);
        }
        if (e.Kind==Change.Focus || e.Kind==Change.Probe)
        {
            if (e.Member!=null) Check(e.Member);
            if (e.Kind==Change.Focus) return this with { Focus=e.Member };
            return id switch
            {
                "A"=>this with {ChannelA=e.Member}, "B"=>this with {ChannelB=e.Member},
                "C"=>this with {ChannelC=e.Member},
                "Ref"=>this with {Reference=e.Member}, _=>throw new DomainError("INVALID_PROBE")
            };
        }
        if (e.Kind==Change.Release && Locked.Contains(id)) return this with {Locked=Locked.Remove(id)};
        if (Locked.Contains(id)) throw new DomainError("LOCKED",id);
        if(e.Kind==Change.Repin)
        {
            if(symbol?.Shape!=Shape.Block || symbol.Name!=e.Source)throw new DomainError("PIN_CONFLICT",id);
            var before=library[symbol.Name!];
            var next=(symbol with {Name=e.Definition}).Validate(library);
            var after=library[next.Name!];
            if(before.Id!=after.Id || after.Version<=before.Version)throw new DomainError("BAD_UPGRADE");
            if(!before.Ports.Keys.SequenceEqual(after.Ports.Keys))throw new DomainError("PORT_MISMATCH");
            return this with {Symbols=Symbols.SetItem(id,next)};
        }
        if (e.Kind==Change.Protect && exists) return this with {Locked=Locked.Add(id)};
        if (e.Kind is Change.Draw or Change.Route)
        {
            if (exists) throw new DomainError("ID_TAKEN",id);
            if (Symbols.Count+Links.Count>=2048) throw new DomainError("SHEET_LIMIT");
            if (e.Kind==Change.Draw)
            {
                var next=e.Symbol ?? throw new DomainError("INVALID_SYMBOL");
                return this with { Symbols=Symbols.Add(id,next.Validate(library)) };
            }
            var wire=e.Link ?? throw new DomainError("INVALID_LINK");
            Check(wire.A); Check(wire.B);
            if (wire.A==wire.B) throw new DomainError("SAME_PIN");
            return this with { Links=Links.Add(id,wire) };
        }
        if (!exists) throw new DomainError("UNKNOWN_TARGET",id);
        if (e.Kind==Change.Erase)
        {
            bool Own(string pin)=>pin.StartsWith(id+".",StringComparison.Ordinal);
            var adjacent=Links.Where(p=>p.Key==id || Own(p.Value.A) || Own(p.Value.B)).Select(p=>p.Key).ToArray();
            if (adjacent.Any(Locked.Contains)) throw new DomainError("LOCKED_LINK",id);
            return this with {Symbols=Symbols.Remove(id),Links=Links.RemoveRange(adjacent)};
        }
        if (symbol==null) throw new DomainError("SYMBOL_MISSING",id);
        if(e.Kind==Change.Rate && (symbol.Package!=null || symbol.Supply!=null))
            throw new DomainError("FIXED_PACKAGE","Edit the board and generate a new drawing.");
        var changed=e.Kind switch
        {
            Change.Layout when e.At.HasValue=>symbol with { At=e.At.Value,Turns=e.Turns,Mirror=e.Mirror },
            Change.Rate when symbol.Shape is Shape.Label or Shape.Bus=>symbol with {Name=e.Text},
            Change.Rate when symbol.Shape is Shape.Resistor or Shape.Step or Shape.Capacitor
                && e.Value.HasValue && e.Unit==symbol.Unit=>symbol with { Value=e.Value.Value },
            _=>throw new DomainError("INVALID_EDIT",id)
        };
        return this with { Symbols=Symbols.SetItem(id,changed.Validate(library)) };
    }
}
