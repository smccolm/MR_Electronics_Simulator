namespace Workshop.Core;

public record LogicEdge(long Ns,int Delta,string Net,char Value);
public record LogicAlert(string Code,string Net,long Ns,string Detail);
public record VectorResult(long Ns,string Bits,string Outputs,string State,string? Expect,bool? Passed);
public record DigitalTrace(long EndNs,LogicEdge[] Events,VectorResult[] Samples,
    LogicAlert[] Diagnostics,SortedDictionary<string,char> Final,bool Complete)
{
    public char At(string net,long ns)
    {
        if(ns<0 || ns>EndNs || !Final.ContainsKey(net))throw new DomainError("LOGIC_SAMPLE",net);
        for(int i=Events.Length-1;i>=0;i--)
            if(Events[i].Ns<=ns && Events[i].Net==net)return Events[i].Value;
        return 'Z';
    }
}

public static class DigitalEngine
{
    public const int MaxDelta=256,MaxEvents=32768;
    private readonly record struct Drive(string Driver,string Net,char Value);
    public static char Resolve(IEnumerable<char> drivers)
    {
        char value='Z';
        foreach(char next in drivers)
        {
            if(next=='Z')continue;
            if(next=='X' || value!='Z' && next!=value)return 'X';
            value=next;
        }
        return value;
    }
    private static char Data(char a)=>a=='Z'?'X':a;
    private static char Invert(char a)=>a switch{'0'=>'1','1'=>'0',_=>'X'};
    private static char Select(char zero,char one,char enable)=>
        enable=='0'?zero:enable=='1'?one:zero==one?zero:'X';
    public static char Evaluate(string type,char a,char b='X',char control='X')
    {
        char and=a=='0'||b=='0'?'0':a=='1'&&b=='1'?'1':'X';
        char or=a=='1'||b=='1'?'1':a=='0'&&b=='0'?'0':'X';
        return type switch
        {
            "Buf"=>Data(a),"Not"=>Invert(a),"Nand"=>Invert(and),"And"=>and,"Or"=>or,"Nor"=>Invert(or),
            "Xor2"=>Data(a)=='X'||Data(b)=='X'?'X':a==b?'0':'1',
            "Tri"=>Select('Z',Data(a),b),"Mux"=>Select(Data(a),Data(b),control),
            _=>throw new DomainError("UNKNOWN_GATE",type)
        };
    }

    public static DigitalTrace Run(Circuit c,LogicPage page,CancellationToken token=default)
    {
        var valid=LogicDesign.Validate(c,page);
        return Simulate(LogicDesign.Flatten(c,valid.Module),valid,token);
    }

    // All drivers in one (time, delta) batch are installed before resolving any
    // net. Each affected device evaluates once against that same snapshot.
    internal static DigitalTrace Simulate(LogicNetlist net,LogicPage page,CancellationToken token=default)
    {
        var vectors=page.Vectors!;
        int delay=page.Timed?page.DelayNs:0;
        long end=vectors[^1].Ns+Math.Max(40,(net.Gates.Length+3)*delay);
        var queue=new PriorityQueue<Drive,(long Ns,int Delta,int Sequence)>();
        var current=new SortedDictionary<string,char>(StringComparer.Ordinal);
        var drivers=new Dictionary<string,Dictionary<string,char>>(StringComparer.Ordinal);
        var consumers=new Dictionary<string,List<int>>(StringComparer.Ordinal);
        foreach(var name in net.Nets){current[name]='Z';drivers[name]=new();consumers[name]=[];}
        var desired=new char[net.Gates.Length];
        var clocks=new char[net.Gates.Length];
        var events=new List<LogicEdge>();
        var samples=new List<VectorResult>();
        var alerts=new List<LogicAlert>();
        var reported=new HashSet<(string,string)>();
        int sequence=0,processed=0,row=0;
        void Post(long ns,int delta,string id,string name,char value)=>
            queue.Enqueue(new(id,name,value),(ns,delta,sequence++));
        void Report(string code,string id,long ns,string detail)
        {
            if(reported.Add((code,id)))alerts.Add(new(code,id,ns,detail));
        }
        foreach(char constant in "01")
            if(current.ContainsKey(constant.ToString()))Post(0,0,"constant",constant.ToString(),constant);
        foreach(var v in vectors)
            for(int i=0;i<net.Root.Inputs.Length;i++)Post(v.Ns,0,"input",net.Root.Inputs[i],v.Bits[i]);
        for(int i=0;i<net.Gates.Length;i++)
        {
            var g=net.Gates[i];
            int bit=Array.IndexOf(net.Memory,g.Path);
            desired[i]=bit<0?'X':page.Initial![bit];
            Post(0,0,"#"+g.Path,g.Output,desired[i]);
            foreach(string name in g.Inputs)consumers[name].Add(i);
        }
        void Sample()
        {
            var v=vectors[row++];
            string output=new(net.Root.Outputs.Select(id=>current[id]).ToArray());
            string state=new(net.Gates.Select((g,i)=>(g,i)).Where(p=>p.g.Type is "Dff" or "Dlatch")
                .Select(p=>desired[p.i]).ToArray());
            bool? pass=v.Expect==null?null:output==v.Expect;
            if(pass==false)Report("VECTOR_MISMATCH","row"+row,v.Ns,$"Expected {v.Expect}, observed {output}.");
            samples.Add(new(v.Ns,v.Bits,output,state,v.Expect,pass));
        }
        bool complete=true;
        var dirty=new SortedSet<string>(StringComparer.Ordinal);
        var affected=new SortedSet<int>();
        while(queue.TryPeek(out _,out var t))
        {
            token.ThrowIfCancellationRequested();
            while(row+1<vectors.Length && vectors[row+1].Ns<=t.Ns)Sample();
            if(t.Delta>=MaxDelta || processed>=MaxEvents || t.Ns>end)
            {
                complete=false;
                Report(processed>=MaxEvents?"EVENT_LIMIT":"OSCILLATION","network",t.Ns,
                    "Network did not settle within the event budget. Inspect feedback and gate delays.");
                end=Math.Min(end,t.Ns);
                break;
            }
            dirty.Clear();affected.Clear();
            bool boot=t.Ns==0 && t.Delta==0;
            if(boot)
            {
                dirty.UnionWith(net.Nets);
                for(int i=0;i<net.Gates.Length;i++)affected.Add(i);
            }
            while(queue.TryPeek(out _,out var next) && next.Ns==t.Ns && next.Delta==t.Delta)
            {
                var update=queue.Dequeue();processed++;
                drivers[update.Net][update.Driver]=update.Value;
                dirty.Add(update.Net);
            }
            foreach(string name in dirty)
            {
                var inputs=drivers[name].Values;
                char value=Resolve(inputs);
                if(inputs.Contains('0') && inputs.Contains('1'))
                    Report("CONTENTION",name,t.Ns,"Opposing drivers. Release one enable or drive equal values.");
                if(value=='Z' && (consumers[name].Count>0 || inputs.Count==0))
                    Report("FLOATING",name,t.Ns,"No active driver. Attach a source or enable an output.");
                if(current[name]==value && !boot)continue;
                current[name]=value;
                events.Add(new(t.Ns,t.Delta,name,value));
                affected.UnionWith(consumers[name]);
            }
            foreach(int index in affected)
            {
                var g=net.Gates[index];
                char a=current[g.Inputs[0]],b=g.Inputs.Length>1?current[g.Inputs[1]]:'X';
                char value;
                if(g.Type=="Dff")
                {
                    char prior=clocks[index];clocks[index]=Data(b);
                    if(boot || prior==clocks[index])continue;
                    if(prior=='0' && b=='1')value=Data(a);
                    else if(prior=='0' && Data(b)=='X' || prior=='X' && b=='1')
                    {
                        value=Select(desired[index],Data(a),'X');
                        Report("UNCERTAIN_CLOCK",g.Path,t.Ns,"Unknown clock transition may have sampled D.");
                    }
                    else continue;
                }
                else if(g.Type=="Dlatch")value=Select(desired[index],Data(a),b);
                else value=Evaluate(g.Type,a,b,g.Inputs.Length==3?current[g.Inputs[2]]:'X');
                if(value==desired[index])continue;
                desired[index]=value;
                Post(t.Ns+delay,delay==0?t.Delta+1:0,"#"+g.Path,g.Output,value);
            }
        }
        if(complete)while(row<vectors.Length)Sample();
        return new(end,[..events],[..samples],[..alerts],current,complete);
    }
}
