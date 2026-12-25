using Workshop.Core;

namespace Workshop.Ngspice;

// Single grounded voltage step, linear R and C. Eliminate both known
// potentials. Factor the nodal conductance once for each distinct timestep.
internal static class Linear
{
    public static Trace Solve(Network n,CancellationToken cancel)
    {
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
            (A:nodes[d.A],B:nodes[d.B],C:d.Model=="capacitor",Value:(double)d.Value)).ToArray();

        Action<double[],double[]> Factor(double stepUs)
        {
            var g=new double[size,size];
            foreach(var p in parts)
            {
                double y=!p.C ? 1/p.Value : stepUs==0 ? 0 : p.Value/stepUs;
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
                for(int i=2;i<size;i++) outcome[i]=-g[i,1]*input;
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
        Factor(0)(old,next);
        double dcA=next[a]-next[reference],dcB=next[b]-next[reference];
        var advance=Factor(10);
        for(int i=1;i<count;i++)
        {
            cancel.ThrowIfCancellationRequested();
            ms[i]=i==1 ? .001 : (i-1)*.01;
            // Backward Euler companion model, with an explicit 1 us source edge.
            (i==1 ? Factor(1) : i==2 ? Factor(9) : advance)(old,next);
            chA[i]=next[a]-next[reference];
            chB[i]=next[b]-next[reference];
            (old,next)=(next,old);
        }
        return new(ms,chA,chB,dcA,dcB);
    }
}
