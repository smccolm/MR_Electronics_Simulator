using System;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

internal sealed partial class Breadboard
{
    // Axes in the lead frame. Form the leads to 2.54 mm without stretching
    // the TO-92 body. Its front is a chord, not a complete cylinder.
    private void SmallPackage(Node3D layer,StockPart part,Vector3 middle,Vector3[] pins)
    {
        var axis=(pins[2]-pins[0]).Normalized();
        var front=axis.Cross(Vector3.Up);
        var frame=new Basis(axis,Vector3.Up,front);
        Vector3 At(float x,float y,float z)=>middle+frame*new Vector3(x,y,z)*Mm;
        for(int i=-1;i<=1;i++)
        {
            var pin=pins[i+1];
            Cable(layer,[pin,At(i*2.54f,1,0),At(i*1.27f,2.4f,0),At(i*1.27f,3.55f,0)],.225f*Mm,Silver);
        }
        float radius=(float)part.Length/2,flat=(float)part.Width-radius;
        float start=Mathf.Acos(-flat/radius),top=3.5f+(float)part.Height;
        using var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(int i,float y)
        {
            float angle=start*(-1+2*i/36f);
            return new(radius*Mathf.Sin(angle),y,-radius*Mathf.Cos(angle));
        }
        void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 normal)
        {
            if((c-a).Cross(b-a).Dot(normal)<0)(b,c)=(c,b);
            tool.SetNormal(normal);
            foreach(var v in new[]{a,b,c})tool.AddVertex(v*Mm);
        }
        for(int i=0;i<=36;i++)
        {
            int j=(i+1)%37;
            var a=Point(i,3.5f);var b=Point(j,3.5f);var c=Point(i,top);var d=Point(j,top);
            var normal=((a+b)*.5f-Vector3.Up*3.5f).Normalized();
            Tri(a,b,c,normal);Tri(b,c,d,normal);
            Tri(c,d,new(0,top,0),Vector3.Up);Tri(a,b,new(0,3.5f,0),Vector3.Down);
        }
        Part(layer,tool.Commit(),middle,"202228",frame);
        var label=new TextMesh{Text=(part.Maker=="Texas Instruments"?"TI":part.Maker=="STMicroelectronics"?"ST":"onsemi")+"\n"+part.Number,Font=ThemeDB.FallbackFont,FontSize=64,
            PixelSize=Math.Min(.79f,5.7f/part.Number.Length)*Mm/64,Depth=0,HorizontalAlignment=HorizontalAlignment.Center};
        Part(layer,label,At(0,5.95f,flat+.01f),"d7d4cc",frame);
    }

    // TO-220, front view. The copper tab continues behind the epoxy
    // and the circular mounting bore passes through both plate faces.
    private void PowerPackage(Node3D layer,StockPart part,Vector3 middle,Vector3[] pins)
    {
        var axis=(pins[2]-pins[0]).Normalized();
        var frame=new Basis(axis,Vector3.Up,axis.Cross(Vector3.Up));
        Vector3 At(float x,float y,float z)=>middle+frame*new Vector3(x,y,z)*Mm;
        void Block(float x,float y,float z,Vector3 size,string color)=>
            Part(layer,new BoxMesh{Size=size*Mm},At(x,y,z),color,frame);
        float w=(float)part.Length,depth=(float)part.Width,h=(float)part.Height;
        const float lift=4,body=9.2f,metal=1.27f;
        float back=-depth/2,front=depth/2,top=lift+h,bore=top-2.8f;
        for(int i=-1;i<=1;i++)
        {
            Block(i*2.54f,1.3f,0,new(.76f,2.65f,.46f),Silver);
            Block(i*2.54f,3.3f,0,new(1.27f,1.5f,.46f),Silver);
        }
        Block(0,lift+body/2,metal/2,new(w,body,depth-metal),"202229");
        Block(0,lift+body/2,back+metal/2,new(w,body,metal),Silver);
        using var tab=new SurfaceTool();
        tab.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(int i,bool inner,float z)
        {
            float t=Mathf.Tau*i/96,u=Mathf.Cos(t),v=Mathf.Sin(t);
            float r=inner?1.85f:Math.Min(w/(2*Math.Abs(u)),(v>0?top-bore:bore-lift-body)/Math.Abs(v));
            return new Vector3(r*u,bore+r*v,z)*Mm;
        }
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n)
        {
            if((c-a).Cross(b-a).Dot(n)<0)(b,d)=(d,b);
            tab.SetNormal(n);
            foreach(var p in new[]{a,b,c,a,c,d})tab.AddVertex(p);
        }
        for(int i=0;i<96;i++)
        {
            foreach(float z in new[]{back,back+metal})
                Face(Point(i,false,z),Point(i+1,false,z),Point(i+1,true,z),Point(i,true,z),
                    z==back?Vector3.Forward:Vector3.Back);
            foreach(bool inner in new[]{false,true})
            {
                var a=Point(i,inner,back);var b=Point(i+1,inner,back);
                var n=(b-a).Cross(Vector3.Back).Normalized();
                Face(a,b,Point(i+1,inner,back+metal),Point(i,inner,back+metal),inner?-n:n);
            }
        }
        Part(layer,tab.Commit(),middle,Silver,frame);
        string brand=part.Maker switch {"Texas Instruments"=>"TI","STMicroelectronics"=>"ST",_=>part.Maker};
        var text=new TextMesh{Text=brand+"\n"+part.Number,Font=ThemeDB.FallbackFont,FontSize=64,
            PixelSize=Math.Min(1.32f,13.6f/part.Number.Length)*Mm/64,Depth=0,HorizontalAlignment=HorizontalAlignment.Center};
        Part(layer,text,At(0,lift+5.1f,front+.02f),"d3d3ce",frame);
    }
    private void Interrupter(Node3D layer,StockPart part,Vector3 middle,Vector3[] pins,bool blocked)
    {
        var axis=(pins[1]-pins[0]).Normalized();
        var z=axis.Cross(Vector3.Up);
        var frame=new Basis(axis,Vector3.Up,z);
        Vector3 At(float x,float y,float l)=>middle+frame*new Vector3(x,y,l)*Mm;
        void Block(float x,float y,float length,Vector3 size,string hex)=>
            Part(layer,new BoxMesh{Size=size*Mm},At(x,y,length),hex,frame);
        foreach(var pin in pins)Part(layer,new BoxMesh{Size=new Vector3(.45f,1.3f,.4f)*Mm},pin+Vector3.Up*.65f*Mm,Silver,frame);
        Block(0,2.7f,0,new(6.3f,3.1f,11.9f),"22252b");
        float slot=part.Number switch {"TCST2103"=>1,"TCST2202"=>.5f,_=>.25f};
        foreach(int side in new[]{-1,1})
        {
            Block(0,8.1f,side*3.75f,new(6.3f,7.7f,4.4f),"171820");
            Block(0,9.35f,side*1.53f,new(slot,3.8f,.07f),"603858");
            // Flanges and real through-holes at the 19 mm mounting pitch.
            var center=At(0,1.15f,side*9.5f);
            using var ring=new SurfaceTool();
            ring.Begin(Mesh.PrimitiveType.Triangles);
            for(int i=0;i<40;i++)
            {
                Vector3 P(int j,float radius,float h)
                {
                    float t=Mathf.Tau*j/40;
                    float u=Mathf.Sin(t),v=Mathf.Cos(t);
                    if(radius==0)radius=Math.Min(3.15f/Math.Abs(u),(side*v>0?2.75f:3.55f)/Math.Abs(v));
                    return new(u*radius*Mm,h*Mm,v*radius*Mm);
                }
                void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
                {
                    if((c-a).Cross(b-a).Dot(normal)<0)(b,d)=(d,b);
                    ring.SetNormal(normal);
                    foreach(var v in new[]{a,b,c,a,c,d})ring.AddVertex(v);
                }
                foreach(float h in new[]{0f,3.1f})
                    Face(P(i,0,h),P(i+1,0,h),P(i+1,1.6f,h),P(i,1.6f,h),h>0?Vector3.Up:Vector3.Down);
                foreach(float r in new[]{0f,1.6f})
                    Face(P(i,r,0),P(i+1,r,0),P(i+1,r,3.1f),P(i,r,3.1f),P(i,1,0).Normalized()*(r==0?1:-1));
            }
            Part(layer,ring.Commit(),center,"24262c",frame);
        }
        Rod(layer,At(-1.7f,11.95f,3.6f),At(-1.7f,11.99f,3.6f),.45f*Mm,Silver);
        if(blocked)Block(0,10,0,new(8,9,.65f),"de9838");
    }

    private void Ceramic(Node3D layer,StockPart part,Vector3 bottom,Vector3 axis)
    {
        var up=Vector3.Up;
        var frame=new Basis(axis,up,axis.Cross(up));
        float w=(float)part.Length,h=(float)part.Height,t=(float)part.Width;
        // Rounded epoxy coating with a shallow crown on the broad faces.
        using var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(int i,int j)
        {
            float a=Mathf.Tau*i/48f,b=Mathf.Pi*j/24f;
            static float Round(float x)=>MathF.CopySign(MathF.Pow(Math.Abs(x),.4f),x);
            float r=j==0 || j==24?0:Round(Mathf.Sin(b));
            return new Vector3(w*r*Round(Mathf.Cos(a)),h*(1+Round(Mathf.Cos(b))),t*r*Round(Mathf.Sin(a)))*(.5f*Mm);
        }
        for(int j=0;j<24;j++)
        for(int i=0;i<48;i++)
        {
            var a=Point(i,j);var b=Point(i+1,j);var c=Point(i+1,j+1);var d=Point(i,j+1);
            foreach(var v in new[]{a,d,c,a,c,b})tool.AddVertex(v);
        }
        tool.GenerateNormals();
        Part(layer,tool.Commit(),bottom,"e6b332",frame);
        Part(layer,new TextMesh{Text=part.Number.Substring(5,4),Font=ThemeDB.FallbackFont,FontSize=64,
            PixelSize=Mm/64,Depth=0,HorizontalAlignment=HorizontalAlignment.Center},
            bottom+up*h*.57f*Mm+frame.Z*(t*.505f*Mm),"684818",frame);
    }
}
