namespace Workshop.Core;

// All stored fabrication coordinates are signed nanometres. Layer 1 is the
// component side. The bottom is always L4 in the lesson, even on a 2-layer build.
public record LandPattern(string Code,string Name,string Part,string Mount,long BodyX,long BodyY,long Height,
    long Pitch,long Rows,long PadX,long PadY,long Drill,string Datasheet);
public readonly record struct PcbPoint(long X,long Y);
public record PcbPad(string Id,string Net,string Unit,PcbPoint At,long Width,long Height,long Drill,int Side,bool Round);
public record TraceLine(string Id,string Net,int Layer,PcbPoint Start,PcbPoint End,long Width);
public record Barrel(string Id,string Net,PcbPoint At,long Diameter,long Drill,int Start,int End);
public record Foil(int Layer,string Name,string? Plane,long Z);
public record PcbHole(PcbPoint At,long Diameter);
public record CopperBoard(long Width,long Height,LandPattern Land,PcbPoint Center,Foil[] Stack,
    PcbPad[] Pads,TraceLine[] Tracks,Barrel[] Vias,PcbHole[] Holes);
public record PcbLayout(string Package="N",string Footprint="N",int Layers=4,string Route="Back",
    long OffsetX=0,long OffsetY=0,long ViaX=28000000,long ViaY=13000000,
    string Fault="None",int Locked=0);
public record PcbStep(string Action,string? Value=null,long X=0,long Y=0,int Layer=0);
public record PcbView(string Mode="Stack",bool Back=false,int Turns=0,int Visible=15,int Solo=0,
    int[]? Opacity=null,int Gap=66,int Depth=0,bool Components=true,bool Labels=true,string Net="Y")
{
    public PcbView Validate()
    {
        if(Mode is not ("Plan" or "Stack" or "Section" or "Package") || Turns is <0 or >3 ||
           Visible is <0 or >15 || Solo is <0 or >4 || Depth is <0 or >4 || Gap is <0 or >100 ||
           Opacity!=null && (Opacity.Length!=4 || Opacity.Any(p=>p is <0 or >100)) ||
           !Pcb.Nets.Contains(Net))throw new DomainError("PCB_VIEW");
        return this;
    }
    public int Alpha(int layer)
    {
        if((Visible&(1<<(layer-1)))==0 || Solo!=0 && layer!=Solo)return 0;
        int a=Opacity?[layer-1]??100;
        return Depth==0 || Depth==layer?a:a/6;
    }
}

public static class Pcb
{
    public const long Mm=1000000;
    public const string Datasheet="https://www.ti.com/lit/ds/symlink/sn74hc00.pdf";
    public static readonly LandPattern[] Packages=[
        new("N","PDIP-14","SN74HC00N","Through-hole",6400000,19300000,4600000,2540000,7620000,1600000,1600000,1000000,Datasheet),
        new("D","SOIC-14","SN74HC00D","Surface mount",3900000,8700000,1750000,1270000,5400000,1550000,600000,0,Datasheet),
        new("PW","TSSOP-14","SN74HC00PW","Surface mount",4400000,5000000,1200000,650000,5800000,1500000,450000,0,Datasheet)];
    public static readonly string[] Nets=["A","B","P","Q","R","Y","GND","VCC"];
    public static readonly string[] Routes=["Back","Front","Compact"];
    public static LandPattern Package(string code)=>Packages.FirstOrDefault(p=>p.Code==code)??throw new DomainError("PCB_PACKAGE");
    public static bool Locked(PcbLayout layout,int layer)=>(layout.Locked&(1<<(layer-1)))!=0;

    public static PcbLayout Apply(PcbLayout old,PcbStep? step)
    {
        if(step==null)throw new DomainError("PCB_STEP");
        string v=step.Value??"";
        if(step.Action=="lock")
        {
            if(step.Layer is <1 or >4 || old.Layers==2 && step.Layer is 2 or 3)throw new DomainError("PCB_LAYER");
            return old with {Locked=old.Locked^(1<<(step.Layer-1))};
        }
        // Rerouting U1 changes both faces and all plated plane clearances.
        if(old.Locked!=0 && step.Action!="package")throw new DomainError("PCB_LOCKED","Unlock the affected stack before changing copper.");
        var result=step.Action switch
        {
            "package"=>old with {Package=Package(v).Code},
            "place"=>old with {Footprint=old.Package,OffsetX=step.X,OffsetY=step.Y},
            "move" when old.Package==old.Footprint=>old with {OffsetX=step.X,OffsetY=step.Y},
            "via" when old.Route!="Front"=>old with {ViaX=step.X,ViaY=step.Y},
            "stack" when step.Layer is 2 or 4=>old with {Layers=step.Layer,Fault="None"},
            "fault" when v=="None" || old.Route!="Front" && (v=="Open" || old.Layers==4 && v is "Ground" or "Power")=>old with {Fault=v},
            "plan" when Routes.Contains(v)=>Candidate(old,v),
            _=>throw new DomainError("PCB_ACTION","Check the action, package placement and active layers.")
        };
        Validate(result);
        if(step.Action is "place" or "move" or "via" or "plan")
        {
            var check=CopperCheck.Inspect(result);
            if(!check.Ok)throw new DomainError(check.Issues[0].Code,check.Issues[0].Detail);
        }
        return result;
    }
    public static PcbLayout Candidate(PcbLayout layout,string name)=>layout with
    {
        Route=name,OffsetX=name=="Compact"?-2*Mm:0,OffsetY=0,
        ViaX=name=="Compact"?24*Mm:28*Mm,ViaY=13*Mm,Fault="None"
    };
    public static void Validate(PcbLayout l)
    {
        Package(l.Package);Package(l.Footprint);
        if(!Routes.Contains(l.Route) || l.Layers is not (2 or 4) || l.Locked is <0 or >15 ||
           l.Layers==2 && (l.Locked&6)!=0 || l.Fault is not ("None" or "Open" or "Ground" or "Power") ||
           l.Route=="Front" && l.Fault!="None" || l.Layers==2 && l.Fault is "Ground" or "Power" ||
           l.OffsetX is < -10000000 or >10000000 || l.OffsetY is < -8000000 or >8000000 ||
           l.ViaX is <0 or >44000000 || l.ViaY is <0 or >26000000)throw new DomainError("PCB_GEOMETRY");
    }

    public static CopperBoard Build(PcbLayout layout)
    {
        Validate(layout);
        var land=Package(layout.Footprint);
        long x=15*Mm+layout.OffsetX,y=13*Mm+layout.OffsetY;
        long width=(layout.Route=="Compact"?36:44)*Mm;
        bool plated=land.Drill!=0;
        var pads=new List<PcbPad>();var tracks=new List<TraceLine>();var vias=new List<Barrel>();
        var pins=LogicDesign.Flatten(Circuit.LabA(),"Xor").PinMap;
        for(int i=1;i<=14;i++)
        {
            string net=i==7?"GND":i==14?"VCC":pins.Single(t=>t.Value.Contains(i.ToString())).Key;
            var pt=new PcbPoint(x+(i<=7?-1:1)*land.Rows/2,y+(i<=7?i-4:11-i)*land.Pitch);
            string gate=i switch{<=3=>"U1A",<=6=>"U1B",7 or 14=>"Supply",<=10=>"U1C",_=>"U1D"};
            pads.Add(new("U1."+i,net,gate,pt,land.PadX,land.PadY,land.Drill,1,plated));
        }
        PcbPoint Pin(int n)=>pads[n-1].At;
        PcbPoint Test(string name,string net,long a,long b,int side=1,bool hole=true)
        {
            var pt=new PcbPoint(a,b);
            pads.Add(new(name,net,"Test",pt,2000000,2000000,hole?900000:0,side,true));return pt;
        }
        void Path(int layer,string net,params PcbPoint[] points)
        {
            for(int i=1;i<points.Length;i++)
                if(points[i-1]!=points[i])tracks.Add(new("T"+(tracks.Count+1),net,layer,points[i-1],points[i],200000));
        }
        PcbPoint Escape(int n,long dx)
        {
            if(plated)return Pin(n);
            var point=new PcbPoint(x+dx,Pin(n).Y);
            string net=pads[n-1].Net;
            Path(1,net,Pin(n),point);vias.Add(new("V"+n,net,point,600000,300000,1,4));return point;
        }
        // Leave two clear routing channels down the center of the package.
        long left=x-1200000,outer=x-6100000;
        var a=Test("TPA","A",3*Mm,6*Mm);
        Path(1,"A",a,new(outer,Pin(1).Y),Pin(1));
        Path(1,"A",new(outer,Pin(1).Y),new(outer,Pin(4).Y),Pin(4));
        Path(1,"B",Pin(2),new(x,Pin(2).Y),new(x,Pin(10).Y),Pin(10));
        Path(4,"B",Escape(2,-4600000),Test("TPB","B",3*Mm,18*Mm));
        Path(1,"P",Pin(3),new(left,Pin(3).Y),new(left,Pin(5).Y),Pin(5));
        Path(1,"P",new(left,Pin(5).Y),new(left,Pin(9).Y),Pin(9));
        var q0=Escape(6,-4600000);var q1=Escape(12,1200000);
        Path(4,"Q",q0,new(x,q0.Y),new(x,q1.Y),q1);
        var r0=Escape(8,1200000);var r1=Escape(13,4600000);
        Path(4,"R",r0,new(x+5500000,r0.Y),new(x+5500000,r1.Y),r1);
        Path(1,"VCC",Pin(14),Test("TPV","VCC",19*Mm,2*Mm));
        Path(1,"GND",Pin(7),Test("TPG","GND",11*Mm,24*Mm));
        bool front=layout.Route=="Front";
        var tp=Test("TP1","Y",width-(layout.Route=="Compact"?3:5)*Mm,18*Mm,front?1:4,false);
        if(front)Path(1,"Y",Pin(11),new(28*Mm,Pin(11).Y),tp);
        else
        {
            var v=new PcbPoint(layout.ViaX,layout.ViaY);
            vias.Add(new("VY","Y",v,1000000,450000,1,4));
            Path(1,"Y",Pin(11),v);
            if(layout.Fault!="Open")Path(4,"Y",v,tp);
        }
        Foil[] stack=[new(1,"F.Cu",null,0),new(2,"In1.Cu","GND",240000),
            new(3,"In2.Cu","VCC",1360000),new(4,"B.Cu",null,1600000)];
        return new(width,26*Mm,land,new(x,y),layout.Layers==4?stack:[stack[0],stack[3]],
            [..pads],[..tracks],[..vias],[new(new(width-3*Mm,3*Mm),2200000),new(new(3*Mm,23*Mm),2200000)]);
    }
}
