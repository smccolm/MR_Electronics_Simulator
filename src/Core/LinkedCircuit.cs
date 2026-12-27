namespace Workshop.Core;

public sealed record CableCheck(string Id,string LeftNet,string RightNet,bool Continuous);
public sealed record LinkedReport(Network Network,CableCheck[] Connections,Issue[] Warnings);

public static class LinkedCircuit
{
    public static Network Physical(Circuit c)=>c.Boards?.Linked==true?Resolve(c).Network:Continuity.Inspect(c).Actual;
    public static string? Label(Circuit c,string ch)=>(c.Boards is {Linked:true} w?w.Probes:c.Board.Clips).GetValueOrDefault(ch);
    public static Placement Visible(Circuit c)
    {
        if(c.Boards is not {Linked:true} w)return c.Board;
        var clips=BoardSet.Map<string>();
        foreach(var (name,probe) in w.Probes)
        {
            var parts=probe.Split('/');
            if(parts[0]==w.Active)clips=clips.Add(name,parts[1].StartsWith('#')?parts[1][1..]:w.BoardInfo.Ports[parts[1]]);
        }
        return c.Board with {Clips=clips};
    }

    public static LinkedReport Resolve(Circuit c)
    {
        var w=c.Boards??BoardSet.Empty;
        var all=w.All(c);
        var local=all.ToDictionary(k=>k.Key,k=>Continuity.StripMap(k.Value.Content.Board));
        var parents=new Dictionary<string,string>(StringComparer.Ordinal);
        string Root(string x)
        {
            while(parents.TryGetValue(x,out var parent))x=parent;
            return x;
        }
        string Strip(string path,string at)=>Root(path+"/"+local[path](at));
        string Tap(string endpoint)
        {
            var pair=endpoint.Split('/');
            return Strip(pair[0],pair[1].StartsWith('#')?pair[1][1..]:all[pair[0]].BoardInfo.Ports[pair[1]]);
        }
        // Finalize the partition before assigning *any* pin, probe or driver.
        foreach(var cable in w.Cables.Values.Where(k=>!k.Open))
        {
            var a=Tap(cable.First);var b=Tap(cable.Second);
            if(a==b)continue;
            if(string.CompareOrdinal(a,b)>0)(a,b)=(b,a);
            parents[b]=a;
        }
        var warnings=new List<Issue>();
        var checks=new List<CableCheck>();
        foreach(var (id,k) in w.Cables)
        {
            var a=Tap(k.First);var b=Tap(k.Second);
            checks.Add(new(id,a,b,a==b));
            if(k.Open)warnings.Add(new("OPEN_CABLE",id,a==b?"Another path still joins these ports.":k.First+" and "+k.Second+" are separated."));
        }
        var nodes=new SortedDictionary<string,string>(StringComparer.Ordinal);
        var devices=new List<Device>();
        var supplies=new List<(string,BenchSupply)>();
        var chips=new List<(string,string)>();
        var rated=new List<string>();
        var errors=new List<Issue>();
        foreach(var (path,unit) in all)
        {
            foreach(var (name,socket) in unit.BoardInfo.Ports)nodes[path+"/"+name]=Strip(path,socket);
            var sheet=unit.Content.Drawing;
            foreach(var (name,seat) in unit.Content.Board.Seats)
            {
                var id=path+"/"+name;
                var sockets=seat.Sockets();
                for(int i=0;i<sockets.Length;i++)nodes[id+"."+(i+1)]=Strip(path,sockets[i]);
                if(seat.Model is "switch" or "jumper")continue;
                if(seat.Package!=null)rated.Add(id);
                if(seat.Stock()?.Group=="Chips"){chips.Add((id,seat.Model));continue;}
                var a=nodes[id+".1"];var b=nodes[id+".2"];
                if(seat.Supply is { } p)
                {
                    supplies.Add((id,p));
                    if(p.Enabled)devices.Add(new(id,"supply",a,b,p.Volts,p.Amps));
                    continue;
                }
                if(seat.Value==null && Placement.Model(sheet,name)!=seat.Model)
                {
                    errors.Add(new("STALE_PART",id,"Restore the symbol on "+path+" or unseat the part."));
                    continue;
                }
                if(a==b)
                {
                    if(seat.Model=="step")errors.Add(new("SOURCE_SHORT",id,"Separate the source terminals."));
                    else warnings.Add(new("BYPASSED",id,"Both leads join the same conductive group."));
                }
                devices.Add(new(id,seat.Model,a,b,seat.Value??sheet.Symbols[name].Value,Package:seat.Package));
            }
        }
        var (flow,ground,power)=Continuity.Evaluate(devices,nodes,errors,[..supplies],[..chips],warnings);
        string? Probe(string name)
        {
            if(!w.Probes.TryGetValue(name,out var endpoint))
            {
                errors.Add(new("PROBE_UNBOUND",name,"Choose "+name+" in Boards / Probes and click a port."));
                return null;
            }
            var net=Tap(endpoint);
            if(flow!=null && flow.Domain(net)==null)errors.Add(new("PROBE_FLOATING",endpoint,"Move the clip to a connected strip."));
            return nodes["clip/"+name]=net;
        }
        var chA=Probe("A");var chB=Probe("B");var reference=Probe("Ref");
        if(flow?.Domain(reference) is { } common)
            foreach(var (ch,net) in new[]{("A",chA),("B",chB)})
                if(flow.Domain(net) is { } island && island!=common)
                    errors.Add(new("ISOLATED_PROBE",ch,"Probe and reference need the same return path."));
        return new(new(nodes,[..devices],[..errors],ground,chA,chB,reference,power,rated.Count==0?null:[..rated]),[..checks],[..warnings]);
    }

    internal static Circuit Protect(Circuit c,BoardSet w)
    {
        var all=w.All(c);
        while(all.Values.Any(u=>u.Content.Board.Seats.Values.Any(s=>s.Supply is {Enabled:true} p && p.Volts>p.Uvl)))
        {
            var before=all;
            foreach(var output in Resolve(c).Network.Power??[])
            {
                var pair=output.Id.Split('/');
                var u=all[pair[0]];var board=u.Content.Board;var s=board.Seats[pair[1]];
                if(s.Supply is not {Enabled:true} p || output.Volts<=(double)p.Uvl+1e-8)continue;
                board=board with {Seats=board.Seats.SetItem(pair[1],s with {Supply=p with {Enabled=false,Alarm=true}})};
                all=all.SetItem(pair[0],u with {Content=u.Content with {Board=board}});
            }
            if(all==before)break;
            c=w.Restore(all,w.Active);
        }
        return c;
    }
}
