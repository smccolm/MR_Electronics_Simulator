using System;
using System.Linq;
using System.Collections.Generic;
using Workshop.Core;
using Godot;

namespace Workshop;

public partial class PanelView
{
    private void Pager(float x,float y,string cmd,int page,int pages)
    {
        if(pages<=1)return;
        Button(x,y,32,"‹",cmd+"/"+(page-1),false,page>0,30);
        Center(x+32,y+20,62,$"{page+1} / {pages}",14,Muted);
        Button(x+94,y,32,"›",cmd+"/"+(page+1),false,page+1<pages,30);
    }

    private void DrawBoards()
    {
        var w=SetOfBoards;
        var size=Workspace.Size;
        float width=size.X-472,h=size.Y;
        DrawAt(Workspace.TopLeft);
        Box(0,0,size.X,h,Paper);
        Box(0,0,size.X,58,"10212a");
        Button(16,12,142,"‹   Breadboard","mapExit");
        Text(179,36,"Linked boards",20);
        Button(353,12,155,"Module library","modules",false,Desk.Persistent);
        LabelText(527,35,width-790,Desk.Title,16,Muted);
        Button(width-249,12,75,"Undo","undo",false,Desk.CanUndo);
        Button(width-167,12,75,"Redo","redo",false,Desk.CanRedo);
        Button(width-85,12,73,"Save","save",false,Desk.Persistent);
        Button(width+14,12,122,Linked?"Linked   ✓":"Local only","linkMode",Linked);
        Button(width+144,12,134,"Oscilloscope","mapScope");
        Button(width+286,12,170,Measuring?"Solving…":"▶   Measure   F5","mapMeasure",true,!Measuring);
        var all=w.All(Design);
        var order=MapOrder();
        mapPage=Math.Min(mapPage,(all.Count-1)/4);
        var shown=order.Skip(mapPage*4).Take(4).ToArray();
        int pages=Math.Max(1,(shown.Max(id=>all[id].BoardInfo.Ports.Count)+3)/4);
        portPage=Math.Min(portPage,pages-1);
        Text(25,97,$"{all.Count} / 8   BOARDS     ·     {w.Cables.Count}   CABLES",14,Muted,true);
        if(pages>1)Text(width-480,97,"Ports",14,Muted);
        Pager(width-421,75,"portPage",portPage,pages);
        if(all.Count>4)Text(width-222,97,"Boards",14,Muted);
        Pager(width-154,75,"mapPage",mapPage,(all.Count+3)/4);
        float m=width/2,cy=(h-32)/2,cw=Math.Min(420,m-151),dy=(h-280)/4;
        for(float x=20;x<width-12;x+=24)
            for(float y=124;y<h-161;y+=24)Dot(x,y,1,"1b303a");
        var points=new Dictionary<string,Vector2>();
        for(int index=0;index<shown.Length;index++)
        {
            string id=shown[index];
            var u=all[id];
            bool active=w.Active==id,right=shown.Length==3?index>0:index%2==1;
            float x=right?m+121:m-121-cw;
            float mid=shown.Length<=2 || shown.Length==3 && index==0?cy:
                cy+(index>=shown.Length-2 && shown.Length==4 || shown.Length==3 && index==2?dy:-dy);
            var ports=u.BoardInfo.Ports.Skip(portPage*4).Take(4).ToArray();
            float ch=122+Math.Max(1,ports.Length)*42,y=mid-ch/2;
            Box(x,y+5,cw,ch,"061015",12);
            Box(x,y,cw,ch,Face,12,active?"48af9d":"375461");
            var header=new Rect2(groupOffset+new Vector2(x+1,y+1),new Vector2(cw-2,90));
            RegisterAction(header,"mapPick/"+id,"Select board "+id,active);
            if(header.HasPoint(OwnerLab.Mouse))Box(x+3,y+3,cw-6,87,"1d3540",9);
            Text(x+19,y+34,FitTip(id,(int)cw-132,21),21,active?Teal:Ink);
            if(active)Text(x+cw-85,y+32,"ACTIVE",14,Teal,true);
            Text(x+19,y+59,FitTip(u.BoardInfo.Origin??"Project board",(int)cw-40,15),15,Muted);
            int parts=u.Content.Board.Seats.Count,pins=u.BoardInfo.Ports.Count;
            Text(x+19,y+81,$"{parts} {(parts==1?"part":"parts")}    ·    {pins} {(pins==1?"port":"ports")}",14,Muted);
            Line(x+16,y+94,x+cw-16,y+94);
            if(ports.Length==0)LabelText(x+19,y+135,cw-35,portPage>0?"No more ports":"Use Ports to name a socket.",15,Muted);
            int row=0;
            foreach(var (name,socket) in ports)
            {
                string key=id+"/"+name;
                float py=y+121+row++*42;
                var p=new Vector2(right?x:x+cw,py);
                points.Add(key,p);
                var zone=new Rect2(groupOffset+new Vector2(x-6,py-18),new Vector2(cw+12,36));
                RegisterAction(zone,"mapPort/"+key,$"Port {key} at {socket}",cableStart==key);
                bool hot=cableStart==key || zone.HasPoint(OwnerLab.Mouse);
                Box(x+13,py-17,cw-26,34,hot?"214a48":"0e1e27",5);
                Text(x+27,py+6,FitTip(name,(int)cw-196,16),16,hot?Teal:Ink);
                Text(x+cw-71,py+6,socket,15,Muted,true);
                int count=0;
                foreach(var tag in w.Probes.Where(t=>t.Value==key))
                {
                    float cx=x+cw-110-count++*31;
                    Dot(cx,py,13,tag.Key=="A"?Amber:tag.Key=="B"?Teal:Muted);
                    Center(cx-14,py+4,28,tag.Key,12,Dark);
                }
            }
        }
        int lane=0;
        Vector2? badge=null;string badgeTitle="",badgeColor=Teal;
        foreach(var (id,k) in w.Cables)
        {
            if(!points.TryGetValue(k.First,out var a) || !points.TryGetValue(k.Second,out var b))continue;
            float xx=m+((lane++%7)-3)*26;
            if(a.X==b.X && a.X>m)xx=m+24+(lane%3)*28;
            bool selected=linkTab=="Cables" && id==pickedCable;
            string color=k.Open?"d38c66":k.Color;
            var route=new[]{a,new Vector2(xx,a.Y),new Vector2(xx,b.Y),b};
            for(int j=0;j<3;j++)
            {
                var p=route[j];var q=route[j+1];
                if(p==q)continue;
                DrawLine(p,q,new Color(Paper),selected?9:7,true);
                if(k.Open)DrawDashedLine(p,q,new Color(color),3,8);
                else DrawLine(p,q,new Color(color),selected?5:3,true);
            }
            if(selected)
            {
                float ly=(a.Y+b.Y)/2;
                badge=new Vector2(xx,ly);badgeTitle=k.Open?"OPEN":id;badgeColor=color;
            }
        }
        if(badge is { } tagAt)
        {
            Box(tagAt.X-28,tagAt.Y-15,56,30,Dark,6,badgeColor);
            Center(tagAt.X-27,tagAt.Y+5,54,FitTip(badgeTitle,50,14),14,badgeColor);
        }
        foreach(var (key,point) in points)
        {
            var lead=w.Cables.Values.FirstOrDefault(k=>k.First==key || k.Second==key);
            Dot(point.X,point.Y,8,Dark);
            Dot(point.X,point.Y,5,cableStart==key?Teal:lead?.Color??Muted);
        }
        var history=Desk.History;
        LabelText(26,h-132,width-56,"Undo   "+(Desk.CanUndo?history.Undo:"—")+"       /       Redo   "+(Desk.CanRedo?history.Redo:"—")+"       ·       Selecting a board adds a history step.",15,Muted);
        Box(22,h-108,width-44,84,Face,9,Rule);
        int i=0;
        foreach(string probe in new[]{"A","B","Ref"})
        {
            float rx=45+i*(width-60)/3;
            string color=i==0?Amber:i==1?Teal:Muted;
            LabelText(rx,h-78,(width-110)/3,probe+"    "+w.Probes.GetValueOrDefault(probe,"Unassigned"),15,color);
            string value=i==2?"Reference":Linked && CurrentReading?$"{(i==0?trace!.Raw.DcA:trace!.Raw.DcB):0.000} V":"—";
            Text(rx,h-45,value,21,i==2?Muted:color,true);
            i++;
        }
        DrawAt(Workspace.TopLeft+new Vector2(width,0));
        DrawLinkTools(w,h);
    }
}
