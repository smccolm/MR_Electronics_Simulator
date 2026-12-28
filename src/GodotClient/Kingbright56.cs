using Godot;
using System;
using System.Collections.Generic;
using Workshop.Core;

namespace Workshop;

internal sealed partial class Breadboard
{
    // Kingbright SC/SA56-11, package drawing in mm. The 8 mm dimension
    // includes the corner feet. The main housing is only 6.8 mm deep.
    private const float FootGap=.1f;
    private ArrayMesh? singleHousing;
    private readonly Dictionary<string,ArrayMesh> displayInk=new();

    private void MountSingle56(Node3D layer,StockPart spec,Vector3 mid,Vector3[] pins,Basis frame)
    {
        float w=(float)spec.Length/2,d=(float)spec.Width/2,h=(float)spec.Height;
        var origin=mid+Vector3.Up*(FootGap*Mm);
        // The remaining length of each 4 mm tail is inside the socket.
        foreach(var pin in pins)
            Rod(layer,pin-Vector3.Up*.04f*Mm,pin+Vector3.Up*(FootGap+h-6.8f)*Mm,.25f*Mm,Silver);
        singleHousing??=Moulding(w,d,h);
        Part(layer,singleHousing,origin,DisplayHousing,frame);
        if(!displayInk.TryGetValue(spec.Number,out var ink))
            displayInk[spec.Number]=ink=EndMark(spec.Number);
        var mark=Part(layer,ink,origin+frame*new Vector3(0,h-4.05f,d+.009f)*Mm,"20242a",frame);
        mark.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
    }

    private static ArrayMesh Moulding(float w,float d,float h)
    {
        using var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 outside)
        {
            var normal=(c-a).Cross(b-a).Normalized();
            if(normal.Dot(outside)<0){(c,b)=(b,c);normal=-normal;}
            tool.SetNormal(normal);
            tool.AddVertex(a*Mm);tool.AddVertex(b*Mm);tool.AddVertex(c*Mm);
        }
        void Band(Vector3[] a,Vector3[] b,Vector3 center)
        {
            for(int i=0;i<a.Length;i++)
            {
                int j=(i+1)%a.Length;
                var outside=(a[i]+a[j])*.5f-center;
                Triangle(a[i],a[j],b[j],outside);
                Triangle(a[i],b[j],b[i],outside);
            }
        }
        void Cap(Vector3[] points,Vector3 outside)
        {
            for(int j=2;j<points.Length;j++)Triangle(points[0],points[j-1],points[j],outside);
        }
        // The small mould breaks and taper of the feet follow the product photo.
        Vector3[] Rim(float y,float inset)
        {
            float x=w-inset,z=d-inset,c=.10f-inset;
            return [new(-x+c,y,-z),new(x-c,y,-z),new(x,y,-z+c),new(x,y,z-c),
                new(x-c,y,z),new(-x+c,y,z),new(-x,y,z-c),new(-x,y,-z+c)];
        }
        float baseY=h-6.8f;
        var bottom=Rim(baseY,0);
        var shoulder=Rim(h-.06f,0);
        var top=Rim(h,.06f);
        Cap(bottom,Vector3.Down);
        Band(bottom,shoulder,Vector3.Up*baseY);
        Band(shoulder,top,Vector3.Up*(h-.06f));
        Cap(top,Vector3.Up);
        foreach(int sx in new[]{-1,1})
        foreach(int sz in new[]{-1,1})
        {
            Vector3 Corner(float x,float y,float z)=>new(sx*(w-x),y,sz*(d-z));
            Vector3[] Foot(float y,float length)=>
                [Corner(0,y,.1f),Corner(.1f,y,0),Corner(length,y,0),
                 Corner(length,y,length),Corner(0,y,length)];
            var pad=Foot(0,.57f);
            Band(pad,Foot(baseY,1.27f),Corner(.28f,0,.28f));
            Cap(pad,Vector3.Down);
        }
        return tool.Commit();
    }

    // Two rows of ink dots on the pin-1 end. A single cached surface avoids
    // a separate scene node for every dot and keeps the lettering legible up close.
    private static ArrayMesh EndMark(string number)
    {
        ReadOnlySpan<byte> Columns(char c)=>c switch
        {
            'K'=>[127,8,20,34,65], 'I'=>[0,65,127,65,0], 'N'=>[127,2,4,8,127],
            'G'=>[62,65,73,73,122], 'B'=>[127,73,73,73,54], 'R'=>[127,9,25,41,70],
            'H'=>[127,8,8,8,127], 'T'=>[1,1,127,1,1], 'S'=>[70,73,73,73,49],
            'C'=>[62,65,65,65,34], '5'=>[79,73,73,73,49], '6'=>[62,73,73,73,48],
            '-'=>[8,8,8,8,8], '1'=>[0,66,127,64,0], 'E'=>[127,73,73,73,65],
            'W'=>[63,64,56,64,63], 'A'=>[126,9,9,9,126], 'Y'=>[3,4,120,4,3],
            _=>[2,1,81,9,6]
        };
        using var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetNormal(Vector3.Back);
        void Print(string line,float y)
        {
            float x=-(line.Length*6-2)*.09f;
            foreach(char c in line)
            {
                foreach(byte column in Columns(c))
                {
                    for(int row=0;row<7;row++)
                    {
                        if((column&(1<<row))==0)continue;
                        var at=new Vector3(x,y+(3-row)*.21f,0);
                        for(int i=0;i<8;i++)
                        {
                            Vector3 Dot(int n)=>at+new Vector3(MathF.Cos(n*Mathf.Tau/8),-MathF.Sin(n*Mathf.Tau/8),0)*.09f;
                            tool.AddVertex(at*Mm);tool.AddVertex(Dot(i)*Mm);tool.AddVertex(Dot(i+1)*Mm);
                        }
                    }
                    x+=.18f;
                }
                x+=.18f;
            }
        }
        Print("KINGBRIGHT",.89f);Print(number,-.89f);
        return tool.Commit();
    }
}
