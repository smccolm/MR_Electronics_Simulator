using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Workshop.Core;

namespace Workshop.Projects;

// No external project path or runtime image is ever replayed. Rebuild just
// the selected units through the same edits as a manual build, then check
// the complete result against the version that was reviewed.
public sealed record UnitRecipe(string Name,string? Origin,Dictionary<string,string> Ports,Edit[] Edits)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public BreadboardType Breadboard {get;init;}
}
public sealed record ModuleTransfer(ModulePin Pin,string LocalKey,string? Instance,string Source,
    bool Group,UnitRecipe[] Boards,Dictionary<string,Cable> Cables)
{
    internal static string Hash<T>(T value)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Wire.Encode(value))));
    internal static string Fingerprint(Module m)=>Hash(m with {Pin=null});

    internal static ModuleTransfer Capture(ModulePin pin,string key,string? instance,Module m)=>
        new(pin,key,instance,m.Source,m.Group,
            [..m.Units.Select(pair=>new UnitRecipe(pair.Key,pair.Value.BoardInfo.Origin,
                new(pair.Value.BoardInfo.Ports),[..pair.Value.Content.LocalEdits]){Breadboard=pair.Value.Content.Board.Breadboard})],new(m.Cables));

    private static void CheckPath(string name)
    {
        if(string.IsNullOrEmpty(name) || name.Split('.').Length>4)throw new DomainError("INVALID_PATH");
        foreach(var item in name.Split('.'))Circuit.Key(item);
    }

    internal Module Rebuild()
    {
        if(Pin==null || Pin.ProjectId==Guid.Empty || Pin.Revision<0 || Boards is not {Length:>0 and <=8}
            || Cables==null || Cables.Count>32 || !Group && (Boards.Length!=1 || Cables.Count!=0))
            throw new DomainError("INVALID_TRANSFER");
        Editing.Label(Pin.Title);Editing.Label(Pin.Kind);Editing.Label(Source);
        if(Pin.Kind=="board")CheckPath(Pin.Key);else Editing.Label(Pin.Key);
        var units=ImmutableSortedDictionary.Create<string,BoardUnit>(StringComparer.Ordinal);
        int count=0;
        foreach(var b in Boards)
        {
            if(b==null || b.Edits==null || b.Ports==null || b.Ports.Count>12 || b.Origin?.Length>512 ||
                b.Origin?.Any(char.IsControl)==true)throw new DomainError("INVALID_TRANSFER");
            CheckPath(b.Name);
            if(units.ContainsKey(b.Name))throw new DomainError("DUPLICATE_BOARD");
            var c=Circuit.LabA() with {Board=Placement.Blank(b.Breadboard)};
            foreach(var e in b.Edits)
            {
                if(++count>8192)throw new DomainError("MODULE_EDIT_LIMIT");
                if(e==null || e.Kind==Change.Assembly || e.Assembly!=null)throw new DomainError("NESTED_TRANSFER");
                c=c.Record(e);
            }
            var ports=b.Ports.ToImmutableSortedDictionary(p=>Circuit.Key(p.Key),p=>c.Board.Layout.Get(p.Value).Id,StringComparer.Ordinal);
            units=units.Add(b.Name,new(new(ports,b.Origin),c));
        }
        string Contact(string endpoint)
        {
            var pair=endpoint?.Split('/');
            if(pair?.Length!=2 || !units.TryGetValue(pair[0],out var u) || !u.BoardInfo.Ports.ContainsKey(pair[1]))
                throw new DomainError("UNKNOWN_PORT");
            return pair[0];
        }
        var cables=ImmutableSortedDictionary.Create<string,Cable>(StringComparer.Ordinal);
        foreach(var (key,wire) in Cables)
        {
            CheckPath(key);
            if(wire==null || Contact(wire.First)==Contact(wire.Second))throw new DomainError("INVALID_CABLE");
            if(cables.Values.Any(k=>k.First==wire.First && k.Second==wire.Second ||
               k.First==wire.Second && k.Second==wire.First))throw new DomainError("DUPLICATE_CABLE");
            cables=cables.Add(key,wire with {Color=Seat.WireColor(wire.Color)});
        }
        var restored=new Module(Source,units,cables,Group,Pin);
        if(Fingerprint(restored)!=Pin.Digest)
            throw new DomainError("MODULE_REPLAY_MISMATCH","This snapshot depends on other boards. Try the full group.");
        return restored;
    }

    internal Circuit Install(Circuit c)
    {
        var names=LocalKey?.Split('@');
        if(names?.Length!=2 || !long.TryParse(names[1],out var n) || n<1 || n.ToString()!=names[1])
            throw new DomainError("INVALID_MODULE_KEY");
        var family=Circuit.Key(names[0]);
        var w=c.Boards??BoardSet.Empty;
        if(w.Modules.Count>=16)throw new DomainError("MODULE_LIMIT");
        if(BoardKits.Library.ContainsKey(family+"@1") || w.Modules.ContainsKey(LocalKey!))
            throw new DomainError("ID_TAKEN",LocalKey);
        var result=c with {Boards=w with {Modules=w.Modules.Add(LocalKey!,Rebuild())}};
        return Instance==null?result:result.Record(new(Change.Assembly,"boards",Assembly:new("place",Instance,Module:LocalKey)));
    }
}
