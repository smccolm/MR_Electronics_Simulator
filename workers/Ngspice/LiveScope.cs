using Workshop.Core;

namespace Workshop.Ngspice;

// The sample clock is independent of the UI frame clock. Raw.Ms is relative
// to StartTick, including when a triggered sweep lags the acquisition head.
public sealed record ScopeHead(double? A,double? B,double? C,LedReading[] Leds);

public sealed record ScopeFrame(long StartTick,long HeadTick,int Hertz,double MsDiv,string Edge,
    double VoltsDiv=1,double X=5,double Y=10,double? ViewMsDiv=null)
{
    // A triggered record can be older than the present operating point.
    public bool Timed {get;init;}
    public ScopeHead? Head {get;init;}
}

public sealed class LiveScope
{
    private readonly bool linkedSource;
    public const int TicksPerMs=100, MaxBatch=512;
    private const int Capacity=2*100*TicksPerMs+2;
    private ProbeSamples probes=null!;
    private readonly Guid project;
    private Network network;
    private readonly PowerFlow flow;
    private readonly double[] dc;
    private readonly bool physical,stimulus;
    private double[] point;
    private string? labelC;
    private string labelA="",labelB="",reference="";
    private Plan plan=null!;
    private long firstTick;
    private long singleStop;
    private int sweepLength;
    private string singleEdge="roll";
    private double singleLevel;
    public bool Single=>singleStop>0;
    public long Tick {get;private set;}
    public long Revision {get;private set;}
    public int Hertz {get;}
    public double DefaultLevel {get;private set;}
    public bool Held {get;set;}
    public long Available=>Tick-firstTick;

    public static void CheckFrequency(int hz)
    {
        if(hz is not (0 or 5 or 10 or 20 or 50 or 100))throw new DomainError("SCOPE_FREQUENCY");
    }

    public LiveScope(Guid id,long revision,Circuit circuit,bool assembly,int hertz=20)
    {
        CheckFrequency(hertz);
        physical=assembly;linkedSource=assembly && circuit.Boards?.Linked==true;
        project=id;
        network=Resolve(circuit);
        var step=network.Devices.FirstOrDefault(d=>d.Model=="step");
        stimulus=step!=null;
        Hertz=stimulus?hertz:0;
        plan=Analysis.Compile(network,Hertz);
        flow=new(network.Devices);
        dc=flow.Solve();
        var board=physical?circuit.Board:null;
        Linear.Ratings(network,board,d=>flow.Voltage(dc,d),flow);
        flow.ResetLatches();
        point=flow.Timed?flow.Solve(false,.001):stimulus?flow.Solve(false):dc;
        if(stimulus)Linear.Ratings(network,board,d=>flow.Voltage(point,d),flow);
        Bind(network,revision,circuit);
    }

    private Network Resolve(Circuit c)=>physical?LinkedCircuit.Physical(c):Network.Resolve(c);

    // Changing a probe starts a new record at the current operating point.
    // Never splice samples from two bindings or reset capacitor history.
    public bool Rebind(long revision,Circuit c)
    {
        var n=Resolve(c);
        if(n.Issues.Length!=0 || !network.Devices.SequenceEqual(n.Devices))return false;
        plan=Analysis.Compile(n,Hertz);
        Bind(n,revision,c);
        return true;
    }

    private void Bind(Network n,long revision,Circuit c)
    {
        network=n;
        probes=new(n,flow.Node,Capacity);
        var first=Network.Channels.Select(n.Signal).First(net=>net!=null)!;
        DefaultLevel=(stimulus?(double)n.Devices.First(d=>d.Model=="step").Value:flow.Timed?(double)n.Devices.First(d=>d.Model=="supply").Value:dc[flow.Node(first)]-dc[flow.Node(n.Reference!)])/2;
        labelA=(physical?LinkedCircuit.Label(c,"A"):c.Drawing.ChannelA)??"";
        labelB=(physical?LinkedCircuit.Label(c,"B"):c.Drawing.ChannelB)??"";
        labelC=physical?LinkedCircuit.Label(c,"C"):c.Drawing.ChannelC;
        reference=physical?LinkedCircuit.Label(c,"Ref")!:c.Drawing.Reference!;
        Revision=revision;
        firstTick=Tick;
        Sample();
        if(Single)Arm(sweepLength/1000d,singleEdge,singleLevel);
    }

    private static int Span(double msDiv,string edge,double? level)
    {
        if(!double.IsFinite(msDiv) || msDiv is <.1 or >10 || !double.IsFinite(level??0) ||
            edge is not ("roll" or "A+" or "A-" or "B+" or "B-" or "C+" or "C-"))throw new DomainError("SCOPE_SETTINGS");
        return (int)Math.Round(msDiv*10*TicksPerMs);
    }

    // Single in Auto mode waits one cycle for the requested edge. If no
    // crossing arrives, stop with an untriggered sweep instead of hanging.
    public void Arm(double msDiv,string edge,double? level)
    {
        sweepLength=Span(msDiv,edge,level);
        singleEdge=edge;singleLevel=level??DefaultLevel;
        singleStop=Tick+sweepLength+(edge=="roll" || Hertz==0?0:100000/Hertz);
    }

    private double? Crossing(long t,string edge,double threshold)
    {
        var v=probes.Values(edge[0]);
        if(v.Length==0)return null;
        double x=v[t%Capacity],y=v[(t+1)%Capacity];
        if(edge[1]=='+'?x<threshold && y>=threshold:x>threshold && y<=threshold)
            return (threshold-x)/(y-x)/TicksPerMs;
        return null;
    }

    private void Sample()
    {
        int i=(int)(Tick%Capacity);
        probes.Sample(i,point);
    }

    public void Advance(int ticks,CancellationToken cancel=default)
    {
        if(ticks is <0 or >MaxBatch)throw new DomainError("SCOPE_BATCH_LIMIT");
        if(Held)return;
        for(int i=0;i<ticks;i++)
        {
            cancel.ThrowIfCancellationRequested();
            bool high=Hertz==0 || Tick%(100000/Hertz)<50000/Hertz;
            if(stimulus || flow.Timed)point=flow.Solve(high,10,point);
            Tick++;
            Sample();
            if(Single)
            {
                if(singleEdge!="roll" && Crossing(Tick-1,singleEdge,singleLevel)!=null)
                {
                    singleEdge="roll";
                    singleStop=Tick+sweepLength;
                }
                if(Tick>=singleStop){singleStop=0;Held=true;return;}
            }
        }
    }

    public ScopeHead Head
    {
        get
        {
            double? Value(char channel)
            {
                var v=probes.Values(channel);
                return v.Length==0?null:v[Tick%Capacity];
            }
            return new(Value('A'),Value('B'),Value('C'),flow.LedCurrents(point));
        }
    }

    public Measurement Snapshot(double msDiv=5,string edge="roll",double? level=null,long? replayStart=null)
    {
        int span=Span(msDiv,edge,level);
        if(Available<1)throw new DomainError("SCOPE_EMPTY");
        long oldest=Math.Max(firstTick,Tick-Capacity+1);
        long start=Math.Max(oldest,Tick-span);
        double threshold=level??DefaultLevel;
        double? offset=null;
        if(replayStart is long from)
        {
            if(from<oldest || from>=Tick)throw new DomainError("SCOPE_WINDOW");
            start=from;
        }
        if(edge!="roll")
        {
            // Auto trigger. Look back at most one extra sweep for the newest
            // complete window, then roll if the selected edge is absent.
            for(long t=start;t>=oldest;t--)
            {
                if(Crossing(t,edge,threshold) is double trigger)
                {
                    start=t;offset=trigger;break;
                }
                if(replayStart!=null)break;
            }
        }
        int length=(int)Math.Min(Tick-start,span+1)+1;
        var ms=new double[length];
        for(int i=0;i<length;i++)ms[i]=i/(double)TicksPerMs;
        return new(project,Revision,"Live",labelA,labelB,reference,plan,
            probes.Finish(ms,flow.Timed?point:dc,start),threshold,offset,null,
            physical?"assembly":"drawing",network.Power,new(start,Tick,Hertz,msDiv,edge){Head=Head,Timed=flow.Timed}){ChannelC=labelC,ProbeIssues=network.ProbeIssues,StepVolts=network.Devices.FirstOrDefault(d=>d.Model=="step")?.Value,LinkedBoards=linkedSource};
    }
}
