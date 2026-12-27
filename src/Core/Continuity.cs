namespace Workshop.Core;

public sealed record ContactBinding(string Pin,string Socket,string Actual,string? Intended);
public sealed record Inspection(ContactBinding[] Contacts,Issue[] Differences,Network Actual,
    IReadOnlyDictionary<string,string>? EquivalentNets=null,bool HasDrawing=true)
{
    public bool Matches => HasDrawing && Differences.Length==0 && Actual.Issues.Length==0;
}

// No drawing edge participates in this union. Only metal strips and inserted
// jumpers close circuits. Equivalent net assignments affect comparison only.
public static class Continuity
{
    public static Inspection Inspect(Circuit c,Network? drawing=null)
    {
        var board=c.Board;
        bool hasDrawing=c.Drawing.Symbols.Count!=0;
        var edges=new Dictionary<string,string>(StringComparer.Ordinal);
        string Root(string strip)
        {
            while(edges.TryGetValue(strip,out var next))strip=next;
            return strip;
        }
        string Net(string socket)=>Root(BoardMap.Get(socket).Strip);
        foreach(var piece in board.Seats.Values.Where(p=>p.Model=="jumper"))
        {
            var a=Net(piece.First);var b=Net(piece.Second);
            if(a==b)continue;
            if(string.CompareOrdinal(a,b)>0)(a,b)=(b,a);
            edges[b]=a;
        }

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
                reports.Add(new("BOARD_ONLY",id,"This part is on the board only. The build includes it."));
            if(piece.Value==null && Placement.Model(c.Drawing,id)!=piece.Model)
            {
                errors.Add(new("STALE_PART",id,"Unseat this part or restore its original drawing symbol."));
                continue;
            }
            var p1=Bind(id+".1",piece.First,drawing.Nets.GetValueOrDefault(id+".1"));
            var p2=Bind(id+".2",piece.Second,drawing.Nets.GetValueOrDefault(id+".2"));
            if(p1.Actual==p2.Actual)
            {
                if(piece.Model=="step")errors.Add(new("SOURCE_SHORT",id,"Separate the two supply terminals before running."));
                else reports.Add(new("BYPASSED",id,"The leads are on the same conductive group."));
            }
            devices.Add(new(id,piece.Model,p1.Actual,p2.Actual,piece.Value??c.Drawing.Symbols[id].Value));
        }
        foreach(var (id,s) in c.Drawing.Symbols)
        {
            if(s.Shape is Shape.Block or Shape.Missing)
                reports.Add(new("NO_PACKAGE",id,"This symbol has no supported physical package."));
            if(Placement.Model(s.Shape)!=null && !board.Seats.ContainsKey(id))
                reports.Add(new(s.Shape==Shape.Step?"MISSING_POWER":"UNPLACED",id,"Insert both leads of "+id+"."));
        }

        var expected=pins.Where(p=>p.Intended!=null).ToArray();
        Dictionary<string,string>? equivalent=null;
        if(reports.Count==0 && errors.Count==0 && drawing.Issues.Length==0 &&
           drawing.Devices.Length==devices.Count && expected.Length==2*devices.Count)
        {
            var probes=new[]{("A",drawing.A),("B",drawing.B),("Ref",drawing.Reference)}
                .Where(p=>p.Item2!=null && board.Clips.ContainsKey(p.Item1))
                .Select(p=>(Net(board.Clips[p.Item1]),p.Item2!)).ToArray();
            equivalent=WiringMatch.Align(drawing,devices,expected,probes);
        }
        if(equivalent==null && hasDrawing)ComparePins(drawing,devices,expected,reports);

        var source=devices.Where(d=>d.Model=="step").ToArray();
        if(source.Length==0)errors.Add(new("MISSING_POWER","VIN","Install a step source from Power."));
        if(source.Length>1)errors.Add(new("MULTIPLE_SOURCES","VIN","The RC solver supports one supply. Remove extra sources."));
        string? ground=source.FirstOrDefault()?.B;
        var live=new HashSet<string>();
        if(ground!=null)
        {
            live.Add(ground);
            bool changed;
            do
            {
                changed=false;
                foreach(var d in devices.Where(d=>d.Model!="capacitor"))
                    if(live.Contains(d.A)||live.Contains(d.B))changed |= live.Add(d.A) | live.Add(d.B);
            }while(changed);
            foreach(var d in devices)
                if(!live.Contains(d.A)||!live.Contains(d.B))
                    errors.Add(new("FLOATING",d.Id,"A lead has no DC return. Inspect occupied strips."));
        }
        string? Probe(string name,string? intended)
        {
            if(!board.Clips.TryGetValue(name,out var socket))
            {
                errors.Add(new("PROBE_UNBOUND",name,"Clip "+name+" to a socket on the build."));
                return null;
            }
            var pin=Bind("clip/"+name,socket,intended);
            if(!live.Contains(pin.Actual))errors.Add(new("PROBE_FLOATING",name,"Move the clip onto a connected strip."));
            bool matches=equivalent!=null ? equivalent.GetValueOrDefault(pin.Actual)==intended :
                expected.Any(p=>p.Intended==intended && p.Actual==pin.Actual);
            if(intended!=null && !matches)
                reports.Add(new("PROBE_MISMATCH",name,"The clip is away from the drawing's measurement net."));
            return pin.Actual;
        }
        var chA=Probe("A",drawing.A);var chB=Probe("B",drawing.B);var reference=Probe("Ref",drawing.Reference);
        if(hasDrawing)foreach(var issue in drawing.Issues)
            reports.Add(new("INTENT_"+issue.Code,issue.Target,issue.Advice));
        return new([..pins],[..reports],new(nodes,[..devices],[..errors],ground,chA,chB,reference),equivalent,hasDrawing);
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
                reports.Add(new("MISSING_POWER",group.Key!,"Check source leads and split rails."));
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
