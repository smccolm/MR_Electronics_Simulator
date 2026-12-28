namespace Workshop.Core;

public sealed record TimerPins(string Trigger,string Threshold,string Control,string Discharge,
    double Minimum,double Maximum,double Drop,double SourceOhms,double SinkOhms);
public sealed record Device(string Id,string Model,string A,string B,decimal Value,decimal? Limit=null,PackagePin? Package=null)
{
    public ClockBus? Bus {get;init;}
    public TimerPins? Timer {get;init;}
    public GainStage? Stage {get;init;}
    public ControlPins? Control {get;init;}
    public Junction? Curve {get;init;}
    public Junction Law()=>Curve??(Package==null?null:PartCatalogue.Resolve(Package.Number,Package.Version).Curve)??Junction.Standard;
}
public sealed record Issue(string Code,string Target,string Advice);
public sealed record Network(SortedDictionary<string,string> Nets,Device[] Devices,Issue[] Issues,
    string? Ground,string? A,string? B,string? Reference,OutputReading[]? Power=null,string[]? Rated=null)
{
    public string? C {get;init;}
    public Issue[] ProbeIssues {get;init;}=[];
    public static IEnumerable<string> Channels => ["A","B","C"];
    public string? Signal(string channel)=>ProbeIssues.Any(i=>i.Target==channel)?null:
        channel switch {"A"=>A,"B"=>B,"C"=>C,_=>null};

    // Keep the original nets for wiring comparisons. Only driven clips in the
    // reference domain can be sampled. A bad signal never masks a good one.
    internal Network CheckProbes(PowerFlow? flow)
    {
        bool Floating(string net)=>flow!=null?flow.Domain(net)==null:
            !Devices.Any(d=>d.A==net || d.B==net);
        var errors=Issues.ToList();
        var warnings=ProbeIssues.ToList();
        if(Reference==null)errors.Add(new("PROBE_UNBOUND","Ref","Connect the shared reference."));
        else if(Floating(Reference))errors.Add(new("PROBE_FLOATING","Ref","Move the reference to a driven return."));
        int valid=0;
        foreach(string name in Channels)
        {
            if(Signal(name) is not {} net)continue;
            if(Floating(net))warnings.Add(new("PROBE_FLOATING",name,"No signal. This strip has no DC reference."));
            else if(flow?.Domain(Reference) is {} common && flow.Domain(net)!=common)
                warnings.Add(new("ISOLATED_PROBE",name,"Probe and reference need the same return path."));
            else valid++;
        }
        if(valid==0)
        {
            if(warnings.Count==0)errors.Add(new("PROBE_UNBOUND","A/B/C","Connect at least one signal clip."));
            else {errors.AddRange(warnings);warnings.Clear();}
        }
        return this with {Issues=[..errors],ProbeIssues=[..warnings]};
    }

    // Deterministic representatives for each connected component. Nothing in
    // this pass uses coordinate coincidence or a projected screen position.
    public static Network Resolve(Circuit circuit)
    {
        var sheet=circuit.Drawing;
        var parent=sheet.Pins(circuit.Library).Keys.ToDictionary(p=>p,p=>p,StringComparer.Ordinal);
        var degree=parent.Keys.ToDictionary(p=>p,_=>0);
        var issues=new List<Issue>();
        string Root(string a)
        {
            while(parent[a]!=a) { parent[a]=parent[parent[a]]; a=parent[a]; }
            return a;
        }
        void Join(string a,string b)
        {
            string x=Root(a),y=Root(b);
            if (string.CompareOrdinal(x,y)>0) (x,y)=(y,x);
            parent[y]=x;
        }
        foreach(var link in sheet.Links.Values)
        {
            Join(link.A,link.B);
            degree[link.A]++; degree[link.B]++;
        }
        var names=new Dictionary<string,string>(StringComparer.Ordinal);
        var devices=new List<Device>();
        void Named(string name,string pin)
        {
            if (names.TryGetValue(name,out var other)) Join(pin,other);
            else names[name]=pin;
        }
        void Model(string id,string model,string a,string b,decimal value)
        {
            switch(model)
            {
                case "jumper": Join(a,b); break;
                case "resistor": case "capacitor": case "step": case "diode":
                    devices.Add(new(id,model,a,b,value)); break;
                default: issues.Add(new("MODEL_MISSING",id,"Replace this part with a supported electrical model.")); break;
            }
        }
        foreach(var (id,s) in sheet.Symbols)
        {
            string pin=id+".1";
            switch(s.Shape)
            {
                case Shape.Ground: Named("$0",pin); break;
                case Shape.Label: Named(s.Name!,pin); break;
                case Shape.Bus:
                    for(int i=0;i<s.Width;i++) Named(s.Name+i,id+"."+i);
                    break;
                case Shape.Dot: break;
                case Shape.Display:
                    if(s.Stock()!.SingleDigit)Join(id+".3",id+".8");
                    break;
                case Shape.Switch:
                    Join(pin,id+".2");Join(id+".3",id+".4");
                    if(s.Package!.Pressed)Join(pin,id+".3");
                    break;
                case Shape.Bjt: case Shape.Mosfet: case Shape.Regulator: case Shape.Driver: case Shape.Logic: case Shape.Comparator: case Shape.Sequence: case Shape.Layout: case Shape.Timer: case Shape.Opamp: case Shape.Opto: case Shape.Slot: case Shape.Scr:
                case Shape.And: case Shape.Or: case Shape.Xor: case Shape.Nand:break;
                case Shape.Supply:
                    if(s.Supply!.Enabled)devices.Add(new(id,"supply",pin,id+".2",s.Value,s.Supply.Amps));
                    break;
                case Shape.Block:
                    var def=circuit.Library[s.Name!];
                    var boundary=def.Ports.ToDictionary(e=>e.Value,e=>id+"."+e.Key);
                    foreach(var member in def.Members.Values)
                    {
                        var pins=member.Pins.Select(p=>{
                            string local=id+"/"+p.Id;
                            parent[local]=local;
                            if (boundary.TryGetValue(p.Net,out var port)) Join(local,port);
                            else Named(id+"/"+p.Net,local);
                            return local;
                        }).ToArray();
                        Model(id+"/"+member.Id,member.Model,pins[0],pins[^1],member.Value);
                    }
                    break;
                default: Model(id,s.Shape.ToString().ToLowerInvariant(),pin,id+".2",s.Value); break;
            }
        }
        var nets=new SortedDictionary<string,string>(StringComparer.Ordinal);
        foreach(var pin in parent.Keys.ToArray()) nets.Add(pin,Root(pin));
        foreach(var (pin,count) in degree.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var type=sheet.Symbols[pin.Split('.')[0]].Shape;
            if(type==Shape.Bus || type==Shape.Display ||
               type==Shape.Sequence && sheet.Symbols[pin.Split('.')[0]].Stock()?.Group=="Displays")continue;
            if (count==0 || (type==Shape.Dot && count<2))
                issues.Add(new("DANGLING",pin,"Wire this end or remove the unused item."));
        }
        var unbound=new List<Issue>();
        string? Probe(string? pin,string channel)
        {
            if (pin!=null && nets.TryGetValue(pin,out var net)) return net;
            if(pin!=null && channel!="Ref")unbound.Add(new("PROBE_UNBOUND",channel,"Missing "+pin+". Click a connected terminal."));
            return null;
        }
        var ground=names.TryGetValue("$0",out var zero)?nets[zero]:null;
        if (ground==null) issues.Insert(0,new("GROUND_MISSING","GND","Place ground and connect the source return."));
        var packages=sheet.Symbols.Where(p=>p.Value.Package!=null).Select(p=>p.Key).ToArray();
        var rated=packages.Length==0?null:packages;
        var elements=devices.Select(d=>d with {A=nets[d.A],B=nets[d.B],Package=sheet.Symbols.GetValueOrDefault(d.Id)?.Package}).ToArray();
        if(sheet.Symbols.Values.Any(s=>s.Supply!=null || s.Stock()?.Active==true || s.Shape is Shape.Logic or Shape.Nand or Shape.And or Shape.Or or Shape.Xor or Shape.Switch or Shape.Diode))
        {
            var all=elements.ToList();
            foreach(var (id,symbol) in sheet.Symbols)
                if(symbol.Stock()?.Active==true)ActiveParts.Add(all,nets,id,symbol.Package!);
            var (flow,_,readings)=Continuity.Evaluate(all,nets,issues,
                sheet.Symbols.Where(p=>p.Value.Supply!=null).Select(p=>(p.Key,p.Value.Supply!)).ToArray(),
                sheet.Symbols.Where(p=>p.Value.Stock()?.StaticGate==true).Select(p=>(p.Key,p.Value.Stock()!)).ToArray(),
                // A generated sheet preserves the physical board's unpowered spares.
                // They remain in the drawing and pin map, outside the active solve.
                observations:sheet.GeneratedVersion!=null?[]:null);
            var aa=Probe(sheet.ChannelA,"A");var bb=Probe(sheet.ChannelB,"B");var rr=Probe(sheet.Reference,"Ref");
            var cc=Probe(sheet.ChannelC,"C");
            if(flow!=null && ground!=null && flow.Domain(ground)==null)
                issues.Add(new("FLOATING","GND","Connect ground to a powered net."));
            return new Network(nets,[..all],[..issues],ground,aa,bb,rr,readings,rated){C=cc,ProbeIssues=[..unbound]}.CheckProbes(flow);
        }
        var sources=elements.Where(d=>d.Model=="step").ToArray();
        if (sources.Length!=1) issues.Add(new("SOURCE_COUNT","VIN","Use exactly one step source."));
        else if (ground!=null && sources[0].B!=ground)
            issues.Add(new("SOURCE_RETURN",sources[0].Id+".2","Connect the negative terminal to ground."));
        foreach(var d in elements)
            if(d.A==d.B) issues.Add(new("BYPASSED",d.Id,"Both pins share a net. Check the junctions."));
        if (ground!=null)
        {
            var reachable=new HashSet<string>{ground};
            bool changed;
            do
            {
                changed=false;
                foreach(var d in elements.Where(d=>d.Model!="capacitor"))
                    if (reachable.Contains(d.A) || reachable.Contains(d.B))
                        changed |= reachable.Add(d.A) | reachable.Add(d.B);
            } while(changed);
            if(sheet.GeneratedVersion!=null && sources.Length==1)
                elements=elements.Where(d=>reachable.Contains(d.A) || reachable.Contains(d.B)).ToArray();
            foreach(var d in elements.Where(d=>!reachable.Contains(d.A)||!reachable.Contains(d.B)))
                issues.Add(new("FLOATING",d.Id,"Give each node a DC path to the source or ground."));
        }
        var a=Probe(sheet.ChannelA,"A");
        var b=Probe(sheet.ChannelB,"B");
        var reference=Probe(sheet.Reference,"Ref");
        var chC=Probe(sheet.ChannelC,"C");
        return new Network(nets,elements,issues.ToArray(),ground,a,b,reference,Rated:rated){C=chC,ProbeIssues=[..unbound]}.CheckProbes(null);
    }
}
