namespace Workshop.Core;

public sealed record ContactBinding(string Pin,string Socket,string Actual,string? Intended);
public sealed record Inspection(ContactBinding[] Contacts,Issue[] Differences,Network Actual,
    IReadOnlyDictionary<string,string>? EquivalentNets=null,bool HasDrawing=true)
{
    public bool Matches => HasDrawing && Differences.Length==0 && Actual.Issues.Length==0;
}

// No drawing edge participates in this union. Only metal strips and inserted
// jumpers and closed contacts join strips. Equivalent net assignments affect comparison only.
public static class Continuity
{
    internal static Func<string,string> StripMap(Placement board)
    {
        var edges=new Dictionary<string,string>(StringComparer.Ordinal);
        string Root(string strip)
        {
            while(edges.TryGetValue(strip,out var next))strip=next;
            return strip;
        }
        string Net(string socket)=>Root(board.Layout.Get(socket).Strip);
        void Join(string first,string second)
        {
            var a=Net(first);var b=Net(second);
            if(a==b)return;
            if(string.CompareOrdinal(a,b)>0)(a,b)=(b,a);
            edges[b]=a;
        }

        foreach(var piece in board.Seats.Values)
        {
            if(piece.Model=="jumper")Join(piece.First,piece.Second);
            if(piece.Stock()?.SingleDigit==true)
            {
                var sockets=piece.Sockets();
                Join(sockets[2],sockets[7]);
            }
            if(piece.Model!="switch")continue;
            var p=piece.Sockets();
            Join(p[0],p[1]);Join(p[2],p[3]);
            if(piece.Package!.Pressed)Join(p[0],p[2]);
        }

        return Net;
    }

    public static Inspection Inspect(Circuit c,Network? drawing=null)
    {
        var board=c.Board;
        bool hasDrawing=c.Drawing.Symbols.Count!=0;
        var Net=StripMap(board);
        drawing??=Network.Resolve(c);
        var reports=new List<Issue>();
        var errors=new List<Issue>();
        var pins=new List<ContactBinding>();
        var devices=new List<Device>();
        var nodes=new SortedDictionary<string,string>(StringComparer.Ordinal);
        ContactBinding Bind(string pin,string socket,string? intended)
        {
            string actual=Net(socket);
            nodes[pin]=actual;
            var contact=new ContactBinding(pin,socket,actual,intended);
            pins.Add(contact);
            return contact;
        }
        foreach(var (id,piece) in board.Seats)
        {
            if(piece.Model=="jumper")
            {
                Bind("wire/"+id+".1",piece.First,null);
                Bind("wire/"+id+".2",piece.Second,null);
                continue;
            }
            if(piece.Value!=null && hasDrawing)
            {
                var symbol=c.Drawing.Symbols.GetValueOrDefault(id);
                if(symbol==null || symbol.Shape.ToString().ToLowerInvariant()!=piece.Model)
                    reports.Add(new("BOARD_ONLY",id,"This part is on the board only. The build includes it."));
                else if(symbol.Value!=piece.Value || symbol.Supply!=piece.Supply ||
                    symbol.Package?.Number!=piece.Package?.Number || symbol.Package?.Version!=piece.Package?.Version ||
                    symbol.Package?.Pressed!=piece.Package?.Pressed)
                    reports.Add(new("VALUE_MISMATCH",id,"Check the board and drawing values, part variant or output state."));
            }
            if(piece.Value==null && Placement.Model(c.Drawing,id)!=piece.Model)
            {
                errors.Add(new("STALE_PART",id,"Unseat this part or restore its original drawing symbol."));
                continue;
            }
            if(piece.Stock() is { Rigid:true })
            {
                var sockets=piece.Sockets();
                for(int i=0;i<sockets.Length;i++)Bind(id+"."+(i+1),sockets[i],drawing.Nets.GetValueOrDefault(id+"."+(i+1)));
                continue;
            }
            var p1=Bind(id+".1",piece.First,drawing.Nets.GetValueOrDefault(id+".1"));
            var p2=Bind(id+".2",piece.Second,drawing.Nets.GetValueOrDefault(id+".2"));
            if(piece.Supply is { } supply)
            {
                if(supply.Enabled)devices.Add(new(id,"supply",p1.Actual,p2.Actual,supply.Volts,supply.Amps));
                continue;
            }
            if(p1.Actual==p2.Actual)
            {
                if(piece.Model=="step")errors.Add(new("SOURCE_SHORT",id,"Separate the two supply terminals before running."));
                else reports.Add(new("BYPASSED",id,"The leads are on the same conductive group."));
            }
            devices.Add(new(id,piece.Model,p1.Actual,p2.Actual,piece.Value??c.Drawing.Symbols[id].Value,Package:piece.Package));
        }
        foreach(var (id,s) in c.Drawing.Symbols)
        {
            if(s.Shape is Shape.Block or Shape.Missing)
                reports.Add(new("NO_PACKAGE",id,"This symbol has no supported physical package."));
            if((Placement.Model(s.Shape)!=null || s.Package!=null || s.Supply!=null) && !board.Seats.ContainsKey(id))
                reports.Add(new(s.Shape==Shape.Step?"MISSING_POWER":"UNPLACED",id,"Insert both leads of "+id+"."));
        }

        var expected=pins.Where(p=>p.Intended!=null).ToArray();
        Dictionary<string,string>? equivalent=null;
        if(reports.Count==0 && errors.Count==0 && drawing.Issues.Length==0 &&
           drawing.Devices.Length==devices.Count && expected.Length==2*devices.Count &&
           devices.All(d=>d.Model is "step" or "capacitor" or "resistor"))
        {
            var probes=new[]{("A",drawing.A),("B",drawing.B),("C",drawing.C),("Ref",drawing.Reference)}
                .Where(p=>p.Item2!=null && board.Clips.ContainsKey(p.Item1))
                .Select(p=>(Net(board.Clips[p.Item1]),p.Item2!)).ToArray();
            equivalent=WiringMatch.Align(drawing,devices,expected,probes);
        }
        if(equivalent==null && hasDrawing)ComparePins(drawing,devices,expected,reports);

        foreach(var (id,seat) in board.Seats)
            if(seat.Stock()?.Active==true)ActiveParts.Add(devices,nodes,id,seat.Package!);
        var (flow,ground,power)=Evaluate(devices,nodes,errors,
            board.Seats.Where(p=>p.Value.Supply!=null).Select(p=>(p.Key,p.Value.Supply!)).ToArray(),
            board.Seats.Where(p=>p.Value.Stock()?.StaticGate==true).Select(p=>(p.Key,p.Value.Stock()!)).ToArray(),reports);
        string? Probe(string name,string? intended)
        {
            if(!board.Clips.TryGetValue(name,out var socket))return null;
            var pin=Bind("clip/"+name,socket,intended);
            bool matches=equivalent!=null ? equivalent.GetValueOrDefault(pin.Actual)==intended :
                expected.Any(p=>p.Intended==intended && p.Actual==pin.Actual);
            // Generated probe-only islands have a label but no device pin
            // to compare. Preserve the probe partition even on an open board.
            if(!matches && intended!=null && c.Drawing.GeneratedVersion!=null &&
               !pins.Any(p=>p.Actual==pin.Actual && !p.Pin.Contains('/')) &&
               !drawing.Nets.Any(kv=>kv.Value==intended &&
                    c.Drawing.Symbols[kv.Key.Split('.')[0]].Shape is not (Shape.Label or Shape.Dot)))
                matches=pins.Where(p=>p.Pin.StartsWith("clip/",StringComparison.Ordinal))
                    .All(p=>(p.Actual==pin.Actual)==(p.Intended==intended));
            if(intended!=null && !matches)
                reports.Add(new("PROBE_MISMATCH",name,"The clip is away from the drawing's measurement net."));
            return pin.Actual;
        }
        var chA=Probe("A",drawing.A);var chB=Probe("B",drawing.B);var chC=Probe("C",drawing.C);var reference=Probe("Ref",drawing.Reference);
        if(hasDrawing)foreach(var issue in drawing.Issues)
            reports.Add(new("INTENT_"+issue.Code,issue.Target,issue.Advice));
        return new([..pins],[..reports],new Network(nodes,[..devices],[..errors],ground,chA,chB,reference,power){C=chC}.CheckProbes(flow),equivalent,hasDrawing);
    }

    // The sheet and the board build independent contact partitions. Only
    // the component models and operating-point checks are shared.
    internal static (PowerFlow? Flow,string? Ground,OutputReading[]? Power) Evaluate(
        List<Device> devices,SortedDictionary<string,string> nodes,List<Issue> errors,
        (string Id,BenchSupply Supply)[] supplies,(string Id,StockPart Part)[] chips,List<Issue>? observations=null)
    {
        foreach(var d in devices.Where(d=>d.Model=="layout"))
            errors.Add(new("LAYOUT_ONLY",d.Id,$"{d.Package!.Number} has a pin layout only. Remove it for electrical simulation."));
        devices.RemoveAll(d=>d.Model=="layout");
        var source=devices.Where(d=>d.Model is "step" or "supply").ToArray();
        var steps=source.Where(d=>d.Model=="step").ToArray();
        if(source.Length==0)
        {
            if(supplies.Length==0)errors.Add(new("MISSING_POWER","VIN","Add a supply or a step from Power."));
            else errors.Add(new("OUTPUT_OFF",supplies[0].Id,"Check alarms and enable a DC output in Power."));
        }
        if(steps.Length>1)errors.Add(new("MULTIPLE_SOURCES","VIN","Use one step stimulus. Add Extech units for independent DC rails."));
        string? ground=source.FirstOrDefault()?.B;
        if(source.Length>0)
        {
            foreach(var group in chips.GroupBy(chip=>source.FirstOrDefault(s=>s.A!=s.B &&
                nodes[chip.Id+"."+chip.Part.SupplyPin]==s.A && nodes[chip.Id+"."+chip.Part.ReturnPin]==s.B)))
            {
                if(group.Key==null)
                {
                    foreach(var chip in group)
                        observations?.Add(new("UNPOWERED",chip.Id, $"No supply across {chip.Part.SupplyPin} and {chip.Part.ReturnPin}. Outputs are undriven."));
                }
                else ResolveGates(group,nodes,group.Key,source,devices,errors,observations);
            }
        }
        PowerFlow? flow=null;
        OutputReading[]? power=null;
        var readouts=new List<OutputReading>();
        if(ground!=null && !errors.Any(i=>i.Code=="SOURCE_SHORT"))
        {
            try
            {
                ActiveParts.Bind(devices);
                flow=new PowerFlow(devices);
                // A spare, disconnected passive island has no absolute potential.
                // Keep its contacts for inspection but omit it from the physical solve.
                if(observations!=null)
                    devices.RemoveAll(d=>flow.Domain(d.A)==null && flow.Domain(d.B)==null);
                foreach(var d in devices)
                    if(flow.Domain(d.A)==null || flow.Domain(d.B)==null)
                        errors.Add(new("FLOATING",d.Id,"A lead has no DC return. Inspect occupied strips."));
                    else if(flow.Domain(d.A)!=flow.Domain(d.B))
                        errors.Add(new("ISOLATED_RETURN",d.Id,"Connect the circuit returns before coupling these islands."));
                if(supplies.Length!=0)
                {
                    var point=flow.Solve();
                    readouts.AddRange(flow.Read(point));
                    foreach(var (id,part) in chips)
                    {
                        var rail=source.FirstOrDefault(d=>d.A==nodes[id+"."+part.SupplyPin] && d.B==nodes[id+"."+part.ReturnPin]);
                        if(rail!=null && flow.Voltage(point,rail)<part.MinVolts-1e-8)
                            errors.Add(new("CHIP_POWER",id,$"Under load the supply falls below {part.MinVolts} V."));
                    }
                }
            }
            catch(DomainError ex){errors.Add(new(ex.Code,string.Join(", ",source.Select(v=>v.Id)),ex.Message));}
        }
        if(supplies.Length!=0)
        {
            power=supplies.Select(pair=>readouts.FirstOrDefault(r=>r.Id==pair.Id)??
                new OutputReading(pair.Id,pair.Supply.Alarm?"ALM":pair.Supply.Enabled?"FAULT":"OFF",0,0)).ToArray();
        }
        return (flow,ground,power);
    }

    // Inputs must have a known rail or gate driver. Resolve cascaded combinational
    // stages in dependency order. Model each driven output with a finite resistance.
    private static void ResolveGates(IEnumerable<(string Id,StockPart Part)> group,SortedDictionary<string,string> pins,Device supply,Device[] sources,
        List<Device> devices,List<Issue> errors,List<Issue>? observations)
    {
        var rails=new Dictionary<string,bool>{{supply.A,true},{supply.B,false}};
        var drivers=new HashSet<string>(sources.SelectMany(s=>new[]{s.A,s.B}));
        var resolved=new HashSet<string>();
        var chips=group.ToArray();
        foreach(var (id,p) in chips)
            if((double)supply.Value<p.MinVolts || (double)supply.Value>p.LogicMax)
            {
                errors.Add(new("CHIP_POWER",id,$"{p.Number} needs {p.MinVolts}–{p.LogicMax} V across pins {p.SupplyPin} and {p.ReturnPin}."));
                return;
            }

        // A driven pin is emitted once, even for a multi-stage path through
        // the same package. A disabled tri-state output claims no net.
        int count;
        var unresolved=new HashSet<string>();
        do
        {
            count=resolved.Count;
            unresolved.Clear();
            foreach(var (id,p) in chips)
            {
                string Pin(int n)=>pins[id+"."+n];
                string code=GateMap.Code(p);
                GateMap.Evaluate(code,n=>rails.TryGetValue(Pin(n),out bool bit)?bit:null,(n,value)=>
                {
                    string key=id+"."+n;
                    if(!value.HasValue){unresolved.Add(id);return;}
                    if(!resolved.Add(key) || GateMap.Open(code) && value.Value)return;
                    var output=Pin(n);
                    if(!drivers.Add(output))
                    {
                        errors.Add(new("OUTPUT_CONFLICT",key,"Separate outputs from other drivers and supply rails."));
                        return;
                    }
                    rails[output]=value.Value;
                    devices.Add(new(key,"resistor",output,value.Value?supply.A:supply.B,p.OutputOhms));
                });
            }
        } while(resolved.Count!=count);
        foreach(string id in unresolved)
            observations?.Add(new("LOGIC_INPUT",id,"Unknown input level. Unresolved outputs are undriven."));
    }

    private static void ComparePins(Network drawing,List<Device> devices,ContactBinding[] expected,List<Issue> reports)
    {
        var wantedSupply=drawing.Devices.FirstOrDefault(d=>d.Model=="step");
        foreach(var group in expected.GroupBy(p=>p.Intended))
        {
            if(group.Select(p=>p.Actual).Distinct().Count()<2)continue;
            string targets=string.Join(", ",group.Select(p=>p.Pin+" @ "+p.Socket));
            reports.Add(new("OPEN",group.Key!,"Separated contacts: "+targets));
            if(wantedSupply!=null && (group.Key==wantedSupply.A || group.Key==wantedSupply.B))
                reports.Add(new("MISSING_POWER",group.Key!,"Check the source leads and jumpers between rails."));
        }
        foreach(var group in expected.GroupBy(p=>p.Actual))
            if(group.Select(p=>p.Intended).Distinct().Count()>1)
                reports.Add(new("SHORT",group.Key,"Separate "+string.Join(", ",group.Select(p=>p.Pin+" @ "+p.Socket))));
        foreach(var device in devices)
        {
            var a=expected.FirstOrDefault(p=>p.Pin==device.Id+".1");
            var b=expected.FirstOrDefault(p=>p.Pin==device.Id+".2");
            if(a==null || b==null)continue;
            bool Other(ContactBinding pin,ContactBinding opposite) =>
                expected.Any(p=>p!=opposite && p.Intended==opposite.Intended && p.Actual==pin.Actual);
            if(device.Model!="resistor" && a.Actual!=b.Actual && a.Intended!=b.Intended && Other(a,b) && Other(b,a))
                reports.Add(new("SWAPPED_PINS",device.Id,"The contacts match the opposite terminal assignments."));
        }
    }
}
