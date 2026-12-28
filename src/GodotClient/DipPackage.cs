using Godot;
using System;
using System.Collections.Generic;
using Workshop.Core;

namespace Workshop;

internal sealed partial class Breadboard
{
    // TI N (R-PDIP-T**) drawing 4040049/E. Local +X runs pin 1 to pin 7,
    // +Z points toward their row. All coordinates below are millimetres.
    private void DipPackage(Node3D layer,StockPart spec,Vector3 mid,Vector3[] pins)
    {
        int row=pins.Length/2;
        var x=(pins[row-1]-pins[0]).Normalized();
        var z=(pins[0]-pins[^1]).Normalized();
        var frame=new Basis(x,Vector3.Up,z);
        float half=(float)spec.Length/2,side=(float)spec.Width/2,top=(float)spec.Height;
        using var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        void Triangle(Vector3 a,Vector3 b,Vector3 c)
        {
            var normal=(c-a).Cross(b-a);
            if(normal.LengthSquared()<1e-12f)return;
            tool.SetNormal(normal.Normalized());
            tool.AddVertex(a*Mm);tool.AddVertex(b*Mm);tool.AddVertex(c*Mm);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            Triangle(a,b,c);Triangle(a,c,d);
        }

        // Clockwise outline viewed from above. The recess ends in a solid
        // floor half way through the upper mould, open at the short edge.
        const int steps=24;
        const float radius=1.02f;
        Vector3[] Outline(float y,float inset,bool cut)
        {
            float l=half-inset,w=side-inset;
            const float bevel=.17f;
            var ring=new List<Vector3>{new(-l+bevel,y,-w),new(l-bevel,y,-w),new(l,y,-w+bevel),
                new(l,y,w-bevel),new(l-bevel,y,w),new(-l+bevel,y,w),new(-l,y,w-bevel)};
            for(int i=0;i<=steps;i++)
            {
                float a=i*Mathf.Pi/steps;
                ring.Add(new(-l+(cut?radius*Mathf.Sin(a):0),y,radius*Mathf.Cos(a)));
            }
            ring.Add(new(-l,y,-w+bevel));
            return ring.ToArray();
        }
        void Join(Vector3[] a,Vector3[] b)
        {
            for(int i=0;i<a.Length;i++)
            {
                int j=(i+1)%a.Length;
                Quad(a[i],a[j],b[j],b[i]);
            }
        }
        var bottom=Outline(.55f,.34f,false);
        var low=Outline(.68f,.23f,false);
        var waist=Outline(2.33f,0,false);
        var seam=Outline(2.51f,0,false);
        var floor=Outline(top-.88f,.105f,false);
        var pocket=Outline(top-.88f,.105f,true);
        var shoulder=Outline(top-.12f,.21f,true);
        var lid=Outline(top,.33f,true);
        Join(bottom,low);Join(low,waist);Join(waist,seam);Join(seam,floor);
        Join(pocket,shoulder);Join(shoulder,lid);
        for(int i=0;i<bottom.Length;i++)
            Triangle(bottom[(i+1)%bottom.Length],bottom[i],new(0,.55f,0));
        // Partition the lid into a rectangle and strips around the concavity.
        float split=-half+2;
        Vector3 Inside(Vector3 p)=>new(split,p.Y,p.Z);
        for(int i=6;i<lid.Length-1;i++)
            Quad(lid[i],lid[i+1],Inside(lid[i+1]),Inside(lid[i]));
        Quad(Inside(lid[0]),lid[1],lid[4],Inside(lid[5]));
        Quad(lid[1],lid[2],lid[3],lid[4]);
        Quad(lid[0],Inside(lid[0]),Inside(lid[^1]),lid[^1]);
        Quad(lid[6],Inside(lid[6]),Inside(lid[5]),lid[5]);
        Part(layer,tool.Commit(),mid,"24252a",frame);
        tool.Begin(Mesh.PrimitiveType.Triangles);
        // The recessed floor faces up. Its boundary runs opposite to
        // the inner wall, so the top view sees solid moulding.
        for(int i=7;i<7+steps;i++)Quad(floor[i],floor[i+1],pocket[i+1],pocket[i]);
        Part(layer,tool.Commit(),mid,"111217",frame);

        // One stamped strip per pad. The broad paddle turns through a
        // quarter-circle before narrowing to the inserted lead at the seat.
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for(int pin=0;pin<pins.Length;pin++)
        {
            float along=((pin<row?pin:pins.Length-1-pin)-(row-1)*.5f)*2.54f;
            int direction=pin<row?1:-1;
            Vector3[] Section(float outwards,float y,float angle,float width)
            {
                var center=new Vector3(along,y,outwards*direction);
                var dx=Vector3.Right*(width/2);
                var normal=new Vector3(0,Mathf.Cos(angle),direction*Mathf.Sin(angle))*.125f;
                return [center-dx+normal,center+dx+normal,center+dx-normal,center-dx-normal];
            }
            float reach=pins[0].DistanceTo(pins[^1])/(2*Mm);
            var previous=Section(side-.175f,2.42f,0,1.42f);
            void Sweep(Vector3[] next)
            {
                if(direction==1)Join(previous,next);else Join(next,previous);
                previous=next;
            }
            for(int i=0;i<=8;i++)
            {
                float angle=Mathf.Pi*i/16;
                Sweep(Section(reach-.32f+.32f*Mathf.Sin(angle),2.1f+.32f*Mathf.Cos(angle),angle,1.42f));
            }
            Sweep(Section(reach,.33f,Mathf.Pi/2,1.42f));
            Sweep(Section(reach,.23f,Mathf.Pi/2,.46f));
            Sweep(Section(reach,-.05f,Mathf.Pi/2,.46f));
        }
        Part(layer,tool.Commit(),mid,"d2d5d8",frame);

        void Print(string text,float row,float size)
        {
            var mesh=new TextMesh { Text=text,Font=ThemeDB.FallbackFont,FontSize=64,
                PixelSize=Mm*size/64,Depth=0,HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center };
            Part(layer,mesh,mid+frame*new Vector3(.45f,top+.016f,row)*Mm,"e7e5dc",new Basis(x,-z,Vector3.Up));
        }
        if(row==2 && spec.Maker=="Vishay")
        {
            var mark=mid+frame*new Vector3(-1.4f,top+.02f,2)*Mm;
            Rod(layer,mark,mark+Vector3.Up*.025f*Mm,.31f*Mm,"eeeece");
            Print("VISHAY",-.91f,.64f);
            Print(spec.Number[2..],.7f,.72f);
        }
        else
        {
            string maker=spec.Model=="layout"?"LAYOUT":spec.Maker.ToUpperInvariant();
            Print(maker,-.99f,Math.Min(row<=4?.75f:1.15f,(float)spec.Length*1.32f/maker.Length));
            Print(spec.Number,.81f,Math.Min(row<=4?1.4f:1.86f,(float)spec.Length*1.32f/spec.Number.Length));
        }
    }
}
