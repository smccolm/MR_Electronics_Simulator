using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

// The viewport owns its camera and lighting. Geometry comes from the copper
// model. Explosion and camera transforms are never written back as positions.
internal sealed class PcbStage
{
    public static readonly Rect2 Window=new(35,200,950,516);
    public readonly SubViewport Surface;
    private readonly Camera3D eye=new(){Projection=Camera3D.ProjectionType.Orthogonal,Near=.1f,Far=300};
    private readonly Node3D rig=new();
    private Node3D parts=null!;
    private CopperBoard board=null!;
    private PcbView view=null!;
    private bool package,plan;
    private float pitch;
    private readonly Dictionary<(string,int),StandardMaterial3D> metals=new();
    private readonly List<(Vector3 At,string Net,string Name)> targets=[];
    private readonly Shader foilShader=new(){Code="""
        shader_type spatial;
        render_mode cull_disabled;
        uniform vec4 tint : source_color;
        uniform vec2 extent;
        uniform vec3 holes[32];
        uniform int count;
        varying vec2 point;
        void vertex() {point = VERTEX.xz;}
        void fragment() {
            vec2 edge=abs(point)-extent+vec2(1.2);
            if(length(max(edge,vec2(0.0)))>1.2) discard;
            for(int i=0;i<count;i++){
                if(distance(point,holes[i].xy)<holes[i].z) discard;
            }
            vec2 d=abs(fract(point/2.54+0.5)-0.5);
            float grid=1.0+0.12*(1.0-smoothstep(0.0,0.018,min(d.x,d.y)));
            ALBEDO=tint.rgb*grid;
            ROUGHNESS=0.58;
            METALLIC=0.16;
            ALPHA=tint.a;
        }
        """};

    public PcbStage(PanelView panel)
    {
        Surface=new SubViewport{Size=(Vector2I)Window.Size,OwnWorld3D=true,Msaa3D=Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled};
        panel.AddChild(Surface);
        Surface.AddChild(new WorldEnvironment{Environment=new Godot.Environment{
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("08151c"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=new Color("cde3f1"),AmbientLightEnergy=.69f}});
        Surface.AddChild(new DirectionalLight3D{RotationDegrees=new(-54,-25,0),LightEnergy=1.02f,
            ShadowEnabled=true,ShadowBias=.016f,ShadowNormalBias=.18f});
        Surface.AddChild(new DirectionalLight3D{RotationDegrees=new(40,140,15),LightEnergy=.48f});
        Surface.AddChild(rig);Surface.AddChild(eye);eye.Current=true;
    }

    // The embedded camera renders in physical pixels. Labels and pointer
    // hit tests share the logical coordinates of the surrounding controls.
    public void Resize(Vector2 pixelsPerUnit)
    {
        var size=(Vector2I)(Window.Size*pixelsPerUnit).Round();
        if(size==Surface.Size || size.X<2 || size.Y<2)return;
        Surface.Size=size;
        Surface.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
    }

    public Vector2 Project(Vector3 p)=>
        Window.Position+eye.UnprojectPosition(parts.ToGlobal(p))*Window.Size/(Vector2)Surface.Size;
    public IEnumerable<(Vector2 At,string Net,string Name)> Picks=>
        targets.OrderBy(t=>eye.GlobalPosition.DistanceSquaredTo(parts.ToGlobal(t.At)))
            .Select(t=>(Project(t.At),t.Net,t.Name));

    public Vector2 CopperPoint(PcbPoint p,int layer)=>Project(Pos(p,Level(layer)+(layer==1?.145f:layer==4?-.145f:0)));

    public string? TrackAt(Vector2 position)
    {
        if(package || !Window.HasPoint(position))return null;
        var candidates=board.Tracks.Where(t=>view.Alpha(t.Layer)>0)
            .OrderBy(t=>t.Net==view.Net?0:t.Layer==(view.Back?4:1)?1:2);
        foreach(var t in candidates)
        {
            var a=CopperPoint(t.Start,t.Layer);
            var b=CopperPoint(t.End,t.Layer);
            var ab=b-a;
            float f=Math.Clamp(ab.Dot(position-a)/Math.Max(.0001f,ab.LengthSquared()),0,1);
            if(position.DistanceTo(a+ab*f)<=6)return t.Net;
        }
        return null;
    }
    public Vector2 LayerPoint(int n)=>Project(new(-M(board.Width)*.5f,Level(n),0));
    private static float M(long n)=>n/1000000f;
    private float Level(int n)
    {
        if(package)return 0;
        if(plan)return (2.5f-n)*.18f;
        var l=board.Stack.First(a=>a.Layer==n);
        int index=Array.IndexOf(board.Stack,l);
        return .8f-M(l.Z)+pitch*((board.Stack.Length-1)*.5f-index);
    }
    private Vector3 Pos(PcbPoint p,float y)=>new(M(p.X-(package?board.Center.X:board.Width/2)),y,
        M(p.Y-(package?board.Center.Y:board.Height/2)));
    private StandardMaterial3D Metal(string hex,int opacity=100)
    {
        if(metals.TryGetValue((hex,opacity),out var m))return m;
        var tint=new Color(new Color(hex),opacity*.01f);
        m=new StandardMaterial3D{AlbedoColor=tint,Roughness=.55f,Metallic=.18f};
        if(opacity<100)m.Transparency=BaseMaterial3D.TransparencyEnum.Alpha;
        if(hex=="ffbb51" || hex=="ff735c")
        {
            m.EmissionEnabled=true;m.Emission=new Color(hex);m.EmissionEnergyMultiplier=.32f;
        }
        return metals[(hex,opacity)]=m;
    }
    private MeshInstance3D Shape(Mesh mesh,Vector3 at,Material material)
    {
        var item=new MeshInstance3D{Mesh=mesh,Position=at,MaterialOverride=material};
        parts.AddChild(item);return item;
    }
    private void Brick(Vector3 at,Vector3 size,string hex,int alpha=100)=>
        Shape(new BoxMesh{Size=size},at,Metal(hex,alpha));
    private void Disc(Vector3 at,float d,float h,string hex,int alpha=100)=>
        Shape(new CylinderMesh{Height=h,TopRadius=d/2,BottomRadius=d/2,RadialSegments=36},at,Metal(hex,alpha));
    private void Trace(TraceLine t,float level,int alpha)
    {
        bool active=t.Net==view.Net;
        var a=Pos(t.Start,level);var b=Pos(t.End,level);
        float w=active?.36f:M(t.Width);
        string color=active?"ffbb51":t.Layer==1?"71e3c6":"9cb9ff";
        var strip=Shape(new BoxMesh{Size=new(a.DistanceTo(b),.076f,w)},(a+b)*.5f,Metal(color,alpha));
        strip.Rotation=new(0,-Mathf.Atan2(b.Z-a.Z,b.X-a.X),0);
        Disc(a,w,.076f,color,alpha);Disc(b,w,.076f,color,alpha);
        targets.Add(((a+b)*.5f,t.Net,t.Id));
    }

    private void Plane(Foil f,int alpha,BoardCheck check)
    {
        float w=M(board.Width),h=M(board.Height);
        string hex=f.Layer switch{1=>"0e5148",2=>"1f5073",3=>"81432f",_=>"253f5d"};
        var holes=new Vector3[32];int count=0;
        void Bore(PcbPoint p,float diameter,string id)
        {
            var at=Pos(p,0);
            var contact=check.Planes.FirstOrDefault(a=>a.Layer==f.Layer && a.Id==id);
            holes[count++]=new(at.X,at.Z,diameter*.5f+M(contact?.Clearance??0));
        }
        foreach(var h1 in board.Holes)Bore(h1.At,M(h1.Diameter),"");
        foreach(var via in board.Vias)Bore(via.At,M(f.Plane!=null?via.Diameter:via.Drill),via.Id);
        foreach(var p in board.Pads.Where(p=>p.Drill!=0))Bore(p.At,M(f.Plane!=null?p.Width:p.Drill),p.Id);
        var mat=new ShaderMaterial{Shader=foilShader};
        mat.SetShaderParameter("tint",new Color(new Color(hex),alpha*.01f));
        mat.SetShaderParameter("extent",new Vector2(w/2,h/2));
        mat.SetShaderParameter("holes",holes);mat.SetShaderParameter("count",count);
        float y=Level(f.Layer);
        var slab=Shape(new BoxMesh{Size=new(w,plan?.03f:.14f,h)},new(0,y,0),mat);
        slab.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        foreach(var h1 in board.Holes)
        {
            float d=M(h1.Diameter);
            Disc(Pos(h1.At,y),d+.55f,.166f,"819798",alpha);
            Disc(Pos(h1.At,y),d,.17f,"091921",alpha);
        }
        if(f.Plane!=null)
        {
            foreach(var p in check.Planes.Where(p=>p.Layer==f.Layer && p.Connected))
            {
                var pt=board.Pads.FirstOrDefault(pad=>pad.Id==p.Id)?.At??board.Vias.First(v=>v.Id==p.Id).At;
                Disc(Pos(pt,y),p.Id=="VY"?2.3f:1.85f,.19f,p.Id=="VY"?"ff735c":"d89d59",alpha);
            }
        }
    }
    private void Pad(PcbPad p,float y,int alpha,bool under)
    {
        var at=Pos(p.At,y);string hex=p.Net==view.Net?"ffbb51":"e5be77";
        if(p.Round)Disc(at,M(p.Width),.105f,hex,alpha);
        else Brick(at,new(M(p.Width),.105f,M(p.Height)),hex,alpha);
        if(p.Drill>0)Disc(at,M(p.Drill),.115f,"10242a",alpha);
        targets.Add((at,p.Net,p.Id));
        if(p.Id=="TP1")Disc(at+Vector3.Up*(under?-.06f:.06f),1.25f,.05f,p.Net==view.Net?"fff1a7":"bd9346",alpha);
    }
    private void Body()
    {
        var d=board.Land;
        float z=M(d.BodyY),w=M(d.BodyX),h=plan?.7f:M(d.Height)*.78f;
        float y=Level(1)+.22f+(package?Math.Max(.35f,view.Gap*.038f):.15f);
        Vector3 center=Pos(board.Center,y+h/2);
        Brick(center,new(w,h,z),"232e3b");
        Brick(center+Vector3.Up*h/2,new(w-.24f,.06f,z-.24f),"364353");
        Disc(center+new Vector3(-w/2+.7f,h/2+.045f,-z/2+.76f),.74f,.065f,"0b161f");
        Disc(center+new Vector3(0,h/2+.048f,-z/2+.24f),.86f,.06f,"192737");
        foreach(var p in board.Pads.Take(14))
        {
            float lead=d.Drill>0?.52f:d.Code=="PW"?.26f:.4f;
            float offset=M(d.Rows)/2-w/2+.25f;
            var at=Pos(p.At,y+h*.42f);
            float down=h*.42f+(d.Drill>0 && !plan?1.86f:0);
            string metal=p.Net==view.Net?"ffbb51":"b0c7cf";
            Brick(at+Vector3.Right*(at.X<center.X?1:-1)*offset/2,new(offset,.19f,lead),metal);
            Brick(at-Vector3.Up*down/2,new(.18f,down+.1f,lead),metal);
            if(d.Drill==0)Brick(Pos(p.At,y),new(.67f,.14f,lead),metal);
            targets.Add((at,p.Net,p.Id));
        }
        targets.Add((center+Vector3.Up*(h/2+.1f),"","U1"));
    }

    public void Render(PcbLayout l,CopperBoard b,BoardCheck report,PcbView v)
    {
        board=b;view=v;targets.Clear();
        if(parts!=null){rig.RemoveChild(parts);parts.QueueFree();}
        parts=new Node3D();rig.AddChild(parts);
        package=v.Mode=="Package";plan=v.Mode=="Plan";
        pitch=v.Gap*.053f;
        rig.Basis=Basis.FromEuler(new Vector3(0,-Mathf.Pi*.5f*v.Turns,v.Back?Mathf.Pi:0));
        if(package)
        {
            foreach(var p in board.Pads.Take(14))Pad(p,0,100,false);
        }
        else
        {
            foreach(var f in board.Stack)
            {
                int a=v.Alpha(f.Layer);if(a==0)continue;
                Plane(f,a,report);
                bool under=f.Layer==4;
                float y=Level(f.Layer)+(under?-.145f:.145f);
                foreach(var t in board.Tracks.Where(t=>t.Layer==f.Layer))Trace(t,y,a);
                if(f.Plane==null)
                    foreach(var p in board.Pads.Where(p=>p.Drill>0 || p.Side==f.Layer))Pad(p,y,a,under);
                foreach(var via in board.Vias)
                {
                    float diam=M(via.Diameter);
                    var pt=Pos(via.At,y);
                    var highlight=via.Net==v.Net;
                    Disc(pt,diam,.12f,highlight?"ffbb51":"daa867",a);
                    Disc(pt,M(via.Drill),.14f,"0b151c",a);
                    targets.Add((pt,via.Net,via.Id));
                }
            }
            if(!plan && board.Stack.Any(f=>v.Alpha(f.Layer)>0))
                foreach(var via in board.Vias)
                    Disc(Pos(via.At,0),M(via.Diameter)*.8f,Level(1)-Level(4)+.19f,
                        via.Net==v.Net?"ffbb51":"bc884b");
        }
        if(v.Components && report.Placed && (package || v.Alpha(1)>0 && v.Depth is 0 or 1))Body();

        eye.Position=plan?new(0,80,.001f):package?new(22,58,32):new(16,36,68);
        eye.LookAt(Vector3.Zero,plan?Vector3.Forward:Vector3.Up);
        // Fit all physical corners including the raised body after a turn.
        var inverse=eye.GlobalBasis.Inverse();
        float top=package?0:Level(1)+.2f;
        float sx=package?M(b.Land.Rows)*.5f+1:M(b.Width)*.5f,sz=package?M(b.Land.BodyY)*.5f+.6f:M(b.Height)*.5f;
        var bounds=new List<Vector3>();
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})foreach(int k in new[]{-1,1})
            bounds.Add(inverse*(rig.Basis*new Vector3(i*sx,j*top,k*sz)));
        if(v.Components)
            foreach(int i in new[]{-1,1})foreach(int k in new[]{-1,1})
                bounds.Add(inverse*(rig.Basis*(Pos(b.Center,top+M(b.Land.Height)+(package?3:0))+
                    new Vector3(i*M(b.Land.BodyX)*.5f,0,k*M(b.Land.BodyY)*.5f))));
        float vertical=bounds.Max(p=>p.Y)-bounds.Min(p=>p.Y),horizontal=bounds.Max(p=>p.X)-bounds.Min(p=>p.X);
        eye.Size=Math.Max(vertical,horizontal*Window.Size.Y/Window.Size.X)*1.12f;
        eye.Position+=eye.GlobalBasis.Y*((bounds.Max(p=>p.Y)+bounds.Min(p=>p.Y))*.5f);
        Surface.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
    }
}
