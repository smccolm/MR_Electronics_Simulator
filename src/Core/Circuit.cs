using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace Workshop.Core;

public sealed class DomainError(string code, string? detail = null)
    : Exception(detail ?? code)
{
    public string Code { get; } = code;
}

// Stored in nanometres. Flip package-local X and Z before the
// quarter-turn rotation. Never reconstruct engineering data from a camera.
public readonly record struct Pose(long Xnm, long Ynm, long Znm, int Turns = 0, bool Back = false)
{
    public (long X, long Y, long Z) Map(long x, long y, long z)
    {
        checked
        {
            if (Back) { x = -x; z = -z; }
            (x,y) = Turns switch
            {
                0 => (x,y), 1 => (-y,x), 2 => (-x,-y), 3 => (y,-x),
                _ => throw new DomainError("INVALID_ROTATION")
            };
            return (Xnm+x,Ynm+y,Znm+z);
        }
    }
}

public sealed record Terminal(string Id, string Net, string? Contact);
public sealed record Part(string Id, string Label, string Model, decimal Value, string Unit,
    ImmutableArray<Terminal> Pins, Pose? Placement = null);
public sealed record Instrument(string Id, string Probe, string Reference);
public sealed record Finding(string Code, string[] Pins);
public sealed record Graph(SortedDictionary<string,string[]> Intended,
    SortedDictionary<string,string[]> Physical, Finding[] Findings);

public sealed record Circuit(
    ImmutableSortedDictionary<string,Part> Parts,
    ImmutableSortedSet<string> Locks,
    ImmutableSortedDictionary<string,Blueprint> Library,
    ImmutableSortedDictionary<string,Instance> Instances)
{
    // A sheet and its physical build share symbol IDs. The original
    // fixed bench is retained for older journals and regression tests.
    public Sheet Drawing { get; init; } = Sheet.Empty;
    public Placement Board { get; init; } = Placement.Empty;
    // Persistent per-board edit streams let the module library rebuild just
    // the selected boards without trusting serialized runtime state or CPUs.
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableList<Edit> LocalEdits {get;init;}=ImmutableList<Edit>.Empty;
    public Circuit Record(Edit edit)
    {
        var updated=this.Apply(edit);
        return edit.Kind==Change.Assembly?updated:updated with {LocalEdits=LocalEdits.Add(edit)};
    }

    public BoardSet? Boards {get;init;}
    public SavedBuild? ExerciseCopy { get; init; }
    public PcbLayout Layout {get; init;}=new();
    public Bench8.Page? Computer {get;init;}
    public Firmware.ProgramPage? Firmware {get;init;}
    public LogicPage? Digital { get; init; }
    public ImmutableSortedDictionary<string,LogicBlock> LogicLibrary { get; init; } =
        ImmutableSortedDictionary.Create<string,LogicBlock>(StringComparer.Ordinal);

    public static readonly ImmutableArray<Instrument> Instruments = [
        new("scope.ch1","V1.1","V1.2"), new("scope.ch2","C1.1","V1.2")];

    public static Circuit LabA()
    {
        Part Two(string id, string model, decimal v, string unit, string n1, string a, string n2, string b)
            => new(id, id, model, v, unit, [new(id+".1",n1,a),new(id+".2",n2,b)]);
        Part[] parts = [
            Two("V1","step",5,"V","vin","positive.1","gnd","return.1"),
            Two("R1","resistor",1000,"ohm","vin","positive.4","out","A10"),
            Two("R2","resistor",1000,"ohm","out","D12","gnd","return.18"),
            Two("C1","capacitor",10,"uF","out","C10","gnd","return.7"),
            Two("J1","jumper",0,"ohm","out","B10","out","C12")
        ];
        return new(parts.ToImmutableSortedDictionary(p=>p.Id,p=>p,StringComparer.Ordinal),
            ImmutableSortedSet.Create<string>(StringComparer.Ordinal),
            ImmutableSortedDictionary.Create<string,Blueprint>(StringComparer.Ordinal),
            ImmutableSortedDictionary.Create<string,Instance>(StringComparer.Ordinal));
    }

    public Build Snapshot(long revision) => new(revision,
        Parts["J1"].Pins[0].Contact == "B10" ? Socket.B10 : Socket.B11,
        (int)Parts["R1"].Value,(int)Parts["R2"].Value,Parts["C1"].Value);

    // Instance member IDs and private nets are scoped to their placement.
    // A bound port resolves to its parent's net. There are no implied contacts.
    public IEnumerable<Terminal> Terminals()
    {
        foreach (var p in Parts.Values)
            foreach (var t in p.Pins) yield return t;
        foreach (var (id,instance) in Instances)
        {
            var ports=Library[instance.Definition].Ports.ToDictionary(k=>k.Value,k=>instance.Bindings[k.Key]);
            foreach (var part in instance.Members.Values)
                foreach (var t in part.Pins)
                    yield return new(id+"/"+t.Id,ports.GetValueOrDefault(t.Net,id+"/"+t.Net),null);
        }
    }

    public Graph Compare()
    {
        // Compare partitions of terminal IDs. Component models are not conductors.
        var pins = Terminals().ToArray();
        static string Strip(string s) => s.Contains('.') ? s.Split('.')[0] : "row."+Build.Strip(s);
        var bridge = Parts["J1"].Pins;
        string mobile = Strip(bridge[0].Contact!), fixedEnd = Strip(bridge[1].Contact!);
        string Actual(Terminal p)
        {
            if (p.Contact is null) return "unbound."+p.Id;
            string strip = Strip(p.Contact);
            return strip == mobile ? fixedEnd : strip;
        }
        static SortedDictionary<string,string[]> Groups(IEnumerable<Terminal> pins, Func<Terminal,string> key) =>
            new(pins.GroupBy(key).ToDictionary(g=>g.Key,g=>g.Select(p=>p.Id).Order(StringComparer.Ordinal).ToArray()),StringComparer.Ordinal);
        var faults = new List<Finding>();
        var mapped = pins.Where(p=>p.Contact is not null).ToArray();
        foreach (var p in pins.Where(p=>p.Contact is null))
            faults.Add(new("UNMAPPED",[p.Id]));
        foreach (var g in mapped.GroupBy(p=>p.Net))
            if (g.Select(Actual).Distinct().Count()>1) faults.Add(new("OPEN",g.Select(p=>p.Id).ToArray()));
        foreach (var g in mapped.GroupBy(Actual))
            if (g.Select(p=>p.Net).Distinct().Count()>1) faults.Add(new("SHORT",g.Select(p=>p.Id).ToArray()));
        foreach (var p in Parts.Values.Where(p=>p.Model=="unresolved"))
            faults.Add(new("MODEL_MISSING",[p.Id]));
        foreach (var (id,instance) in Instances)
            foreach (var p in instance.Members.Values.Where(p=>p.Model=="unresolved"))
                faults.Add(new("MODEL_MISSING",[id+"/"+p.Id]));
        return new(Groups(pins,p=>p.Net),Groups(mapped,Actual),faults.ToArray());
    }

    public static string Key(string? id)
    {
        if (id == null || !Regex.IsMatch(id, @"\A[A-Za-z][a-zA-Z0-9_-]{0,47}\z"))
            throw new DomainError("INVALID_ID");
        return id;
    }

    public static readonly ImmutableArray<decimal> Resistors = [1000,1500,2000,2200,3300,4700];
    public static readonly ImmutableArray<decimal> Capacitors = [4.7m,10,22,47];

    public static Part SetValue(Part part, decimal? value, string? unit)
    {
        if (part.Unit != unit) throw new DomainError("UNIT_MISMATCH",part.Unit);
        // The teaching kit contains only these rated values.
        bool valid = part.Model switch
        {
            "resistor" => value.HasValue && Resistors.Contains(value.Value),
            "capacitor" => value.HasValue && Capacitors.Contains(value.Value),
            _ => false
        };
        if (!valid) throw new DomainError("UNSUPPORTED_VALUE",part.Id);
        return part with { Value = value!.Value };
    }
}
