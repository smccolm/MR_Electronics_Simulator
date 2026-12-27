using Godot;
using System.Linq;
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

    private void MountPackage(Node3D layer,Seat seat,StockPart part)
    {
        var pins=seat.Sockets().Select(MountPoint).ToArray();
        var mid=FootprintCenter(seat);
        Vector3 up=Vector3.Up,axis=(pins[1]-pins[0]).Normalized();
        float length=(float)part.Length*Mm,width=(float)part.Width*Mm,height=(float)part.Height*Mm;
        if(part.AcrossGap)
        {
            bool chip=part.Model=="nand";
            var bodyHeight=chip?height:3.4f*Mm;
            var start=mid+up*(chip? 0.65f:.35f)*Mm;
            var top=mid+up*bodyHeight;
            Box(layer,(start+top)/2,new(length,top.Y-start.Y,width),"232c36");
            foreach(var tip in pins)
            {
                var edge=new Vector3(tip.X,mid.Y,mid.Z+Mathf.Sign(tip.Z-mid.Z)*width*.47f);
                if(!chip)edge.X=mid.X+Mathf.Sign(tip.X-mid.X)*2.25f*Mm;
                Cable(layer,[tip,tip+up*.85f*Mm,edge+up*1.55f*Mm],.25f*Mm,Silver);
            }
            if(chip)
            {
                var left=(pins[0]-pins[6]).Normalized();
                var notch=top+left*(length/2-1.2f*Mm);
                Rod(layer,notch,notch+up*.025f,Mm,"101923");
                var dot=top+left*7.62f*Mm-axis*2.1f*Mm;
                Rod(layer,dot,dot+up*.03f,.39f*Mm,"d7cfac");
                for(int i=0;i<3;i++)
                {
                    var bar=top+axis*(i-1)*.7f*Mm;
                    Box(layer,bar,new((i==0?7:4)*Mm,.026f,.13f*Mm),"77808a");
                }
            }
            else
            {
                Box(layer,top,new(length,.28f*Mm,width),"b0bbc0");
                foreach(int x in new[]{-1,1})
                foreach(int z in new[]{-1,1})
                {
                    var rivet=top+new Vector3(x,0,z)*2.25f*Mm;
                    Rod(layer,rivet,rivet+up*.25f*Mm,.34f*Mm,"354551");
                }
                Rod(layer,top,mid+up*(height-(seat.Package!.Pressed? 0.55f*Mm:0)),1.75f*Mm,
                    seat.Package.Pressed?"e9ad50":"f5eacf");
            }
            return;
        }
        if(part.Model=="capacitor")
        {
            var bottom=mid+up*1.15f*Mm;
            var lid=bottom+up*height;
            for(int i=0;i<2;i++)Cable(layer,[pins[i],pins[i]+up*.42f*Mm,bottom+axis*(2*i-1)*Mm],.23f*Mm,Silver);
            Rod(layer,bottom,lid,width/2,"21628b");
            Rod(layer,lid,lid+up*.025f,width*.45f,Silver);
            Rod(layer,bottom,bottom+up*.35f*Mm,width*.51f,"152e42");
            Rod(layer,bottom+axis*width*.46f,lid+axis*width*.46f,.38f*Mm,"bad8ea");
            var mark=lid+axis*width*.29f+up*.04f;
            var cross=axis.Cross(up)*Mm*.58f;
            Rod(layer,mark-cross,mark+cross,.11f*Mm,"293c46");
            return;
        }
        bool diode=part.Model=="diode";
        var center=mid+up*(width/2+.55f*Mm);
        Cable(layer,[pins[0],pins[0]+center-mid,pins[1]+center-mid,pins[1]],.25f*Mm,Silver);
        Rod(layer,center-axis*length/2,center+axis*length/2,width/2,diode?"de6e30":"e2c394");
        string[] rings=diode?["24222b"]:["70361d","202429","cb3026",Brass];
        for(int i=0;i<rings.Length;i++)
        {
            float t=diode? 0.23f:i==3? 0.29f:-.38f+.15f*i;
            Rod(layer,center+axis*length*t,center+axis*length*(t+(diode? 0.15f:.073f)),width*.514f,rings[i]);
        }
    }
}
