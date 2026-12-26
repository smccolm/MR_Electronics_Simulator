namespace Workshop.Core;

// Match electrical nodes, not part names. Each pair of nodes has a multiset
// of devices, so parallel parts and exact decimal ratings are significant.
internal static class WiringMatch
{
    private sealed record Node((string,decimal,int)[] Terminals,
        Dictionary<string,(string,decimal,int)[]> Links);

    private static Dictionary<string,Node> Graph(IEnumerable<Device> devices)
    {
        var ends=new List<(string From,string To,(string,decimal,int) Type)>();
        foreach(var d in devices)
        {
            // Only resistors have interchangeable leads. Preserve the ordered
            // terminals of the step source and the bench capacitor.
            int side=d.Model=="resistor"?0:1;
            ends.Add((d.A,d.B,(d.Model,d.Value,side)));
            ends.Add((d.B,d.A,(d.Model,d.Value,-side)));
        }
        return ends.GroupBy(e=>e.From).ToDictionary(g=>g.Key,g=>new Node(
            g.Select(e=>e.Type).Order().ToArray(),
            g.GroupBy(e=>e.To).ToDictionary(h=>h.Key,h=>h.Select(e=>e.Type).Order().ToArray())));
    }

    internal static Dictionary<string,string>? Align(Network drawing,List<Device> devices,
        ContactBinding[] pins,(string Actual,string Intended)[] probes)
    {
        // Keep exact builds on the inexpensive path, including large boards.
        var direct=new Dictionary<string,string>();
        var used=new HashSet<string>();
        bool exact=true;
        foreach(var pin in pins)
        {
            if(direct.TryAdd(pin.Actual,pin.Intended!))exact &= used.Add(pin.Intended!);
            else exact &= direct[pin.Actual]==pin.Intended;
        }
        if(exact && probes.All(p=>direct.GetValueOrDefault(p.Actual)==p.Intended))return null;

        var built=Graph(devices);
        var wanted=Graph(drawing.Devices);
        if(built.Count!=wanted.Count)return null;
        var candidates=new Dictionary<string,string[]>();
        foreach(var (net,node) in built)
        {
            var options=wanted.Where(pair=>node.Links.Count==pair.Value.Links.Count &&
                node.Terminals.SequenceEqual(pair.Value.Terminals)).Select(pair=>pair.Key)
                .OrderByDescending(key=>key==direct[net]).ToArray();
            if(options.Length==0)return null;
            candidates.Add(net,options);
        }

        // Start at distinctive nodes, then prefer neighbours of assigned nodes.
        // Bound work on highly symmetric drawings. Only a complete bijection
        // can replace the ordinary pin-by-pin diagnostics.
        var order=new List<string>();
        while(order.Count<built.Count)
        {
            var next=built.Keys.Where(k=>!order.Contains(k))
                .OrderBy(k=>candidates[k].Length)
                .ThenByDescending(k=>built[k].Links.Keys.Count(order.Contains)).First();
            order.Add(next);
        }
        var map=new Dictionary<string,string>();
        used.Clear();
        int remaining=32768;
        bool Search(bool checkProbes)
        {
            if(map.Count==order.Count)return true;
            var actual=order[map.Count];
            foreach(var intended in candidates[actual])
            {
                if(--remaining<0)return false;
                if(used.Contains(intended))continue;
                if(checkProbes && probes.Any(p=>(p.Actual==actual)!=(p.Intended==intended)))continue;
                bool fits=true;
                foreach(var (a,b) in map)
                {
                    var left=built[actual].Links.GetValueOrDefault(a);
                    var right=wanted[intended].Links.GetValueOrDefault(b);
                    if(left==null ? right!=null : right==null || !left.SequenceEqual(right))
                    {fits=false;break;}
                }
                if(!fits)continue;
                map.Add(actual,intended);
                used.Add(intended);
                if(Search(checkProbes))return true;
                map.Remove(actual);
                used.Remove(intended);
            }
            return false;
        }

        if(Search(true))return map;
        // A misplaced probe must still be reported, without turning an
        // otherwise correct resistor swap into opens and shorts.
        if(exact || probes.Length==0)return null;
        remaining=32768;
        return Search(false)?map:null;
    }
}
