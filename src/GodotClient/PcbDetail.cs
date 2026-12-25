using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private void DrawPcbTags()
    {
        var v=Lens;
        var picks=stage!.Picks.Where(p=>PcbStage.Window.HasPoint(p.At)).ToArray();
        bool package=v.Mode=="Package";
        if(package)
        {
            var d=Pcb.Package(Layout.Package);
            Text(59,235,d.Part,19);
            Text(59,261,"Pin 1   /   Dot end",14,Muted);
            for(int i=0;i<14;i++)
            {
                var pad=copper.Pads[i];bool left=i<7;
                float x=left?62:811,y=296+(left?i:13-i)*48;
                var color=pad.Net==v.Net?Amber:Muted;
                Box(x,y,147,39,pad.Net==v.Net?"392e21":"14262e",6,pad.Net==v.Net?Amber:Rule);
                Text(x+13,y+25,(i+1).ToString("D2"),15,color,true);
                Text(x+53,y+25,pad.Net,16,pad.Net==v.Net?Amber:Ink);
                Text(x+105,y+25,pad.Unit=="Supply"?"Pwr":pad.Unit,13,Muted);
                Zone(x,y,147,39,"net:"+pad.Net);
                if(v.Labels && pad.Net==v.Net)
                {
                    var point=picks.FirstOrDefault(t=>t.Name==pad.Id);
                    if(point.Name!=null)Line(left?x+147:x,y+20,point.At.X,point.At.Y,Amber,1.6f);
                }
            }
            Text(60,681,previewPackage?"Preview only   /   Copper still uses "+copper.Land.Name:"Exploded land pattern",15,previewPackage?Amber:Muted);
            Text(761,681,"TI   ·   SN74HC00   Rev H",14,Ice);
        }
        bool under=v.Back;
        foreach(var pick in picks)
        {
            if(pick.Net=="")continue;
            float r=package?10:7;
            Zone(pick.At.X-r,pick.At.Y-r,r*2,r*2,"net:"+pick.Net);
        }
        if(!v.Labels)return;
        if(v.Mode=="Stack" && v.Gap>=30)
        {
            foreach(var f in copper.Stack.Where(s=>v.Alpha(s.Layer)>0))
            {
                Vector2 pt=stage.LayerPoint(f.Layer);
                if(pt.X<60 || pt.X>535)continue;
                float x=Math.Max(46,pt.X-75);
                Line(x+41,pt.Y,pt.X,pt.Y,LayerColor(f.Layer),1.6f);
                Box(x,pt.Y-12,40,24,"152a32",5,LayerColor(f.Layer));
                Center(x,pt.Y+5,40,"L"+f.Layer,14,LayerColor(f.Layer));
                Zone(x,pt.Y-12,40,24,"solo:"+f.Layer);
            }
        }
        var printed=new HashSet<string>();
        foreach(var p in picks)
        {
            if(!printed.Add(p.Name))continue;
            if(p.Name=="U1" && !under)
            {
                Box(p.At.X-20,p.At.Y-13,40,26,"223141",4);
                Center(p.At.X-20,p.At.Y+5,40,"U1",15,Ink);continue;
            }
            if(package || p.Name.StartsWith("T") && !p.Name.StartsWith("TP"))continue;
            bool selected=p.Net==v.Net;
            if(!selected && !p.Name.StartsWith("TP"))continue;
            if(under && v.Mode=="Plan" && p.Name.StartsWith("U1.") && copper.Land.Drill==0 && v.Alpha(4)==100)continue;
            float x=p.At.X,y=p.At.Y;
            string label=p.Name;
            bool left=x<490;
            float end=Math.Clamp(x+(left?-52:52),124,897);
            float cy=Math.Clamp(y+(p.Name=="VY"?-38:p.Name=="TP1"?35:-23),225,687);
            float w=label.Length>4?72:57;
            string color=selected?Amber:Muted;
            Line(x,y,end,cy,color,1.5f);Dot(x,y,selected?4:2.5f,color);
            Box(end-(left?w:0),cy-13,w,26,selected?"3e3020":"12252e",5,color);
            Center(end-(left?w:0),cy+5,w,label,14,color);
            Zone(end-(left?w:0),cy-13,w,26,"net:"+p.Net);
        }
        if(!package && v.Mode=="Plan")Text(51,695,"Top projection    /    Select a pad or track to follow its net",14,Muted);
    }

    // Detail through the selected signal barrel. Widths use one horizontal
    // scale and foil thickness is exaggerated to keep the edges readable.
    private void DrawCut()
    {
        var v=Lens;
        var via=copper.Vias.FirstOrDefault(a=>a.Id=="VY");
        if(via==null)
        {
            Text(71,285,"Front access keeps Y on L1.",24);
            Text(71,331,"Select Back or Compact in Routes to inspect a plated via.",17,Muted);return;
        }
        Text(64,237,"VY    /    "+MmText(via.At.X)+"  ×  "+MmText(via.At.Y),17,Ice,true);
        Text(693,237,"Foil thickness exaggerated",15,Muted);
        const float center=501,scale=154;
        float radius=via.Diameter*.5f/1e6f*scale;
        float bore=via.Drill*.5f/1e6f*scale;
        Box(208,305,587,302,"243840",2);
        for(int i=0;i<49;i++)Line(209,310+6*i,794,310+6*i,"263d43",1);
        Box(center-radius,285,2*radius,342,"563b22");
        Box(center-bore-6,281,2*bore+12,350,"eba64c");
        Box(center-bore,270,2*bore,380,RackInk);
        foreach(var f in copper.Stack)
        {
            var contact=CheckBoard.Planes.FirstOrDefault(p=>p.Id=="VY" && p.Layer==f.Layer);
            bool joined=contact?.Connected??true;
            float z=f.Z/1600000f;
            float y=305+302*(v.Back?1-z:z);
            bool hidden=v.Alpha(f.Layer)==0;
            bool bad=f.Plane!=null && joined;
            string tint=bad?Unknown:LayerColor(f.Layer);
            float separation=contact==null?0:contact.Clearance/1e6f*scale;
            Text(68,y+6,"L"+f.Layer+"   "+LayerName(f.Layer),16,tint);
            if(!hidden)
            {
                foreach(int side in new[]{-1,1})
                {
                    float edge=center+side*(radius+separation);
                    var color=new Color(new Color(tint),v.Alpha(f.Layer)*.01f);
                    DrawRect(new Rect2(side<0?208:edge,y-6,side<0?edge-208:795-edge,12),color);
                    if(joined)Box(side<0?center-radius:center+bore,y-10,radius-bore,20,bad?Unknown:Amber,2);
                    else
                    {
                        Line(center+side*radius,y,edge,y,Low);
                        Line(edge,y-8,edge,y+8,tint,2);
                    }
                }
            }
            string info=bad?"SHORT":contact==null?f.Layer==4 && Layout.Fault=="Open"?"Open track":"Y   /   Pad":"0.30 mm gap";
            Text(817,y+5,hidden?info+"  ·  Off":info,14,bad?Unknown:hidden?Muted:Ink);
            Zone(58,y-15,127,31,"solo:"+f.Layer);
        }
        Text(401,267,"Drill    "+MmText(via.Drill),15,Amber,true);
        Text(66,675,"Core   /   1.60 mm",15,Muted);
        Text(360,675,"Plated land   /   "+MmText(via.Diameter),15,Amber);
        Text(667,675,"Y    ·    L1 through L4",15,Ice);
        Zone(center-radius,278,radius*2,354,"net:Y");
    }
}
