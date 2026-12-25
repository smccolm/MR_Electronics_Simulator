using Workshop.Core;

namespace Workshop.Instruments;

// Backward Euler capacitor companions. Factor once for each load condition.
// Superposition gives the exact affine port relation I = g*V + bias per step.
// The port can then be driven in voltage or current limit without iteration.
internal sealed class DrivenNetwork
{
    private readonly record struct Branch(int A,int B,double Conductance,bool Cap);
    private readonly Branch[] branches;
    private readonly double[,] matrix;
    private readonly double[] gain;
    private readonly int size,a,b,reference;
    private readonly double port;
    public int Size=>size;

    public DrivenNetwork(Network network,int rate,double load)
    {
        var source=network.Devices.Single(d=>d.Model=="step");
        var ids=new Dictionary<string,int>{{source.B,0},{source.A,1}};
        foreach(var d in network.Devices){ids.TryAdd(d.A,ids.Count);ids.TryAdd(d.B,ids.Count);}
        size=ids.Count;
        if(size>66 || network.Devices.Length>256)throw new DomainError("MODEL_LIMIT");
        int Node(string? key)=>key!=null && ids.TryGetValue(key,out int k)?k:throw new DomainError("FLOATING_PROBE",key);
        a=Node(network.A);b=Node(network.B);reference=Node(network.Reference);
        var components=network.Devices.Where(d=>d.Model!="step").Select(d=>
            new Branch(ids[d.A],ids[d.B],d.Model=="capacitor"?(double)d.Value*rate*1e-6:1/(double)d.Value,
                d.Model=="capacitor")).ToList();
        if(load>0)components.Add(new(b,reference,1/load,false));
        branches=components.ToArray();
        matrix=new double[size,size];
        foreach(var p in branches)Stamp(matrix,p.A,p.B,p.Conductance);
        Factor(matrix,2);
        gain=new double[size];gain[1]=1;
        for(int i=2;i<size;i++)gain[i]=-matrix[i,1];
        Solve(matrix,gain,2);
        for(int i=1;i<size;i++)port+=matrix[1,i]*gain[i];
    }

    private static void Stamp(double[,] m,int i,int j,double y)
    {
        m[i,i]+=y;m[j,j]+=y;m[i,j]-=y;m[j,i]-=y;
    }
    private static void Factor(double[,] m,int first)
    {
        for(int i=first;i<m.GetLength(0);i++)
        for(int j=first;j<=i;j++)
        {
            double value=m[i,j];
            for(int k=first;k<j;k++)value-=m[i,k]*m[j,k];
            if(i==j && value<=0)throw new DomainError("FLOATING","Check the return path after fault injection.");
            m[i,j]=i==j?Math.Sqrt(value):value/m[j,j];
        }
    }
    private static void Solve(double[,] m,double[] x,int first)
    {
        for(int i=first;i<x.Length;i++)
        {
            for(int j=first;j<i;j++)x[i]-=m[i,j]*x[j];
            x[i]/=m[i,i];
        }
        for(int i=x.Length-1;i>=first;i--)
        {
            for(int j=i+1;j<x.Length;j++)x[i]-=m[j,i]*x[j];
            x[i]/=m[i,i];
        }
    }

    public (double A,double B,double Ma,double Terminal,bool Limited) Advance(double request,Source source,
        double[] last,double[] next)
    {
        Array.Clear(next);
        foreach(var p in branches)
        {
            if(!p.Cap)continue;
            double i=p.Conductance*(last[p.A]-last[p.B]);
            next[p.A]+=i;next[p.B]-=i;
        }
        double bias=-next[1];
        next[0]=next[1]=0;
        Solve(matrix,next,2);
        for(int j=2;j<size;j++)bias+=matrix[1,j]*next[j];
        double v=(request-source.Ohms*bias)/(1+source.Ohms*port);
        double amps=port*v+bias;
        bool limited=Math.Abs(amps)*1000>source.LimitMa;
        if(limited && port>0)
        {
            amps=Math.CopySign(source.LimitMa*.001,amps);
            v=(amps-bias)/port;
        }
        next[1]=v;
        for(int i=2;i<size;i++)next[i]+=gain[i]*v;
        return (next[a]-next[reference],next[b]-next[reference],amps*1000,v,limited);
    }

    // Disconnect the source, open the capacitors and inject one ampere
    // between B and Ref. Only the connected resistance island is relevant.
    public double? Equivalent()
    {
        if(b==reference)return 0;
        var island=new Dictionary<int,int>{{reference,0}};
        int count;
        do
        {
            count=island.Count;
            foreach(var p in branches.Where(p=>!p.Cap))
            {
                if(island.ContainsKey(p.A))island.TryAdd(p.B,island.Count);
                if(island.ContainsKey(p.B))island.TryAdd(p.A,island.Count);
            }
        }while(island.Count!=count);
        if(!island.ContainsKey(b))return null;
        var m=new double[count,count];var x=new double[count];
        foreach(var p in branches.Where(p=>!p.Cap && island.ContainsKey(p.A)))
            Stamp(m,island[p.A],island[p.B],p.Conductance);
        x[island[b]]=1;Factor(m,1);Solve(m,x,1);return x[island[b]];
    }
}
