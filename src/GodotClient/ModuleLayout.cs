using System;
using System.Linq;
using Godot;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class PanelView
{
    private void DrawModuleLayout(ModuleView v,float w,float h)
    {
        var unit=v.Boards[unitPage];
        var parts=v.Parts.Where(p=>p.Board==unit.Name).ToArray();
        var ports=v.Ports.Where(p=>p.Board==unit.Name).ToArray();
        Text(23,40,FitTip(unit.Name,242,19),19,Teal);
        Text(288,39,FitTip(unit.Origin??(unit.SchematicOnly?"Schematic":"Breadboard"),(int)w-470,15),15,Muted);
        Pager(w-151,17,"modUnit",unitPage,v.Boards.Length);
        float cw=w-305;
        Box(20,64,cw,h-121,"09161e",8,"263e49");
        if(unit.SchematicOnly)
        {
            Center(20,h/2-18,cw,"Schematic only",21,Teal);
            Center(20,h/2+16,cw,"Place a copy and use Generate board to lay out the parts.",15,Muted);
        }
        else DrawSocketPreview(20,64,cw,h-121,parts,ports,BoardMap.For(unit.Breadboard));
        string meta=$"{parts.Length} parts · {ports.Length} ports · "+(unit.HasSchematic?"Schematic":"No schematic")+
            " · "+((unit.Firmware,unit.Computer) switch
            {
                (true,true)=>"Firmware + computer",(true,false)=>"Firmware",(false,true)=>"Computer",_=>"No saved code"
            });
        LabelText(28,h-24,cw-16,meta,14,Muted);
        float tx=w-260;
        bool named=ports.Length!=0;
        int rows=(int)((h-132)/46),count=named?ports.Length:parts.Length;
        Text(tx,90,named?"Ports":"Parts",17);
        Pager(w-151,69,"modDetail",detailPage,(count+rows-1)/rows);
        for(int i=0;i<rows && rows*detailPage+i<count;i++)
        {
            int ix=rows*detailPage+i;
            float y=114+i*46;
            string tone=named?PortColor(ix):Teal;
            Line(tx,y,w-22,y);
            Dot(tx+5,y+22,5,tone);
            Text(tx+21,y+27,FitTip(named?ports[ix].Name:parts[ix].Id,121,15),15);
            string value=named?ports[ix].Socket:parts[ix].Rating==""?PartName(parts[ix]):parts[ix].Rating;
            LabelText(tx+148,y+27,92,FitTip(value,90,15),15,Muted);
        }
    }

    private static string PortColor(int index)=>CableTints[index%CableTints.Length];

    private void DrawSocketPreview(float x,float y,float w,float h,ModulePart[] parts,ModulePort[] ports,BoardLayout layout)
    {
        bool large=layout==BoardMap.Jameco;
        float pitch=large?Math.Min((w-44)/96,(h-38)/84):Math.Min((w-44)/32f,(h-38)/20.5f);
        var center=new Vector2(x+w/2,y+h/2);
        Vector2 At(Hole socket)=>center+new Vector2(socket.X-layout.CenterX,socket.Z2*.5f)*pitch;
        var dims=(large?new Vector2(95,83):new Vector2(31.6f,19.7f))*pitch;
        var corner=center-dims/2;
        Box(corner.X,corner.Y+5,dims.X,dims.Y,"40545a",8);
        Box(corner.X,corner.Y,dims.X,dims.Y,large?"373e47":"c3d1d0",8);
        if(large)Box(corner.X+4*pitch,corner.Y+3.5f*pitch,73*pitch,76*pitch,"e5dfca",4);
        foreach(float z in large?new[]{-27f,-9,9,27}:new[]{0f})
            Box(corner.X+(large?4:0)*pitch,center.Y+(z-.56f)*pitch,(large?65:31.6f)*pitch,1.12f*pitch,"9caeaf");
        foreach(var rail in layout.Holes.Where(p=>p.Id[0]>'J').GroupBy(p=>p.Strip))
        {
            var a=At(rail.First());var b=At(rail.Last());
            string color=rail.Key[0] is 'P' or 'Q'?"ca4a42":"376fa0";
            Line(a.X,a.Y,b.X,b.Y,color,Math.Max(1,pitch*.28f));
        }
        foreach(var hole in layout.Points)
        {
            var p=At(hole);
            Dot(p.X,p.Y,.255f*pitch,"91a4a4");
            Dot(p.X,p.Y,.165f*pitch,"283a42");
        }
        foreach(var part in parts.OrderBy(p=>p.Model=="jumper"))
        {
            var pads=part.Sockets.Select(s=>At(BoardMap.Get(s))).ToArray();
            if(pads.Length<2)continue;
            var a=pads[0];var b=pads[1];var mid=(a+b)/2;
            if(pads.Length>2)
            {
                float left=pads.Min(p=>p.X),top=pads.Min(p=>p.Y),width=pads.Max(p=>p.X)-left,height=pads.Max(p=>p.Y)-top;
                foreach(var p in pads)Dot(p.X,p.Y,pitch*.28f,"637677");
                Box(left-pitch*.32f,top+.27f*pitch,width+.64f*pitch,height-.54f*pitch,"1d292d",4,"556268");
                Dot(a.X,a.Y,3,Amber);
                if(part.Model is "nand" or "and" or "or" or "xor")Center(left,top+height*.5f+4,width,part.Model.ToUpperInvariant(),12,Ink);
                else Dot(left+width/2,top+height/2,pitch*.65f,"4b555c");
                continue;
            }
            if(part.Model is "step" or "supply")
            {
                Dot(a.X,a.Y,pitch*.46f,"b6302b");Dot(b.X,b.Y,pitch*.46f,"1e262d");
                Center(a.X-9,a.Y+4,18,"+",12,Ink);Center(b.X-9,b.Y+4,18,"−",12,Ink);continue;
            }
            if(part.Model=="jumper")
            {
                var bump=new Vector2(0,-pitch*.46f);
                var wire=new[]{a,a.Lerp(b,.18f)+bump,a.Lerp(b,.82f)+bump,b};
                DrawPolyline(wire,new Color("27383e"),pitch*.39f,true);
                DrawPolyline(wire,new Color(part.Color??Seat.Orange),pitch*.26f,true);
                continue;
            }
            DrawLine(a,b,new Color("54696c"),3,true);
            if(part.Model=="capacitor")
            {
                Dot(mid.X,mid.Y,pitch,"215986");Dot(mid.X,mid.Y,pitch*.76f,"b4c4cc");
                Line(mid.X-5,mid.Y-5,mid.X+5,mid.Y+5,Dark);Line(mid.X-5,mid.Y+5,mid.X+5,mid.Y-5,Dark);
                continue;
            }
            var axis=a.DirectionTo(b);
            float half=Math.Min(1.53f*pitch,a.DistanceTo(b)*.39f);
            DrawLine(mid-axis*half,mid+axis*half,new Color(part.Model=="diode"?"8f4125":"e0b977"),pitch*.94f,true);
            foreach(float offset in part.Model=="diode"?new[]{.65f}:new[]{-.71f,.71f})
            {
                var p=mid+axis*offset*half;
                DrawLine(p-axis.Orthogonal()*.46f*pitch,p+axis.Orthogonal()*.46f*pitch,
                    new Color(part.Model=="diode"?Dark:"b58954"),.19f*pitch,true);
            }
        }
        for(int i=0;i<ports.Length;i++)
        {
            var p=At(BoardMap.Get(ports[i].Socket));
            DrawArc(p,.41f*pitch,0,Mathf.Tau,24,new Color("23393d"),5,true);
            DrawArc(p,.41f*pitch,0,Mathf.Tau,24,new Color(PortColor(i)),3,true);
        }
    }
}
