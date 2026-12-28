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
            if(layer.GetChild(i) is not MeshInstance3D part)continue;
            if(part.Mesh is ArrayMesh surface)
            {
                var bounds=part.Transform*surface.GetAabb();
                shapes.Add(new(target,bounds.GetCenter(),Vector3.Up,0,0,bounds.Size/2));
            }
            if(part.Mesh is BoxMesh box)shapes.Add(new(target,part.Position,Vector3.Up,0,0,box.Size/2));
            if(part.Mesh is SphereMesh dome)
                shapes.Add(new(target,part.Position,Vector3.Up,dome.Height/2,dome.Radius));
            if(part.Mesh is CylinderMesh cylinder)
                shapes.Add(new(target,part.Position,part.Transform.Basis.Y,cylinder.Height/2,cylinder.TopRadius));
        }
    }

    private readonly record struct HoverShape(Target Target,Vector3 Center,Vector3 Axis,float Half,float Radius,Vector3 Extent=default)
    {
        // Intersect the cylinder's axial slab with the radial interval along
        // the same ray. Distance is signed relative to the camera pivot plane.
        public float Entry(Vector3 point,Vector3 ray,float tolerance)
        {
            var offset=point-Center;
            if(Extent!=Vector3.Zero)
            {
                float enter=float.NegativeInfinity,exit=float.PositiveInfinity;
                for(int i=0;i<3;i++)
                {
                    float extent=Extent[i]+tolerance;
                    if(Math.Abs(ray[i])<1e-6f)
                    {
                        if(Math.Abs(offset[i])>extent)return float.PositiveInfinity;
                        continue;
                    }
                    float t=-offset[i]/ray[i],span=extent/Math.Abs(ray[i]);
                    enter=Math.Max(enter,t-span);exit=Math.Min(exit,t+span);
                }
                return enter<=exit?enter:float.PositiveInfinity;
            }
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
