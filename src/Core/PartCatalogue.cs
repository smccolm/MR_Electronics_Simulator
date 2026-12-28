using System.Collections.Immutable;

namespace Workshop.Core;

// Offsets are formed lead positions on the 2.54 mm grid, viewed from above.
// The published lead pitch is separate from the socket pattern.
public sealed record StockPin(string Name,int X,int Z);
public sealed record PackagePin(string Number,int Version,int Turns,bool Pressed=false);
public sealed record StockPart(string Group,string Number,string Maker,string Name,string Prefix,
    string Model,decimal Value,string Rating,string Package,double Length,double Width,double Height,
    string Pitch,string Marking,string Fidelity,string Datasheet,ImmutableArray<StockPin> Pins,
    int Version=1,string Reviewed="2026-12-27",
    string License="Original workshop model. Manufacturer documents linked only.")
{
    public string? Polarity {get;init;}
    public double Threshold {get;init;}
    public double Resistance {get;init;}
    public string? Function {get;init;}
    public double MinVolts {get;init;}=2;
    public int OutputOhms {get;init;}=25;
    internal int SupplyPin=>Function is "4049" or "4050"?1:Pins.Length;
    internal int ReturnPin=>Pins.Length/2;
    internal double LogicMax=>Function==null?6:Volts;
    public Junction? Curve {get;init;}
    public bool Ceramic=>Model=="capacitor" && Maker=="KEMET";
    public bool Placeable=>Model!="reference";
    public bool Simulated=>Model is not ("reference" or "layout");
    public bool Lookup=>Datasheet.StartsWith("https://www.digikey.ca/en/products/result?",StringComparison.Ordinal);
    public bool Rigid=>Pins.Length>2;
    public bool Active=>Model is "bjt" or "mosfet" or "regulator" or "driver" or "comparator" or "sequence" or "display" or "layout" or "timer" or "opamp" or "opto" or "slot" or "scr";
    public bool StaticGate=>Group=="Chips" && !Active;
    public bool IsLed=>Group=="LEDs";
    public string? Tint {get;init;}
    public double WireMm {get;init;}=.5;
    public double PitchMm {get;init;}
    public double MinSpan {get;init;}=2.54;
    public double LeadMm {get;init;}=25.4;
    public double Watts {get;init;}=.25;
    public double Volts {get;init;}=75;
    public double Amps {get;init;}=.3;
    public double MaxSpan=> (PitchMm>0?PitchMm:Length)+2*(LeadMm-6);
    public bool SingleDigit=>Model=="display" && Pins.Length==10;
    public bool WideDisplay=>Model=="display" && Pins[0].Z-Pins[^1].Z==6;
    public string FirstRows(int turns)=>WideDisplay?(turns==0?"FGHI":"BCDE"):turns==0?"F":"E";
    public bool AcrossGap=>Rigid && Pins.Length!=3;
    public double Standoff(Seat seat)
    {
        if(PitchMm<=0)return .55;
        double spread=BoardMap.Get(seat.First).Distance(BoardMap.Get(seat.Second))*2.54-PitchMm;
        return Math.Clamp(1.15+.28*spread,1.15,3.75);
    }
    public (int X,int Z) Offset(int pin,int turns)
    {
        var p=Pins[pin];
        return turns switch
        {
            0=>(p.X,p.Z),1=>(-p.Z,p.X),2=>(-p.X,-p.Z),3=>(p.Z,-p.X),
            _=>throw new DomainError("INVALID_ROTATION","Use quarter turns 0 to 3.")
        };
    }
    public string[] Sockets(string first,int turns)
    {
        if(!Placeable)throw new DomainError("REFERENCE_ONLY",Number);
        BoardMap.Get(first);
        if(AcrossGap && (turns is not (0 or 2) || !FirstRows(turns).Contains(first[0])))
            throw new DomainError("STRADDLE_GAP",WideDisplay?"Put pin 1 on one of rows "+FirstRows(turns)+", across the gap.":"Pin 1 needs row "+(turns==0?"F, extending right":"E, extending left")+". Rotate to swap sides.");
        if(Pins.Length==3 && turns is not (0 or 2))
            throw new DomainError("PACKAGE_ROW","Place the three formed leads along a row.");
        var sockets=new string[Pins.Length];
        for(int i=0;i<sockets.Length;i++)
        {
            var (x,z)=Offset(i,turns);
            sockets[i]=BoardMap.Shift(first,x,z*2) ??
                throw new DomainError("PACKAGE_EDGE",$"Pin {i+1} misses the grid. Move inward or rotate.");
        }
        return sockets;
    }
    public Seat Place(string first,int turns,bool pressed=false,string? second=null)
    {
        if(!Placeable)throw new DomainError("REFERENCE_ONLY",Number);
        if(pressed && Model is not ("switch" or "slot"))throw new DomainError("SWITCH_ACTION");
        if(second!=null)
        {
            if(Rigid)throw new DomainError("FIXED_PACKAGE","This part has a rigid pin pattern.");
            Offset(0,turns);
            double mm=BoardMap.Get(first).Distance(BoardMap.Get(second))*2.54;
            if(first==second)throw new DomainError("SAME_SOCKET",first);
            if(mm<MinSpan-1e-6 || mm>MaxSpan+1e-6)
                throw new DomainError("LEAD_SPAN",$"{mm:0.##} mm apart. Choose {MinSpan:0.##}–{MaxSpan:0.##} mm for {Number}.");
            return new(first,second,Model,Value,Package:new(Number,Version,turns));
        }
        var sockets=Sockets(first,turns);
        return new(first,sockets[1],Model,Value,Package:new(Number,Version,turns,pressed));
    }
}

public static partial class PartCatalogue
{
    private static ImmutableArray<StockPin> Dip()
    {
        string[] names=["1A","1B","1Y","2A","2B","2Y","GND","3Y","3A","3B","4Y","4A","4B","VCC"];
        return [..names.Select((name,i)=>new StockPin(name,i<7?i:13-i,i<7?0:-3))];
    }

    // Append versions here. Replay always resolves the recorded number AND version.
    public static readonly ImmutableArray<StockPart> All=[
        new("Capacitors","ECEA1EKS100","Panasonic","Electrolytic","C","capacitor",10,
            "10 µF  ±20%   ·   25 V","Radial KS-A",5,5,5,"2 mm  →  2.54 mm","Stripe marks negative",
            "Ideal capacitance, no leakage or ESR",
            "https://industrial.panasonic.com/ww/products/pt/aluminum-cap-lead/models/ECEA1EKS100",
            [new("+",0,0),new("−",1,0)]) { PitchMm=2, WireMm=.45, LeadMm=14, Volts=25 },
        new("Chips","SN74HC00N","Texas Instruments","Quad NAND","U","nand",0,
            "4 × 2-input NAND   ·   2–6 V","PDIP-14",19.3,6.35,4.3,"2.54 × 7.62 mm","Notch faces pins 1 and 14",
            "Static logic, rail inputs, no gate delay",
            "https://www.ti.com/lit/ds/symlink/sn74hc00.pdf",Dip()),
        new("Diodes","1N4148-TAP","Vishay","Switching diode","D","diode",0.65m,
            "75 V reverse   ·   300 mA DC max","DO-35",3.4,1.75,1.75,"Axial  →  7.62 mm","Black band marks K",
            "0.65 V knee + 10 Ω, no breakdown",
            "https://www.vishay.com/docs/81857/1n4148.pdf",
            [new("A",0,0),new("K",3,0)]) { MinSpan=5 },
        new("Resistors","CFR-25JB-52-1K","Yageo","Carbon film","R","resistor",1000,
            "1 kΩ  ±5%   ·   0.25 W","Axial CFR-25",6.3,2.4,2.4,"Axial  →  10.16 mm","Brown · black · red · gold",
            "Ideal resistance, no thermal drift",
            "https://www.mouser.com/datasheet/2/447/Yageo_08272021_CFR_Series-2530393.pdf",
            [new("1",0,0),new("2",4,0)]) { MinSpan=7.62, WireMm=.55 },
        new("Switches","B3F-1000","Omron","Pushbutton","S","switch",0,
            "Normally open   ·   3–24 V DC, 1–50 mA","Tactile SPST",6,6,4.3,
            "4.5 × 6.5  →  5.08 × 7.62 mm","1–2 and 3–4 paired",
            "Press joins both pairs, no bounce",
            "https://components.omron.com/us-en/datasheet_pdf/A070-E1.pdf",
            [new("A",0,0),new("A",0,-3),new("B",2,0),new("B",2,-3)]) { Tint="f5eacf" },
        ..Families(),..Expansion(),..LogicStock(),..SemiconductorStock(),..TimerStock(),..AnalogStock(),..SequentialStock(),..SegmentStock(),..DirectoryParts()
    ];

    private static readonly Dictionary<(string,int),StockPart> ByVersion=All.Where(p=>p.Placeable).ToDictionary(p=>(p.Number,p.Version));
    public static StockPart Resolve(string? number,int version) =>
        ByVersion.GetValueOrDefault((number??"",version)) ??
        throw new DomainError("PART_VERSION",$"Catalogue part {number} v{version} is unavailable.");

    private static string Key(string s)=>s.ToLowerInvariant().Replace("μ","u").Replace("µ","u")
        .Replace("ω","ohm").Replace(" ","").Replace("-","");
    private static readonly Lazy<(StockPart Part,string Key)[]> Index=new(()=>All.GroupBy(p=>p.Number).Select(g=>g.MaxBy(p=>p.Version)!)
        .OrderByDescending(p=>p.Simulated).ThenBy(p=>p.Group,StringComparer.Ordinal).ThenBy(p=>p.Number,StringComparer.Ordinal)
        .Select(p=>(p,Key(FormattableString.Invariant($"{p.Group} {p.Name} {p.Number} {p.Maker} {p.Package} {p.Rating} {p.Value:G29}"))+
            (p.Name=="Ceramic C0G"?"np0":p.Group=="Displays"?"sevensegment"+(p.Model=="display"?"lednumeric"+p.Polarity!.ToLowerInvariant():"decoderchip"):p.Model=="mosfet"?p.Polarity!.ToLowerInvariant()+"mos":p.Group=="Chips"?"logic"+(p.Name.Contains("mux",StringComparison.Ordinal)?"multiplexer":""):p.Model=="bjt"?"bipolarbjt":""))).ToArray());

    public static StockPart[] Search(string query="")
    {
        query=System.Text.RegularExpressions.Regex.Replace(query.ToLowerInvariant(),@"\b(\d+)\s*pins?\b","$1pin");
        query=System.Text.RegularExpressions.Regex.Replace(query,@"(\d)\s+(?=(?:[km]?(?:ohm|ω)|[pnuµμ]f)\b)","$1");
        var words=query.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(Key).Where(w=>w.Length>0).ToArray();
        var exact=Index.Value.FirstOrDefault(x=>string.Equals(x.Part.Number,query.Trim(),StringComparison.OrdinalIgnoreCase)).Part;
        if(exact!=null)return [exact];
        bool Matches(StockPart p,string key,string w)
        {
            if(p.Model=="capacitor")
            {
                // Match the two package styles people see on the workbench.
                if(w is "blue" or "can" or "cans" or "electrolytics" or "aluminum" or "aluminium")
                    return !p.Ceramic;
                if(w is "yellow" or "ceramics")return p.Ceramic;
            }
            if(w.Length>2 && w[^1]=='f' && w[^2] is 'p' or 'n' or 'u' &&
                decimal.TryParse(w[..^2],System.Globalization.NumberStyles.AllowDecimalPoint,
                    System.Globalization.CultureInfo.InvariantCulture,out var v))
                return p.Model=="capacitor" && p.Value==v/(w[^2]=='p'?1000000:w[^2]=='n'?1000:1);
            return w.EndsWith("pin",StringComparison.Ordinal) && char.IsDigit(w[0])?
            w==p.Pins.Length+"pin":key.Contains(w,StringComparison.Ordinal);
        }
        return Index.Value.Where(x=>words.All(w=>Matches(x.Part,x.Key,w))).Select(x=>x.Part).ToArray();
    }
}

// Board-plane body keepouts in mm. Flexible jumper insulation may arch over a
// package but its plug must still clear the body. Probe taps are non-occupying.
internal readonly record struct Keepout(double X,double Z,double HalfX,double HalfZ,double Cos=1,double Sin=0,double Bottom=0,double Top=double.PositiveInfinity)
{
    // Project both boxes onto each pair of local axes. A diagonal lead
    // changes body orientation, never the moulding length or diameter.
    private bool Overlap(Keepout b)
    {
        double x=b.X-X,z=b.Z-Z;
        double c=Math.Abs(Cos*b.Cos+Sin*b.Sin),s=Math.Abs(Cos*b.Sin-Sin*b.Cos);
        return Math.Abs(x*Cos+z*Sin)<HalfX+c*b.HalfX+s*b.HalfZ-1e-6 &&
            Math.Abs(z*Cos-x*Sin)<HalfZ+s*b.HalfX+c*b.HalfZ-1e-6;
    }
    public bool Hits(Keepout b)=>Bottom<b.Top && b.Bottom<Top && Overlap(b) && b.Overlap(this);
    public static IEnumerable<Keepout> Body(Seat seat)
    {
        var holes=seat.Sockets().Select(BoardMap.Get).ToArray();
        if(seat.Model is "step" or "supply" or "jumper")
        {
            double radius=seat.Model=="jumper"?Seat.JumperPlugRadiusMm:.65;
            foreach(var h in holes)yield return new(h.X*2.54,h.Z2*1.27,radius,radius);
            yield break;
        }
        var p=seat.Stock();
        double x=holes.Average(h=>h.X)*2.54,z=holes.Average(h=>h.Z2)*1.27;
        if(p is {Rigid:false})
        {
            double span=holes[0].Distance(holes[1]);
            if(p.PitchMm>0 && !p.Ceramic)yield return new(x,z,p.Length/2,p.Width/2,Bottom:p.Standoff(seat));
            else yield return new(x,z,p.Length/2,p.Width/2,(holes[1].X-holes[0].X)/span,
                (holes[1].Z2-holes[0].Z2)*.5/span,Bottom:p.Ceramic?p.Standoff(seat):0,Top:p.Height+(p.Ceramic?p.Standoff(seat):.55));
            yield break;
        }
        bool vertical=p!=null?seat.Package!.Turns%2!=0:
            Math.Abs(holes[0].X-holes[1].X)*2<Math.Abs(holes[0].Z2-holes[1].Z2);
        double length=p?.Length??(seat.Model=="resistor"?6.3:4),width=p?.Width??(seat.Model=="resistor"?2.4:4);
        yield return new(x,z,(vertical?width:length)/2,(vertical?length:width)/2);
    }
}
