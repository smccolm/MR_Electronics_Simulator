using System.Collections.Immutable;

namespace Workshop.Core;

public sealed record AssemblyStep(string Action,string? Id=null,string? First=null,string? Second=null,
    string? Module=null,string? Color=null,string? Source=null);
public sealed record BoardInfo(ImmutableSortedDictionary<string,string> Ports,string? Origin=null);
public sealed record BoardUnit(BoardInfo BoardInfo,Circuit Content);
public sealed record Cable(string First,string Second,string Color,bool Open=false);
public sealed record ModulePin(Guid ProjectId,string Title,long Revision,string Key,string Kind,string Digest);
public sealed record Module(string Source,ImmutableSortedDictionary<string,BoardUnit> Units,
    ImmutableSortedDictionary<string,Cable> Cables,bool Group,ModulePin? Pin=null);

// Each editor works on the active circuit. Stored boards and module snapshots
// are detached, so no snapshot can contain the workspace or another library.
public sealed record BoardSet(string Active,BoardInfo BoardInfo,ImmutableSortedDictionary<string,BoardUnit> Others,
    ImmutableSortedDictionary<string,Module> Modules,ImmutableSortedDictionary<string,Cable> Cables,
    ImmutableSortedDictionary<string,string> Probes,bool Linked)
{
    internal static ImmutableSortedDictionary<string,T> Map<T>()=>ImmutableSortedDictionary.Create<string,T>(StringComparer.Ordinal);
    private static readonly BoardInfo Blank=new(Map<string>());
    public static readonly BoardSet Empty=new("Main",Blank,Map<BoardUnit>(),Map<Module>(),Map<Cable>(),Map<string>(),false);
    public ImmutableSortedDictionary<string,BoardUnit> All(Circuit c)=>Others.Add(Active,new(BoardInfo,c with {Boards=null}));
    public Circuit Restore(ImmutableSortedDictionary<string,BoardUnit> all,string active)
    {
        var unit=all[active];
        return unit.Content with {Boards=this with {Active=active,BoardInfo=unit.BoardInfo,Others=all.Remove(active)}};
    }

    public static Circuit Apply(Circuit c,AssemblyStep step)
    {
        var w=c.Boards??Empty;
        var all=w.All(c);
        var cables=w.Cables;
        var probes=w.Probes;
        var ports=w.BoardInfo.Ports;
        string Id()=>Circuit.Key(step.Id);
        string BoardId()=>step.Id!=null && all.ContainsKey(step.Id)?step.Id:throw new DomainError("UNKNOWN_BOARD");
        string Endpoint(string? value,bool socket=false)
        {
            var pair=value?.Split('/');
            if(pair?.Length==2 && all.TryGetValue(pair[0],out var card) &&
               (card.BoardInfo.Ports.ContainsKey(pair[1]) || socket && pair[1].StartsWith('#') && card.Content.Board.Layout.Get(pair[1][1..]).Id==pair[1][1..]))
                return value!;
            throw new DomainError("UNKNOWN_PORT",value??"");
        }
        void CheckFree(Func<string,bool> used)
        {
            if(cables.Values.Any(k=>used(k.First)||used(k.Second)) || probes.Values.Any(used))
                throw new DomainError("PORT_IN_USE","Remove connected cables and clips first.");
        }
        switch(step.Action)
        {
            case "demo":return BoardKits.Demo(c);
            case "select":return w.Restore(all,BoardId());
            case "new":
            {
                var name=Id();
                if(all.Keys.Any(k=>k.Split('.')[0]==name))throw new DomainError("ID_TAKEN",name);
                if(all.Count>=8)throw new DomainError("BOARD_LIMIT");
                return w.Restore(all.Add(name,new(Blank,Circuit.LabA() with {Board=Placement.Blank(c.Board.Breadboard)})),name);
            }
            case "remove":
            {
                var board=BoardId();
                if(all.Count==1)throw new DomainError("LAST_BOARD");
                CheckFree(x=>x.StartsWith(board+"/",StringComparison.Ordinal));
                all=all.Remove(board);
                return w.Restore(all,board==w.Active?all.Keys.First():w.Active);
            }
            case "port":
            case "removePort":
            {
                var name=Id();
                if(step.Action=="port")
                {
                    if(ports.ContainsKey(name))throw new DomainError("ID_TAKEN",name);
                    if(ports.Count>=12)throw new DomainError("PORT_LIMIT");
                    ports=ports.Add(name,c.Board.Layout.Get(step.First).Id);
                }
                else
                {
                    if(!ports.ContainsKey(name))throw new DomainError("UNKNOWN_PORT",name);
                    CheckFree(x=>x==w.Active+"/"+name);
                    ports=ports.Remove(name);
                }
                w=w with {BoardInfo=w.BoardInfo with {Ports=ports}};
                break;
            }
            case "save":
            case "saveGroup":
            {
                var name=Id();
                bool group=step.Action=="saveGroup";
                var units=group?all:Map<BoardUnit>().Add(w.Active,all[w.Active]);
                if(units.Values.All(u=>u.BoardInfo.Ports.Count==0) || units.Values.All(u=>u.Content.Board.Seats.Count==0))
                    throw new DomainError("MODULE_EMPTY","Add parts and at least one named port first.");
                if(w.Modules.Count>=16)throw new DomainError("MODULE_LIMIT");
                if(BoardKits.Library.ContainsKey(name+"@1"))throw new DomainError("RESERVED_NAME",name);
                int version=1;
                while(w.Modules.ContainsKey(name+"@"+version))version++;
                var source=Editing.Label(step.Source??("Project / "+(group?"linked boards":w.Active)));
                w=w with {Modules=w.Modules.Add(name+"@"+version,new(source,units,group?cables:Map<Cable>(),group))};
                break;
            }
            case "place":
            {
                var id=Id();
                var key=step.Module??"";
                var m=w.Modules.GetValueOrDefault(key)??BoardKits.Library.GetValueOrDefault(key)??throw new DomainError("UNKNOWN_MODULE",key);
                if(all.Count+m.Units.Count>8)throw new DomainError("BOARD_LIMIT");
                if(cables.Count+m.Cables.Count>32)throw new DomainError("CABLE_LIMIT");
                if(all.Keys.Any(x=>x.Split('.')[0]==id))throw new DomainError("ID_TAKEN",id);
                foreach(var (child,unit) in m.Units)
                {
                    var path=m.Group?id+"."+child:id;
                    if(path.Split('.').Length>4)throw new DomainError("BOARD_DEPTH");
                    var origin=key+" / "+child+(unit.BoardInfo.Origin==null?"":" > "+unit.BoardInfo.Origin);
                    if(origin.Length>512)throw new DomainError("BOARD_DEPTH");
                    all=all.Add(path,unit with {BoardInfo=unit.BoardInfo with {Origin=origin}});
                }
                foreach(var (child,k) in m.Cables)
                {
                    if(cables.ContainsKey(id+"."+child))throw new DomainError("ID_TAKEN",child);
                    cables=cables.Add(id+"."+child,k with {First=id+"."+k.First,Second=id+"."+k.Second});
                }
                return (w with {Cables=cables,Linked=w.Linked||m.Cables.Count>0}).Restore(all,w.Active);
            }
            case "connect":
            {
                var a=Endpoint(step.First);var b=Endpoint(step.Second);
                if(a.Split('/')[0]==b.Split('/')[0])throw new DomainError("SAME_BOARD","Use a jumper on one board.");
                if(cables.Values.Any(k=>k.First==a && k.Second==b || k.First==b && k.Second==a))throw new DomainError("DUPLICATE_CABLE");
                if(cables.Count>=32)throw new DomainError("CABLE_LIMIT");
                var name=Id();
                if(cables.ContainsKey(name))throw new DomainError("ID_TAKEN",name);
                w=w with {Linked=true,Cables=cables.Add(name,new(a,b,Seat.WireColor(step.Color??Seat.Orange)))};
                break;
            }
            case "open":case "close":case "removeCable":
            {
                var name=step.Id??"";
                var k=cables.GetValueOrDefault(name)??throw new DomainError("UNKNOWN_CABLE",name);
                w=w with {Cables=step.Action=="removeCable"?cables.Remove(name):cables.SetItem(name,k with {Open=step.Action=="open"})};
                break;
            }
            case "tap":
                if(step.Id is not ("A" or "B" or "C" or "Ref"))throw new DomainError("INVALID_PROBE");
                w=w with {Linked=true,Probes=step.First==null?probes.Remove(step.Id):probes.SetItem(step.Id,Endpoint(step.First,true))};
                break;
            case "local":case "linked":w=w with {Linked=step.Action=="linked"};break;
            default:throw new DomainError("ASSEMBLY_COMMAND");
        }
        return c with {Boards=w};
    }
}
