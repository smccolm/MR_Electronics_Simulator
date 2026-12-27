using System.Collections.Immutable;

namespace Workshop.Core;

public sealed record Blueprint(string Id, int Version, string Title, string Source,
    ImmutableSortedDictionary<string,Part> Members, ImmutableSortedDictionary<string,string> Ports,
    ImmutableArray<string> Dependencies,string? LibraryPin=null);
public sealed record Instance(string Id, string Definition,
    ImmutableSortedDictionary<string,string> Bindings, ImmutableSortedDictionary<string,Part> Members);

public enum Change { Set, Rename, Rewire, Move, Lock, Unlock, Unresolved, Extract, Fork, Place, Override, Upgrade, Draw, Route, Layout, Rate, Erase, Probe, Focus, Protect, Release, Note, Fit, Jumper, Clip, Unseat, Clamp, Unclamp, KeepBuild, RecallBuild, Logic, DefineLogic, Pcb, Install, Repin, Firmware, Computer, AddPart, BoardRate, Recolor, MountPart, Actuate, AddSupply, Power, Generate, SyncPart, Assembly }
public sealed record Edit([property:System.Text.Json.Serialization.JsonRequired] Change Kind, [property:System.Text.Json.Serialization.JsonRequired] string Target, decimal? Value = null, string? Unit = null,
    string? Text = null, string? Member = null, string? Definition = null, int Version = 1,
    string[]? Selection = null, Dictionary<string,string>? Ports = null, string[]? Dependencies = null,
    string? Source = null, Symbol? Symbol = null, Link? Link = null, Grid? At = null,
    int Turns = 0, bool Mirror = false, string? First = null, string? Second = null, LogicPage? Logic=null, LogicBlock? Block=null,PcbStep? BoardEdit=null,
    Passive[]? Devices=null,Firmware.Command? Program=null,Bench8.Command? Cpu=null, string? Color=null,BenchSupply? Supply=null,AssemblyStep? Assembly=null);

public static class Editing
{
    public static string Label(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length>160 || value.Any(char.IsControl))
            throw new DomainError("INVALID_LABEL");
        return value;
    }

    public static Circuit Apply(this Circuit c, Edit edit)
    {
        var id = Circuit.Key(edit.Target);
        if(edit.Supply!=null && edit.Kind!=Change.AddSupply)throw new DomainError("POWER_CONTROL",id);
        if(edit.Color!=null && edit.Kind is not (Change.Jumper or Change.Recolor))throw new DomainError("COLOR_REQUIRES_JUMPER",id);
        if(edit.Kind==Change.Assembly)
        {
            if(id!="boards" || edit.Assembly==null)throw new DomainError("ASSEMBLY_COMMAND");
            return BenchSupply.Protect(BoardSet.Apply(c,edit.Assembly));
        }
        if(edit.Assembly!=null)throw new DomainError("ASSEMBLY_COMMAND");
        if(edit.Kind==Change.Generate)return BoardDrawing.Apply(c,edit);
        if(edit.Kind==Change.SyncPart)return Synchronization.CopyPart(c,edit);
        if(edit.Kind is Change.Draw or Change.Route && c.Board.Seats.GetValueOrDefault(id)?.Value!=null)
            throw new DomainError("ID_TAKEN",id);
        if (edit.Kind==Change.Computer)
        {
            if(id!="workspace" || edit.Cpu==null)throw new DomainError("COMPUTER_COMMAND");
            return c with {Computer=Bench8.Computer.Apply(c,edit.Cpu)};
        }
        if (edit.Kind==Change.Firmware)
        {
            if(id!="workspace" || edit.Program==null)throw new DomainError("FIRMWARE_COMMAND");
            var command=edit.Program;
            string? truth=null;
            if(command.Action=="bind")
            {
                var name=Circuit.Key(command.Name);
                var net=LogicDesign.Flatten(c,name);
                if(net.Memory.Length!=0 || net.Root.Inputs.Length!=2 || net.Root.Outputs.Length!=1)
                    throw new DomainError("LOGIC_INTERFACE");
                truth=string.Concat(LogicTables.Generate(c,name).Rows.Select(r=>r.Outputs));
            }
            try{return c with {Firmware=Firmware.Debugger.Apply(c.Firmware??Firmware.ProgramPage.New(),command,truth)};}
            catch(Firmware.FirmwareError ex){throw new DomainError(ex.Message);}
        }
        if (edit.Kind==Change.Install)
        {
            var key=id+"@"+edit.Version;
            if(edit.Version<1 || c.Library.ContainsKey(key))throw new DomainError("BAD_VERSION",key);
            var def=Passive.Definition(edit);
            CheckDependencies(id,def.Dependencies,c.Library);
            return c with {Library=c.Library.Add(key,def)};
        }
        if (edit.Kind==Change.Repin)return c with {Drawing=c.Drawing.Apply(edit,c.Library)};
        if (edit.Kind==Change.Pcb)
        {
            if(id!="U1")throw new DomainError("PCB_TARGET");
            return c with {Layout=Pcb.Apply(c.Layout,edit.BoardEdit)};
        }
        if (edit.Kind is Change.Logic or Change.DefineLogic) return LogicDesign.Apply(c,edit);
        if ((int)edit.Kind >= (int)Change.Fit) return BenchSupply.Protect(Placement.Apply(c,edit));
        if ((int)edit.Kind >= (int)Change.Draw)
            return c with { Drawing=c.Drawing.Apply(edit,c.Library) };
        var part = c.Parts.GetValueOrDefault(id);
        var instance = c.Instances.GetValueOrDefault(id);
        bool unused = part is null && instance is null;
        Part Part() => part ?? throw new DomainError("PART_MISSING",id);
        Instance Placed() => instance ?? throw new DomainError("INSTANCE_MISSING",id);
        Blueprint Definition() => c.Library.GetValueOrDefault(edit.Definition ?? "")
            ?? throw new DomainError("DEFINITION_MISSING");
        Circuit Replace(Part p) => c with { Parts = c.Parts.SetItem(id,p) };
        if (edit.Kind == Change.Unlock)
        {
            if (!c.Locks.Contains(id)) throw new DomainError("UNLOCKED",id);
            return c with { Locks = c.Locks.Remove(id) };
        }
        if (c.Locks.Contains(id)) throw new DomainError("LOCKED",id);
        switch (edit.Kind)
        {
            case Change.Lock:
                if (unused) throw new DomainError("UNKNOWN_TARGET",id);
                return c with { Locks = c.Locks.Add(id) };
            case Change.Set: return Replace(Circuit.SetValue(Part(),edit.Value,edit.Unit));
            case Change.Rename: return Replace(Part() with { Label = Label(edit.Text) });
            case Change.Rewire:
            case Change.Move:
                var pins = Part().Pins;
                var pin = pins.FirstOrDefault(p=>p.Id==edit.Member) ?? throw new DomainError("PIN_MISSING");
                if (edit.Kind==Change.Move && (pin.Id!="J1.1" || edit.Text is not ("B10" or "B11")))
                    throw new DomainError("INVALID_CONTACT");
                var changed = edit.Kind==Change.Move ? pin with { Contact=edit.Text }
                    : pin with { Net=Circuit.Key(edit.Text) };
                return Replace(Part() with { Pins=pins.Replace(pin,changed) });
            case Change.Unresolved:
                if (!unused) throw new DomainError("ID_TAKEN",id);
                return Replace(new(id,Label(edit.Text),"unresolved",0,"unknown",
                    [new(id+".1",Circuit.Key(edit.Member),null)]));
            case Change.Extract:
            case Change.Fork:
                var key = id+"@"+edit.Version;
                if (edit.Version<1 || c.Library.ContainsKey(key)) throw new DomainError("BAD_VERSION",key);
                Blueprint def;
                if (edit.Kind==Change.Fork)
                {
                    var existing = Definition();
                    def = existing with { Id=id, Version=edit.Version, Source=edit.Definition!,
                        Title=Label(edit.Text ?? existing.Title) };
                }
                else
                {
                    var selection = edit.Selection ?? [];
                    if (selection.Length==0 || selection.Distinct().Count()!=selection.Length ||
                        selection.Any(p=>p is null || !c.Parts.ContainsKey(p))) throw new DomainError("INVALID_SELECTION");
                    var members = selection.Select(p=>c.Parts[p]).ToImmutableSortedDictionary(p=>p.Id,
                        p=>p with { Pins=[..p.Pins.Select(t=>t with {Contact=null})], Placement=null },StringComparer.Ordinal);
                    var outside = c.Parts.Values.Where(p=>!members.ContainsKey(p.Id))
                        .SelectMany(p=>p.Pins).Select(t=>t.Net).ToHashSet();
                    var boundary = members.Values.SelectMany(p=>p.Pins).Select(t=>t.Net).Where(outside.Contains).ToHashSet();
                    var ports = PortMap(edit.Ports);
                    if (ports.Count!=boundary.Count || !boundary.SetEquals(ports.Values)) throw new DomainError("PORT_BOUNDARY");
                    def = new(id,edit.Version,Label(edit.Text ?? id),Label(edit.Source ?? "local selection"),
                        members,ports,[..edit.Dependencies ?? []]);
                }
                // Older versions are immutable. Walk pinned dependencies by family as well
                // as key to prevent reintroducing this definition through an earlier version.
                CheckDependencies(id,def.Dependencies,c.Library);
                return c with { Library=c.Library.Add(key,def) };
            case Change.Place:
            case Change.Upgrade:
                var next = Definition();
                var bindings = edit.Kind==Change.Place ? PortMap(edit.Ports) : Placed().Bindings;
                if (!next.Ports.Keys.SequenceEqual(bindings.Keys)) throw new DomainError("PORT_MISMATCH");
                if (edit.Kind==Change.Place && !unused) throw new DomainError("ID_TAKEN",id);
                var values = next.Members;
                if (edit.Kind==Change.Upgrade)
                {
                    var before = c.Library[Placed().Definition];
                    if (next.Id!=before.Id || next.Version<=before.Version) throw new DomainError("BAD_UPGRADE");
                    foreach (var (member,p) in Placed().Members)
                        if (p.Value!=before.Members[member].Value)
                        {
                            if (!values.TryGetValue(member,out var updated)) throw new DomainError("OVERRIDE_CONFLICT");
                            values=values.SetItem(member,Circuit.SetValue(updated,p.Value,p.Unit));
                        }
                }
                return c with { Instances=c.Instances.SetItem(id,new(id,edit.Definition!,bindings,values)) };
            case Change.Override:
                var target = Placed();
                var name = Circuit.Key(edit.Member);
                var old = target.Members.GetValueOrDefault(name) ?? throw new DomainError("PART_MISSING");
                var local = target.Members.SetItem(name,Circuit.SetValue(old,edit.Value,edit.Unit));
                return c with { Instances=c.Instances.SetItem(id,target with { Members=local }) };
            default: throw new DomainError("UNSUPPORTED");
        }
    }

    private static ImmutableSortedDictionary<string,string> PortMap(Dictionary<string,string>? ports)
        => (ports ?? []).ToImmutableSortedDictionary(k=>Circuit.Key(k.Key),k=>Circuit.Key(k.Value),StringComparer.Ordinal);

    private static void CheckDependencies(string id, ImmutableArray<string> roots, ImmutableSortedDictionary<string,Blueprint> library)
    {
        var pending = new Stack<string>(roots);
        var seen = new HashSet<string>();
        while (pending.TryPop(out var key))
        {
            if (string.IsNullOrEmpty(key)) throw new DomainError("DEFINITION_MISSING");
            if (key.StartsWith(id+"@",StringComparison.Ordinal)) throw new DomainError("RECURSIVE_BLUEPRINT",key);
            if (!seen.Add(key)) continue;
            if (!library.TryGetValue(key,out var node)) throw new DomainError("DEFINITION_MISSING",key);
            foreach (var nested in node.Dependencies) pending.Push(nested);
        }
    }
}
