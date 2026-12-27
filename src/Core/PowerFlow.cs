namespace Workshop.Core;

// Modified nodal analysis. Positive source current is delivered to A from B.
// Each electrically separate island has its own local datum. The datums do
// not connect islands and may never be used to take a cross-island reading.
public sealed class PowerFlow
{
    private readonly Device[] sources,loads;
    private readonly Dictionary<string,int> index=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> references=new(StringComparer.Ordinal);
    private readonly bool[] limited,conducting;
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
                throw new DomainError("SOURCE_CONFLICT",ids+" form a source loop. Separate outputs or switch one off.");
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
        conducting=new bool[loads.Length];
    }

    private int Row(int i)=>size-sources.Length+i;
    public double[] Solve(bool high=true,double stepUs=0,double[]? previous=null)
    {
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
                double g=d.Model switch
                {
                    "resistor"=>1/value,
                    "capacitor"=>stepUs==0?0:value/stepUs,
                    "diode"=>1e-9+(conducting[i]?0.1:0),
                    _=>throw new DomainError("MODEL_MISSING",d.Id)
                };
                if(build)
                {
                    m[a,a]+=g;m[b,b]+=g;m[a,b]-=g;m[b,a]-=g;
                }
                double bias=conducting[i]?value/10:
                    d.Model=="capacitor" && previous!=null?g*(previous[a]-previous[b]):0;
                rhs[a]+=bias;rhs[b]-=bias;
            }
            if(build)Factor(m);
            Substitute(m,rhs);
            bool changed=false;
            for(int i=0;i<loads.Length;i++)
            {
                var d=loads[i];
                if(d.Model!="diode")continue;
                bool on=Voltage(rhs,d)>(double)d.Value+1e-10;
                if(on!=conducting[i]){conducting[i]=on;changed=true;}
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
                    throw new DomainError("SOURCE_BACKFEED",s.Id+" would absorb power. Check polarity and other sources.");
            }
            return rhs;
        }
        throw new DomainError("POWER_CONVERGENCE","Check competing sources and diode paths.");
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
                throw new DomainError("POWER_SINGULAR","No unique operating point. Check returns and source wiring.");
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
