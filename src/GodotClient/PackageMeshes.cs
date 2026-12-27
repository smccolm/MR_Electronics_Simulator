using Godot;
using System.Linq;
using System;
using System.Collections.Generic;
using Workshop.Core;

namespace Workshop;

internal sealed partial class Breadboard
{
    private const float Mm=Pitch/2.54f;
    private static Vector3 FootprintCenter(Seat seat)
    {
        var pins=seat.Sockets();
        return pins.Aggregate(Vector3.Zero,(v,p)=>v+MountPoint(p))/pins.Length;
    }

    private static StockPart? PhysicalPackage(Seat s)=>s.Stock()??(s.Model switch
    {
        "resistor"=>PartCatalogue.Resolve("CFR-25JB-52-1K",1),
        "capacitor"=>PartCatalogue.Resolve("ECEA1EKS100",1),_=>null
    });

    // Illumination is a settled operating-point indication, independent of
    // where (or whether) the oscilloscope leads are attached.
    private static Dictionary<string,float>? LedDrive(Circuit c)
    {
        if(!c.Board.Seats.Values.Any(s=>s.Stock()?.IsLed==true))return null;
        var lit=new Dictionary<string,float>();
        try
        {
            var n=LinkedCircuit.Physical(c);
            if(n.Issues.Any(i=>i.Code is not ("PROBE_FLOATING" or "PROBE_UNBOUND" or "ISOLATED_PROBE")))return null;
            var dc=new PowerFlow(n.Devices);
            var solution=dc.Solve();
            string prefix=c.Boards is {Linked:true} w?w.Active+"/":"";
            foreach(var d in n.Devices.Where(d=>d.Model=="diode" && d.Id.StartsWith(prefix,StringComparison.Ordinal)))
            {
                var current=(dc.Voltage(solution,d)-(double)d.Value)/10;
                lit[d.Id[prefix.Length..]]=Mathf.Sqrt((float)Math.Clamp(current/.015,0,1));
            }
        }
        catch(DomainError){return null;}
        return lit;
    }

    private void MountPackage(Node3D layer,Seat seat,StockPart part,decimal value,float drive)
    {
        var pins=seat.Sockets().Select(MountPoint).ToArray();
        var mid=FootprintCenter(seat);
        Vector3 up=Vector3.Up,axis=(pins[1]-pins[0]).Normalized();
        float length=(float)part.Length*Mm,width=(float)part.Width*Mm,height=(float)part.Height*Mm;
        if(part.AcrossGap)
        {
            if(part.Group=="Chips"){DipPackage(layer,part,mid,pins);return;}
            var start=mid+up*.35f*Mm;
            var top=mid+up*3.4f*Mm;
            Box(layer,(start+top)/2,new(length,top.Y-start.Y,width),"232c36");
            foreach(var tip in pins)
            {
                var edge=new Vector3(mid.X+Mathf.Sign(tip.X-mid.X)*2.25f*Mm,mid.Y,mid.Z+Mathf.Sign(tip.Z-mid.Z)*width*.47f);
                Cable(layer,[tip,tip+up*.85f*Mm,edge+up*1.55f*Mm],.25f*Mm,Silver);
            }
            {
                Box(layer,top,new(length,.28f*Mm,width),"b0bbc0");
                foreach(int x in new[]{-1,1})
                foreach(int z in new[]{-1,1})
                {
                    var rivet=top+new Vector3(x,0,z)*2.25f*Mm;
                    Rod(layer,rivet,rivet+up*.25f*Mm,.34f*Mm,"354551");
                }
                Rod(layer,top,mid+up*(height-(seat.Package!.Pressed? 0.55f*Mm:0)),1.75f*Mm,
                    seat.Package.Pressed?"e9ad50":part.Tint!);
            }
            return;
        }
        float wire=(float)part.WireMm*Mm/2;
        if(part.PitchMm>0)
        {
            var bottom=mid+up*(float)part.Standoff(seat)*Mm;
            var lid=bottom+up*height;
            for(int i=0;i<2;i++)
            {
                var exit=bottom+axis*(2*i-1)*(float)part.PitchMm*.5f*Mm;
                Cable(layer,[pins[i],pins[i]+up*.4f*Mm,exit-up*.4f*Mm,exit],wire,Silver);
            }
            if(part.IsLed){Lens(layer,part,bottom,axis,drive);return;}
            Rod(layer,bottom,lid-up*.07f*Mm,width/2,"21628b");
            Rod(layer,lid-up*.07f*Mm,lid,width*.45f,Silver);
            Rod(layer,bottom,bottom+up*.35f*Mm,width*.501f,"152e42");
            var normal=axis.Cross(up);
            for(int j=-4;j<=4;j++)
            {
                var stripe=axis.Rotated(up,.065f*j)*(width/2-.055f*Mm);
                Rod(layer,bottom+stripe+up*.37f*Mm,lid+stripe-up*.11f*Mm,.13f*Mm,"c3deea");
            }
            for(int i=1;i<=3;i++)
            {
                var dash=bottom+axis*(width/2+.09f*Mm)+up*(height*i/4);
                Rod(layer,dash-normal*.4f*Mm,dash+normal*.4f*Mm,.095f*Mm,"203446");
            }
            return;
        }
        bool diode=part.Model=="diode",precision=part.Maker=="Vishay" && !diode;
        var center=mid+up*(width/2+.55f*Mm);
        for(int i=0;i<2;i++)
        {
            var end=center+axis*(i-.5f)*length;
            var corner=pins[i]+center-mid;
            float bend=Math.Min(end.DistanceTo(corner)*.9f,.63f*Mm);
            var inward=axis*(1-i*2);
            Vector3 Curve(float t)=>corner+inward*bend*(1-Mathf.Cos(t))-up*bend*(1-Mathf.Sin(t));
            Cable(layer,[pins[i],Curve(0),Curve(.52f),Curve(1.05f),Curve(Mathf.Pi/2),end],wire,Silver);
        }
        string body=diode?"de6e30":precision?"63a6c2":"e2c394";
        Rod(layer,center-axis*length/2,center+axis*length/2,width*.465f,body);
        foreach(int sign in new[]{-1,1})
            Rod(layer,center+axis*length*(sign*.31f),center+axis*length*(sign*.48f),width/2,body);
        string[] rings=diode?["24222b"]:Bands(value,precision);
        for(int i=0;i<rings.Length;i++)
        {
            float t=diode?.24f:i==rings.Length-1?.34f:-.4f+.61f*i/(rings.Length-2);
            Rod(layer,center+axis*length*t,center+axis*length*(t+(diode?.14f:.071f)),width*(diode || Math.Abs(t)>.3f?.505f:.47f),rings[i]);
        }
    }

    internal static string[] Bands(decimal value,bool precision)
    {
        string[] colors=["171a1c","693418","d12d28","fa701c","f3d032","298a49","264db3","8b3988","898988","eeeae2",Silver,Brass];
        int exponent=0,digits=precision?3:2;
        while(value>=(precision?1000:100)){value/=10;exponent++;}
        while(value>0 && value<(precision?100:10)){value*=10;exponent--;}
        if(decimal.Truncate(value)!=value || value<=0 || exponent is <-2 or >9)return [];
        var codes=((int)value).ToString().Select(c=>colors[c-'0']).ToList();
        if(codes.Count!=digits)return [];
        codes.Add(colors[exponent<0?12+exponent:exponent]);
        codes.Add(precision?colors[1]:Brass);
        return codes.ToArray();
    }

    private void Lens(Node3D layer,StockPart part,Vector3 bottom,Vector3 axis,float drive)
    {
        var up=Vector3.Up;
        float radius=(part.Width>5?2.5f:1.4f)*Mm;
        float height=(float)part.Height*Mm;
        var equator=bottom+up*(height-radius);
        string tint=part.Tint!;
        var material=new StandardMaterial3D
        {
            AlbedoColor=new Color(tint).Lerp(Colors.White,.34f*drive).Darkened(.29f*(1-drive)),
            Roughness=.24f,EmissionEnabled=drive>0,Emission=new Color(tint),EmissionEnergyMultiplier=drive*1.45f
        };
        if(part.Package=="Clear")
        {
            // Water-clear epoxy with visible lead frame and reflector cup.
            var emission=new Color(tint);
            var glass=new Color("d2e5ee").Lerp(emission,.19f+.45f*drive);
            glass.A=.28f+.3f*drive;
            material.AlbedoColor=glass;
            material.Transparency=BaseMaterial3D.TransparencyEnum.Alpha;
            var cup=bottom+axis*Mm*.55f+up*3.25f*Mm;
            var post=bottom-axis*1.27f*Mm;
            Rod(layer,post,post+up*3.5f*Mm,.25f*Mm,Silver);
            Cable(layer,[bottom+axis*1.27f*Mm,bottom+axis*1.27f*Mm+up*1.9f*Mm,cup],.31f*Mm,Silver);
            Part(layer,new CylinderMesh {TopRadius=1.25f*Mm,BottomRadius=.7f*Mm,Height=1.1f*Mm},
                cup,Silver);
            Rod(layer,cup+up*.55f*Mm,cup+up*.73f*Mm,.41f*Mm,tint);
            Cable(layer,[post+up*3.5f*Mm,post+up*4.35f*Mm,cup+up*.75f*Mm],.035f*Mm,Brass);
        }
        var body=Rod(layer,bottom,equator,radius,tint);
        body.MaterialOverride=material;
        var dome=Part(layer,new SphereMesh { Radius=radius,Height=radius*2,RadialSegments=40,Rings=18 },equator,tint);
        dome.MaterialOverride=material;
        // A clipped flange, flat on the K side. Do not stretch the lens to
        // match the distance between the selected holes.
        float rim=(float)part.Width*Mm/2;
        using var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Edge(int i)
        {
            float a=Mathf.Tau*i/48;
            return axis*Math.Min(radius,rim*Mathf.Cos(a))+axis.Cross(up)*rim*Mathf.Sin(a);
        }
        var rise=up*Mm;
        for(int i=0;i<48;i++)
        {
            var a=Edge(i);var b=Edge(i+1);
            tool.SetNormal(up.Cross(b-a).Normalized());
            foreach(var p in new[]{a,b,b+rise,a,b+rise,a+rise})tool.AddVertex(p);
            tool.SetNormal(up);
            foreach(var p in new[]{rise,a+rise,b+rise})tool.AddVertex(p);
            tool.SetNormal(-up);
            foreach(var p in new[]{Vector3.Zero,b,a})tool.AddVertex(p);
        }
        Part(layer,tool.Commit(),bottom,tint).MaterialOverride=material;
    }
}
