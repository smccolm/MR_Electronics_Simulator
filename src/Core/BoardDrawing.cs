namespace Workshop.Core;

public sealed record WirePath(string Id,string First,string Second,string Color);
public sealed record NetPath(string Name,string Actual,string Anchor,string[] Strips,
    ContactBinding[] Contacts,WirePath[] Jumpers,string[] Probes);
public sealed record DrawingDraft(Sheet Sheet,Network Network,NetPath[] Paths,Issue[] Changes,
    Issue[] Warnings,Edit? Edit);

// Generator v1 is replayed at the journal revision that produced it. Do not
// infer connections from poses or use intended nets to complete a broken build.
public sealed class BoardDrawing
{
    private readonly Circuit circuit;
    private readonly Inspection report;
    private readonly Dictionary<string,Symbol> parts=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> names=new(StringComparer.Ordinal),anchors=new(StringComparer.Ordinal);
    private readonly HashSet<string> reserved;
    private readonly List<Issue> warnings=[];
    private readonly string? ground,input;
    private Sheet sheet;
    private int serial;

    private BoardDrawing(Circuit c)
    {
        if(c.Board.Seats.Count==0)throw new DomainError("EMPTY_BOARD","Place a component or jumper first.");
        circuit=c;
        report=Continuity.Inspect(c);
        reserved=c.Board.Seats.Keys.ToHashSet(StringComparer.Ordinal);
        sheet=Sheet.Empty with {GeneratedVersion=1,Prediction=c.Drawing.Prediction,Explanation=c.Drawing.Explanation};
        foreach(var (id,seat) in c.Board.Seats)
        {
            if(seat.Model=="jumper")continue;
            if(!report.Actual.Nets.ContainsKey(id+".1"))throw new DomainError("STALE_PART",id+" needs its original rating.");
            decimal value=seat.Value??c.Drawing.Symbols[id].Value;
            string unit=seat.Model switch{"resistor"=>"ohm","capacitor"=>"uF","bjt" or "mosfet" or "driver" or "regulator" or "logic" or "comparator" or "sequence" or "display" or "layout" or "timer" or "opamp" or "opto" or "slot" or "scr" or "nand" or "and" or "or" or "xor" or "switch"=>"",_=>"V"};
            var shape=Enum.Parse<Shape>(seat.Model,true);
            parts.Add(id,new(shape,default,Value:value,Unit:unit,Package:seat.Package,Supply:seat.Supply));
        }
        var source=report.Actual.Devices.FirstOrDefault(d=>d.Model=="step")??
            report.Actual.Devices.FirstOrDefault(d=>d.Model=="supply");
        ground=source?.B;
        input=source?.A;
        int index=0;
        foreach(string net in report.Contacts.Select(p=>p.Actual).Distinct().Order(StringComparer.Ordinal))
            names.Add(net,net==ground?"GND":net==input?"VIN":net==report.Actual.B?"OUT":"N"+(++index));
    }

    public static DrawingDraft Preview(Circuit c)=>new BoardDrawing(c).Build();

    public static Circuit Apply(Circuit c,Edit edit)
    {
        if(edit.Target!="sheet" || edit.Version!=1)throw new DomainError("GENERATOR_VERSION");
        if(edit.Member!=(c.Drawing.Symbols.Count==0?"create":"replace"))throw new DomainError("DRAWING_CONFLICT");
        if(c.Drawing.Locked.Count!=0)throw new DomainError("LOCKED",c.Drawing.Locked.First());
        var draft=Preview(c);
        return c with {Drawing=draft.Sheet};
    }

    private string Next(string prefix)
    {
        string id;
        do{id=prefix+(++serial);}while(!reserved.Add(id));
        return id;
    }

    private void Place(string id,Symbol s)=>sheet=sheet.Apply(new(Change.Draw,id,Symbol:s),circuit.Library);
    private string Joint(int x,int y)
    {
        var id=Next("Junction");
        Place(id,new(Shape.Dot,new(x,y)));
        return id+".1";
    }
    private void Route(string a,string b)=>sheet=sheet.Apply(new(Change.Route,Next("W"),Link:new(a,b)),circuit.Library);
    private string Net(string id,int pin)=>report.Actual.Nets[id+"."+pin];
    private string Label(string net,int x,int y,bool left=false)
    {
        var id=Next("Net");
        Place(id,net==ground?new(Shape.Ground,new(x,y)):new(Shape.Label,new(x,y),Mirror:left,Name:names[net]));
        anchors.TryAdd(net,id+".1");
        return id+".1";
    }

    // Recognize a path of series devices with optional parallel shunts at
    // every stage. Discover its order electrically, including reversed parts.
    private bool Ladder()
    {
        if(ground==null || input==null || ground==input || parts.Values.Any(s=>s.Stock()?.Rigid==true || s.Shape is Shape.Nand or Shape.And or Shape.Or or Shape.Xor or Shape.Switch) ||
            parts.Values.Count(s=>s.Shape is Shape.Supply or Shape.Step)!=1)return false;
        var source=parts.Single(p=>p.Value.Shape is Shape.Supply or Shape.Step).Key;
        var remaining=parts.Keys.Where(id=>id!=source).ToList();
        bool Touches(string id,string net)=>Net(id,1)==net || Net(id,2)==net;
        if(remaining.Any(id=>Net(id,1)==Net(id,2)))return false;
        var chain=new List<(string Net,string[] Branches,string? Next)>();
        var seen=new HashSet<string>();
        string stage=input;
        while(seen.Add(stage))
        {
            var branches=remaining.Where(id=>Touches(id,stage) && Touches(id,ground)).ToArray();
            foreach(string id in branches)remaining.Remove(id);
            var series=remaining.Where(id=>Touches(id,stage)).ToArray();
            if(series.Length>1)return false;
            chain.Add((stage,branches,series.FirstOrDefault()));
            if(series.Length==0)break;
            string next=series[0];
            remaining.Remove(next);
            stage=Net(next,1)==stage?Net(next,2):Net(next,1);
            if(seen.Contains(stage))return false;
        }
        if(remaining.Count!=0)return false;

        // Explicit T junctions. The bottom return is a single continuous bus.
        int x=0;
        string? bottom=null,entry=null;
        foreach(var (net,branches,series) in chain)
        {
            string? prior=null;
            string[] columns=net==input?[source,..branches]:branches;
            for(int i=0;i<Math.Max(1,columns.Length);i++)
            {
                if(i>0)x+=10;
                string top=Joint(x,-6);
                if(i==0)
                {
                    Route(Label(net,x,-9),top);
                    if(entry!=null)Route(entry,top);
                }
                if(prior!=null)Route(prior,top);
                prior=top;
                if(i>=columns.Length)continue;
                string id=columns[i];
                bool first=Net(id,1)==net;
                Place(id,parts[id] with {At=new(x,0),Turns=first?1:3});
                Route(top,id+(first?".1":".2"));
                string ret=Joint(x,6);
                Route(id+(first?".2":".1"),ret);
                if(bottom==null)Route(ret,Label(ground,x,8));
                else Route(bottom,ret);
                bottom=ret;
            }
            if(series==null)break;
            bool forward=Net(series,1)==net;
            Place(series,parts[series] with {At=new(x+6,-6),Turns=forward?0:2});
            Route(prior!,series+(forward?".1":".2"));
            entry=series+(forward?".2":".1");
            x+=12;
        }
        return true;
    }

    // Non-ladder circuits use matching named wire ends. This keeps multi-pin
    // packages readable and avoids routing a wire through another symbol.
    private void LabelledParts()
    {
        int x=0,y=0,rowHeight=0;
        int columns=Math.Clamp((int)Math.Ceiling(Math.Sqrt(parts.Count)),1,4);
        foreach(var (id,s) in parts.OrderByDescending(p=>p.Value.Shape is Shape.Step or Shape.Supply)
            .ThenByDescending(p=>p.Value.Stock()?.Pins.Length??2))
        {
            int count=s.Stock()?.Pins.Length??2;
            if(x>=columns*23){y+=rowHeight+8;rowHeight=0;x=0;}
            rowHeight=Math.Max(rowHeight,count==3?7:count);
            var sym=s with {At=new(x,y+count/2)};
            Place(id,sym);
            var pins=sym.Pins(id,circuit.Library);
            for(int i=1;i<=count;i++)
            {
                string pin=id+"."+i,net=Net(id,i);
                var pos=pins[pin];
                bool left=pos.X<x;
                Route(pin,Label(net,pos.X+(left?-3:3),pos.Y,left));
            }
            x+=23;
        }
    }

    private DrawingDraft Build()
    {
        if(!Ladder())LabelledParts();
        int orphanY=sheet.Symbols.Values.Select(s=>s.At.Y).DefaultIfEmpty(0).Max()+12;
        var paths=new List<NetPath>();
        foreach(var (net,name) in names)
        {
            var contacts=report.Contacts.Where(p=>p.Actual==net).ToArray();
            var leads=contacts.Where(p=>!p.Pin.Contains('/')).ToArray();
            if(!anchors.ContainsKey(net))
            {
                Label(net,0,orphanY);
                orphanY+=5;
            }
            var jumpers=contacts.Where(p=>p.Pin.StartsWith("wire/",StringComparison.Ordinal) && p.Pin.EndsWith(".1",StringComparison.Ordinal))
                .Select(p=>{
                    string id=p.Pin[5..^2];var wire=circuit.Board.Seats[id];
                    return new WirePath(id,wire.First,wire.Second,wire.Color??Seat.Orange);
                }).ToArray();
            var strips=contacts.Select(p=>BoardMap.Get(p.Socket).Strip).Distinct().Order(StringComparer.Ordinal).ToArray();
            var probes=contacts.Where(p=>p.Pin.StartsWith("clip/",StringComparison.Ordinal)).Select(p=>p.Pin[5..]).ToArray();
            paths.Add(new(name,net,anchors[net],strips,contacts,jumpers,probes));
            if(leads.Length==0)warnings.Add(new("ISOLATED_NET",name,"No device on "+string.Join(", ",strips)+"."));
            if(leads.Length==1)warnings.Add(new("OPEN_PIN",leads[0].Pin,"Only one device lead on "+name+" at "+leads[0].Socket+"."));
            foreach(string channel in probes)
            {
                string socket=circuit.Board.Clips[channel];
                string pin=leads.FirstOrDefault(p=>p.Socket==socket)?.Pin??
                    leads.FirstOrDefault(p=>p.Pin.EndsWith(".1",StringComparison.Ordinal))?.Pin??
                    leads.FirstOrDefault()?.Pin??anchors[net];
                sheet=sheet.Apply(new(Change.Probe,channel,Member:pin),circuit.Library);
            }
        }
        var network=Network.Resolve(circuit with {Drawing=sheet});
        // Validate the bijection for every lead and clip, even on islands
        // where simulation would be impossible or probes are still missing.
        var used=new HashSet<string>();
        foreach(var path in paths)
        {
            string drawn=network.Nets[path.Anchor];
            if(!used.Add(drawn) || path.Contacts.Any(p=>!p.Pin.Contains('/') && network.Nets[p.Pin]!=drawn) ||
                path.Probes.Any(ch=>(ch=="A"?network.A:ch=="B"?network.B:ch=="C"?network.C:network.Reference)!=drawn))
                throw new DomainError("GENERATED_NET_MISMATCH",path.Name);
        }
        var changes=new List<Issue>();
        if(report.HasDrawing)
        {
            changes.AddRange(report.Differences);
            foreach(var (name,old) in new[]{("A",circuit.Drawing.ChannelA),("B",circuit.Drawing.ChannelB),("C",circuit.Drawing.ChannelC),("Ref",circuit.Drawing.Reference)})
                if(old!=null && !circuit.Board.Clips.ContainsKey(name))changes.Add(new("PROBE_REMOVED",name,"No clip for "+old+"."));
                else if(old==null && circuit.Board.Clips.TryGetValue(name,out var location))
                    changes.Add(new("PROBE_ADDED",name,"New clip on "+location+"."));
            foreach(char rail in "PNQS")
            {
                var left=paths.Find(p=>p.Strips.Contains(rail+"L"));
                var right=paths.Find(p=>p.Strips.Contains(rail+"R"));
                if(left==null || right==null || left==right)continue;
                if(left.Contacts.Any(a=>a.Intended!=null && right.Contacts.Any(b=>b.Intended==a.Intended)))
                    changes.Insert(0,new("RAIL_BREAK",rail.ToString(),$"{rail}15 and {rail}16 are separate. Check {left.Name} and {right.Name}."));
            }
        }
        warnings.AddRange(report.Actual.Issues);
        if(circuit.Drawing.Locked.Count!=0)warnings.Insert(0,new("LOCKED",circuit.Drawing.Locked.First(),"Unlock the drawing before replacing it."));
        return new(sheet,network,[..paths],[..changes],[..warnings],circuit.Drawing.Locked.Count==0?
            new(Change.Generate,"sheet",Member:report.HasDrawing?"replace":"create"):null);
    }
}
