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

    public Rect2 PackageBounds(Seat seat)
    {
        var part=seat.Stock()!;
        var center=FootprintCenter(seat);
        var box=new Rect2(Project(tray.ToGlobal(center)),Vector2.Zero);
        foreach(int signX in new[]{-1,1})
        foreach(int signZ in new[]{-1,1})
        foreach(int top in new[]{0,1})
        {
            var p=center+new Vector3((float)part.Length*.5f*signX,(float)part.Height*top,(float)part.Width*.5f*signZ)*Mm;
            box=box.Expand(Project(tray.ToGlobal(p)));
        }
        return box.Grow(4);
    }

    private static StockPart? PhysicalPackage(Seat s)=>s.Stock()??(s.Model switch
    {
        "resistor"=>PartCatalogue.Resolve("CFR-25JB-52-1K",1),
        "capacitor"=>PartCatalogue.Resolve("ECEA1EKS100",1),_=>null
    });

    // Outside a live run, give immediate wiring feedback even without probes.
    private PowerFlow? freeTimer;
    private double[] timerPoint=[];
    private double timerDebt;

    // The DC supply can run a timer even with every probe unplugged.
    // A scope run takes exclusive ownership of the visible light.
    public void TickTimers(double delta)
    {
        if(freeTimer==null)return;
        timerDebt+=Math.Min(.1,delta)*5000;
        int due=(int)timerDebt;
        timerDebt-=due;
        try
        {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            for(int j=0;j<due;j++)
            {
                timerPoint=freeTimer.Solve(true,10,timerPoint);
                if(j%16==15 && System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds>=2)break;
            }
            ShowLeds(freeTimer.LedCurrents(timerPoint));
        }
        catch(DomainError){freeTimer=null;ShowLeds([]);}
    }

    private LedReading[] SteadyLeds(Circuit c)
    {
        freeTimer=null;timerDebt=0;
        if(!c.Board.Seats.Values.Any(s=>s.Model=="display" || s.Stock()?.IsLed==true))return [];
        try
        {
            var n=LinkedCircuit.Physical(c);
            if(n.Issues.Any(i=>i.Code is not ("PROBE_FLOATING" or "PROBE_UNBOUND" or "ISOLATED_PROBE")))return [];
            var dc=new PowerFlow(n.Devices);
            if(dc.Timed && !n.Devices.Any(d=>d.Model=="step"))
            {
                timerPoint=dc.Solve(false,.001);
                freeTimer=dc;
                return dc.LedCurrents(timerPoint);
            }
            return dc.LedCurrents(dc.Solve());
        }
        catch(DomainError){return [];}
    }

    private void MountPackage(Node3D layer,Seat seat,StockPart part,decimal value,string? lampId)
    {
        var pins=seat.Sockets().Select(MountPoint).ToArray();
        var mid=FootprintCenter(seat);
        Vector3 up=Vector3.Up,axis=(pins[1]-pins[0]).Normalized();
        float length=(float)part.Length*Mm,width=(float)part.Width*Mm,height=(float)part.Height*Mm;
        if(part.Rigid)
        {
            if(part.Model=="display"){MountDisplay(layer,part,mid,pins,lampId);return;}
            if(part.Package=="TO-220"){PowerPackage(layer,part,mid,pins);return;}
            if(part.Pins.Length==3){SmallPackage(layer,part,mid,pins);return;}
            if(part.Model=="slot"){Interrupter(layer,part,mid,pins,seat.Package!.Pressed);return;}
            if(part.Model!="switch"){DipPackage(layer,part,mid,pins);return;}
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
            if(part.Ceramic){Ceramic(layer,part,bottom,axis);return;}
            if(part.IsLed){Lens(layer,part,bottom,axis,lampId);return;}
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
        bool epoxy=diode && part.Package=="DO-41";
        string body=epoxy?"25282d":diode?"de6e30":precision?"63a6c2":"e2c394";
        Rod(layer,center-axis*length/2,center+axis*length/2,width*.465f,body);
        if(epoxy)
        {
            Rod(layer,center-axis*length*.475f,center+axis*length*.475f,width*.5f,body);
            Rod(layer,center+axis*length*.21f,center+axis*length*.35f,width*.508f,"d9dad8");
            var mark=new TextMesh{Text=part.Number.Split('-')[0],Font=ThemeDB.FallbackFont,
                FontSize=64,PixelSize=.62f*Mm/64,Depth=0,HorizontalAlignment=HorizontalAlignment.Center};
            Part(layer,mark,center+up*width*.505f-axis*.45f*Mm,"b6bdc2",new Basis(axis,-axis.Cross(up),up));
            return;
        }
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

}
