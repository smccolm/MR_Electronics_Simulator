using Workshop.Core;

namespace Workshop.Ngspice;

// Single grounded voltage step, linear R and C plus piecewise conducting diodes. Eliminate both known
// potentials. Factor the nodal conductance once for each distinct timestep.
internal static class Linear
{
    internal static void Ratings(Network n,Placement? board,Func<Device,double> voltage)
    {
        if(board!=null || n.Rated!=null || n.Devices.Any(d=>d.Package!=null))
        {
            foreach(var d in n.Devices)
            {
                var pin=d.Package??board?.Seats.GetValueOrDefault(d.Id)?.Package;
                if(pin==null && n.Rated?.Contains(d.Id)!=true)continue;
                var part=pin==null?null:PartCatalogue.Resolve(pin.Number,pin.Version);
                double bias=voltage(d);
                if(d.Model=="capacitor" && bias < -1e-6)
                    throw new DomainError("REVERSE_BIAS",d.Id+" is reversed. Put pin 1 (+) at the higher DC voltage.");
                if(d.Model=="capacitor" && bias>(part?.Volts??25)+1e-6 || d.Model=="resistor" && bias*bias/(double)d.Value>(part?.Watts??.25)+1e-6 ||
                    d.Model=="diode" && (bias < -(part?.Volts??75)-1e-6 || (bias-(double)d.Value)/10>(part?.Amps??.3)+1e-6))
                    throw new DomainError("PART_LIMIT",d.Id+" exceeds its DC rating. Check the source and load.");
            }
        }
    }

    // DC rails have already settled when a separate stimulus begins.
    // The power panel and both probe channels use the same circuit equations.
    private static Trace Powered(Network n,CancellationToken cancel,Placement? board)
    {
        var flow=new PowerFlow(n.Devices);
        var dc=flow.Solve();
        Ratings(n,board,d=>flow.Voltage(dc,d));
        bool pulse=n.Devices.Any(d=>d.Model=="step");
        var point=pulse?flow.Solve(false):dc;
        int a=flow.Node(n.A!),b=flow.Node(n.B!),r=flow.Node(n.Reference!);
        const int count=5003;
        var ms=new double[count];var va=new double[count];var vb=new double[count];
        for(int i=0;i<count;i++)
        {
            cancel.ThrowIfCancellationRequested();
            ms[i]=i==0?0:i==1?.001:(i-1)*.01;
            if(i>0 && pulse)point=flow.Solve(true,i==1?1:i==2?9:10,point);
            va[i]=point[a]-point[r];vb[i]=point[b]-point[r];
        }
        return new(ms,va,vb,dc[a]-dc[r],dc[b]-dc[r]);
    }

    public static Trace Solve(Network n,CancellationToken cancel,Placement? board=null)
    {
        if(n.Devices.Any(d=>d.Model=="supply"))return Powered(n,cancel,board);
        var supply=n.Devices.Single(d=>d.Model=="step");
        var nodes=new Dictionary<string,int> { [n.Ground!]=0,[supply.A]=1 };
        foreach(var d in n.Devices)
        {
            nodes.TryAdd(d.A,nodes.Count);
            nodes.TryAdd(d.B,nodes.Count);
        }
        int size=nodes.Count;
        int a=nodes[n.A!],b=nodes[n.B!],reference=nodes[n.Reference!];
        double input=(double)supply.Value;
        var parts=n.Devices.Where(d=>d.Model!="step").Select(d=>
            (A:nodes[d.A],B:nodes[d.B],C:d.Model=="capacitor",Diode:d.Model=="diode",Value:(double)d.Value)).ToArray();

        var conducting=new bool[parts.Length];
        var diodes=Enumerable.Range(0,parts.Length).Where(i=>parts[i].Diode).ToArray();
        Action<double[],double[]> Factor(double stepUs)
        {
            var g=new double[size,size];
            var bias=new double[size];
            for(int k=0;k<parts.Length;k++)
            {
                var p=parts[k];
                if(p.Diode && conducting[k])
                {
                    bias[p.A]+=p.Value/10;
                    bias[p.B]-=p.Value/10;
                }
                double y=p.Diode ? 1e-9+(conducting[k] ? 0.1 : 0) : !p.C ? 1/p.Value : stepUs==0 ? 0 : p.Value/stepUs;
                g[p.A,p.A]+=y; g[p.B,p.B]+=y;
                g[p.A,p.B]-=y; g[p.B,p.A]-=y;
            }
            // Positive definite for a connected passive network with a DC path.
            for(int i=2;i<size;i++)
            for(int j=2;j<=i;j++)
            {
                double sum=g[i,j];
                for(int k=2;k<j;k++) sum-=g[i,k]*g[j,k];
                if(i==j && sum<=0) throw new DomainError("SINGULAR",nodes.First(e=>e.Value==i).Key);
                g[i,j]=i==j ? Math.Sqrt(sum) : sum/g[j,j];
            }
            return (last,outcome)=>
            {
                outcome[1]=input;
                for(int i=2;i<size;i++) outcome[i]=bias[i]-g[i,1]*input;
                if(stepUs>0)
                    foreach(var p in parts)
                        if(p.C)
                        {
                            double current=p.Value/stepUs*(last[p.A]-last[p.B]);
                            if(p.A>=2) outcome[p.A]+=current;
                            if(p.B>=2) outcome[p.B]-=current;
                        }
                for(int i=2;i<size;i++)
                {
                    for(int j=2;j<i;j++) outcome[i]-=g[i,j]*outcome[j];
                    outcome[i]/=g[i,i];
                }
                for(int i=size-1;i>=2;i--)
                {
                    for(int j=i+1;j<size;j++) outcome[i]-=g[j,i]*outcome[j];
                    outcome[i]/=g[i,i];
                    if(!double.IsFinite(outcome[i])) throw new DomainError("NON_FINITE");
                }
            };
        }

        const int count=5003;
        var ms=new double[count];
        var chA=new double[count];
        var chB=new double[count];
        var old=new double[size];
        var next=new double[size];
        // Reuse the factorization until a diode crosses its knee. Never emit
        // a partial trace when an active set fails to settle.
        Action<double[],double[]>? advance=null;
        void SolveStep(int step)
        {
            for(int pass=0;pass<32;pass++)
            {
                cancel.ThrowIfCancellationRequested();
                var solve=step==10 ? (advance??=Factor(step)) : Factor(step);
                solve(old,next);
                bool settled=true;
                foreach(int k in diodes)
                {
                    var p=parts[k];
                    var on=next[p.A]-next[p.B]>p.Value+1e-10;
                    if(on==conducting[k])continue;
                    conducting[k]=on;settled=false;advance=null;
                }
                if(settled)return;
            }
            throw new DomainError("DIODE_CONVERGENCE","Diodes did not settle. Check the circuit.");
        }
        SolveStep(0);
        Ratings(n,board,d=>next[nodes[d.A]]-next[nodes[d.B]]);
        double dcA=next[a]-next[reference],dcB=next[b]-next[reference];
        for(int i=1;i<count;i++)
        {
            cancel.ThrowIfCancellationRequested();
            ms[i]=i==1 ? .001 : (i-1)*.01;
            // Backward Euler companion model, with an explicit 1 us source edge.
            SolveStep(i==1?1:i==2?9:10);
            chA[i]=next[a]-next[reference];
            chB[i]=next[b]-next[reference];
            (old,next)=(next,old);
        }
        return new(ms,chA,chB,dcA,dcB);
    }
}
