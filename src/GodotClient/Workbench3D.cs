using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

// The original fixture and the editable board share lighting, projection and
// material helpers. All editable socket positions come from the contact map.
internal sealed partial class Breadboard
{
    private Node3D tray=null!, rails=null!, fitted=null!, ghost=null!;
    public bool IsWorkbench { get; private set; }
    public float Zoom { get; private set; }=1;
    private Vector2 pan;
    public BenchView Orientation=>new(Yaw,Tilt,Separation,Zoom,pan.X,pan.Y);
    public static readonly BenchView DefaultView=new(-7,56,0);
    private static Vector3 MountPoint(string id)
    {
        var h=BoardMap.Get(id);
        return new((h.X-15.5f)*Pitch,.028f,h.Z2*.5f*Pitch);
    }
    private static Vector3 ClipTop(string name,string socket) => MountPoint(socket)+
        new Vector3(name=="B"?-.59f:-.24f,1.27f,name=="A"?-.55f:.45f);
    private static Vector3 Center(Seat s)
    {
        var a=MountPoint(s.First);var b=MountPoint(s.Second);
        return s.Model=="step" ? a+Vector3.Up*.93f :
            (a+b)*.5f+Vector3.Up*(s.Model switch{"capacitor"=>1.14f,"jumper"=>1.44f,_=>.55f});
    }
    public Vector2 ProjectSocket(string id)=>camera.UnprojectPosition(tray.ToGlobal(MountPoint(id)));
    public Vector2 ProjectBody(Seat s)=>camera.UnprojectPosition(tray.ToGlobal(Center(s)));
    public Vector2 ProjectClip(string name,string socket)=>camera.UnprojectPosition(tray.ToGlobal(ClipTop(name,socket)));
    public Vector2 ProjectStrip(string id)=>camera.UnprojectPosition(rails.ToGlobal(MountPoint(id)-Vector3.Up*.62f));

    public string? SocketAt(Vector2 p,float multiplier=1)
    {
        if(Tilt<20)return null;
        string? best=null;
        float radius=Pitch*900/camera.Size*.46f*multiplier;
        var origin=ProjectSocket("A1");
        var u=ProjectSocket("A2")-origin;
        var v=ProjectSocket("B1")-origin;
        var rel=p-origin;
        float x=rel.Cross(v)/u.Cross(v);
        float z=u.Cross(rel)/u.Cross(v);
        foreach(var h in BoardMap.Holes)
        {
            if(Mathf.Abs(h.X-1-x)>.5f*multiplier || Mathf.Abs((h.Z2+11)*.5f-z)>.5f*multiplier)continue;
            float d=ProjectSocket(h.Id).DistanceTo(p);
            if(d<radius){radius=d;best=h.Id;}
        }
        return best;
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
        Yaw=view.Yaw%360;Zoom=Math.Clamp(view.Zoom,.7f,1.65f);
        Tilt=Math.Clamp(view.Tilt,-90,90);
        if(Math.Abs(Tilt)<20)Tilt=Tilt<0?-20:20;
        Separation=Math.Clamp(view.Separation,0,1);
        var basis=new Basis(Vector3.Up,Mathf.DegToRad(Yaw))*new Basis(Vector3.Right,Mathf.DegToRad(-Tilt));
        float Span(Vector3 axis)=>Math.Abs(axis.X)*24.2f+Math.Abs(axis.Z)*14.85f+Math.Abs(axis.Y)*(2.25f+Separation*4);
        float unit=Math.Max(Span(basis.X)/920,Span(basis.Y)/479)/Zoom;
        camera.Size=unit*900;
        pan=new(Math.Clamp(view.PanX,-480,480),Math.Clamp(view.PanY,-240,240));
        tray.Position=Vector3.Up*Separation*2;rails.Position=-tray.Position;
        camera.Transform=new Transform3D(basis,Vector3.Up*.47f+basis.Z*50+(basis.X*(222+pan.X)-basis.Y*(47-pan.Y))*unit);
    }

    private static void Clear(Node3D layer)
    {
        foreach(Node3D child in layer.GetChildren()){child.Visible=false;child.QueueFree();}
    }

    public void BuildPhysical(Circuit c)
    {
        Clear(fitted);
        foreach(var (id,p) in c.Board.Seats) Mount(fitted,p,c.Drawing.Symbols.GetValueOrDefault(id)?.Value??0);
        foreach(var (name,socket) in c.Board.Clips) Clip(fitted,name,socket);
    }

    public void Hint(Circuit c,Placement? proposed)
    {
        Clear(ghost);
        if(proposed==null)return;
        foreach(var (id,p) in proposed.Seats)
            if(c.Board.Seats.GetValueOrDefault(id)!=p) Mount(ghost,p,c.Drawing.Symbols.GetValueOrDefault(id)?.Value??0);
        foreach(var (name,socket) in proposed.Clips)
            if(c.Board.Clips.GetValueOrDefault(name)!=socket) Clip(ghost,name,socket);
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
        var a=MountPoint(seat.First);var b=MountPoint(seat.Second);
        var axis=(b-a).Normalized();
        var up=Vector3.Up;
        var mid=(a+b)*.5f;
        var center=mid+up*.55f;
        if(seat.Model=="step")
        {
            foreach(var (tip,s,color) in new[]{(a,-1,"e84836"),(b,1,"273543")})
            {
                Rod(layer,tip,tip+up*.34f,.063f,Silver);
                Rod(layer,tip+up*.28f,tip+up*.91f,.182f,color);
                Cable(layer,[tip+up*.86f,tip+up*1.16f,tip+up*1.39f+new Vector3(-.35f,0,s*.24f),
                    tip+up*1.56f+new Vector3(-1,0,s*.49f)],.085f,color);
            }
        }
        else if(seat.Model=="jumper")
        {
            var span=b-a;
            Cable(layer,[a,a+up*.88f,a+up*1.26f+span*.09f,a+up*1.45f+span*.28f,
                b+up*1.45f-span*.28f,b+up*1.26f-span*.09f,b+up*.88f,b],.083f,"fc8e25");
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
