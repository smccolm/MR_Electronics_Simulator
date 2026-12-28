using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    internal sealed record LeadTip(string Pin,string Socket,string[] Peers);
    internal sealed record PartTip(string Layer,string Name,string Type,string Value,LeadTip[] Leads);
    internal readonly List<PartTip> PartTips=new(2);

    private PartTip DescribePart(Breadboard.Target target,string layer,Placement board,Inspection wiring)
    {
        string id=target.Id;
        var seat=target.Probe?null:board.Seats[id];
        bool jumper=seat?.Model=="jumper";
        string prefix=target.Probe?"clip/"+id:(jumper?"wire/":"")+id+".";

        LeadTip Lead(string number,string socket)
        {
            var pin=target.Probe?prefix:prefix+number;
            var net=wiring.Contacts.FirstOrDefault(p=>p.Pin==pin)?.Actual;
            // A wire joins both ends into one net. Show its local neighbours
            // separately so each end explains what the wire bridges.
            var strip=BoardMap.Get(socket).Strip;
            var peers=new List<string>();
            foreach(var p in wiring.Contacts)
            {
                if(target.Probe ? p.Pin==prefix : p.Pin.StartsWith(prefix,StringComparison.Ordinal))continue;
                bool connected=jumper || net==null ? BoardMap.Get(p.Socket).Strip==strip : p.Actual==net;
                if(!connected)continue;
                string label=p.Pin.StartsWith("wire/") ? p.Pin[5..p.Pin.LastIndexOf('.')] :
                    p.Pin.StartsWith("clip/") ? p.Pin=="clip/Ref"?"Reference":"Clip "+p.Pin[5..] : p.Pin;
                if(!peers.Contains(label))peers.Add(label);
            }
            string mark=seat?.Model is "step" or "supply"?(number=="1"?"+":"−"):number;
            return new(mark,socket,[..peers]);
        }

        if(seat==null)
            return new(layer,id=="Ref"?"Reference":"Clip "+id,"Probe","High impedance",
                [Lead(id=="Ref"?"R":id,board.Clips[id])]);
        if(seat.Supply is { } supply)
        {
            var read=(Linked?Mounted:wiring.Actual).Power?.FirstOrDefault(r=>r.Id==(Linked?Design.Boards!.Active+"/"+id:id));
            string status=read is {Mode:"CV" or "CC"}?$"{read.Mode} {read.Volts:0.###} V":
                $"{read?.Mode}  {supply.Volts:0.##} V";
            return new(layer,id,"Extech 382260",status,[Lead("1",seat.First),Lead("2",seat.Second)]);
        }
        if(seat.Stock() is { } part)
        {
            var leads=seat.Sockets().Select((socket,i)=>{
                var lead=Lead((i+1).ToString(),socket);
                return lead with {Pin=part.Model=="resistor"?lead.Pin:lead.Pin+" "+part.Pins[i].Name};
            }).ToArray();
            string spec=part.Model=="slot"?(seat.Package!.Pressed?"Beam blocked":"Beam clear"):
                part.Model=="switch"?(seat.Package!.Pressed?"Held":"Open"):
                part.IsLed?part.Name+" · "+part.Rating:part.Rating;
            return new(layer,id,part.Number,spec,leads);
        }
        string type=seat.Model switch {
            "step"=>"Step source","resistor"=>"Resistor","capacitor"=>"Capacitor",_=>"Jumper wire"};
        string value=jumper?$"{BoardMap.Get(seat.First).Distance(BoardMap.Get(seat.Second))*2.54:0.##} mm span":
            seat.Part() is { } own?Rating(own):
            Page.Symbols.TryGetValue(id,out var symbol) && Placement.Model(symbol.Shape)==seat.Model
                ? Rating(symbol) : "Unlinked";
        return new(layer,id,type,value,[Lead("1",seat.First),Lead("2",seat.Second)]);
    }

    private string FitTip(string text,int width,int size)
    {
        if(font.GetStringSize(text,fontSize:size).X<=width)return text;
        int end=text.Length;
        do {end--;} while(end>0 && font.GetStringSize(text[..end]+"…",fontSize:size).X>width);
        return text[..end]+"…";
    }

    private string PeerLabels(string[] peers,int width)
    {
        if(peers.Length==0)return "No other contacts";
        string shown=peers[0];
        for(int i=1;i<peers.Length;i++)
        {
            string more=shown+"  ·  "+peers[i];
            if(font.GetStringSize(more,fontSize:14).X>width)
            {
                string count="   +"+(peers.Length-i);
                return FitTip(shown,width-(int)Math.Ceiling(font.GetStringSize(count,fontSize:14).X),14)+count;
            }
            shown=more;
        }
        return FitTip(shown,width,14);
    }

    private void DrawPartTips(string? socket)
    {
        PartTips.Clear();
        var mouse=OwnerLab.Mouse;
        var area=Workspace.BoardArea;
        if(mounting!=null || !area.HasPoint(mouse) || Board.Tilt<0 || EditingField || orbiting || boardPanning ||
            movingBody || dragHole!=null || dragClip!=null || cursorDrag)return;

        var (actual,preview)=Board.PartsAt(mouse);
        // The channel badge is drawn above its 3D clip.
        if(Board.CanPick)
            foreach(var (name,at) in Built.Clips)
                if(Board.ProjectClip(name,at).DistanceTo(mouse)<=9)actual=new(name,true);
        var plan=PreviewVisible?suggestion!.Preview:null;
        if(actual==null && preview==null && socket!=null)
        {
            // Accept the socket rings as well as the component geometry.
            if(Built.Occupant(socket) is string id)actual=new(id,false);
            if(plan?.Occupant(socket) is string next && plan.Seats[next]!=Built.Seats.GetValueOrDefault(next))
                preview=new(next,false);
            foreach(var (name,at) in Built.Clips)
                if(at==socket)actual=new(name,true);
            if(plan!=null)
                foreach(var (name,at) in plan.Clips)
                    if(at==socket && Built.Clips.GetValueOrDefault(name)!=at)preview=new(name,true);
        }
        if(actual is { } part)PartTips.Add(DescribePart(part,"Built",Built,Report));
        if(preview is { } proposed && plan!=null && previewWiring!=null)
            PartTips.Add(DescribePart(proposed,showingPlan?"Plan":"Repair",plan,previewWiring));
        if(PartTips.Count==0)return;

        DrawAt(Vector2.Zero);
        const int width=394;
        int Extra(PartTip t)=>font.GetStringSize(t.Value,fontSize:16).X>width-264 ||
            font.GetStringSize(t.Name+"   "+t.Type,fontSize:16).X>160?24:0;
        float height=PartTips.Sum(t=>56+Extra(t)+26*t.Leads.Length)+6*(PartTips.Count-1);
        float x=mouse.X+26+width<=area.End.X-6?mouse.X+26:mouse.X-width-26;
        float y=Math.Clamp(mouse.Y-height*.5f,area.Position.Y+6,Math.Max(area.Position.Y+6,area.End.Y-height-6));
        foreach(var tip in PartTips)
        {
            bool built=tip.Layer=="Built";
            string accent=built?Amber:Teal;
            int extra=Extra(tip);
            int h=56+extra+26*tip.Leads.Length;
            Box(x+2,y+4,width,h,"06101599",10);
            Box(x,y,width,h,"0d1e27",10,built?"886538":"318878");
            Box(x+12,y+10,62,23,built?"392e20":"123f3b",5);
            Center(x+12,y+26,62,tip.Layer.ToUpperInvariant(),13,accent);
            int titleWidth=extra==0?160:width-100;
            int space=titleWidth-(int)Math.Ceiling(font.GetStringSize("   "+tip.Type,fontSize:16).X);
            LabelText(x+85,y+28,titleWidth+5,FitTip(tip.Name,space,16)+"   "+tip.Type,16,Ink);
            if(extra!=0)LabelText(x+13,y+51,width-26,tip.Value,15,accent);
            else DrawString(font,new(x+250,y+28),tip.Value,HorizontalAlignment.Right,width-264,16,new Color(accent));
            Line(x+14,y+43+extra,x+width-14,y+43+extra);
            float row=y+66+extra;
            foreach(var lead in tip.Leads)
            {
                LabelText(x+12,row,55,lead.Pin,13,Muted);
                Text(x+70,row,lead.Socket,16,Ink,true);
                Text(x+111,row,"→",15,accent);
                LabelText(x+136,row,width-150,PeerLabels(lead.Peers,width-150),14,lead.Peers.Length==0?Muted:Ink);
                row+=26;
            }
            y+=h+6;
        }
    }
}
