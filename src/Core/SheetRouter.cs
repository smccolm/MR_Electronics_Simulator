namespace Workshop.Core;

public sealed partial class BoardDrawing
{
    internal sealed record Terminal(string Pin,Grid At,Grid Exit);

    // Keep electrically adjacent parts close. Ignore common rails when
    // choosing neighbours and alternate row direction to avoid long wraps.
    private IEnumerable<string> PlacementOrder()
    {
        var attached=new Dictionary<string,List<string>>();
        var signals=new Dictionary<string,List<string>>();
        foreach(string id in parts.Keys)
        {
            signals[id]=[];
            foreach(var pin in parts[id].Pins(id,circuit.Library).Keys)
            {
                string net=report.Actual.Nets[pin];
                if(net==input || net==ground || signals[id].Contains(net))continue;
                signals[id].Add(net);
                if(!attached.TryGetValue(net,out var peers))attached[net]=peers=[];
                peers.Add(id);
            }
        }
        var seen=new HashSet<string>();
        foreach(var start in parts.Keys.OrderByDescending(id=>parts[id].Shape is Shape.Supply or Shape.Step)
            .ThenByDescending(id=>signals[id].Count))
        {
            string? next=start;
            while(next!=null && seen.Add(next))
            {
                yield return next;
                next=signals[next].SelectMany(net=>attached[net]).Where(peer=>!seen.Contains(peer))
                    .GroupBy(peer=>peer).OrderByDescending(g=>g.Count()).FirstOrDefault()?.Key;
            }
        }
    }

    // Match seven parallel branches by net identity, not by reference
    // designator. A different pin order on the physical chip doesn't
    // require crossing all seven wires on the schematic.
    private Dictionary<string,Symbol> SegmentBank()
    {
        var drivers=parts.Keys.Where(id=>parts[id].Shape==Shape.Sequence && parts[id].Stock()?.Group=="Displays").ToArray();
        var digits=parts.Keys.Where(id=>parts[id].Stock()?.SingleDigit==true).ToArray();
        if(drivers.Length!=1 || digits.Length!=1)return [];
        string driver=drivers[0],digit=digits[0];
        var bank=new Dictionary<string,Symbol>
        {
            [driver]=parts[driver] with {SegmentBlock=true,At=new(0,0)},
            [digit]=parts[digit] with {SegmentBlock=true,At=new(36,0)}
        };
        var driverPins=parts[driver].Stock()!.Pins.ToArray();
        var displayPins=parts[digit].Stock()!.Pins.ToArray();
        for(int i=0;i<7;i++)
        {
            string name="abcdefg"[i].ToString();
            int output=Array.FindIndex(driverPins,pin=>pin.Name==name);
            int inputPin=Array.FindIndex(displayPins,pin=>pin.Name==name);
            if(output<0 || inputPin<0)return [];
            string a=Net(driver,output+1),b=Net(digit,inputPin+1);
            if(a==b)return [];
            string? resistor=parts.Keys.FirstOrDefault(id=>parts[id].Shape==Shape.Resistor && !bank.ContainsKey(id) &&
                (Net(id,1)==a && Net(id,2)==b || Net(id,2)==a && Net(id,1)==b));
            if(resistor==null)return [];
            bank.Add(resistor,parts[resistor] with {At=new(18,(i-3)*6),Turns=Net(resistor,1)==a?0:2});
        }
        return bank;
    }

    private IEnumerable<(string Id,Symbol Part)> Positions()
    {
        var bank=SegmentBank();
        foreach(var entry in bank)yield return (entry.Key,entry.Value);
        var other=PlacementOrder().Where(id=>!bank.ContainsKey(id)).ToArray();
        int count=other.Length;
        var chips=other.Where(id=>parts[id].Stock()?.Rigid==true).ToArray();
        if(bank.Count!=0 && chips.Length==1 && count<=6)
        {
            string chip=chips[0];
            bool timer=parts[chip].Shape==Shape.Timer && parts[chip].Stock()!.Pins.Length==8;
            yield return (chip,parts[chip] with {At=new(-25,0),TimerBlock=timer});
            int offset=-(count-2)*6;
            foreach(var id in other.Where(id=>id!=chip))
            {
                yield return (id,parts[id] with {At=new(-49,offset)});
                offset+=12;
            }
            yield break;
        }
        int columns=Math.Clamp((int)Math.Ceiling(Math.Sqrt(count*1.25)),1,8);
        int y=bank.Count==0?0:-11*(int)Math.Ceiling((double)count/columns),row=0;
        foreach(var ids in other.Chunk(columns))
        {
            int height=ids.Max(id=>Math.Max(8,parts[id].Stock()?.Pins.Length??2));
            y+=height/2;
            for(int i=0;i<ids.Length;i++)
            {
                string id=ids[i];
                int x=26*((row%2==0?i:columns-1-i)-(bank.Count==0?0:columns));
                yield return (id,parts[id] with {At=new(x,y)});
            }
            y+=height/2+14;row++;
        }
    }

    private void ConnectParts()
    {
        var router=new SheetRouter();
        var groups=new Dictionary<string,List<Terminal>>();
        foreach(var (id,symbol) in Positions())
        {
            Place(id,symbol);
            var (x,y)=symbol.At;
            var pins=symbol.Pins(id,circuit.Library);
            int half=symbol.TimerBlock==true?8:symbol.SegmentBlock==true?20:pins.Count>3?pins.Count/2:pins.Count==3?4:2;
            int width=symbol.TimerBlock==true?6:5;
            router.Block(x-width,y-half-2,x+width,y+half);
            foreach(var (pin,at) in pins)
            {
                bool vertical=pins.Count==3 && Math.Abs(at.Y-y)==3 || symbol.TimerBlock==true && Math.Abs(at.Y-y)==8;
                var dir=vertical?
                    new Grid(0,Math.Sign(at.Y-y)):new Grid(Math.Sign(at.X-x),0);
                var exit=at+dir+dir+dir;
                string net=report.Actual.Nets[pin];
                if(!groups.TryGetValue(net,out var terminals))groups[net]=terminals=[];
                terminals.Add(new(pin,at,exit));
                router.Block(Math.Min(at.X,exit.X),Math.Min(at.Y,exit.Y),Math.Max(at.X,exit.X),Math.Max(at.Y,exit.Y));
            }
        }
        // Reserve shared rails first. Only a net that cannot get through within
        // the search or sheet budget uses repeated names as a last resort.
        foreach(var (net,ends) in groups.OrderBy(p=>p.Value.Count!=1).ThenByDescending(p=>p.Value.Count))
        {
            if(ends.Count>1 && router.Connect(ends,net==ground,out var tree,out var tag))
            {
                var nodes=ends.ToDictionary(t=>t.At,t=>t.Pin);
                if(tag is Grid point)nodes.Add(point,Label(net,point.X,point.Y));
                anchors.TryAdd(net,ends[0].Pin);
                // Emit each run once, compressing pairs of runs into one
                // editable elbow when there is no branch at the bend.
                var stack=new Stack<(Grid At,Grid? Parent,string Start,Grid? Bend)>();
                stack.Push((ends[0].At,null,ends[0].Pin,null));
                while(stack.TryPop(out var run))
                {
                    var (at,parent,start,bend)=run;
                    foreach(var next in tree[at])
                    {
                        if(next==parent)continue;
                        var adjacent=tree[next];
                        if(adjacent.Count==2 && next!=tag)
                        {
                            if(adjacent[0].X==adjacent[1].X || adjacent[0].Y==adjacent[1].Y)
                            {stack.Push((next,at,start,bend));continue;}
                            if(bend==null){stack.Push((next,at,start,next-at));continue;}
                        }
                        string end=nodes.TryGetValue(next,out var pin)?pin:Joint(next.X,next.Y);
                        Route(start,end,bend?.X==0);
                        stack.Push((next,at,end,null));
                    }
                }
            }
            else foreach(var t in ends)
            {
                Route(t.Pin,Label(net,t.Exit.X,t.Exit.Y,t.Exit.X<t.At.X));
                router.ReserveLabel(t.Exit,t.Exit.X<t.At.X,net==ground);
            }
        }
    }
}

// Grow a rectilinear tree by adding each pin to the nearest routed branch.
// Only perpendicular straight runs may cross. The crossing is never a pin,
// corner or junction and cannot be used as a branch point by another net.
internal sealed class SheetRouter
{
    private static readonly Grid[] Steps=[new(1,0),new(-1,0),new(0,1),new(0,-1)];
    private readonly HashSet<Grid> obstacles=[];
    private readonly Dictionary<Grid,bool> tracks=[];
    private int budget=200000;

    public void Block(int left,int top,int right,int bottom)
    {
        for(int x=left;x<=right;x++)
            for(int y=top;y<=bottom;y++)obstacles.Add(new(x,y));
    }

    public void ReserveLabel(Grid p,bool left,bool ground)
    {
        if(ground)Block(p.X-1,p.Y+1,p.X+3,p.Y+2);
        else Block(p.X+(left?-4:0),p.Y-1,p.X+(left?0:4),p.Y-1);
    }

    private readonly record struct Visit(Grid Point,Grid Direction);

    private List<Grid>? Reach(Grid start,Dictionary<Grid,List<Grid>> tree)
    {
        int minX=tree.Keys.Min(p=>p.X),maxX=tree.Keys.Max(p=>p.X);
        int minY=tree.Keys.Min(p=>p.Y),maxY=tree.Keys.Max(p=>p.Y);
        // Weighted distance keeps the preview responsive on large assemblies.
        int Estimate(Grid p)=>2*(Math.Abs(Math.Clamp(p.X,minX,maxX)-p.X)+Math.Abs(Math.Clamp(p.Y,minY,maxY)-p.Y));
        var queue=new PriorityQueue<Visit,(int Estimate,int ToGo,int Order)>();
        var distance=new Dictionary<Visit,int>();
        var from=new Dictionary<Visit,Visit>();
        int order=0;
        var initial=new Visit(start,default);
        distance[initial]=0;
        int estimate=Estimate(start);
        queue.Enqueue(initial,(estimate,estimate,order++));
        int remaining=20000;
        while(queue.TryDequeue(out var v,out var rank) && remaining-- > 0 && budget-- > 0)
        {
            int length=rank.Estimate-rank.ToGo;
            if(length!=distance[v])continue;
            if(tree.ContainsKey(v.Point))
            {
                var path=new List<Grid>{v.Point};
                while(v!=initial){v=from[v];path.Add(v.Point);}
                return path;
            }
            bool crossing=tracks.ContainsKey(v.Point);
            foreach(var delta in Steps)
            {
                if(crossing && delta!=v.Direction)continue;
                var p=v.Point+delta;
                if(obstacles.Contains(p) || p==start)continue;
                bool across=tracks.TryGetValue(p,out bool vertical);
                if(across && (vertical==(delta.X==0) || tree.ContainsKey(p)))continue;
                var next=new Visit(p,delta);
                int cost=length+1+(across?16:0)+(v!=initial && delta!=v.Direction?4:0);
                if(distance.TryGetValue(next,out int prior) && prior<=cost)continue;
                distance[next]=cost;
                from[next]=v;
                int toGo=Estimate(p);
                queue.Enqueue(next,(cost+toGo,toGo,order++));
            }
        }
        return null;
    }

    public bool Connect(List<BoardDrawing.Terminal> ends,bool ground,
        out Dictionary<Grid,List<Grid>> tree,out Grid? tag)
    {
        tag=null;
        tree=new(){[ends[0].Exit]=[]};
        var cells=tree;
        if(budget<=0 || ends.Count>96)return false;
        foreach(var t in ends)obstacles.Remove(t.Exit);
        try
        {
            var remaining=ends.Skip(1).ToList();
            while(remaining.Count>0)
            {
                var t=remaining.MinBy(e=>cells.Keys.Min(p=>Math.Abs(p.X-e.Exit.X)+Math.Abs(p.Y-e.Exit.Y)))!;
                remaining.Remove(t);
                var path=Reach(t.Exit,tree);
                // A crowded package may be easier to escape than to reach.
                if(path==null && tree.Count==1)
                {
                    path=Reach(ends[0].Exit,new(){[t.Exit]=[]});
                    path?.Reverse();
                }
                if(path==null)return false;
                for(int i=1;i<path.Count;i++)
                {
                    tree[path[i-1]].Add(path[i]);
                    tree.Add(path[i],[path[i-1]]);
                }
            }
        }
        finally{foreach(var t in ends)obstacles.Add(t.Exit);}
        foreach(var t in ends)
        {
            var delta=new Grid(Math.Sign(t.At.X-t.Exit.X),Math.Sign(t.At.Y-t.Exit.Y));
            for(var p=t.Exit;p!=t.At;p+=delta)
            {
                tree[p].Add(p+delta);
                tree.Add(p+delta,[p]);
            }
        }
        bool Clear(Grid p)
        {
            if(obstacles.Contains(p) || tracks.ContainsKey(p))return false;
            for(int x=ground?-1:0;x<=4;x++)
                for(int y=ground?1:-1;y<=(ground?2:-1);y++)
                {
                    var q=p+new Grid(x,y);
                    if(obstacles.Contains(q) || tracks.ContainsKey(q) || cells.ContainsKey(q))return false;
                }
            return true;
        }
        tag=tree.Keys.Where(Clear).OrderByDescending(p=>ground?p.Y:-p.Y).Cast<Grid?>().FirstOrDefault();
        if(tag==null && ground)return false;
        if(tag!=null)ReserveLabel(tag.Value,false,ground);
        foreach(var (p,neighbors) in tree)
            if(p==tag || neighbors.Count!=2 || tracks.ContainsKey(p) ||
               neighbors[0].X!=neighbors[1].X && neighbors[0].Y!=neighbors[1].Y)obstacles.Add(p);
            else tracks[p]=neighbors[0].X==neighbors[1].X;
        return true;
    }
}
