using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

// The original fixture and the editable board share lighting and
// material helpers. All editable socket positions come from the contact map.
internal sealed partial class Breadboard
{
    private Node3D tray=null!, rails=null!, fitted=null!, ghost=null!;
    public bool IsWorkbench { get; private set; }
    public float Zoom { get; private set; }=1;
    private Vector2 pan;
    private const float PixelsPerUnit=29f, SocketHeight=.028f;
    private static readonly Vector3 Pivot=Vector3.Up*SocketHeight;
    private Vector2 ViewCenter=>Layout.BoardArea.GetCenter();
    internal bool HasPreview=>ghost.GetChildren().Any(node=>node is MeshInstance3D {Visible:true});
    private float inverseDistance;
    public BenchView Orientation=>new(Yaw,Tilt,Separation,Zoom,pan.X,pan.Y);
    public static readonly BenchView DefaultView=new(-7,56,0);
    private static Vector3 MountPoint(string id)
    {
        var h=BoardMap.Get(id);
        return new((h.X-15.5f)*Pitch,SocketHeight,h.Z2*.5f*Pitch);
    }
    private static Vector3 ClipTop(string name,string socket) => MountPoint(socket)+
        new Vector3(name=="B"?-.59f:-.24f,1.27f,name=="A"?-.55f:.45f);
    private static Vector3 Center(Seat s)
    {
        if(s.Stock() is { } part)
            return FootprintCenter(s)+Vector3.Up*Mm*(float)(part.Height*.5+(part.Model=="capacitor"?1.15:.4));
        var a=MountPoint(s.First);var b=MountPoint(s.Second);
        return s.Model is "step" or "supply" ? a+Vector3.Up*.93f :
            (a+b)*.5f+Vector3.Up*(s.Model switch{"capacitor"=>1.14f,"jumper"=>1.44f,_=>.55f});
    }
    private static Vector3[] WirePath(Vector3 a,Vector3 b)
    {
        var up=Vector3.Up;
        var span=b-a;
        return [a,a+up*.88f,a+up*1.26f+span*.09f,a+up*1.45f+span*.28f,
            b+up*1.45f-span*.28f,b+up*1.26f-span*.09f,b+up*.88f,b];
    }
    public Vector2[] ProjectWire(string first,string second)=>
        WirePath(MountPoint(first),MountPoint(second)).Select(p=>Project(tray.ToGlobal(p))).ToArray();
    public Vector2 ProjectSocket(string id)=>Project(tray.ToGlobal(MountPoint(id)));
    public Vector2 ProjectBody(Seat s)=>Project(tray.ToGlobal(Center(s)));
    public Vector2 ProjectClip(string name,string socket)=>Project(tray.ToGlobal(ClipTop(name,socket)));
    public Vector2 ProjectStrip(string id)=>Project(rails.ToGlobal(MountPoint(id)-Vector3.Up*.62f));

    // A point on the pivot plane and the view direction, in world space.
    // Socket picking and component inspection must use the same off-centre lens.
    private (Vector3 Point,Vector3 Ray) ViewRay(Vector2 screen)
    {
        var delta=(screen-ViewCenter-pan)/(PixelsPerUnit*Zoom);
        var basis=camera.Basis;
        var offset=basis.X*delta.X-basis.Y*delta.Y;
        return (Pivot+offset,offset*inverseDistance-basis.Z);
    }

    private Vector3? OnPlane(Vector2 screen,float height)
    {
        var (point,ray)=ViewRay(screen);
        if(ray.Y>=-1e-5f)return null;
        return point+ray*((tray.Position.Y+height-point.Y)/ray.Y);
    }

    private static string? NearestSocket(Vector3 point)
    {
        var x=point.X/Pitch+15.5f;
        var z=point.Z/Pitch;
        foreach(var hole in BoardMap.Holes)
            if(new Vector2(hole.X-x,hole.Z2*.5f-z).LengthSquared()<.46f*.46f)return hole.Id;
        return null;
    }

    // At the horizon socket rows overlap. With contacts exposed, the deck can
    // also be above the camera at shallow positive angles.
    public bool CanPick => Tilt>0 && camera.Position.Y>tray.Position.Y+SocketHeight;

    public string? SocketAt(Vector2 screen) =>
        CanPick && OnPlane(screen,SocketHeight) is Vector3 hit ? NearestSocket(hit) : null;

    public string? MoveBody(Seat seat,Vector2 from,Vector2 to)
    {
        float height=Center(seat).Y;
        if(!CanPick || OnPlane(from,height) is not Vector3 a || OnPlane(to,height) is not Vector3 b)return null;
        return NearestSocket(MountPoint(seat.First)+b-a);
    }

    public void EnableWorkbench(Node3D scene,BenchView view)
    {
        deck.Visible=strips.Visible=false;
        IsWorkbench=true;
        // Only the editable bench needs these scene-owned nodes.
        tray=new();rails=new();fitted=new();ghost=new();
        scene.AddChild(tray);scene.AddChild(rails);
        tray.AddChild(fitted);tray.AddChild(ghost);
        Box(tray,new(0,-.34f,0),new(23.48f,.45f,14.3f),"8d9b9d");
        Box(tray,new(0,-.1f,0),new(23.34f,.12f,14.18f),"bdc8c6");
        foreach(int side in new[]{-1,1})
        {
            Box(tray,new(0,-.065f,side*3.5f*Pitch),new(23.3f,.13f,5.66f*Pitch),"b5beba");
            Box(tray,new(0,-.065f,side*8*Pitch),new(23.3f,.13f,2.87f*Pitch),"acbbb8");
            Box(tray,new(0,-.026f,side*.62f*Pitch),new(23.22f,.06f,.09f),"7a898a");
        }
        foreach(var (name,sign,hex) in new[]{("P",-1,"dc533a"),("N",1,"2c74b1"),("Q",-1,"dc533a"),("S",1,"2c74b1")})
        foreach(var half in new[]{"1","16"})
        {
            var p=MountPoint(name+half);
            Box(tray,new(p.X+7*Pitch,.015f,p.Z+sign*.67f*Pitch),new(14.55f*Pitch,.022f,.064f),hex);
        }
        var holes=BoardMap.Holes.Select(h=>MountPoint(h.Id)).ToList();
        RepeatedBox(tray,holes.Select(p=>p-Vector3.Up*.02f).ToList(),new(.335f,.016f,.335f),"758889");
        RepeatedBox(tray,holes,new(.215f,.021f,.215f),"1d2e37");
        foreach(var strip in BoardMap.Holes.GroupBy(h=>h.Strip))
        {
            var a=MountPoint(strip.First().Id);var b=MountPoint(strip.Last().Id);
            Box(rails,(a+b)*.5f-Vector3.Up*.66f,new(Math.Abs(a.X-b.X)+.36f,.11f,Math.Abs(a.Z-b.Z)+.36f),Brass);
        }
        RepeatedBox(rails,holes.Select(h=>h-Vector3.Up*.61f).ToList(),new(.23f,.19f,.23f),"ba7a32");
        Frame(view);
    }

    public void Frame(BenchView view)
    {
        Yaw=view.Yaw%360;Zoom=Math.Clamp(view.Zoom,BenchView.MinZoom,BenchView.MaxZoom);
        Tilt=Math.Clamp(view.Tilt,-90,90);
        Separation=Math.Clamp(view.Separation,0,1);
        var basis=new Basis(Vector3.Up,Mathf.DegToRad(Yaw))*new Basis(Vector3.Right,Mathf.DegToRad(-Tilt));
        float limit=BenchView.PanLimit(Zoom);
        pan=new(Math.Clamp(view.PanX,-limit,limit),Math.Clamp(view.PanY,-limit,limit));
        tray.Position=Vector3.Up*Separation*2;rails.Position=-tray.Position;

        // Keep scale at the pivot independent of yaw, tilt and contact separation.
        // Shift the lens to the work area so panning never skews the viewing angle.
        var shift=(new Vector2(720,450)-ViewCenter-pan)*new Vector2(1,-1)/(PixelsPerUnit*Zoom);
        float height=Layout.Size.Y/(PixelsPerUnit*Zoom);
        if(Math.Abs(Tilt)==90)
        {
            inverseDistance=0;
            camera.SetOrthogonal(height,1,100);
            camera.Transform=new(basis,Pivot+basis.Z*50+basis.X*shift.X+basis.Y*shift.Y);
            return;
        }
        // Ease toward parallel projection near Plan, with bounded camera coordinates.
        float distance=52/Math.Max(.05f,Mathf.Cos(Mathf.DegToRad(Tilt)));
        inverseDistance=1/distance;
        camera.SetFrustum(height*.5f,shift*.5f,distance*.5f,distance*1.5f);
        camera.Transform=new(basis,Pivot+basis.Z*distance);
    }

    public BenchView ZoomAt(Vector2 cursor,float factor)
    {
        float zoom=Math.Clamp(Zoom*factor,BenchView.MinZoom,BenchView.MaxZoom);
        var nextPan=pan+(cursor-ViewCenter-pan)*(1-zoom/Zoom);
        return Orientation with {Zoom=zoom,PanX=nextPan.X,PanY=nextPan.Y};
    }

    public BenchView Fit()
    {
        // Bound the deck, contact strips and tall components at the current angle.
        var half=Layout.BoardArea.Size*.5f-new Vector2(16,10);
        float ratio=0;
        foreach(float x in new[]{-12.1f,12.1f})
        foreach(float z in new[]{-7.4f,7.4f})
        foreach(float y in new[]{-.75f-2*Separation,2+2*Separation})
        {
            var edge=Project(new(x,y,z))-ViewCenter-pan;
            ratio=Math.Max(ratio,Math.Max(Math.Abs(edge.X)/half.X,Math.Abs(edge.Y)/half.Y));
        }
        return Orientation with {PanX=0,PanY=0,Zoom=Math.Clamp(Zoom/ratio,BenchView.MinZoom,BenchView.MaxZoom)};
    }

    private static void Clear(Node3D layer)
    {
        foreach(Node3D child in layer.GetChildren()){child.Visible=false;child.QueueFree();}
    }

    public void BuildPhysical(Circuit c)=>BuildLayer(c,fitted,LinkedCircuit.Visible(c),installedHits);

    private void BuildLayer(Circuit c,Node3D layer,Placement? placement,List<HoverShape> shapes)
    {
        Clear(layer);
        shapes.Clear();
        if(placement==null)return;
        foreach(var (id,p) in placement.Seats)
        {
            if(layer==ghost && c.Board.Seats.GetValueOrDefault(id)==p)continue;
            int start=layer.GetChildCount();
            Mount(layer,p,p.Value??c.Drawing.Symbols.GetValueOrDefault(id)?.Value??0);
            RegisterShapes(layer,start,shapes,new(id,false));
        }
        foreach(var (name,socket) in placement.Clips)
        {
            if(layer==ghost && c.Board.Clips.GetValueOrDefault(name)==socket)continue;
            int start=layer.GetChildCount();
            Clip(layer,name,socket);
            RegisterShapes(layer,start,shapes,new(name,true));
        }
    }

    public void Hint(Circuit c,Placement? proposed)
    {
        BuildLayer(c,ghost,proposed,previewHits);
        if(proposed==null)return;
        var tint=new StandardMaterial3D{AlbedoColor=new Color("159b90a3"),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha};
        foreach(MeshInstance3D node in ghost.GetChildren())
            if(node.Visible){node.MaterialOverride=tint;node.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;}
    }

    private void Clip(Node3D owner,string name,string socket)
    {
        var a=MountPoint(socket);var b=ClipTop(name,socket);
        var axis=(b-a).Normalized();
        string color=name=="A"?"ed9531":name=="B"?"12aa90":"30475b";
        Rod(owner,a,a+axis*.48f,.044f,Silver);
        Rod(owner,a+axis*.4f,b,.131f,color);
        Rod(owner,b-axis*.16f,b,.153f,"253847");
    }

    private void Mount(Node3D layer,Seat seat,decimal value)
    {
        if(seat.Stock() is { } part){MountPackage(layer,seat,part);return;}
        var a=MountPoint(seat.First);var b=MountPoint(seat.Second);
        var axis=(b-a).Normalized();
        var up=Vector3.Up;
        var mid=(a+b)*.5f;
        var center=mid+up*.55f;
        if(seat.Model is "step" or "supply")
        {
            foreach(var (tip,s,color) in new[]{(a,-1,"e84836"),(b,1,"273543")})
            {
                Rod(layer,tip,tip+up*.34f,.063f,Silver);
                Rod(layer,tip+up*.28f,tip+up*.91f,.182f,color);
                if(seat.Supply is { } supply)
                    Rod(layer,tip+up*.65f,tip+up*.78f,.19f,supply.Alarm?"ffaf4f":supply.Enabled?"2ef7c5":"909eaa");
                Cable(layer,[tip+up*.86f,tip+up*1.16f,tip+up*1.39f+new Vector3(-.35f,0,s*.24f),
                    tip+up*1.56f+new Vector3(-1,0,s*.49f)],.085f,color);
            }
        }
        else if(seat.Model=="jumper")
        {
            Cable(layer,WirePath(a,b),.083f,seat.Color??Seat.Orange);
            foreach(var p in new[]{a,b})Rod(layer,p,p+up*.26f,.105f,"23323e");
        }
        else if(seat.Model=="capacitor")
        {
            Cable(layer,[a,a+up*.27f,center-axis*.17f],.047f,Silver);
            Cable(layer,[b,b+up*.27f,center+axis*.17f],.047f,Silver);
            Rod(layer,center,center+up*1.32f,.53f,"156495");
            Rod(layer,center+up*1.32f,center+up*1.36f,.48f,Silver);
            Rod(layer,center+up*.04f,center+up*.14f,.54f,"152e42");
            Rod(layer,center+axis*.51f+up*.13f,center+axis*.51f+up*1.27f,.056f,"b2d6e4");
            for(int sign=-1;sign<=1;sign+=2)
                Rod(layer,center+new Vector3(-.25f,1.36f,sign*.25f),center+new Vector3(.25f,1.36f,-sign*.25f),.018f,"384554");
        }
        else
        {
            Cable(layer,[a,a+up*.55f,b+up*.55f,b],.044f,Silver);
            Rod(layer,center-axis*.97f,center+axis*.97f,.256f,"ddbd8a");
            foreach(int sign in new[]{-1,1})
                Rod(layer,center+axis*(sign*.72f),center+axis*(sign*.96f),.284f,"e2c896");
            string[] colors=["202429","70361d","cb3026","ed841d","ebcb49","2b8652","285ac0","79379b","817e80","f5f5f2"];
            if(value<=0)return;
            int exp=(int)Math.Floor(Math.Log10((double)value))-1;
            double scaled=(double)value/Math.Pow(10,exp);
            int digits=(int)Math.Round(scaled);
            // Arbitrary precise values keep their printed rating in the inspector.
            if(Math.Abs(scaled-digits)>1e-6 || digits<10 || digits>99)return;
            string[] rings=[colors[digits/10],colors[digits%10],exp<0?Brass:colors[exp],Brass];
            for(int i=0;i<4;i++)
            {
                float t=i==3?.48f:-.65f+.29f*i;
                Rod(layer,center+axis*t,center+axis*(t+.135f),.264f,rings[i]);
            }
        }
    }
}
