using Godot;
using System;
using System.Collections.Generic;

namespace Workshop;

internal sealed partial class Breadboard
{
    internal readonly record struct Target(string Id,bool Probe);
    private readonly List<HoverShape> installedHits=new(),previewHits=new();

    // Keep the actual cylinders for bodies, leads, bends, plugs and clips in
    // tray coordinates. No physics objects, screen bounds or duplicate models.
    private static void RegisterShapes(Node3D layer,int start,List<HoverShape> shapes,Target target)
    {
        int end=layer.GetChildCount();
        for(int i=start;i<end;i++)
        {
            var part=layer.GetChild<MeshInstance3D>(i);
            if(part.Mesh is CylinderMesh cylinder)
                shapes.Add(new(target,part.Position,part.Transform.Basis.Y,cylinder.Height/2,cylinder.TopRadius));
        }
    }

    private readonly record struct HoverShape(Target Target,Vector3 Center,Vector3 Axis,float Half,float Radius)
    {
        // Intersect the cylinder's axial slab with the radial interval along
        // the same ray. Distance is signed relative to the camera pivot plane.
        public float Entry(Vector3 point,Vector3 ray,float tolerance)
        {
            var offset=point-Center;
            float y=offset.Dot(Axis),dy=ray.Dot(Axis);
            float half=Half+tolerance,radius=Radius+tolerance;
            float near=float.NegativeInfinity,far=float.PositiveInfinity;
            if(Math.Abs(dy)>1e-6f)
            {
                float middle=-y/dy,extent=half/Math.Abs(dy);
                near=middle-extent;
                far=middle+extent;
            }
            else if(Math.Abs(y)>half)return float.PositiveInfinity;

            var radial=offset-Axis*y;
            var direction=ray-Axis*dy;
            float a=direction.LengthSquared(),b=radial.Dot(direction);
            float c=radial.LengthSquared()-radius*radius;
            if(a<1e-10f)return c<=0?near:float.PositiveInfinity;
            float discriminant=b*b-a*c;
            if(discriminant<0)return float.PositiveInfinity;
            float root=MathF.Sqrt(discriminant);
            near=Math.Max(near,(-b-root)/a);
            return near<=Math.Min(far,(-b+root)/a)?near:float.PositiveInfinity;
        }
    }

    internal (Target? Built,Target? Preview) PartsAt(Vector2 screen)
    {
        if(Tilt<0 || !Layout.BoardArea.HasPoint(screen))return default;
        var (point,ray)=ViewRay(screen);
        point-=tray.Position;
        Target? Nearest(List<HoverShape> shapes,float tolerance)
        {
            float best=float.PositiveInfinity;
            Target? hit=null;
            foreach(var shape in shapes)
            {
                float t=shape.Entry(point,ray,tolerance);
                if(t<best){best=t;hit=shape.Target;}
            }
            return hit;
        }
        // A transparent preview can share the pointer with real hardware.
        // Only expand thin wires by a few pixels if neither layer was hit.
        var actual=Nearest(installedHits,0);
        var preview=Nearest(previewHits,0);
        if(actual!=null || preview!=null)return (actual,preview);
        float pad=3/(PixelsPerUnit*Zoom);
        return (Nearest(installedHits,pad),Nearest(previewHits,pad));
    }
}
