using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Workshop.Core;
using Workshop.Instruments;
using Workshop.Projects;

namespace Workshop.Catalogue;

public record Credit(string Origin="original",string? Author=null,string? Source=null,string? Revision=null,
    string? Retrieved=null,string? Licence=null,string Reuse="local",string? Attribution=null,
    string? Changes=null,bool Retain=false,bool Reviewed=false);

public record Description(string Id,string Title,int Version=1,string Function="network",string[]? Tags=null,
    string[]? Packages=null,decimal? MinV=null,decimal? MaxV=null,string[]? Dependencies=null,
    Credit? Credit=null,string? Parent=null);

public record Model(Passive[]? Devices=null,string[]? Ports=null,LogicBlock? Logic=null,string? Truth=null,
    BoardMapData? Board=null,Edit[]? Layout=null,Setup? Experiment=null);

public record Manifest(Description Info,Model Model,string Format,string? SourceHash=null,
    string[]? Gaps=null,string? Original=null,int Schema=1)
{
    [JsonIgnore] public string Key=>Info.Id+"@"+Info.Version;
    [JsonIgnore] public string ModelHash
    {
        get
        {
            // Decimal equality ignores trailing zeroes, JSON preserves them.
            // Device order also carries no meaning for a passive netlist.
            var inv=System.Globalization.CultureInfo.InvariantCulture;
            if(Model.Devices==null)return Hash(Wire.Encode(Model));
            var devices=Model.Devices.OrderBy(d=>d.Id,StringComparer.Ordinal).Select(d=>d with
                {Value=decimal.Parse(d.Value.ToString("G29",inv),System.Globalization.NumberStyles.Float,inv)});
            return Hash(Wire.Encode(Model with {Devices=[..devices],Ports=Model.Ports?.Order(StringComparer.Ordinal).ToArray()}));
        }
    }
    [JsonIgnore] public string Kind=>Model.Logic!=null?"logic":Model.Board!=null?"board":
        Model.Layout!=null?"layout":Model.Experiment!=null?"experiment":Model.Devices is {Length:>0}?"circuit":"reference";
    [JsonIgnore] public string[] Links=>[..(Info.Dependencies??[]).Concat(Info.Parent==null?[]:new[]{Info.Parent}).Distinct()];
    public static string Hash(string text)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    public static string Pinned(string? key)
    {
        var pair=key?.Split('@');
        if(pair?.Length!=2 || !int.TryParse(pair[1],out int version) || version<=0 ||
            pair[0]+"@"+version!=key)throw new DomainError("INVALID_PIN");
        try{Circuit.Key(pair[0]);}catch(DomainError){throw new DomainError("INVALID_PIN");}
        return key!;
    }

    public Edit Install()=>new(Change.Install,Info.Id,Version:Info.Version,Text:Info.Title,Source:Format+" / "+ModelHash,
        Ports:Model.Ports!.ToDictionary(p=>p,p=>p),Devices:Model.Devices,Dependencies:Info.Dependencies);

    public Manifest Validate()
    {
        if(Schema!=1 || Info==null || Model==null)throw new DomainError("INVALID_MANIFEST");
        Pinned(Key);
        Editing.Label(Info.Title);Editing.Label(Info.Function);Editing.Label(Format);
        if(Info.MinV.HasValue!=Info.MaxV.HasValue || Info.MinV>Info.MaxV || Info.MinV<0 || Info.MaxV>1000000)
            throw new DomainError("INVALID_RANGE");
        foreach(var list in new[]{Info.Tags,Info.Packages,Info.Dependencies})
        {
            if(list?.Length>32)throw new DomainError("TOO_MANY_FIELDS");
            foreach(var value in list??[])Editing.Label(value);
        }
        foreach(var link in Links)Pinned(link);
        var rights=Info.Credit;
        if(rights!=null)
        {
            if(rights.Origin is not ("original" or "third-party" or "adapted") ||
               rights.Reuse is not ("reference" or "local" or "redistribute"))throw new DomainError("INVALID_CREDIT");
            foreach(var field in new[]{rights.Author,rights.Source,rights.Revision,rights.Retrieved,rights.Licence,rights.Attribution,rights.Changes})
                if(field!=null && (field.Length>1024 || field.Any(char.IsControl)))throw new DomainError("INVALID_CREDIT");
        }
        if(rights?.Reuse=="reference" && Kind!="reference")throw new DomainError("REFERENCE_ONLY");
        if(Original!=null && (rights?.Retain!=true || rights.Reuse=="reference" || Hash(Original)!=SourceHash))
            throw new DomainError("ORIGINAL_MISMATCH");
        if(Kind=="circuit" && Gaps is not {Length:>0})
        {
            if(Model.Ports is not {Length:>0} || Model.Ports.Any(string.IsNullOrEmpty) ||
               Model.Ports.Distinct().Count()!=Model.Ports.Length)throw new DomainError("INVALID_PORTS");
            Passive.Definition(Install());
        }
        if(Model.Layout!=null && (Model.Layout.Length is <1 or >128 ||
            Model.Layout.Any(e=>e==null || e.Kind is not (Change.Fit or Change.AddPart or Change.AddSupply or Change.Power or Change.MountPart or Change.Actuate or Change.Clip or Change.Jumper))))
            throw new DomainError("INVALID_LAYOUT");
        Model.Experiment?.Resolve();
        return this;
    }

    public string[] Warnings()
    {
        var issues=new List<string>();
        var c=Info.Credit??new();
        static bool Missing(string? s)=>string.IsNullOrWhiteSpace(s) ||
            s.Trim().ToUpperInvariant() is "?" or "UNKNOWN" or "NOASSERTION" or "NONE" or "UNRESOLVED" or "TBD";
        if(Missing(c.Author))issues.Add("AUTHOR_MISSING");
        if(Missing(c.Source) || Missing(c.Revision))issues.Add("SOURCE_MISSING");
        if(!DateOnly.TryParseExact(c.Retrieved,"yyyy-MM-dd",out _))issues.Add("DATE_MISSING");
        if(Missing(c.Licence) || c.Licence!.Contains('?') ||
           c.Licence.Contains("unknown",StringComparison.OrdinalIgnoreCase) ||
           c.Licence.Contains("unverified",StringComparison.OrdinalIgnoreCase))issues.Add("LICENCE_UNKNOWN");
        if(Missing(c.Attribution))issues.Add("ATTRIBUTION_MISSING");
        if(c.Origin=="adapted" && (Missing(c.Changes) || Info.Parent==null))issues.Add("HISTORY_MISSING");
        if(c.Reuse!="redistribute" || !c.Reviewed)issues.Add("LOCAL_ONLY");
        if(Kind=="reference")issues.Add("MODEL_MISSING");
        issues.AddRange(Gaps??[]);
        return [..issues];
    }
}

public static class Starters
{
    private static readonly Lazy<Dictionary<string,Manifest>> Cache=new(()=>Generate()
        .Select(m=>m.Validate()).ToDictionary(m=>m.Key));
    public static IReadOnlyDictionary<string,Manifest> All=>Cache.Value;

    public static Edit[] Layout(Placement board)=>
        [..board.Seats.Select(p=>p.Value.Supply is { } supply?
            new Edit(Change.AddSupply,p.Key,First:p.Value.First,Second:p.Value.Second,Supply:supply with {Enabled=false}):
            p.Value.Package is { } pin?
            new Edit(Change.MountPart,p.Key,Definition:pin.Number,Version:pin.Version,First:p.Value.First,Second:p.Value.Stock()!.AcrossGap?null:p.Value.Second,Turns:pin.Turns):
            new Edit(p.Value.Model=="jumper"?Change.Jumper:p.Value.Value!=null?Change.AddPart:Change.Fit,
            p.Key,p.Value.Value,p.Value.Part()?.Unit,Member:p.Value.Model,Color:p.Value.Color,
            First:p.Value.First,Second:p.Value.Second)),
            ..board.Seats.Where(p=>p.Value.Package?.Pressed==true).Select(p=>new Edit(Change.Actuate,p.Key,Text:"press")),
            ..board.Seats.Where(p=>p.Value.Supply?.Enabled==true).Select(p=>new Edit(Change.Power,p.Key,Member:"on")),
            ..board.Clips.Select(p=>new Edit(Change.Clip,p.Key,First:p.Value))];

    private static IEnumerable<Manifest> Generate()
    {
        var c=Circuit.LabA();
        Credit credit=new(Author:"MR Electronics Simulator",Source:"src/Catalogue/Manifest.cs",Revision:"M7",
            Retrieved:"2026-12-26",Attribution:"Workshop examples");
        foreach(int rev in new[]{1,2})
        {
            Passive[] parts=[new("R1","resistor","IN","OUT",rev==1?1000:1500,"ohm"),
                new("R2","resistor","OUT","GND",1000,"ohm"),new("C1","capacitor","OUT","GND",10,"uF")];
            yield return new(new("Divider","Loaded divider",rev,"low pass filter",["analogue","rc","divider"],
                ["axial","radial"],0,5,Credit:credit),new(parts,["IN","OUT","GND"]),"workshop");
        }
        foreach(var name in new[]{"Xor","Half","Full","Counter","Latch","FlipFlop","Register"})
        {
            var module=LogicDesign.Module(c,name);
            string? truth=name is "Xor" or "Half" or "Full"
                ?string.Join("",LogicTables.Generate(c,name).Rows.Select(r=>r.Outputs)):null;
            string[] packages=name=="Xor"?[..Pcb.Packages.SelectMany(p=>new[]{p.Name,p.Part,p.Code}),"DIP14","74HC00"]:[];
            var deps=module.Cells.Where(g=>LogicDesign.Kits.Contains(g.Type)).Select(g=>g.Type+"@1").Distinct().ToArray();
            string title=name switch {"Half"=>"Half adder","Full"=>"Full adder","Xor"=>"Four NAND XOR",
                "Latch"=>"D latch","FlipFlop"=>"D flip-flop",_=>"4-bit "+name.ToLowerInvariant()};
            yield return new(new(name,title,Function:truth!=null?"combinational":"sequential",
                Tags:["digital",name],Packages:packages,Dependencies:deps,Credit:credit),new(Logic:module,Truth:truth),"workshop");
        }
        foreach(var e in Exercise.LoadedRc())c=c.Apply(e);
        yield return new(new("RcBench","RC breadboard",Function:"placement",Tags:["rc","breadboard"],Credit:credit),
            new(Layout:Layout(Planner.Propose(c).Preview!)),"workshop");
        foreach(var fixture in new[]{Fixture.Filter,Fixture.Led,Fixture.Curve})
            yield return new(new("Test"+fixture,fixture+" study",Function:"acquisition",Tags:["scope",fixture.ToString()],Credit:credit),
                new(Experiment:Setup.Preset(fixture).Resolve()),"workshop");
    }
}
