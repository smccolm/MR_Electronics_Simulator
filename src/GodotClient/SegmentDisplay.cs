using Godot;
using System;
using System.Collections.Generic;
using Workshop.Core;

namespace Workshop;

internal sealed partial class Breadboard
{
    private const string DisplayHousing="ffffff";

    // The seven light pipes have bevelled ends. Coordinates on the diffuser
    // are millimetres in the package drawing, including the slant and dot.
    private const string DigitCode="""
        shader_type spatial;
        uniform vec2 face_mm;
        uniform vec2 digit_mm;
        uniform vec4 tint : source_color;
        uniform float width_mm;
        uniform float lean;
        uniform float dot_radius;
        uniform bool single_56;
        uniform vec4 abcd;
        uniform vec4 efgp;

        float pipe_distance(vec2 p, float span, float r) {
            vec2 a=abs(p);
            return max(a.y-r,(a.x+a.y-span+r*0.21)*0.7071);
        }

        // Local coordinates for one upright. The outer corner follows the
        // rounded light pipe. The inner end clears the centre bar's mitre.
        float upright(vec2 p, float r, float h) {
            float outside=length(max(p-vec2(-r,h-2.0*r),vec2(0.0)))-2.0*r;
            return max(max(abs(p.x)-r,outside),max(0.09-p.y,(0.14-p.x-p.y)*0.7071));
        }

        void fragment() {
            vec2 p=(UV-0.5)*face_mm;
            float r=width_mm*0.5;
            float y=(digit_mm.y-width_mm)*0.5;
            float x=(digit_mm.x-width_mm)*0.5;
            float dot_d=length(p-vec2(single_56?5.08:face_mm.x*0.405,y))-dot_radius;
            p.x+=lean*p.y;
            vec4 first,second;
            if(single_56) {
                // 8 mm across the sloped sides, 14.22 mm tall, 1.5 mm bars.
                p.x*=inversesqrt(1.0+lean*lean);
                float end=abs(p.x)-(x-r-0.20);
                first=vec4(max(end,abs(p.y+y)-r),upright(vec2(p.x-x,-p.y),r,y+r),
                    upright(vec2(p.x-x,p.y),r,y+r),max(end,abs(p.y-y)-r));
                second=vec4(upright(vec2(-p.x-x,p.y),r,y+r),upright(vec2(-p.x-x,-p.y),r,y+r),
                    max(abs(p.y)-r,(abs(p.x)+abs(p.y)-x+0.12)*0.7071),dot_d);
            } else {
                p.x+=0.28;
                first=vec4(pipe_distance(p+vec2(0.0,y),x,r),
                    pipe_distance(p.yx+vec2(y*0.5,-x),y*0.5,r),
                    pipe_distance(p.yx-vec2(y*0.5,x),y*0.5,r),
                    pipe_distance(p-vec2(0.0,y),x,r));
                second=vec4(pipe_distance(p.yx+vec2(-y*0.5,x),y*0.5,r),
                    pipe_distance(p.yx+vec2(y*0.5,x),y*0.5,r),
                    pipe_distance(p,x,r),dot_d);
            }
            float aa=max(0.018,0.6*length(fwidth(p)));
            vec4 lo=vec4(-aa), hi=vec4(aa);
            vec4 a=1.0-smoothstep(lo,hi,first);
            vec4 b=1.0-smoothstep(lo,hi,second);
            float ink=min(1.0,dot(a+b,vec4(1.0)));
            float power=dot(abcd,a)+dot(efgp,b);
            vec4 u=max(first,vec4(0.0)),v=max(second,vec4(0.0));
            float halo=dot(abcd,exp(-u*2.25))+dot(efgp,exp(-v*2.25));
            ALBEDO=mix(vec3(0.021,0.025,0.032),vec3(0.117,0.122,0.125),ink);
            if(single_56) ALBEDO=mix(vec3(0.036,0.054,0.057),vec3(0.18,0.196,0.145),ink);
            EMISSION=tint.rgb*(2.85*power+0.48*halo)+vec3(0.12*power*power);
            ROUGHNESS=0.58;
        }
        """;

    // The shader already emits the light of each active bar. The spill
    // light above the digit must not paint a second, false centre bar.
    private const uint DiffuserLayer=1u<<1;
    private Shader? digitShader;
    private sealed class Digit(ShaderMaterial face,OmniLight3D light)
    {
        public readonly float[] Power=new float[8];
        private Vector4 lastA,lastB;
        public void Update()
        {
            var a=new Vector4(Power[0],Power[1],Power[2],Power[3]);
            var b=new Vector4(Power[4],Power[5],Power[6],Power[7]);
            if(a==lastA && b==lastB)return;
            face.SetShaderParameter("abcd",a);
            face.SetShaderParameter("efgp",b);
            lastA=a;lastB=b;
            float flux=a.Dot(Vector4.One)+b.Dot(new Vector4(1,1,1,.22f));
            light.LightEnergy=1.5f*flux;
            light.Visible=flux>0;
        }
    }
    private readonly List<Digit> digits=new();
    private readonly Dictionary<string,(Digit Digit,int Segment)> segments=new();

    private void MountDisplay(Node3D layer,StockPart spec,Vector3 mid,Vector3[] pins,string? id)
    {
        var x=(pins[1]-pins[0]).Normalized();
        var z=(pins[0]-pins[^1]).Normalized();
        bool small=!spec.WideDisplay;
        if(small)(x,z)=(-z,x);
        float depth=(float)(small?spec.Length:spec.Width);
        float width=(float)(small?spec.Width:spec.Length);
        float height=(float)spec.Height;
        Vector3 Up(float mm)=>Vector3.Up*mm*Mm;
        var orientation=new Basis(x,Vector3.Up,z);
        void Body(float y,float h,float w,float d,string color)=>
            Part(layer,new BoxMesh{Size=new Vector3(w,h,d)*Mm},mid+Up(y+h/2),color,orientation);
        bool single56=spec.SingleDigit && !small;
        if(single56)MountSingle56(layer,spec,mid,pins,orientation);
        else
        {
            foreach(var p in pins)Rod(layer,p-Up(.04f),p+Up(1.55f),.25f*Mm,Silver);
            Body(.1f,1.2f,width-.15f,depth-.15f,"2f353c");
            Body(1.3f,height-1.2f,width,depth,DisplayHousing);
            Body(height+.1f,.035f,width,depth,"272c33");
        }
        int count=spec.SingleDigit?1:2;
        float pitch=width/count;
        var tint=new Color(spec.Tint!);
        for(int i=0;i<count;i++)
        {
            var center=mid+x*((i-(count-1)*.5f)*(count==2?12.7f:0)*Mm);
            var size=single56?new Vector2(pitch-.12f,depth-.12f):new Vector2(pitch-.22f,depth-.26f);
            var face=Part(layer,new QuadMesh{Size=size*Mm},
                center+Up(height+(single56?FootGap+.01f:.15f)),"272c33",new Basis(x,-z,Vector3.Up));
            var material=new ShaderMaterial{Shader=digitShader??=new Shader{Code=DigitCode}};
            material.SetShaderParameter("tint",tint);
            material.SetShaderParameter("single_56",single56);
            material.SetShaderParameter("face_mm",size);
            material.SetShaderParameter("digit_mm",small?new Vector2(6.2f,9.9f):new Vector2(8,14.22f));
            material.SetShaderParameter("lean",Mathf.Tan(Mathf.DegToRad(small?10:8)));
            material.SetShaderParameter("width_mm",small?1f:count==1?1.5f:1.3f);
            material.SetShaderParameter("dot_radius",small?.6f:count==1?.75f:.84f);
            face.MaterialOverride=material;
            face.Layers=DiffuserLayer;
            face.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            if(id==null || layer!=fitted)continue;
            var light=new OmniLight3D{Position=center+Up(height+2.5f),LightColor=tint,Visible=false,
                OmniRange=25*Mm,OmniAttenuation=1.7f,ShadowEnabled=true,ShadowBias=.018f,ShadowNormalBias=.12f};
            light.LightCullMask&=~DiffuserLayer;
            layer.AddChild(light);
            var digit=new Digit(material,light);
            digits.Add(digit);
            string prefix=id+"."+(spec.SingleDigit?"":(i+1).ToString());
            for(int j=0;j<8;j++)segments.Add(prefix+(j==7?"dp":((char)('a'+j)).ToString()),(digit,j));
        }
    }
}
