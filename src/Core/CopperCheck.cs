namespace Workshop.Core;

public record CopperIssue(string Code,string[] Objects,string Detail);
public record PlaneContact(string Id,int Layer,string Plane,long Clearance,bool Connected);
public record BoardCheck(bool Ok,bool Placed,bool ReachesTp1,CopperIssue[] Issues,
    string[][] Islands,PlaneContact[] Planes,string[] Path);
public record BoardPlan(PcbLayout Layout,double AreaMm2,double LengthMm,int ViaCount,string Access,
    double EdgeMm,bool Allowed,string[] Constraints);

public static class CopperCheck
{
    public const long Minimum=200000;
    public const long Antipad=300000;
    private record Shape(string Id,string Net,int Mask,PcbPoint A,PcbPoint B,long Radius,bool Box=false);

    // Capsules for traces and drills, rectangles for SMD lands. Distances are
    // calculated in the local nanometre frame, without snapping to the display.
    private static double Distance(PcbPoint p,PcbPoint a,PcbPoint b)
    {
        double dx=b.X-a.X,dy=b.Y-a.Y;
        double t=dx==0 && dy==0?0:Math.Clamp(((p.X-a.X)*dx+(p.Y-a.Y)*dy)/(dx*dx+dy*dy),0,1);
        double x=p.X-a.X-t*dx,y=p.Y-a.Y-t*dy;
        return Math.Sqrt(x*x+y*y);
    }
    private static double Gap(Shape s,Shape t)
    {
        if(t.Box && !s.Box)return Gap(t,s);
        if(s.Box)
        {
            var a=s.A;var b=s.B;
            bool Inside(PcbPoint p)=>p.X>=a.X && p.X<=b.X && p.Y>=a.Y && p.Y<=b.Y;
            if(Inside(t.A) || Inside(t.B))return -t.Radius;
            PcbPoint[] corners=[a,new(b.X,a.Y),b,new(a.X,b.Y)];
            return Enumerable.Range(0,4).Min(i=>Gap(s with {A=corners[i],B=corners[(i+1)%4],Box=false},t));
        }
        static long Cross(PcbPoint p,PcbPoint q,PcbPoint r)=>
            (q.X-p.X)*(r.Y-p.Y)-(q.Y-p.Y)*(r.X-p.X);
        static bool Opposite(Shape a,Shape b)=>Math.Sign(Cross(a.A,a.B,b.A))*Math.Sign(Cross(a.A,a.B,b.B))<0;
        if(Opposite(s,t) && Opposite(t,s))return -s.Radius-t.Radius;
        double d=Math.Min(Math.Min(Distance(s.A,t.A,t.B),Distance(s.B,t.A,t.B)),
            Math.Min(Distance(t.A,s.A,s.B),Distance(t.B,s.A,s.B)));
        return d-s.Radius-t.Radius;
    }

    public static BoardCheck Inspect(PcbLayout l)=>Inspect(l,Pcb.Build(l));
    public static BoardCheck Inspect(PcbLayout l,CopperBoard b)
    {
        var issues=new List<CopperIssue>();
        var contacts=new List<PlaneContact>();
        var shapes=new List<Shape>();
        var neighbors=new Dictionary<string,SortedSet<string>>(StringComparer.Ordinal);
        int all=b.Stack.Sum(f=>1<<(f.Layer-1));
        bool placed=l.Package==l.Footprint;
        void Issue(string code,string detail,params string[] ids)=>issues.Add(new(code,ids,detail));
        void Join(string a,string d){neighbors[a].Add(d);neighbors[d].Add(a);}
        void Add(Shape s)
        {
            if(!neighbors.TryAdd(s.Id,new(StringComparer.Ordinal)))throw new DomainError("DUPLICATE_COPPER_ID");
            if((s.Mask&all)!=s.Mask || s.Mask==0)Issue("LAYER_ABSENT","Copper on a missing layer.",s.Id);
            if(new[]{s.A,s.B}.Any(p=>Math.Min(Math.Min(p.X,b.Width-p.X),Math.Min(p.Y,b.Height-p.Y))<s.Radius+250000))
                Issue("BOARD_EDGE",s.Id+" is too close to the edge.",s.Id);
            foreach(var other in shapes)
            {
                if((s.Mask&other.Mask)==0)continue;
                double gap=Gap(s,other);
                bool hole=s.Net=="" || other.Net=="";
                if(gap<=0 && !hole)Join(s.Id,other.Id);
                if((hole || s.Net!=other.Net) && gap<Minimum)
                {
                    string code=hole?"HOLE_CONFLICT":gap<=0?"COPPER_SHORT":"CLEARANCE";
                    Issue(code,other.Id+" and "+s.Id+" violate spacing.",other.Id,s.Id);
                }
            }
            shapes.Add(s);
        }
        if(!placed)Issue("FOOTPRINT_MISMATCH",Pcb.Package(l.Package).Name+" cannot use "+b.Land.Name+" lands.","U1");
        var body=new Shape("U1","",1,
            new(b.Center.X-b.Land.BodyX/2,b.Center.Y-b.Land.BodyY/2),
            new(b.Center.X+b.Land.BodyX/2,b.Center.Y+b.Land.BodyY/2),0,true);
        foreach(var p in b.Pads.Where(p=>p.Unit=="Test" && p.Side==1))
            if(Gap(body,new(p.Id,p.Net,1,p.At,p.At,p.Width/2))<Minimum)
                Issue("BODY_CONFLICT","U1 obstructs "+p.Id+".","U1",p.Id);
        foreach(var h in b.Holes)
            if(Gap(body,new("mount","",1,h.At,h.At,h.Diameter/2))<Minimum)
                Issue("BODY_CONFLICT","U1 overlaps a mounting hole.","U1");
        foreach(var hole in b.Holes.Select((h,i)=>(h,i)))
            Add(new("H"+(hole.i+1),"",all,hole.h.At,hole.h.At,hole.h.Diameter/2));
        foreach(var p in b.Pads)
        {
            int mask=p.Drill>0?all:1<<(p.Side-1);
            var c=p.At;
            if(p.Round)Add(new(p.Id,p.Net,mask,c,c,p.Width/2));
            else Add(new(p.Id,p.Net,mask,new(c.X-p.Width/2,c.Y-p.Height/2),new(c.X+p.Width/2,c.Y+p.Height/2),0,true));
        }
        foreach(var via in b.Vias)
        {
            if(via.Start!=1 || via.End!=4 || via.Drill<250000 || via.Diameter-via.Drill<250000)
            {
                Issue("VIA_SPAN","Only complete plated through holes with a valid ring are supported.",via.Id);
                continue;
            }
            Add(new(via.Id,via.Net,all,via.At,via.At,via.Diameter/2));
        }
        foreach(var track in b.Tracks)
        {
            if(track.Layer is not (1 or 4) || track.Start==track.End || track.Width<150000)
                Issue("TRACK_RULE","Use nonzero outer-layer signal tracks.",track.Id);
            Add(new(track.Id,track.Net,1<<(track.Layer-1),track.Start,track.End,track.Width/2));
        }
        // A barrel passes a plane but makes a joint only at a copper contact.
        foreach(var f in b.Stack.Where(f=>f.Plane!=null))
        {
            neighbors.Add(f.Name,new(StringComparer.Ordinal));
            foreach(var s in shapes.Where(s=>s.Mask==all && s.Net!=""))
            {
                bool fault=s.Id=="VY" && (f.Layer==2 && l.Fault=="Ground" || f.Layer==3 && l.Fault=="Power");
                bool joint=s.Net==f.Plane || fault;
                contacts.Add(new(s.Id,f.Layer,f.Plane!,joint?0:Antipad,joint));
                if(joint)Join(s.Id,f.Name);
                if(joint && s.Net!=f.Plane)Issue("PLANE_SHORT",s.Net+" shorts to "+f.Plane+" on L"+f.Layer+".",s.Id,f.Name);
            }
        }
        // Keep separate physical islands even when their intended net labels agree.
        Dictionary<string,string> Walk(string start)
        {
            var paths=new Dictionary<string,string>{{start,""}};
            var q=new Queue<string>();q.Enqueue(start);
            while(q.TryDequeue(out var id))
                foreach(var other in neighbors[id])if(paths.TryAdd(other,id))q.Enqueue(other);
            return paths;
        }
        var islands=new List<string[]>();
        var index=new Dictionary<string,int>();
        foreach(var id in neighbors.Keys)
        {
            if(index.ContainsKey(id))continue;
            var members=Walk(id).Keys.Order(StringComparer.Ordinal).ToArray();
            foreach(var m in members)index[m]=islands.Count;
            islands.Add(members);
        }
        foreach(var group in b.Pads.GroupBy(p=>p.Net))
            if(group.Select(p=>index[p.Id]).Distinct().Count()!=1)
                Issue("UNROUTED",group.Key+" has disconnected pads.",group.Select(p=>p.Id).ToArray());
        var from=Walk("U1.11");
        var path=new List<string>();
        if(from.ContainsKey("TP1"))
            for(string id="TP1";id!="";id=from[id])path.Add(id);
        path.Reverse();
        return new(issues.Count==0,placed,path.Count>0,[..issues],[..islands],[..contacts],[..path]);
    }

    public static BoardPlan[] Plans(PcbLayout layout)=>Pcb.Routes.Select(route=>
    {
        var proposed=Pcb.Candidate(layout,route);
        var b=Pcb.Build(proposed);var report=Inspect(proposed,b);
        var limits=report.Issues.Select(i=>i.Code).ToList();
        if(layout.Locked!=0)limits.Add("PCB_LOCKED");
        var test=b.Pads.Single(p=>p.Id=="TP1");
        double length=b.Tracks.Sum(t=>Distance(t.Start,t.End,t.End))/Pcb.Mm;
        return new BoardPlan(proposed,b.Width*(double)b.Height/1e12,Math.Round(length,3),b.Vias.Length,
            test.Side==4?"Back":"Front",(b.Width-test.At.X)/(double)Pcb.Mm,limits.Count==0,[..limits]);
    }).ToArray();
}
