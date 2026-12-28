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
    private const float SocketHeight=.028f;
    private const float ContactTravel=2;
    private BoardLayout sockets=BoardMap.Compact;
    private Node3D surface=null!;
    private bool Station=>sockets==BoardMap.Jameco;
    // Enclose the half-diagonal of each deck, parts and exposed contacts
    // at every rotation. This stays fixed even as the orbit eye backs away.
    private float BenchRadius=>Station?50f:16f;
    private float PixelsPerUnit=>Station
        ? Math.Clamp(Math.Min(Layout.BoardArea.Size.X/75,Layout.BoardArea.Size.Y/68),4,10)
        : 29f;
    internal BenchView InitialView=>Station?new(-90,72,0):DefaultView;
    private static readonly Vector3 Pivot=Vector3.Up*SocketHeight;
    private Vector2 ViewCenter=>Layout.BoardArea.GetCenter();
    internal bool HasPreview=>ghost.GetChildren().Any(node=>node is MeshInstance3D {Visible:true});
    private float inverseDistance;
    public BenchView Orientation=>new(Yaw,Tilt,Separation,Zoom,pan.X,pan.Y);
    public static readonly BenchView DefaultView=new(-7,56,0);
    private static Vector3 MountPoint(string id)
    {
        var h=BoardMap.Get(id);
        float height=BoardMap.IsPost(h) && h.Id==h.Strip?PostHeight:SocketHeight;
        return new((h.X-BoardMap.LayoutOf(h).CenterX)*Pitch,height,h.Z2*.5f*Pitch);
    }
    internal static Vector3 ClipTop(string name,string socket) => MountPoint(socket)+
        new Vector3(name=="B"?-.59f:name=="C"?.54f:-.24f,1.27f,name=="A"?-.55f:.45f);
    internal Vector3 Center(Seat s,bool preview=false)
    {
        if(PhysicalPackage(s) is { } part)
            return FootprintCenter(s)+Vector3.Up*Mm*(float)(part.Height*.5+(part.Standoff(s)));
        var a=MountPoint(s.First);var b=MountPoint(s.Second);
        return s.Model is "step" or "supply" ? a+Vector3.Up*.93f :
            (a+b)*.5f+Vector3.Up*(s.Model switch{"capacitor"=>1.14f,"jumper"=>1.45f+WireLift(a,b,preview?plannedDisplays:displays),_=>.55f});
    }
    private const float WireRadius=.083f;
    private readonly List<Aabb> displays=new(),plannedDisplays=new();

    // A plug beside a display has room to rise vertically. If the wire
    // crosses the face, delay its bend until the insulation clears the case.
    private static float WireLift(Vector3 a,Vector3 b,List<Aabb> cases)
    {
        float lift=0;
        foreach(var box in cases)
            if(box.IntersectsSegment(a,b))
                lift=Math.Max(lift,box.End.Y+.15f-Math.Min(a.Y,b.Y)-.88f);
        return lift;
    }

    private static Vector3[] WirePath(Vector3 a,Vector3 b,List<Aabb> cases)
    {
        var up=Vector3.Up;
        var span=b-a;
        var lift=up*WireLift(a,b,cases);
        return [a,a+lift+up*.88f,a+lift+up*1.26f+span*.09f,a+lift+up*1.45f+span*.28f,
            b+lift+up*1.45f-span*.28f,b+lift+up*1.26f-span*.09f,b+lift+up*.88f,b];
    }
    public Vector2[] ProjectWire(string first,string second)=>
        WirePath(MountPoint(first),MountPoint(second),displays).Select(p=>Project(tray.ToGlobal(p))).ToArray();
    public Vector2 ProjectSocket(string id)=>Project(tray.ToGlobal(MountPoint(id)));
    public Vector2 ProjectBody(Seat s,float alongMm=0)
    {
        Vector3 at=Center(s);
        if(alongMm!=0)at+=(MountPoint(s.Second)-MountPoint(s.First)).Normalized()*alongMm*Mm;
        return Project(tray.ToGlobal(at));
    }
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

    private string? NearestSocket(Vector3 point)
    {
        float x=point.X/Pitch+sockets.CenterX,z=point.Z/Pitch;
        // Z2 represents half-pitches. Check both neighbours to retain the
        // same round hit area on integer and half-integer socket rows.
        int column=Mathf.RoundToInt(x),first=Mathf.FloorToInt(2*z);
        for(int row=first;row<=first+1;row++)
            if(sockets.At(column,row) is { } near &&
                new Vector2(near.X-x,near.Z2*.5f-z).LengthSquared()<.46f*.46f)return near.Id;
        if(Station)
            foreach(var post in sockets.Posts)
                if(post.Id!=post.Strip && new Vector2(post.X-x,post.Z2*.5f-z).LengthSquared()<.86f*.86f)return post.Id;
        return null;
    }

    // At the horizon socket rows overlap. With contacts exposed, the deck can
    // also be above the camera at shallow positive angles.
    public bool CanPick => Tilt>0 && camera.Position.Y>tray.Position.Y+SocketHeight;

    public string? SocketAt(Vector2 screen)
    {
        if(!CanPick)return null;
        if(Station && OnPlane(screen,PostHeight) is Vector3 cap)
            foreach(var post in sockets.Posts)
                if(post.Id==post.Strip && cap.DistanceTo(MountPoint(post.Id))<1.54f)return post.Id;
        return OnPlane(screen,SocketHeight) is Vector3 hit ? NearestSocket(hit) : null;
    }

    public string? MoveBody(Seat seat,Vector2 from,Vector2 to)
    {
        float height=Center(seat).Y;
        if(!CanPick || OnPlane(from,height) is not Vector3 a || OnPlane(to,height) is not Vector3 b)return null;
        return NearestSocket(MountPoint(seat.First)+b-a);
    }

    public void EnableWorkbench(Node3D scene,BenchView? view,BoardLayout? layout=null)
    {
        deck.Visible=strips.Visible=false;
        IsWorkbench=true;
        // The bench occupies one narrow depth interval. Give it the whole
        // shadow texture and follow the camera's far plane (zero = no cap).
        keyLight.DirectionalShadowMode=DirectionalLight3D.ShadowMode.Orthogonal;
        keyLight.DirectionalShadowMaxDistance=0;
        keyLight.DirectionalShadowFadeStart=1;
        // Only the editable bench needs these scene-owned nodes.
        tray=new();rails=new();fitted=new();ghost=new();
        scene.AddChild(tray);scene.AddChild(rails);
        tray.AddChild(fitted);tray.AddChild(ghost);forming=new();tray.AddChild(forming);
        surface=new();tray.AddChild(surface);
        BuildDeck(layout??BoardMap.Compact);
        Frame(view??InitialView);
    }

    private void CompactDeck()
    {
        Box(surface,new(0,-.34f,0),new(23.48f,.45f,14.3f),"8d9b9d");
        Box(surface,new(0,-.1f,0),new(23.34f,.12f,14.18f),"bdc8c6");
        foreach(int side in new[]{-1,1})
        {
            Box(surface,new(0,-.065f,side*3.5f*Pitch),new(23.3f,.13f,5.66f*Pitch),"b5beba");
            Box(surface,new(0,-.065f,side*8*Pitch),new(23.3f,.13f,2.87f*Pitch),"acbbb8");
            Box(surface,new(0,-.026f,side*.62f*Pitch),new(23.22f,.06f,.09f),"7a898a");
        }
        foreach(var (name,sign,hex) in new[]{("P",-1,"dc533a"),("N",1,"2c74b1"),("Q",-1,"dc533a"),("S",1,"2c74b1")})
        {
            var p=MountPoint(name+"1");
            Box(surface,new(0,.015f,p.Z+sign*.67f*Pitch),new((BoardMap.Rows-.45f)*Pitch,.022f,.064f),hex);
        }
    }

    private void BuildDeck(BoardLayout layout)
    {
        sockets=layout;
        Clear(surface);Clear(rails);
        if(Station)StationDeck();else CompactDeck();
        var holes=sockets.Holes.Select(h=>MountPoint(h.Id)).ToList();
        if(Station)StationSockets(holes);
        else
        {
            RepeatedBox(surface,holes.Select(p=>p-Vector3.Up*.02f).ToList(),new(.335f,.016f,.335f),"758889");
            RepeatedBox(surface,holes,new(.215f,.021f,.215f),"1d2e37");
        }
        foreach(var strip in sockets.Holes.GroupBy(h=>h.Strip))
        {
            var a=MountPoint(strip.First().Id);var b=MountPoint(strip.Last().Id);
            Box(rails,(a+b)*.5f-Vector3.Up*.66f,new(Math.Abs(a.X-b.X)+.36f,.11f,Math.Abs(a.Z-b.Z)+.36f),Brass);
        }
        RepeatedBox(rails,holes.Select(h=>h-Vector3.Up*.61f).ToList(),new(.23f,.19f,.23f),"ba7a32");
        IncludeShadowPivot(surface);
        IncludeShadowPivot(rails);
    }

    // Godot 4.8 culls directional shadow casters against a centred frustum,
    // even when SetFrustum shifts the lens to a corner socket. Extend only
    // their render bounds to the optical axis for the full contact travel.
    // Picking still uses the original mesh. Do this once per geometry build.
    private static void IncludeShadowPivot(Node3D layer)
    {
        var travel=Vector3.Up*ContactTravel;
        foreach(var child in layer.GetChildren())
        {
            if(child is not MeshInstance3D {Visible:true} part ||
               part.CastShadow==GeometryInstance3D.ShadowCastingSetting.Off)continue;
            var local=part.Transform.AffineInverse();
            part.CustomAabb=part.Mesh.GetAabb().Expand(local*(Pivot-travel)).Expand(local*(Pivot+travel));
        }
    }

    // Store the pivot in deck space so it follows the parts when contacts separate.
    // Only the resulting pan needs to be written to the project's camera record.
    internal Vector3? OrbitPoint {get;private set;}
    public void Frame(BenchView view,Vector3? orbitPoint=null)
    {
        Yaw=view.Yaw%360;Zoom=Math.Clamp(view.Zoom,BenchView.MinZoom,BenchView.MaxZoom);
        Tilt=Math.Clamp(view.Tilt,-90,90);
        Separation=Math.Clamp(view.Separation,0,1);
        var basis=new Basis(Vector3.Up,Mathf.DegToRad(Yaw))*new Basis(Vector3.Right,Mathf.DegToRad(-Tilt));
        tray.Position=Vector3.Up*Separation*ContactTravel;rails.Position=-tray.Position;
        float distance=(Station?185f:52f)/Math.Max(.05f,Mathf.Cos(Mathf.DegToRad(Tilt)));
        inverseDistance=Math.Abs(Tilt)==90?0:1/distance;
        OrbitPoint=orbitPoint;
        var nextPan=new Vector2(view.PanX,view.PanY);
        if(orbitPoint is Vector3 target)
        {
            // Invert ViewRay at the actual body depth. A flat socket-plane
            // offset would let tall parts and raised wires drift during orbit.
            var local=basis.Transposed()*(target+tray.Position-Pivot);
            nextPan=new Vector2(-local.X,local.Y)*(PixelsPerUnit*Zoom/(1-local.Z*inverseDistance));
        }
        float limit=BenchView.PanLimit(Zoom);
        pan=new(Math.Clamp(nextPan.X,-limit,limit),Math.Clamp(nextPan.Y,-limit,limit));

        // Keep scale at the pivot independent of yaw, tilt and contact separation.
        // Shift the lens to the work area so panning never skews the viewing angle.
        var shift=(new Vector2(720,450)-ViewCenter-pan)*new Vector2(1,-1)/(PixelsPerUnit*Zoom);
        float height=Layout.Size.Y/(PixelsPerUnit*Zoom);
        if(Math.Abs(Tilt)==90)
        {
            float offset=Station?100:50;
            camera.SetOrthogonal(height,offset-BenchRadius,offset+BenchRadius);
            camera.Transform=new(basis,Pivot+basis.Z*offset+basis.X*shift.X+basis.Y*shift.Y);
            return;
        }
        // Move the clip planes with the deck. Rescale the entire near-plane
        // window so framing, cursor zoom and the picking rays are unchanged.
        float near=distance-BenchRadius,scale=near/distance;
        camera.SetFrustum(height*scale,shift*scale,near,distance+BenchRadius);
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
        foreach(float x in Station?new[]{-35.3f,35.3f}:new[]{-12.1f,12.1f})
        foreach(float z in Station?new[]{-30.9f,30.9f}:new[]{-7.4f,7.4f})
        foreach(float y in new[]{(Station?-2f:-.75f)-ContactTravel*Separation,(Station?5f:2f)+ContactTravel*Separation})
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

    public void BuildPhysical(Circuit c)
    {
        if(sockets!=c.Board.Layout)
        {
            Clear(ghost);ShowDraft(null);previewHits.Clear();
            BuildDeck(c.Board.Layout);
        }
        BuildLayer(c,fitted,LinkedCircuit.Visible(c),installedHits);
    }

    private void BuildLayer(Circuit c,Node3D layer,Placement? placement,List<HoverShape> shapes)
    {
        Clear(layer);
        shapes.Clear();
        if(layer==fitted)
        {
            lamps.Clear();digits.Clear();segments.Clear();
            steadyLeds=SteadyLeds(c);
        }
        var cases=layer==fitted?displays:plannedDisplays;
        cases.Clear();
        if(placement==null)return;
        foreach(var seat in placement.Seats.Values)
        {
            if(seat.Stock() is not {Model:"display"} spec)continue;
            var size=new Vector3((float)spec.Length,(float)spec.Height+FootGap,(float)spec.Width)*Mm;
            var corner=FootprintCenter(seat)-new Vector3(size.X,0,size.Z)*.5f;
            cases.Add(new Aabb(corner,size).Grow(WireRadius));
        }
        string prefix=c.Boards is {Linked:true} w?w.Active+"/":"";
        foreach(var (id,p) in placement.Seats)
        {
            if(layer==ghost && c.Board.Seats.GetValueOrDefault(id)==p)continue;
            int start=layer.GetChildCount();
            Mount(layer,p,p.Value??c.Drawing.Symbols.GetValueOrDefault(id)?.Value??0,layer==fitted?prefix+id:null);
            RegisterShapes(layer,start,shapes,new(id,false));
        }
        if(layer==fitted)ShowLeds();
        foreach(var (name,socket) in placement.Clips)
        {
            if(layer==ghost && c.Board.Clips.GetValueOrDefault(name)==socket)continue;
            int start=layer.GetChildCount();
            Clip(layer,name,socket);
            RegisterShapes(layer,start,shapes,new(name,true));
        }
        if(layer==fitted)IncludeShadowPivot(layer);
    }

    private Node3D? forming;
    private Seat? draft;
    public void ShowDraft(Seat? seat)
    {
        if(draft==seat || forming==null)return;
        draft=seat;
        Clear(forming);
        if(seat==null)return;
        Mount(forming,seat,seat.Value!.Value,null);
        var tint=new StandardMaterial3D{AlbedoColor=new Color("39d8bca3"),
            Transparency=BaseMaterial3D.TransparencyEnum.Alpha,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded};
        foreach(MeshInstance3D node in forming.GetChildren())
            if(node.Visible){node.MaterialOverride=tint;node.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;}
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
        string color=name=="A"?"ed9531":name=="B"?"12aa90":name=="C"?"e55294":"30475b";
        Rod(owner,a,a+axis*.48f,.044f,Silver);
        Rod(owner,a+axis*.4f,b,.131f,color);
        Rod(owner,b-axis*.16f,b,.153f,"253847");
    }

    private void Mount(Node3D layer,Seat seat,decimal value,string? lampId)
    {
        if(PhysicalPackage(seat) is { } part){MountPackage(layer,seat,part,value,lampId);return;}
        var a=MountPoint(seat.First);var b=MountPoint(seat.Second);
        var up=Vector3.Up;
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
            Cable(layer,WirePath(a,b,layer==ghost?plannedDisplays:displays),WireRadius,seat.Color??Seat.Orange);
            foreach(var p in new[]{a,b})Rod(layer,p,p+up*.26f,(float)Seat.JumperPlugRadiusMm*Mm,"23323e");
        }
    }
}
