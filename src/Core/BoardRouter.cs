namespace Workshop.Core;

// Plan in physical strip space, then verify against the independent contact
// extractor. No grid coordinate, display label or device value identifies a net.
internal sealed class BoardRouter
{
    private readonly Circuit circuit;
    private readonly Placement original;
    private readonly Network network;
    private readonly Dictionary<string,Symbol> parts;
    private int attempts;
    private Issue? obstacle;
    private readonly bool independent;
    private BoardLayout Layout=>original.Layout;

    private BoardRouter(Circuit c,bool independent)
    {
        circuit=c;
        original=c.Board;
        this.independent=independent;
        network=Network.Resolve(c);
        parts=c.Drawing.Symbols.Where(p=>DeviceSymbol(p.Value)).ToDictionary(StringComparer.Ordinal);
    }

    internal static bool DeviceSymbol(Symbol s)=>Placement.Model(s.Shape)!=null || s.Package!=null || s.Supply!=null;
    internal static bool Compatible(Symbol s,Seat p)=>s.Shape.ToString().ToLowerInvariant()==p.Model &&
        s.Package?.Number==p.Package?.Number && s.Package?.Version==p.Package?.Version;
    private static string Strip(string socket)=>BoardMap.Get(socket).Strip;

    // Groups contain the strips joined by an installed switch or jumper.
    // Requirements come only from the requested net of each actual device pin.
    private sealed class Groups
    {
        private readonly Dictionary<string,string> roots;
        private readonly Dictionary<string,string> needs;
        internal Groups(BoardLayout layout)
        {
            roots=layout.Points.Select(h=>h.Strip).Distinct().ToDictionary(s=>s);
            needs=new();
        }
        internal Groups(Groups from){roots=new(from.roots);needs=new(from.needs);}
        internal string Root(string hole)=>roots[Strip(hole)];
        internal string? Net(string hole)=>needs.GetValueOrDefault(Root(hole));
        internal bool Join(string first,string second)
        {
            var a=Root(first);var b=Root(second);
            if(a==b)return true;
            var left=Net(first);var right=Net(second);
            if(left!=null && right!=null && left!=right)return false;
            foreach(string s in roots.Keys.Where(k=>roots[k]==b).ToArray())roots[s]=a;
            needs.Remove(b);
            if(right!=null)needs[a]=right;
            return true;
        }
        internal bool Assign(string id,Seat seat,Network n)
        {
            if(seat.Model=="jumper")return Join(seat.First,seat.Second);
            var pins=seat.Sockets();
            if(seat.Stock()?.SingleDigit==true && !Join(pins[2],pins[7]))return false;
            if(seat.Model=="switch" && (!Join(pins[0],pins[1]) || !Join(pins[2],pins[3]) ||
               seat.Package!.Pressed && !Join(pins[0],pins[2])))return false;
            for(int i=0;i<pins.Length;i++)
            {
                var net=n.Nets[id+"."+(i+1)];
                if(Net(pins[i]) is string other && net!=other)return false;
                needs[Root(pins[i])]=net;
            }
            return true;
        }
        internal string[] Nets=>needs.Values.Distinct().Order(StringComparer.Ordinal).ToArray();
        internal string[] Roots(string net)=>needs.Where(p=>p.Value==net).Select(p=>p.Key).ToArray();
    }

    internal static Proposal Plan(Circuit c,bool independent=false)=>new BoardRouter(c,independent).Route();
    private Proposal Reject(string code,string target,string hint)=>new(false,[],[new(code,target,hint)],attempts,null);
    private Proposal Route()
    {
        if(circuit.Drawing.Symbols.Values.Any(s=>s.Shape is Shape.Block or Shape.Missing))
            return Reject("NO_PACKAGE","sheet","Expand blocks and resolve missing symbols before placement.");
        if(parts.Count==0)return Reject("EMPTY","sheet","Place components on the schematic first.");
        if(parts.Count>32 || original.Seats.Count>128)
            return Reject("PLAN_LIMIT","board","Plan at most 32 components and 128 occupied parts and wires at a time.");
        foreach(var (id,p) in original.Seats)
        {
            if(p.Model=="jumper")
            {
                if(parts.ContainsKey(id))return Reject("ID_CONFLICT",id,"A wire has the same ID as a component. Rename or remove it.");
                continue;
            }
            if(!parts.TryGetValue(id,out var symbol))
            {
                var candidates=parts.Where(pair=>!original.Seats.ContainsKey(pair.Key) && Compatible(pair.Value,p) &&
                    pair.Value.Value==p.Value).Select(pair=>pair.Key).ToArray();
                if(candidates.Length>1)
                    return Reject("AMBIGUOUS_MATCH",id,"Could match "+string.Join(", ",candidates.Take(4))+". Resolve part IDs before planning.");
                return Reject("BOARD_ONLY",id,"Keep this part by updating the schematic, or remove it from the board first.");
            }
            if(!Compatible(symbol,p))
                return Reject("PACKAGE_CONFLICT",id,"Different parts share this ID. Resolve the package or pin count first.");
            if(original.Locked.Contains(id) && Rated(p,symbol)!=p)
                return Reject("LOCK_CONFLICT",id,"Unlock "+id+" before changing its value, output or switch state.");
        }
        var inspection=Continuity.Inspect(circuit,network);
        if(inspection.Matches)return new(true,[],[],0,original);
        var bad=network.Issues.FirstOrDefault(i=>i.Code is "BYPASSED" or "OUTPUT_CONFLICT" or "SOURCE_SHORT" or "SOURCE_RETURN" or "MULTIPLE_SOURCES");
        if(bad!=null)return Reject(bad.Code,bad.Target,bad.Advice);
        // Prefer hand placement, then permit moving only unlocked obstacles.
        foreach(int pass in new[]{0,1,2})
        {
            var board=Placement.Blank(original.Breadboard);
            var groups=new Groups(Layout);
            foreach(var (id,p) in original.Seats.OrderByDescending(p=>original.Locked.Contains(p.Key)))
            {
                bool locked=original.Locked.Contains(id);
                if(!locked && (p.Model=="jumper" || pass==2))continue;
                var seat=p.Model=="jumper"?p:Rated(p,parts[id]);
                var trial=new Groups(groups);
                if(!trial.Assign(id,seat,network))
                {
                    if(locked)return Reject("LOCK_CONFLICT",id,"Locked contacts join different nets. Unlock "+id+" or the wire on its strip.");
                    continue;
                }
                board=board.Insert(id,seat);
                groups=trial;
            }
            board=board with {Locked=original.Locked};
            if(pass==0)
                foreach(var (id,p) in original.Seats.Where(p=>p.Value.Model=="jumper" && !original.Locked.Contains(p.Key)))
                    if(groups.Join(p.First,p.Second))board=board.Insert(id,p);
            var todo=parts.Where(p=>!board.Seats.ContainsKey(p.Key))
                .OrderByDescending(p=>p.Value.Stock()?.Pins.Length??0)
                .ThenByDescending(p=>p.Value.Shape is Shape.Supply or Shape.Step)
                .ThenBy(p=>p.Key,StringComparer.Ordinal).ToArray();
            int limit=original.Locked.Count==original.Seats.Count?Planner.Budget:pass==0?1536:pass==1?2688:Planner.Budget;
            Placement? Search(int index,Placement current,Groups map)
            {
                if(index==todo.Length)return Wire(current,map);
                var (id,s)=todo[index];
                foreach(var seat in Candidates(id,s,map,current))
                {
                    if(attempts>=limit)return null;
                    attempts++;
                    var branch=new Groups(map);
                    if(!branch.Assign(id,seat,network))continue;
                    Placement placed;
                    try{placed=current.Insert(id,seat);}
                    catch(DomainError){continue;}
                    var solved=Search(index+1,placed,branch);
                    if(solved!=null)return solved;
                }
                obstacle??=new("NO_FIT",id,"Clear nearby sockets or bodies, rotate "+id+" or make space across the center gap.");
                return null;
            }
            var target=Search(0,board,groups);
            if(target!=null)return Finish(target);
            if(original.Seats.Count==0 || original.Locked.Count==original.Seats.Count)break;
        }
        return new(false,[],[obstacle??new("NO_FIT","board","No route in the placement budget. Free a socket on each shared strip or move an unlocked part.")],attempts,null);
    }

    private static Seat Rated(Seat seat,Symbol s)=>seat.Value==null?seat:seat with
    {
        Value=s.Value,Supply=s.Supply,
        Package=seat.Package==null?null:seat.Package with {Pressed=s.Package!.Pressed}
    };

    private IEnumerable<Seat> Candidates(string id,Symbol s,Groups groups,Placement board)
    {
        string a=network.Nets[id+".1"],b=network.Nets[id+".2"];
        var used=board.Seats.Values.SelectMany(p=>p.Sockets()).ToHashSet();
        var available=Layout.Holes.Where(h=>!used.Contains(h.Id)).ToArray();
        double Cost(Hole h,string net)
        {
            var old=groups.Net(h.Id);
            if(old!=null)return old==net?0:10000;
            return 35+Math.Abs(h.X-12)*.35+Math.Abs(h.Z2+7)*.15;
        }
        if(s.Stock() is { } part)
        {
            // Fixed lead patterns are always constructed by the catalogue,
            // including PDIP pin numbering and the opposite row on rotation.
            var options=new List<(Seat Seat,double Score)>();
            foreach(var h in available.Where(h=>h.Id[0] is >= 'A' and <= 'J'))
            foreach(int turn in new[]{0,2,1,3})
            {
                if(used.Contains(h.Id) || part.AcrossGap && (turn%2!=0 || !part.FirstRows(turn).Contains(h.Id[0])))continue;
                var end=part.Offset(part.Pins.Length-1,turn);
                var extent=part.Offset(1,turn);
                if(Layout.At(h.X+extent.X,h.Z2+2*extent.Z)==null || Layout.At(h.X+end.X,h.Z2+2*end.Z)==null)continue;
                if(!part.AcrossGap && (turn%2!=0 && part.Model=="capacitor" ||
                    Layout==BoardMap.Compact && (h.Z2+2*extent.Z is < -11 or >11)))continue;
                Seat seat;
                try{seat=part.Place(h.Id,turn,s.Package!.Pressed);}
                catch(DomainError){continue;}
                var pins=seat.Sockets();
                if(pins.Any(used.Contains))continue;
                double score=0;
                for(int i=0;i<pins.Length;i++)score+=Cost(BoardMap.Get(pins[i]),network.Nets[id+"."+(i+1)]);
                if(score<10000)options.Add((seat,score+(turn==s.Package!.Turns?0:1)));
            }
            foreach(var x in options.OrderBy(x=>x.Score))yield return x.Seat;
            yield break;
        }
        bool supply=s.Shape is Shape.Supply or Shape.Step;
        double Priority(Hole h,string net,char rail)=>Cost(h,net)+(supply && h.Id[0]==rail?-20:0);
        var left=available.Where(h=>Cost(h,a)<10000).OrderBy(h=>Priority(h,a,'P')).Take(36).ToArray();
        var right=available.Where(h=>Cost(h,b)<10000).OrderBy(h=>Priority(h,b,'N')).Take(36).ToArray();
        var candidates=from x in left from y in right
            where x!=y && (a==b || groups.Root(x.Id)!=groups.Root(y.Id))
            let d=x.Distance(y)
            where supply || (s.Shape==Shape.Resistor?d is >=3 and <=11:d is >=1 and <=9)
            orderby Priority(x,a,'P')+Priority(y,b,'N')+Math.Abs(d-(supply?1:s.Shape==Shape.Resistor?4:2))
            select new Seat(x.Id,y.Id,s.Shape.ToString().ToLowerInvariant(),
                s.Supply!=null || independent || original.Seats.GetValueOrDefault(id)?.Value!=null?s.Value:null,Supply:s.Supply);
        foreach(var seat in candidates)yield return seat;
    }

    private Placement? Wire(Placement board,Groups groups)
    {
        var occupied=board.Seats.Values.SelectMany(p=>p.Sockets()).ToHashSet();
        var free=Layout.Points.Where(h=>!occupied.Contains(h.Id)).ToList();
        var previous=new Queue<string>(original.Seats.Where(p=>p.Value.Model=="jumper" && !board.Seats.ContainsKey(p.Key)).Select(p=>p.Key));
        int seq=1;
        foreach(string net in groups.Nets)
        {
            while(groups.Roots(net).Length>1)
            {
                var holes=free.Where(h=>groups.Net(h.Id)==net).ToArray();
                var count=holes.GroupBy(h=>groups.Root(h.Id)).ToDictionary(g=>g.Key,g=>g.Count());
                var roots=groups.Roots(net);
                // Do not use the last socket on both sides of a connection
                // until all remaining branches can reach the combined strip.
                var links=from a in holes from b in holes
                    where string.CompareOrdinal(a.Id,b.Id)<0 && groups.Root(a.Id)!=groups.Root(b.Id)
                    where roots.Length==2 || count[groups.Root(a.Id)]+count[groups.Root(b.Id)]>2
                    orderby a.Distance(b)
                    select (a,b);
                bool linked=false;
                foreach(var (a,b) in links)
                {
                    string id;
                    if(previous.Count>0)id=previous.Peek();
                    else
                    {
                        while(original.Seats.ContainsKey("J"+seq) || board.Seats.ContainsKey("J"+seq) ||
                            circuit.Drawing.Symbols.ContainsKey("J"+seq) || circuit.Drawing.Links.ContainsKey("J"+seq))seq++;
                        id="J"+seq;
                    }
                    try{board=board.Insert(id,new(a.Id,b.Id,"jumper",Color:original.Seats.GetValueOrDefault(id)?.Color));}
                    catch(DomainError){continue;}
                    if(previous.Count>0)previous.Dequeue();
                    groups.Join(a.Id,b.Id);
                    free.Remove(a);free.Remove(b);
                    linked=true;
                    break;
                }
                if(!linked)
                {
                    obstacle=new("NO_ROUTE",net,"Free a socket on "+string.Join(" and ",roots.Take(3))+" for a jumper.");
                    return null;
                }
            }
        }
        foreach(var (channel,net) in new[]{("A",network.A),("B",network.B),("C",network.C),("Ref",network.Reference)})
        {
            if(net==null)continue;
            string? at=original.Clips.GetValueOrDefault(channel);
            if(at==null || groups.Net(at)!=net)
                at=(free.FirstOrDefault(h=>groups.Net(h.Id)==net && !board.Clips.ContainsValue(h.Id))??
                    Layout.Points.FirstOrDefault(h=>groups.Net(h.Id)==net))?.Id;
            if(at==null){obstacle=new("PROBE_UNBOUND",channel,"Attach this probe to a device net.");return null;}
            board=board with {Clips=board.Clips.SetItem(channel,at)};
        }
        return board;
    }

    private Proposal Finish(Placement target)
    {
        var free=new List<Edit>();
        var install=new List<Edit>();
        foreach(var (id,p) in original.Seats)
        {
            var next=target.Seats.GetValueOrDefault(id);
            if(next==null || next.First!=p.First || next.Second!=p.Second || next.Package?.Turns!=p.Package?.Turns)
                free.Add(new(Change.Unseat,id));
        }
        foreach(var (id,p) in target.Seats)
        {
            var old=original.Seats.GetValueOrDefault(id);
            if(old==p)continue;
            bool retained=old!=null && !free.Any(e=>e.Target==id);
            if(p.Model=="jumper")install.Add(new(Change.Jumper,id,First:p.First,Second:p.Second,Color:p.Color));
            else if(p.Package is { } pkg)
            {
                if(!retained)install.Add(new(Change.MountPart,id,Definition:pkg.Number,Version:pkg.Version,First:p.First,Second:p.Stock()!.Rigid?null:p.Second,Turns:pkg.Turns));
                if(pkg.Pressed!=(retained && old!.Package!.Pressed))
                    install.Add(new(Change.Actuate,id,Text:pkg.Pressed?"press":"release"));
            }
            else if(p.Supply!=null || p.Value!=null)
                install.Add(new(Change.SyncPart,id,Member:"board",First:p.First,Second:p.Second));
            else install.Add(new(Change.Fit,id,First:p.First,Second:p.Second));
        }
        foreach(string name in new[]{"A","B","C","Ref"})
            if(original.Clips.GetValueOrDefault(name)!=target.Clips.GetValueOrDefault(name))
                install.Add(new(Change.Clip,name,First:target.Clips.GetValueOrDefault(name)));
        Edit[] edits=[..free,..install];
        if(edits.Length>128)return Reject("PLAN_LIMIT","board","Fit a few components by hand before planning the remaining changes.");
        try
        {
            var model=edits.Aggregate(circuit,(c,e)=>c.Apply(e));
            var check=Continuity.Inspect(model,network);
            var problem=check.Differences.FirstOrDefault(i=>!i.Code.StartsWith("INTENT_",StringComparison.Ordinal));
            if(problem!=null)return Reject(problem.Code,problem.Target,problem.Advice);
            if(!target.Seats.SequenceEqual(model.Board.Seats) || !target.Clips.SequenceEqual(model.Board.Clips))
                return Reject("POWER_CONTROL","board","Check the supply alarm and output limit before planning.");
            return new(true,edits,[],attempts,model.Board);
        }
        catch(DomainError ex){return Reject(ex.Code,"board",ex.Message);}
    }
}
