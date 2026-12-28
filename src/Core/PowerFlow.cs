namespace Workshop.Core;

public sealed record LedReading(string Id,double Amps);

// Modified nodal analysis. Positive source current is delivered to A from B.
// Each electrically separate island has its own local datum. The datums do
// not connect islands and may never be used to take a cross-island reading.
public sealed class PowerFlow
{
    private readonly Device[] sources,loads;
    private readonly Dictionary<string,int> index=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> references=new(StringComparer.Ordinal);
    private readonly bool[] limited,sourcing;
    private readonly int[] region;
    private readonly Junction[] curves;
    private readonly (double G,double Gm,double Bias)[] channels;
    private readonly double[] currents;
    public double Amps(Device d)
    {
        int i=Array.IndexOf(loads,d);
        return i<0?0:currents[i];
    }
    private readonly (int P,int N,int Rail)[] controls;
    private readonly record struct TimerState(int Index,int Gnd,int Trig,int Threshold,int Control,TimerPins Spec);
    private readonly TimerState[] timers;
    private readonly ClockedParts[] banks;
    public bool Timed=>timers.Length>0 || banks.Length>0;
    private readonly int[] dischargeNodes;
    private readonly int size;
    private double[,]? lu;
    private int[] swaps=[];
    private double cachedStep;
    public string[] Grounds=>references.Values.Distinct().ToArray();
    public string? Domain(string? net)=>net==null?null:references.GetValueOrDefault(net);
    public int Node(string net)=>index[net];

    public PowerFlow(IEnumerable<Device> devices)
    {
        sources=devices.Where(d=>d.Model is "supply" or "step").ToArray();
        loads=devices.Where(d=>d.Model is not ("supply" or "step")).ToArray();
        if(sources.Length+loads.Length>256)throw new DomainError("MODEL_LIMIT","Up to 256 devices.");
        var parent=new Dictionary<string,string>(StringComparer.Ordinal);
        string Root(string a)
        {
            parent.TryAdd(a,a);
            while(a!=parent[a]){parent[a]=parent[parent[a]];a=parent[a];}
            return a;
        }
        foreach(var d in sources)
        {
            string a=Root(d.A),b=Root(d.B);
            if(a==b && d.A!=d.B)
            {
                string ids=string.Join(" + ",sources.Where(s=>Root(s.A)==a).Select(s=>s.Id));
                throw new DomainError("SOURCE_CONFLICT",ids+" conflict. Turn one off or rewire.");
            }
            if(d.A==d.B && d.Model=="step")throw new DomainError("SOURCE_SHORT",d.Id+" is shorted.");
            parent[a]=b;
        }
        foreach(var d in loads.Where(d=>d.Model!="capacitor"))
        {
            var a=Root(d.A);parent[a]=Root(d.B);
        }
        var datum=new Dictionary<string,string>();
        foreach(var d in sources)datum.TryAdd(Root(d.B),d.B);
        int next=1; // entry zero is the local zero of each island
        foreach(var key in parent.Keys.ToArray())
            if(datum.TryGetValue(Root(key),out string? ground))
            {
                references[key]=ground;
                index[key]=key==ground?0:next++;
            }
        loads=loads.Where(d=>Domain(d.A)!=null && Domain(d.A)==Domain(d.B)).ToArray();
        size=next+sources.Length;
        if(size>100 || index.Count>66)throw new DomainError("MODEL_LIMIT","Reduce the number of sources or nodes.");
        limited=sources.Select(s=>s.A==s.B).ToArray();
        region=new int[loads.Length];
        channels=new (double,double,double)[loads.Length];
        currents=new double[loads.Length];
        sourcing=new bool[loads.Length];
        curves=loads.Select(d=>d.Law()).ToArray();
        dischargeNodes=new int[loads.Length];
        var clocks=new List<TimerState>();
        for(int i=0;i<loads.Length;i++)
        {
            if(loads[i].Model=="digital")region[i]=-1;
            if(loads[i].Timer is not {} pins)continue;
            dischargeNodes[i]=Node(pins.Discharge);
            clocks.Add(new(i,Node(loads[i].B),Node(pins.Trigger),Node(pins.Threshold),Node(pins.Control),pins));
        }
        timers=clocks.ToArray();
        banks=loads.Select(d=>d.Bus).OfType<ClockBus>().Distinct().Select(bus=>new ClockedParts(bus,loads,
            pin=>index.GetValueOrDefault(pin))).ToArray();
        controls=loads.Select(d=>d.Control is {} p && Domain(p.Positive)!=null && Domain(p.Positive)==Domain(p.Negative)?
            (Node(p.Positive),Node(p.Negative),p.Rail==null?0:Node(p.Rail)):(0,0,0)).ToArray();
    }

    // A preview of the high DC endpoint must not latch a thyristor
    // before sample zero. Later pulses retain the previous conducting state.
    public void ResetLatches()
    {
        foreach(var bank in banks)bank.Reset();
        for(int i=0;i<loads.Length;i++)
        {
            int initial=loads[i].Model switch {"digital"=>-1,"scr" or "timer"=>0,_=>region[i]};
            if(initial!=region[i]){region[i]=initial;lu=null;}
        }
    }

    // Off-state voltage is not a forward drop. The same terminal voltage
    // can correspond to either state after the gate pulse has finished.
    public bool Conducting(Device thyristor)
    {
        int i=Array.IndexOf(loads,thyristor);
        return i>=0 && loads[i].Model=="scr" && region[i]==1;
    }

    private int Row(int i)=>size-sources.Length+i;
    // Clock the SR latch once from the last converged point. Re-evaluating
    // during a Newton pass can count a rejected solution as a trigger.
    private void ClockTimers(double[] point)
    {
        foreach(var bank in banks)if(bank.Sample(point,region))lu=null;
        foreach(var t in timers)
        {
            int i=t.Index;
            double ground=point[t.Gnd],supply=point[controls[i].Rail]-ground;
            double control=point[t.Control]-ground,reset=point[controls[i].P]-ground;
            int state=supply<t.Spec.Minimum-1e-6 || supply>t.Spec.Maximum+1e-6 ? -1 :
                reset<.7 ? 0 : point[t.Trig]-ground<control*.5 ? 1 :
                point[t.Threshold]-ground>control ? 0 : region[i]==1?1:0;
            if(region[i]!=state){region[i]=state;lu=null;}
        }
    }

    public double[] Solve(bool high=true,double stepUs=0,double[]? previous=null)
    {
        if(Timed && stepUs>0 && previous!=null)ClockTimers(previous);
        var rhs=new double[size];
        for(int pass=0;pass<64;pass++)
        {
            Array.Clear(rhs);
            bool build=lu==null || stepUs!=cachedStep;
            if(build){lu=new double[size,size];cachedStep=stepUs;}
            var m=lu!;
            for(int i=0;i<sources.Length;i++)
            {
                var s=sources[i];
                int a=Node(s.A),b=Node(s.B),r=Row(i);
                if(build)
                {
                    m[a,r]-=1;m[b,r]+=1;
                    if(limited[i])m[r,r]=1;
                    else {m[r,a]+=1;m[r,b]-=1;}
                }
                rhs[r]=limited[i]?(double)s.Limit!.Value:s.Model=="step" && !high?0:(double)s.Value;
            }
            for(int i=0;i<loads.Length;i++)
            {
                var d=loads[i];
                int a=Node(d.A),b=Node(d.B);
                double value=(double)d.Value;
                var law=curves[i];
                int state=region[i];
                var (p,n,rail)=controls[i];
                // The output stage draws from V+ when sourcing a load and
                // returns to V− when sinking. The set point is relative to V−.
                int from=a,ret=sourcing[i]?rail:b;
                double g,bias=0;
                switch(d.Model)
                {
                    case "digital":
                        ret=state==1?rail:b;
                        g=state<0?1e-9:1/law.Ohms;
                        if(state==1 && build){m[a,rail]-=g;m[a,b]+=g;m[ret,rail]+=g;m[ret,b]-=g;}
                        break;
                    case "timer":
                        var spec=d.Timer!;
                        if(state==1)
                        {
                            // Deliver load current from the real supply. In
                            // the low state a separate transistor sinks DIS.
                            ret=rail;
                            g=1/spec.SourceOhms;
                            if(build){m[a,rail]-=g;m[a,b]+=g;m[ret,rail]+=g;m[ret,b]-=g;}
                            bias=-spec.Drop*g;
                        }
                        else
                        {
                            g=state<0?1e-9:1/spec.SinkOhms;
                            if(build && state==0)
                            {
                                int drain=dischargeNodes[i];
                                double gd=1/spec.SinkOhms;
                                m[drain,drain]+=gd;m[drain,b]-=gd;m[b,drain]-=gd;m[b,b]+=gd;
                            }
                        }
                        break;
                    case "resistor":g=1/value;break;
                    case "capacitor":
                        g=stepUs==0?0:value/stepUs;
                        if(previous!=null)bias=g*(previous[a]-previous[b]);
                        break;
                    case "diode":
                        g=state>0?1/law.Ohms:state<0?1/law.ReverseOhms:0;
                        bias=(state<0?-law.Reverse:value)*g;
                        g+=1e-9;
                        break;
                    case "scr":
                        g=state==1?2:1e-9;
                        if(state==1)bias=value*g;
                        break;
                    case "regulator":
                        // The series pass element conducts between input and output.
                        // Ground senses the set point for either rail polarity.
                        g=1e-9;
                        if(state!=0)
                        {
                            if(d.Control!.Positive==d.A)from=n;else ret=p;
                            g=1/law.Ohms;
                            if(state==1)bias=value*g;
                            else
                            {
                                if(build){m[from,p]-=g;m[from,n]+=g;m[ret,p]+=g;m[ret,n]-=g;}
                                bias=-(double)(d.Limit??2)*g;
                            }
                        }
                        break;
                    case "mosfet":
                        var channel=channels[i];
                        g=channel.G+1e-9;
                        bias=channel.Bias;
                        if(build)
                        {
                            m[a,p]+=channel.Gm;m[a,n]-=channel.Gm;
                            m[b,p]-=channel.Gm;m[b,n]+=channel.Gm;
                        }
                        break;
                    case "bjt":
                        var stage=d.Stage!;
                        g=1e-9;
                        if(state==1)
                        {
                            double k=stage.Gain;
                            if(build){m[a,p]+=k;m[a,n]-=k;m[b,p]-=k;m[b,n]+=k;}
                            bias=k*stage.Knee;
                        }
                        if(state==2){g+=1/law.Ohms;bias=stage.Offset/law.Ohms;}
                        break;
                    case "photo":
                        // Linear transfer limited by collector saturation, or dark.
                        g=1e-9+(state==2?.02:0);
                        if(state==1)
                        {
                            double k=value/5;
                            if(build){m[a,p]+=k;m[a,n]-=k;m[b,p]-=k;m[b,n]+=k;}
                            bias=1.05*k;
                        }
                        break;
                    case "comparator":
                        ret=state==1?rail:b;
                        g=state==0?1e-9:state==1?.02:.08;
                        if(state==1 && build){m[a,rail]-=g;m[a,b]+=g;m[ret,rail]+=g;m[ret,b]-=g;}
                        break;
                    case "opamp":
                        // Norton output stage, gain referenced to V−. In saturation
                        // follow the rail, including a changing supply.
                        g=.02;
                        if(state==-2)g=1e-9;
                        else if(state<0)bias=.005*g;
                        else if(state>0)
                        {
                            if(build){m[a,rail]-=g;m[a,b]+=g;m[ret,rail]+=g;m[ret,b]-=g;}
                            bias=-(double)(d.Limit??1.5m)*g;
                        }
                        else if(build)
                        {
                            double k=value*g;
                            m[a,p]-=k;m[a,n]+=k;m[ret,p]+=k;m[ret,n]-=k;
                        }
                        break;
                    default:throw new DomainError("MODEL_MISSING",d.Id);
                }
                if(build){m[from,a]+=g;m[ret,b]+=g;m[from,b]-=g;m[ret,a]-=g;}
                rhs[from]+=bias;rhs[ret]-=bias;
            }
            if(build)Factor(m);
            Substitute(m,rhs);
            bool changed=false;
            for(int i=0;i<loads.Length;i++)
            {
                var d=loads[i];
                if(d.Model is "resistor" or "capacitor")continue;
                var (p,n,rail)=controls[i];
                double v=Voltage(rhs,d),input=rhs[p]-rhs[n],knee=(double)d.Value;
                var law=curves[i];
                int next=region[i];
                switch(d.Model)
                {
                    case "diode":
                        next=v>knee+1e-10?1:law.Reverse>0 && v< -law.Reverse-1e-10?-1:0;
                        break;
                    case "comparator":
                        next=rhs[rail]-rhs[Node(d.B)]<1.5?0:input<0?-1:knee>0?1:0;
                        break;
                    case "opamp":
                        double headroom=(double)(d.Limit??1.5m);
                        double supply=rhs[rail]-rhs[Node(d.B)];
                        next=supply<=1.505?-2:input*knee<.005?-1:input*knee>supply-headroom?1:0;
                        // With negative feedback, releasing one rail can make
                        // the open-loop estimate jump straight to the other.
                        // Test the closed-loop solution between the two.
                        if(next!=-2 && next*region[i]<0)next=0;
                        if(next==region[i])
                        {
                            double target=next==-2?0:Math.Clamp(input*knee,.005,supply-headroom);
                            bool draw=next!=-2 && target-v>1e-8;
                            if(draw!=sourcing[i]){sourcing[i]=draw;changed=true;}
                        }
                        break;
                    case "regulator":
                        double drop=(double)(d.Limit??2);
                        next=input<=drop?0:input>=knee+drop?1:2;
                        currents[i]=next==0?0:(Math.Min(knee,input-drop)-v)/law.Ohms;
                        break;
                    case "bjt":
                        var stage=d.Stage!;
                        double drive=stage.Gain*Math.Max(0,input-stage.Knee);
                        double saturated=(v-stage.Offset)/law.Ohms;
                        // With a floating clamp rail the active tangent can go
                        // negative. Try the saturated solution before cutting off.
                        next=drive<=1e-12 || region[i]!=1 && v<stage.Offset-1e-10?0:saturated<drive?2:1;
                        currents[i]=next==0?0:Math.Min(drive,saturated);
                        break;
                    case "mosfet":
                        // Square-law channel. Set the low-Vds slope from Rds(on)
                        // at 10 V. Reuse LU until the tangent needs updating.
                        double over=Math.Max(0,input-knee),k=1/(law.Ohms*(10-knee));
                        double x=Math.Clamp(v,0,over);
                        double current=k*(over*Math.Min(v,over)-.5*x*x);
                        currents[i]=current;
                        var old=channels[i];
                        if(Math.Abs(old.G*v+old.Gm*input-old.Bias-current)>1e-10+Math.Abs(current)*1e-7 ||
                            (over>0 && x==0 && old.G==0) || (over==0 && (old.G!=0 || old.Gm!=0)))
                        {
                            double slope=k*(over-x),gm=over>0?k*Math.Min(v,over):0;
                            channels[i]=(slope,gm,slope*v+gm*input-current);
                            changed=true;
                        }
                        break;
                    case "photo":
                        double expected=knee*Math.Max(0,input-1.05)/5;
                        next=expected<=1e-12?0:v*.02<expected?2:1;
                        break;
                    case "scr":
                        bool triggered=input>=.8-1e-9 && v>knee;
                        bool holding=region[i]==1 && 2*(v-knee)>=.005;
                        next=triggered || holding?1:0;
                        break;
                }
                if(next!=region[i]){region[i]=next;changed=true;}
            }
            // Settle nonlinear loads before testing compliance. Change one
            // regulator per pass so a series string can find its limiting unit.
            if(!changed)
            {
                int adjust=-1;
                double excess=0;
                for(int i=0;i<sources.Length;i++)
                {
                    var s=sources[i];
                    if(s.Limit==null || s.A==s.B)continue;
                    double error=limited[i]?Voltage(rhs,s)-(double)s.Value-1e-8:
                        rhs[Row(i)]-(double)s.Limit-1e-9;
                    if(error>excess){excess=error;adjust=i;}
                }
                if(adjust>=0){limited[adjust]=!limited[adjust];changed=true;}
            }
            if(changed){lu=null;continue;}
            for(int i=0;i<sources.Length;i++)
            {
                var s=sources[i];
                if(s.Limit==null)continue;
                if(rhs[Row(i)]< -1e-8 || Voltage(rhs,s)< -1e-8)
                    throw new DomainError("SOURCE_BACKFEED",s.Id+" is backfed. Check other sources and polarity.");
            }
            return rhs;
        }
        throw new DomainError("POWER_CONVERGENCE","Check competing sources and diode paths.");
    }

    // Read the solved branch at the same instant as the voltage probes.
    // Only connected loads enter this system. A missing lamp is dark.
    public LedReading[] LedCurrents(double[] point)
    {
        List<LedReading>? values=null;
        for(int i=0;i<loads.Length;i++)
        {
            var d=loads[i];
            if(d.Model!="diode" || d.Package is not {} pkg)continue;
            var part=PartCatalogue.Resolve(pkg.Number,pkg.Version);
            if(!part.IsLed && part.Model!="display")continue;
            double amps=curves[i].Amps(Voltage(point,d),(double)d.Value);
            (values??=[]).Add(new(d.Id,Math.Max(0,amps)));
        }
        return values?.ToArray()??[];
    }

    public double Voltage(double[] point,Device d)=>point[Node(d.A)]-point[Node(d.B)];
    public OutputReading[] Read(double[] point)
    {
        var result=new List<OutputReading>();
        for(int i=0;i<sources.Length;i++)
        {
            var d=sources[i];
            if(d.Limit==null)continue;
            result.Add(new(d.Id,limited[i]?"CC":"CV",Math.Max(0,Voltage(point,d)),Math.Max(0,point[Row(i)])));
        }
        return [..result];
    }

    // Reuse the pivoted factors for each interval until a diode or regulator
    // changes mode. Row and column zero are eliminated, never stamped as a wire.
    private void Factor(double[,] m)
    {
        swaps=new int[size];
        for(int k=1;k<size;k++)
        {
            int pivot=k;
            for(int i=k+1;i<size;i++)
                if(Math.Abs(m[i,k])>Math.Abs(m[pivot,k]))pivot=i;
            if(Math.Abs(m[pivot,k])<1e-15)
                throw new DomainError("POWER_SINGULAR","No unique solution. Check returns and sources.");
            swaps[k]=pivot;
            if(pivot!=k)for(int j=1;j<size;j++)(m[k,j],m[pivot,j])=(m[pivot,j],m[k,j]);
            for(int i=k+1;i<size;i++)
            {
                double f=m[i,k]/=m[k,k];
                if(f==0)continue;
                for(int j=k+1;j<size;j++)m[i,j]-=f*m[k,j];
            }
        }
    }

    private void Substitute(double[,] m,double[] v)
    {
        v[0]=0;
        for(int k=1;k<size;k++)(v[k],v[swaps[k]])=(v[swaps[k]],v[k]);
        for(int i=1;i<size;i++)
            for(int j=1;j<i;j++)v[i]-=m[i,j]*v[j];
        for(int i=size-1;i>=1;i--)
        {
            for(int j=i+1;j<size;j++)v[i]-=m[i,j]*v[j];
            v[i]/=m[i,i];
            if(!double.IsFinite(v[i]))throw new DomainError("NON_FINITE");
        }
    }
}
