using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    // Project the selected copper route over the stack. Dashes indicate the
    // far face and a thin ring indicates an isolated internal plane crossing.
    private void TraceSelection()
    {
        var v=Lens;
        foreach(var t in copper.Tracks.Where(t=>t.Net==v.Net && v.Alpha(t.Layer)>0))
        {
            Vector2 a=stage!.CopperPoint(t.Start,t.Layer),b=stage.CopperPoint(t.End,t.Layer);
            bool far=t.Layer!=(v.Back?4:1);
            void Stroke(Vector2 start,Vector2 end)
            {
                DrawLine(start,end,new Color("3b291cad"),6,true);
                DrawLine(start,end,new Color(far?"ffcf85":"ffc05c"),3,true);
            }
            if(far)
            {
                var d=a.DirectionTo(b);
                float len=a.DistanceTo(b);
                for(float at=0;at<len;at+=13)Stroke(a+d*at,a+d*Math.Min(len,at+8));
            }
            else Stroke(a,b);
        }
        foreach(var via in copper.Vias.Where(t=>t.Net==v.Net))
        {
            var layers=copper.Stack.Where(f=>v.Alpha(f.Layer)>0).ToArray();
            if(layers.Length==0)continue;
            if(v.Mode=="Stack" && layers.Length>1)
            {
                var first=stage!.CopperPoint(via.At,layers[0].Layer);
                var last=stage.CopperPoint(via.At,layers[^1].Layer);
                DrawLine(first,last,new Color("533820"),7,true);
                DrawLine(first,last,new Color(Amber),3.5f,true);
            }
            foreach(var f in layers)
            {
                var pt=stage!.CopperPoint(via.At,f.Layer);
                bool outer=f.Plane==null;
                if(!outer && (v.Mode=="Plan" || v.Gap<24))continue;
                bool shorted=CheckBoard.Planes.Any(c=>c.Id==via.Id && c.Layer==f.Layer && c.Connected);
                if(outer || shorted)
                {
                    Dot(pt.X,pt.Y,8,"412d19");Dot(pt.X,pt.Y,6,shorted?Unknown:Amber);Dot(pt.X,pt.Y,3,Dark);
                }
                else
                {
                    DrawArc(pt,11,0,Mathf.Tau,36,new Color(Dark),4,true);
                    DrawArc(pt,11,0,Mathf.Tau,36,new Color(LayerColor(f.Layer)),2,true);
                }
            }
        }
    }

    private void DrawPcbTags()
    {
        var v=Lens;
        var picks=stage!.Picks.Where(p=>PcbStage.Window.HasPoint(p.At)).ToArray();
        bool package=v.Mode=="Package";
        if(!package)TraceSelection();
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
            Button(727,656,228,"Copy TI datasheet link","datasheet");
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
                float x=47;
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
            if(p.Name=="U1" && !under && package)
            {
                Box(p.At.X-20,p.At.Y-13,40,26,"223141",4);
                Center(p.At.X-20,p.At.Y+5,40,"U1",15,Ink);continue;
            }
            if(package || p.Name=="U1" || p.Name.StartsWith("T") && !p.Name.StartsWith("TP"))continue;
            bool selected=p.Net==v.Net;
            if(!selected && !p.Name.StartsWith("TP"))continue;
            if(under && v.Mode=="Plan" && p.Name.StartsWith("U1.") && copper.Land.Drill==0 && v.Alpha(4)==100)continue;
            float x=p.At.X,y=p.At.Y;
            string label=p.Name;
            bool left=x<490;
            if(p.Name=="TPB" && v.Mode=="Stack" && left && !under)left=false;
            float end=Math.Clamp(x+(left?-52:52),124,897);
            float cy=Math.Clamp(y+(p.Name=="VY"?-38:p.Name=="TP1"?35:p.Name=="TPB"?(under?-32:19):-23),225,687);
            float w=label.Length>4?72:57;
            string color=selected?Amber:Muted;
            Line(x,y,end,cy,color,1.5f);Dot(x,y,selected?4:2.5f,color);
            Box(end-(left?w:0),cy-13,w,26,selected?"3e3020":"12252e",5,color);
            Center(end-(left?w:0),cy+5,w,label,14,color);
            Zone(end-(left?w:0),cy-13,w,26,"net:"+p.Net);
        }
        if(!package)
        {
            Box(51,675,284,31,"0d202a",5,Rule);
            Line(64,690,91,690,Amber,2);
            Text(100,696,"Near",14,Ink);
            for(int x=157;x<191;x+=12)Line(x,690,x+7,690,Amber,2);
            Text(201,696,"Far",14,Ink);
            DrawArc(new Vector2(256,690),7,0,Mathf.Tau,24,new Color(Ice),2,true);
            Text(271,696,"Clear",14,Ink);
        }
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
            string info=bad?"Short to "+f.Plane:contact==null?f.Layer==4 && Layout.Fault=="Open"?"Open track":"Y   /   Pad":"0.30 mm gap";
            Text(812,y-5,info,14,bad?Unknown:Ink);
            if(hidden)Button(811,y+2,163,$"Layer hidden · Show L{f.Layer}","reveal:"+f.Layer,false,true,29);
            else Text(812,y+17,"Layer visible",14,Muted);
            Zone(58,y-15,127,31,"solo:"+f.Layer);
        }
        Text(401,267,"Drill    "+MmText(via.Drill),15,Amber,true);
        Text(66,675,"Core   /   1.60 mm",15,Muted);
        Text(360,675,"Plated land   /   "+MmText(via.Diameter),15,Amber);
        Text(667,675,"Y    ·    L1 through L4",15,Ice);
        Zone(center-radius,278,radius*2,354,"net:Y");
    }
}
