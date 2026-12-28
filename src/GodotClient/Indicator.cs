using System;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

internal sealed partial class Breadboard
{
    // A single continuous optical shell avoids the internal cap and doubled
    // transparency of a sphere intersecting a cylinder. Scatter depends on
    // the distance from the viewing ray to the actual die in view space.
    private Shader? epoxy,flare;
    private const string LensCode="""
        shader_type spatial;
        render_mode blend_mix, depth_draw_never, cull_back, unshaded;
        uniform vec4 dye : source_color;
        uniform float height;
        varying float altitude;
        uniform float power;
        uniform float haze;
        uniform float radius;
        uniform vec3 die;
        varying vec3 center;
        void vertex() {
            altitude=VERTEX.y/height;
            center=(MODELVIEW_MATRIX*vec4(die,1.0)).xyz;
        }
        void fragment() {
            vec3 pigment=dye.rgb;
            vec3 delta=center-VERTEX;
            vec3 normal=normalize(NORMAL);
            float r=length(delta-VIEW*dot(VIEW,delta))/radius;
            float rim=pow(1.0-clamp(dot(normal,VIEW),0.0,1.0),3.0);
            float core=exp(-r*r*13.0);
            float fill=exp(-r*r*1.4);
            vec3 refl=reflect(-VIEW,normal);
            float key=pow(max(0.0,dot(refl,normalize(vec3(-0.55,0.72,0.42)))),38.0);
            float strip=exp(-115.0*pow(abs(refl.x-0.53),2.0))*smoothstep(0.2,0.9,refl.y);
            vec3 cool=vec3(0.66,0.81,0.94);
            vec3 tint=mix(cool,pigment,haze);
            vec3 reflected=cool*(0.32*rim+0.75*key+0.39*strip);
            // A clear lens still carries light at the rim and converges it in
            // the crown. In unshaded mode put radiance in the colour output.
            float crown=smoothstep(0.60,1.0,altitude);
            float focus=smoothstep(0.88,1.0,altitude);
            float flange=exp(-800.0*pow(abs(altitude-0.115),2.0));
            vec3 light=pigment*(0.76+0.95*fill+1.45*crown+0.9*rim+0.6*flange+0.7*haze);
            light+=vec3(core*1.5+0.85*focus*focus);
            ALBEDO=mix(tint*(0.19+0.19*normal.y),vec3(0.0),power)+reflected+power*light;
            ALPHA=clamp(0.13+0.46*haze+0.38*rim+0.50*key+0.22*strip+power*(0.28+0.38*crown+0.2*flange),0.0,0.98);
        }
        """;

    private const string FlareCode="""
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
        uniform vec4 tint : source_color;
        uniform float power;
        void vertex() {
            vec4 p=MODELVIEW_MATRIX[3];
            POSITION=PROJECTION_MATRIX*(p+vec4(VERTEX.xy,0.0,0.0));
        }
        void fragment() {
            vec2 v=UV-0.5;
            float q=dot(v,v);
            float center=exp(-q*950.0);
            ALBEDO=tint.rgb*(0.32*exp(-q*21.0)+0.81*exp(-q*103.0))+center*vec3(1.0,0.97,0.9);
            ALPHA=power*(1.0-smoothstep(0.15,0.25,q));
        }
        """;

    private sealed class Lamp(StandardMaterial3D die,ShaderMaterial shell,
        MeshInstance3D inner,MeshInstance3D crown,OmniLight3D light)
    {
        public double Amps;
        private float previous=-1;

        public void Update()
        {
            float power=Mathf.Sqrt((float)Math.Clamp(1.2*Amps/(.003+Amps),0,1));
            if(previous==power)return;
            previous=power;
            die.EmissionEnergyMultiplier=6*power;
            shell.SetShaderParameter("power",power);
            ((ShaderMaterial)inner.MaterialOverride).SetShaderParameter("power",power);
            ((ShaderMaterial)crown.MaterialOverride).SetShaderParameter("power",.82f*power);
            light.LightEnergy=7.5f*power;
            inner.Visible=crown.Visible=light.Visible=power>0;
        }
    }

    private readonly Dictionary<string,Lamp> lamps=new();
    private LedReading[] steadyLeds=[];

    public void ShowLeds(LedReading[]? sample=null)
    {
        if(lamps.Count==0 && digits.Count==0)return;
        foreach(var digit in digits)Array.Clear(digit.Power);
        foreach(var lamp in lamps.Values)lamp.Amps=0;
        foreach(var reading in sample??steadyLeds)
            if(lamps.TryGetValue(reading.Id,out var lit))lit.Amps=reading.Amps;
            else if(segments.TryGetValue(reading.Id,out var led))
                led.Digit.Power[led.Segment]=Mathf.Sqrt((float)Math.Clamp(1.2*reading.Amps/(.002+reading.Amps),0,1));
        foreach(var digit in digits)digit.Update();
        foreach(var lamp in lamps.Values)lamp.Update();
    }

    private void Lens(Node3D layer,StockPart part,Vector3 bottom,Vector3 axis,string? lampId)
    {
        var up=Vector3.Up;
        bool big=part.Width>5;
        float radius=(big?2.5f:1.45f)*Mm, height=(float)part.Height*Mm, rim=(float)part.Width*.5f*Mm;
        var tint=new Color(part.Tint!);
        var normal=axis.Cross(up);
        var frame=new Basis(axis,up,normal);
        var emitter=bottom+up*(height*.513f)+axis*(.14f*radius);
        int start=layer.GetChildCount();
        // Stamped cathode with conical reflector, anode post and fine bond.
        var post=bottom-axis*1.27f*Mm;
        var tip=bottom-axis*radius*.72f+up*height*.47f;
        Cable(layer,[post,post+up*height*.21f,tip],.19f*Mm,Silver);
        var cathode=bottom+axis*1.27f*Mm;
        var foot=emitter-up*radius*.48f;
        Cable(layer,[cathode,cathode+up*height*.17f,foot],.29f*Mm,Silver);
        Part(layer,new CylinderMesh{TopRadius=radius*.51f,BottomRadius=radius*.3f,
            Height=radius*.46f,RadialSegments=32},foot+up*radius*.23f,Silver);
        var die=Part(layer,new BoxMesh{Size=new Vector3(.29f,.10f,.29f)*radius},emitter,"653831",frame);
        var chip=new StandardMaterial3D{AlbedoColor=tint.Darkened(.72f),
            EmissionEnabled=true,Emission=tint.Lerp(Colors.White,.45f),EmissionEnergyMultiplier=0};
        die.MaterialOverride=chip;
        Vector3 Wire(float t)=>tip.Lerp(emitter,t)+up*radius*(.06f+1.2f*t*(1-t));
        for(int i=0;i<12;i++)Rod(layer,Wire(i/12f),Wire((i+1)/12f),.022f*Mm,Brass);
        // The sub-millimetre reflector would otherwise enclose the light
        // source. External leads and neighbouring parts still cast shadows.
        for(int i=start;i<layer.GetChildCount();i++)
            layer.GetChild<MeshInstance3D>(i).CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        var material=new ShaderMaterial{Shader=epoxy??=new Shader{Code=LensCode}};
        material.SetShaderParameter("dye",tint);
        material.SetShaderParameter("height",height);
        material.SetShaderParameter("power",0f);
        material.SetShaderParameter("haze",part.Package=="Clear"?.06f:.89f);
        material.SetShaderParameter("radius",radius);
        material.SetShaderParameter("die",emitter-bottom);
        using var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Ring(int i,int j)
        {
            float a=Mathf.Tau*i/48f;
            float b=Mathf.Pi*.5f*Math.Max(0,j-3)/14;
            float r=j<2?rim:radius*Mathf.Cos(b);
            float y=j==0?0:j<=2?Mm:height-radius+radius*Mathf.Sin(b);
            return axis*Math.Min(radius,r*Mathf.Cos(a))+normal*r*Mathf.Sin(a)+up*y;
        }
        for(int i=0;i<48;i++)
        for(int j=0;j<17;j++)
        {
            var a=Ring(i,j);var b=Ring(i+1,j);var c=Ring(i+1,j+1);var d=Ring(i,j+1);
            foreach(var p in new[]{a,b,c,a,c,d})tool.AddVertex(p);
        }
        tool.GenerateNormals();
        var shell=Part(layer,tool.Commit(),bottom,part.Tint!);
        shell.MaterialOverride=material;
        shell.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        if(lampId==null || layer!=fitted)return;
        MeshInstance3D Glow(Vector3 at,float width)
        {
            var halo=Part(layer,new QuadMesh{Size=Vector2.One*radius*width},at,part.Tint!);
            var glow=new ShaderMaterial{Shader=flare??=new Shader{Code=FlareCode},RenderPriority=3};
            glow.SetShaderParameter("tint",tint);
            halo.MaterialOverride=glow;
            halo.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            return halo;
        }
        var inner=Glow(emitter,5.8f);
        var crown=Glow(bottom+up*(height-.23f*radius),5.4f);
        // Forward+ computes visibility separately for each source. Shadows
        // can overlap, or receive fill from a different colour and direction.
        var light=new OmniLight3D{Position=emitter,LightColor=tint,LightEnergy=0,
            OmniRange=18*Mm,OmniAttenuation=1.65f,ShadowEnabled=true,
            ShadowBias=.015f,ShadowNormalBias=.12f,LightSpecular=.68f};
        layer.AddChild(light);
        lamps.Add(lampId,new(chip,material,inner,crown,light));
    }
}
