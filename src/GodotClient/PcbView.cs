using System;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private static string LayerColor(int n)=>n switch{1=>Teal,2=>Ice,3=>"f39a77",_=>"acbaff"};
    private static string LayerName(int n)=>n switch{1=>"Top",2=>"GND",3=>"+5 V",_=>"Bottom"};
    private static string MmText(long n)=>Number(n/1e6," mm");

    private void DrawPcb()
    {
        var v=Lens;
        Box(0,0,1440,900,Dark);Box(0,0,1440,76,"102029");
        Box(24,17,43,43,"173e3c",9,"38766e");
        for(int i=2;i>=0;i--)
        {
            int y=30+6*i;
            Line(31,y,45,y+6,Teal,2);Line(45,y+6,59,y,Teal,2);
            if(i==0){Line(31,y,45,y-6,Teal,2);Line(45,y-6,59,y,Teal,2);}
        }
        Text(81,36,"Lab B · XOR example",20);
        Text(81,57,"PCB studio",14,Muted);
        Button(289,19,121,"‹   Return   F9","exit",false,true,38);
        Button(417,19,105,"XOR   ·   F8","logic",false,true,38);
        Text(532,44,"REV "+State.Revision.ToString("D3"),14,Muted,true);
        Text(638,45,"Views",15,Muted);
        Button(692,20,53,"A","recall:A",false,Desk.View.Views?.First!=null,36);
        Button(751,20,120,"Save view A","store:A",false,true,36);
        Button(882,20,53,"B","recall:B",false,Desk.View.Views?.Second!=null,36);
        Button(941,20,120,"Save view B","store:B",false,true,36);
        Button(1083,19,97,"Undo","undo",false,Desk.CanUndo,38);
        Button(1188,19,97,"Redo","redo",false,Desk.CanRedo,38);
        Button(1293,19,123,"Save project","save",false,Desk.Persistent,38);
        int x=24;
        foreach(string mode in new[]{"Plan","Stack","Section","Package"})
        {
            int width=mode=="Stack"?135:116;
            Button(x,91,width,mode=="Stack"?"3D stack":mode=="Section"?"Via section":mode=="Plan"?"Top view":mode,"mode:"+mode,v.Mode==mode,true,39);
            x+=width+7;
        }
        Button(543,91,109,"Flip   F","flip",v.Back,true,39);
        Button(660,91,123,"Rotate   R","turn",false,v.Mode!="Section",39);
        Button(791,91,78,"Reset","home",false,true,39);
        Button(877,91,119,Layout.Layers+" layers","layers:"+(6-Layout.Layers),false,Layout.Locked==0,39);
        Button(1012,91,98,"Layers","page:Layers",pcbPanel=="Layers",true,39);
        Button(1118,91,191,"Package and faults","page:Build",pcbPanel=="Build",true,39);
        Button(1317,91,99,"Routes","page:Routes",pcbPanel=="Routes",true,39);

        Box(24,147,972,584,Face,12,Rule);
        Text(47,182,"Lab B   /   SN74HC00",19);
        Text(295,181,previewPackage?"Package preview":copper.Land.Name+"    ·    "+MmText(copper.Width)+" × 26 mm",15,Muted);
        var visible=copper.Stack.Where(f=>v.Alpha(f.Layer)>0).Select(f=>"L"+f.Layer);
        string layers=string.Join(" ",v.Back?visible.Reverse():visible);
        string face=(v.Back?"Back":"Front")+(v.Mode=="Section"?" · VY cut":" "+v.Turns*90+"°");
        Text(598,181,$"{face}   /   Net {v.Net}   /   "+(layers==""?"No layers":layers),14,Ice);
        if(Layout.Locked!=0)Text(912,181,"Locked",14,Amber);
        Box(35,200,950,516,RackInk,6);
        if(v.Mode=="Section")DrawCut();
        else
        {
            if(DisplayServer.GetName()!="headless")DrawTextureRect(stage!.Surface.GetTexture(),PcbStage.Window,false);
            DrawPcbTags();
        }
        Box(1012,147,404,584,Face,12,Rule);
        if(pcbPanel=="Layers")DrawLayers();
        else if(pcbPanel=="Build")DrawBuildPcb();
        else DrawRoutes();
        DrawPcbStatus();
    }

    private void DrawLayers()
    {
        var v=Lens;
        Text(1033,184,"Copper stack",21);
        Text(1256,181,"Board order",14,Muted);
        Text(1033,219,"Show",13,Muted);Text(1102,219,"Isolate",13,Muted);
        Text(1212,219,"Opacity",13,Muted);Text(1341,219,"Lock",13,Muted);
        for(int n=1;n<=4;n++)
        {
            int y=233+60*(n-1);
            bool exists=copper.Stack.Any(f=>f.Layer==n),visible=(v.Visible&(1<<(n-1)))!=0;
            Box(1029,y,369,54,"0f2029",7);
            Box(1029,y+6,4,42,exists?LayerColor(n):Rule,2);
            Button(1040,y+10,43,"L"+n,"show:"+n,exists && visible,exists);
            Button(1090,y+10,83,LayerName(n),"solo:"+n,v.Solo==n,exists);
            Button(1183,y+10,32,"−","opacity:"+n+":-10",false,exists && (v.Opacity?[n-1]??100)>0);
            Center(1217,y+33,59,exists?(v.Opacity?[n-1]??100)+"%":"—",14,Muted);
            Button(1278,y+10,32,"+","opacity:"+n+":10",false,exists && (v.Opacity?[n-1]??100)<100);
            Button(1321,y+10,67,Pcb.Locked(Layout,n)?"Fixed":"Free","lock:"+n,Pcb.Locked(Layout,n),exists);
        }
        Line(1031,487,1396,487);
        Text(1032,523,"Separation",16);
        Button(1210,498,45,"−","gap:-17",false,v.Gap>0);
        Center(1257,522,89,v.Gap+"%",16,Teal);
        Button(1349,498,45,"+","gap:17",false,v.Gap<100);
        Text(1032,571,"Depth   /   Wheel",16);
        Button(1210,546,45,"‹","depth:-1");
        Center(1257,570,89,v.Depth==0?"All":"L"+v.Depth,16,Ice);
        Button(1349,546,45,"›","depth:1");
        Button(1031,597,178,"Components","parts",v.Components);
        Button(1217,597,178,"Labels","labels",v.Labels);
        Text(1032,664,"Visibility changes only the view.",15,Muted);
        Text(1032,692,"Locks protect copper during edits.",15,Muted);
    }

    private void DrawBuildPcb()
    {
        var land=Pcb.Package(Layout.Package);
        bool free=Layout.Locked==0,placed=CheckBoard.Placed;
        Text(1033,183,"U1 package",21);
        int i=0;
        foreach(var d in Pcb.Packages)
        {
            Button(1031+i*123,205,116,d.Name,"sku:"+d.Code,Layout.Package==d.Code,true,37);i++;
        }
        Text(1032,278,land.Part+"    /    "+land.Mount,16,Ice);
        Text(1032,309,"Body     "+Number(land.BodyY/1e6)+" × "+MmText(land.BodyX)+"     ·     14 pins",15,Muted);
        Text(1032,337,"Pitch     "+MmText(land.Pitch)+"     ·     Rows   "+MmText(land.Rows),15,Muted);
        Text(1032,368,land.Drill>0?"Fits a 2.54 mm breadboard grid":"Breadboard use requires an adapter",15,land.Drill>0?Teal:Amber);
        Button(1032,386,362,placed?"Placed    /    "+land.Name:"Replace lands and place U1","place",!placed,free && !placed,39);
        Line(1032,444,1395,444);
        Text(1034,475,"Adjust in 1 mm steps",16);
        bool move=free && placed && Layout.Fault=="None";
        Button(1032,491,78,"U1   ‹","move:-1",false,move);
        Button(1116,491,78,"U1   ›","move:1",false,move);
        Button(1214,491,86,"VY   ↑","via:-1",false,move && Layout.Route!="Front");
        Button(1306,491,88,"VY   ↓","via:1",false,move && Layout.Route!="Front");
        Text(1033,556,"U1 offset   "+MmText(Layout.OffsetX)+"     /     VY   "+(Layout.Route=="Front"?"—":MmText(Layout.ViaY)),14,Muted);
        Text(1033,598,"Fault injection",18);
        i=0;
        foreach(var name in new[]{"None","Ground","Power","Open"})
        {
            bool ok=free && (name=="None" || placed && Layout.Route!="Front" && (Layout.Layers==4 || name=="Open"));
            Button(1032+i++*92,614,86,name=="None"?"Repair":name,"fault:"+name,Layout.Fault==name,ok,36);
        }
        Text(1033,681,"Ground and Power bridge a plane to Y.",14,Muted);
        Text(1033,705,"Open removes the rear track to TP1.",14,Muted);
    }

    private void DrawRoutes()
    {
        Text(1033,183,"Compare layouts",21);
        Text(1033,212,"Select a proposal to review before applying.",15,Muted);
        int n=0;
        foreach(var o in options)
        {
            int y=231+108*n++;
            bool chosen=o.Layout.Route==chosenRoute;
            Box(1030,y,366,98,chosen?"163c3c":RackInk,7,chosen?Teal:Rule);
            if(chosen)Line(1034,y+12,1034,y+86,Teal,3);
            Zone(1030,y,366,98,"select:"+o.Layout.Route);
            Text(1046,y+28,o.Layout.Route,17,chosen?Teal:Ink);
            Text(1220,y+28,o.Allowed?o.Access+" access":"Blocked",15,o.Allowed?Ice:Amber);
            Text(1046,y+56,$"{o.AreaMm2} mm²    /    {Number(o.LengthMm)} mm    /    {o.ViaCount} vias",15);
            Text(1046,y+81,"TP1 to right edge    "+Number(o.EdgeMm," mm"),14,Muted);
        }
        var p=options.Single(o=>o.Layout.Route==chosenRoute);
        LabelText(1032,582,362,p.Allowed?"Applying moves U1 and replaces routing.":string.Join(", ",p.Constraints),15,p.Allowed?Muted:Amber);
        Text(1033,609,"The new layout clears injected faults.",14,Muted);
        Button(1031,630,363,"Apply   /   "+chosenRoute,"accept",true,p.Allowed,40);
        Text(1033,701,"Lengths include all tracks on both faces.",14,Muted);
    }

    private void DrawPcbStatus()
    {
        var v=Lens;
        Box(24,747,1392,129,Face,12,Rule);
        Text(46,781,"Probe",18);
        int x=121;
        foreach(var net in Pcb.Nets)
        {
            Button(x,757,61,net,"net:"+net,v.Net==net,true,35);x+=67;
        }
        string pins=string.Join("  ",copper.Pads.Where(p=>p.Net==v.Net && p.Id.StartsWith("U1.")).Select(p=>p.Id));
        Text(683,781,pins,15,Ice,true);
        bool pass=CheckBoard.Ok;
        Dot(1190,774,4,pass?Teal:Unknown);
        Text(1205,780,pass?"Copper connected":"Check required",16,pass?Teal:Unknown);
        Line(45,802,1393,802);
        string path=v.Net=="Y"?Layout.Fault=="Open"?"U1.11    →    L1    →    VY    ×    TP1":Layout.Route=="Front"?"U1.11    →    L1    →    TP1":"U1.11    →    L1    →    VY    →    L4    →    TP1":
            string.Join("    /    ",copper.Pads.Where(p=>p.Net==v.Net).Select(p=>p.Unit+"   "+p.Id));
        string value=v.Net switch{"VCC"=>"+5 V","GND"=>"0 V",_=>xorTrace.Final[v.Net].ToString()};
        LabelText(46,844,515,path,16,Amber);
        Text(578,844,"Intended   "+v.Net+"   "+value,16,Ink);
        string note=pcbNote!=""?pcbNote:!pass?CheckBoard.Issues[0].Detail:
            Layout.Route=="Front"?"Top access    /    No Y via":Layout.Layers==4?"VY clears GND and +5 V by 0.30 mm.":"Through via    /    No internal planes";
        LabelText(787,844,607,note,16,pass?pcbNote!=""?Amber:Muted:Unknown);
    }
}
