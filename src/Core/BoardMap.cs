using System.Collections.Immutable;

namespace Workshop.Core;

public enum BreadboardType { Compact, Jameco3220 }

public sealed record Hole(string Id,int X,int Z2,string Strip)
{
    public long Xnm => X*2540000L;
    public long Znm => Z2*1270000L;
    public double Distance(Hole other) => Math.Sqrt(Math.Pow(X-other.X,2)+Math.Pow((Z2-other.Z2)*.5,2));
}

// The layout belongs to the placement. Socket names are unique across the
// layouts so detached seats (previews, kits and captures) retain their geometry.
public sealed class BoardLayout
{
    public ImmutableArray<Hole> Holes {get;}
    public ImmutableArray<Hole> Points {get;}
    public ReadOnlySpan<Hole> Posts=>Points.AsSpan(Holes.Length,Points.Length-Holes.Length);
    public float CenterX {get;}
    private readonly Dictionary<string,Hole> byId;
    private readonly Dictionary<(int,int),Hole> grid;

    internal BoardLayout(ImmutableArray<Hole> holes,float centerX,params Hole[] posts)
    {
        Holes=holes;
        Points=posts.Length==0?holes:holes.AddRange(posts);
        CenterX=centerX;
        byId=Points.ToDictionary(h=>h.Id,StringComparer.Ordinal);
        grid=holes.ToDictionary(h=>(h.X,h.Z2));
    }
    internal Hole? Find(string? id)=>id==null?null:byId.GetValueOrDefault(id);
    public Hole Get(string? id)=>Find(id)??throw new DomainError("INVALID_SOCKET",id);
    public Hole? At(int x,int z2)=>grid.GetValueOrDefault((x,z2));
}

public static class BoardMap
{
    public const string Banks="PNABCDEFGHIJQS";
    public const int Rows=30;
    private static readonly int[] Z2=[-17,-15,-11,-9,-7,-5,-3,3,5,7,9,11,15,17];
    private static ImmutableArray<Hole> Make()
    {
        var list=new List<Hole>();
        for(int i=0;i<Banks.Length;i++)
        for(int row=1;row<=Rows;row++)
        {
            char c=Banks[i];
            string strip=c switch
            {
                >= 'A' and <= 'E'=>"AE"+row,
                >= 'F' and <= 'J'=>"FJ"+row,
                _=>c.ToString()
            };
            list.Add(new(c.ToString()+row,row,Z2[i],strip));
        }
        return [..list];
    }
    public static readonly BoardLayout Compact=new(Make(),15.5f);
    public static readonly BoardLayout Jameco=MakeJameco();
    public static readonly ImmutableArray<Hole> Holes=Compact.Holes;
    public static BoardLayout For(BreadboardType type)=>type switch
    {
        BreadboardType.Compact=>Compact,
        BreadboardType.Jameco3220=>Jameco,
        _=>throw new DomainError("INVALID_BREADBOARD")
    };

    // WBU-208-R viewed with the binding posts on the right. Row 1 is
    // nearest the transverse buses. All coordinates are in 0.1 inch pitches.
    private static BoardLayout MakeJameco()
    {
        var holes=ImmutableArray.CreateBuilder<Hole>(3220);
        for(int bank=1;bank<=4;bank++)
        foreach(char c in "ABCDEFGHIJ")
        for(int row=1;row<=63;row++)
        {
            int z=36*bank-90+Z2[c-'A'+2];
            holes.Add(new($"{c}{row}-{bank}",64-row,z,$"{(c<='E'?"AE":"FJ")}{row}-{bank}"));
        }
        // Moulded gaps every five holes do not break the underlying conductor.
        for(int bus=1;bus<=7;bus++)
        foreach(char line in "NP")
        for(int i=0;i<50;i++)
        {
            int step=i+i/5-29;
            int offset=line=='N'?-1:1;
            int x=bus<=5?32-step:(bus==6?71:67)-(offset+1)/2;
            int z=bus<=5?36*(bus-3)+offset:2*step;
            holes.Add(new($"{line}{i+1}-{bus}",x,z,$"{line}-{bus}"));
        }
        // The banana jack and wire lug are two entries on one terminal.
        var posts=new List<Hole>();
        foreach(var (name,z) in new[]{("VA",0),("VB",20),("VC",40),("GND",60)})
        {
            posts.Add(new(name,85,z,name));
            posts.Add(new(name+"-L",82,z,name));
        }
        return new(holes.MoveToImmutable(),43,[..posts]);
    }

    public static Hole Get(string? id)=>Compact.Find(id)??Jameco.Get(id);
    public static bool IsPost(Hole h)=>h.Strip is "VA" or "VB" or "VC" or "GND";
    public static BoardLayout LayoutOf(Hole h)=>Compact.Find(h.Id)!=null?Compact:Jameco;
    public static string? Shift(string id,int dx,int dz2)
    {
        var h=Get(id);
        return LayoutOf(h).At(h.X+dx,h.Z2+dz2)?.Id;
    }
    public static string? Rotate(string pivot,string tip)
    {
        var a=Get(pivot); var b=Get(tip);
        return Shift(pivot,(a.Z2-b.Z2)/2,2*(b.X-a.X));
    }
}
