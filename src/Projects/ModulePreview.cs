using System.Globalization;
using Workshop.Core;

namespace Workshop.Projects;

public sealed record ModuleQuery(string Action="search",string? Query=null,string Scope="all",int Offset=0,int Limit=24,
    string? Token=null,string? Alias=null,string? Instance=null);
public sealed record ModuleCard(string Token,ModulePin Pin,string Description,int Boards,int Parts,int Ports,int Cables,
    string[] Types,bool Local);
public sealed record ModulePart(string Board,string Id,string Model,string Rating,string? Number,string[] Sockets,
    string[] Nets,string? Color,bool Locked);
public sealed record ModulePort(string Board,string Name,string Socket,string Net);
public sealed record ModuleBoard(string Name,string? Origin,int Layers,bool Firmware,bool Computer,bool SchematicOnly,bool HasSchematic=false,
    BreadboardType Breadboard=BreadboardType.Compact);
public sealed record ModuleView(ModuleBoard[] Boards,ModulePart[] Parts,ModulePort[] Ports,
    Dictionary<string,Cable> Cables,Issue[] Warnings,string LocalKey,string Instance,bool Installed,
    string? ImportBlock,string? PlaceBlock,string[] Destinations);
public sealed record ModuleResult(ModuleCard[] Items,int Total,int Skipped=0,ModuleView? Preview=null);

internal static class ModulePreview
{
    private static string Rating(string model,decimal value,BenchSupply? supply)
    {
        string Num(decimal v)=>v.ToString("G29",CultureInfo.InvariantCulture);
        if(supply!=null)return Num(supply.Volts)+" V / "+Num(supply.Amps)+" A"+(supply.Enabled?" on":" off");
        return model switch
        {
            "resistor"=>value>=1000?Num(value/1000)+" kΩ":Num(value)+" Ω",
            "capacitor"=>Num(value)+" µF","step"=>Num(value)+" V","diode"=>Num(value)+" V",
            _=>""
        };
    }

    internal static IEnumerable<ModulePart> Parts(Module m,IReadOnlyDictionary<string,string>? nets=null)
    {
        foreach(var (board,u) in m.Units)
        {
            var c=u.Content;
            foreach(var (id,s) in c.Board.Seats)
            {
                var holes=s.Sockets();
                var value=s.Value??c.Drawing.Symbols.GetValueOrDefault(id)?.Value??0;
                yield return new(board,id,s.Model,Rating(s.Model,value,s.Supply),s.Package?.Number,holes,
                    nets==null?[]:[..holes.Select((_,i)=>nets.GetValueOrDefault(board+"/"+id+"."+(i+1),"—"))],
                    s.Model=="jumper"?s.Color??Seat.Orange:null,c.Board.Locked.Contains(id));
            }
            if(c.Board.Seats.Count!=0)continue;
            var drawing=nets==null?null:Network.Resolve(c);
            foreach(var (id,s) in c.Drawing.Symbols)
            {
                if(s.Shape is Shape.Dot or Shape.Label or Shape.Ground or Shape.Bus)continue;
                var model=s.Shape.ToString().ToLowerInvariant();
                yield return new(board,id,model,Rating(model,s.Value,s.Supply),s.Package?.Number,[],
                    drawing==null?[]:[..drawing.Nets.Where(p=>p.Key.StartsWith(id+".",StringComparison.Ordinal))
                        .Select(p=>board+"/"+p.Value)],null,c.Drawing.Locked.Contains(id));
            }
        }
    }

    internal static ModuleView View(Circuit target,Module m,string key,string id,bool installed,string? importBlock)
    {
        var isolated=(BoardSet.Empty with {Cables=m.Cables}).Restore(m.Units,m.Units.Keys.First());
        var links=LinkedCircuit.Resolve(isolated);
        var nets=links.Network.Nets;
        var ports=m.Units.SelectMany(b=>b.Value.BoardInfo.Ports.Select(p=>
            new ModulePort(b.Key,p.Key,p.Value,nets[b.Key+"/"+p.Key]))).ToArray();
        var boards=m.Units.Select(b=>new ModuleBoard(b.Key,b.Value.BoardInfo.Origin,b.Value.Content.Layout.Layers,
            b.Value.Content.Firmware!=null,b.Value.Content.Computer!=null,b.Value.Content.Board.Seats.Count==0,b.Value.Content.Drawing.Symbols.Count!=0,b.Value.Content.Board.Breadboard)).ToArray();
        var warnings=links.Warnings.Concat(links.Network.Issues.Where(i=>i.Code is not
            ("MISSING_POWER" or "PROBE_UNBOUND" or "OUTPUT_OFF"))).ToList();
        string? blocked=importBlock;
        if(blocked==null)
        {
            try
            {
                var w=target.Boards??BoardSet.Empty;
                var withModule=installed?target:target with {Boards=w with {Modules=w.Modules.Add(key,m)}};
                var placed=withModule.Apply(new(Change.Assembly,"boards",Assembly:new("place",id,Module:key)));
                var combined=LinkedCircuit.Resolve(placed).Network;
                foreach(var issue in combined.Issues.Where(i=>i.Code is "MULTIPLE_SOURCES" or "SOURCE_CONFLICT" or "MODEL_LIMIT"))
                    if(!warnings.Contains(issue))warnings.Add(issue);
            }
            catch(DomainError e){blocked=e.Code;}
        }
        return new(boards,[..Parts(m,nets)],ports,new(m.Cables),[..warnings],key,id,installed,importBlock,blocked,
            m.Group?[..m.Units.Keys.Select(name=>id+"."+name)]:[id]);
    }
}
