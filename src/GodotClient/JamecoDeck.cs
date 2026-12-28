using Godot;
using System;
using System.Collections.Generic;
using Workshop.Core;

namespace Workshop;

internal sealed partial class Breadboard
{
    private const float PostHeight=3.1f;

    private void StationDeck()
    {
        const string plate="171b26",plastic="f0e9cc",edge="d6cdb0",ink="363934";
        const string blue="2c6094",red="bd4142";
        // Pitch units for the plastic. Half a pitch is one Z2 coordinate.
        Vector3 At(float x,float z,float y=0)=>new((x-sockets.CenterX)*Pitch,y,z*Pitch);
        void Slab(float x,float z,float width,float depth,float top,float height,string color)=>
            Box(surface,At(x,z,top-height/2),new(width*Pitch,height,depth*Pitch),color);
        var type=new Dictionary<(string,float),TextMesh>();
        void Print(string value,float x,float z,float size=.53f,string color=ink,float y=.023f)
        {
            if(!type.TryGetValue((value,size),out var print))
                type[(value,size)]=print=new TextMesh {Text=value,Font=ThemeDB.FallbackFont,FontSize=56,
                    PixelSize=Pitch*size/56,Depth=0,HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Center};
            Part(surface,print,At(x,z,y),color,new Basis(Vector3.Back,Vector3.Right,Vector3.Up))
                .CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        }
        // The base is 9.5 by 8.3 inches. The rounded corners and moulding
        // profiles are visual estimates from the reference photograph.
        const float top=-1.65f;
        Slab(43,0,95,79,top,.4f,plate);
        Slab(43,0,91,83,top-.002f,.39f,plate);
        foreach(float x in new[]{-2.5f,88.5f})
        foreach(float z in new[]{-39.5f,39.5f})
            Rod(surface,At(x,z,top-.4f),At(x,z,top),2*Pitch,plate);

        for(int bank=1;bank<=4;bank++)
        {
            float mid=bank*18-45;
            Slab(32,mid,65.7f,13.95f,-.45f,1.2f,edge);
            foreach(int side in new[]{-1,1})
            {
                float z=mid+side*3.85f;
                Slab(32,z,65.7f,6.2f,-.07f,.46f,edge);
                Slab(32,z,65.55f,6.1f,0,.1f,plastic);
                Slab(32,mid+side*.68f,65.45f,.18f,-.14f,.4f,"c7bfa3");
                foreach(int row in new[]{1,5,10,15,20,25,30,35,40,45,50,55,60,63})
                    Print(row.ToString(),64-row,mid+side*6.47f,.51f);
            }
            foreach(float x in new[]{.29f,63.71f})
            {
                foreach(char row in "ABCDEFGHIJ")
                    Print(row.ToString(),x,sockets.Get($"{row}1-{bank}").Z2*.5f);
                Print(bank.ToString(),x,mid,.81f,"695c3d",-.42f);
            }
        }

        for(int i=1;i<=7;i++)
        {
            bool cross=i>=6;
            float x=cross?i==6?70.5f:66.5f:32,z=cross?0:(i-3)*18;
            float w=cross?3.94f:65.5f,h=cross?65.5f:3.94f;
            Slab(x,z,w,h,-.06f,1.59f,edge);
            Slab(x,z,w-.09f,h-.09f,0,.1f,plastic);
            foreach(int sign in new[]{-1,1})
            {
                string tint=sign>0?red:blue;
                float sx=cross?x-sign*1.3f:x,sz=cross?z:z+sign*1.3f;
                Slab(sx,sz,cross?.14f:59.7f,cross?59.7f:.14f,.014f,.016f,tint);
                foreach(int end in new[]{-1,1})
                {
                    float tx=cross?sx:x+end*31.1f,tz=cross?z+end*31.1f:sz;
                    Print(sign>0?"+":"−",tx,tz,.96f,tint);
                }
            }
            Print(i.ToString(),cross?x:x+31.1f,cross?-31.1f:z,.68f);
        }
        Print("JAMECO",84,-29,2.2f,"f3f5fb",top+.036f);
        Print("ValuePro",84,-18,1.86f,"e6e8ef",top+.036f);
        foreach(var (name,color) in new[]{("VA","be282b"),("VB","ebbd39"),("VC","1579ab"),("GND","242632")})
        {
            var point=MountPoint(name);
            void Disc(float lo,float hi,float radius,string tint)=>
                Rod(surface,new(point.X,lo,point.Z),new(point.X,hi,point.Z),radius,tint);
            Disc(top,-1,1.68f,"30333c");
            Disc(-1,.2f,.85f,Silver);
            Disc(.15f,.47f,1.54f,color);
            Disc(.47f,PostHeight-.15f,1.4f,color);
            for(int n=0;n<20;n++)
            {
                float a=Mathf.Tau*n/20;
                var q=new Vector3(point.X+1.4f*Mathf.Cos(a),.46f,point.Z+1.4f*Mathf.Sin(a));
                Rod(surface,q,q+Vector3.Up*2.43f,.102f,color);
            }
            Disc(PostHeight-.15f,PostHeight,1.36f,color);
            Disc(PostHeight,PostHeight+.014f,.64f,Silver);
            Disc(PostHeight+.014f,PostHeight+.026f,.54f,"13141a");
            var lug=MountPoint(name+"-L");
            Box(surface,lug+new Vector3(1,-.23f,0),new(2,.29f,1.02f),Brass);
            Rod(surface,lug-Vector3.Up*.38f,lug,.62f,Brass);
            Rod(surface,lug,lug+Vector3.Up*.02f,.3f,"222526");
            Print(name,77,point.Z/Pitch,1.95f,"f6f4f0",top+.04f);
        }
    }

    // A single instanced four-sided funnel around each recessed contact.
    private void StationSockets(List<Vector3> holes)
    {
        var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=0;i<4;i++)
        {
            var turn=new Basis(Vector3.Up,i*Mathf.Pi/2);
            var a=turn*new Vector3(-.279f,0,-.279f);
            var b=turn*new Vector3(.279f,0,-.279f);
            var c=turn*new Vector3(.148f,-.019f,-.148f);
            var d=turn*new Vector3(-.148f,-.019f,-.148f);
            tool.SetNormal((turn*new Vector3(0,1,.85f)).Normalized());
            foreach(var p in new[]{a,b,c,a,c,d})tool.AddVertex(p);
        }
        var mesh=tool.Commit();
        mesh.SurfaceSetMaterial(0,Finish("cfbf98"));
        var rims=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=mesh,InstanceCount=holes.Count};
        for(int i=0;i<holes.Count;i++)rims.SetInstanceTransform(i,new(Basis.Identity,holes[i]));
        surface.AddChild(new MultiMeshInstance3D{Multimesh=rims});
        RepeatedBox(surface,holes.ConvertAll(p=>p-Vector3.Up*.024f),new(.307f,.018f,.307f),"302c28");
    }
}
