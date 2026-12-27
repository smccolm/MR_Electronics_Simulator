using System;
using System.Linq;
using Godot;

namespace Workshop;

public partial class PanelView
{
    private void DrawNandNetwork()
    {
        for(int x=65;x<880;x+=20)
            for(int y=257;y<500;y+=20)Dot(x,y,1,"1c343e");
        Text(62,239,"SN74HC00     /     Quad 2-input NAND",15,Muted);
        Text(647,239,"Select a signal to probe",15,Muted);
        string Tint(string net)=>net==PinNet?Amber:BitColor(ValueOf(net));
        void Wire(string net,params (float X,float Y)[] points)
        {
            for(int i=1;i<points.Length;i++)
            {
                var a=points[i-1];var b=points[i];
                if(net==PinNet)Line(a.X,a.Y,b.X,b.Y,"513c23",8);
                Line(a.X,a.Y,b.X,b.Y,Tint(net),net==PinNet?3:2);
                Zone(Math.Min(a.X,b.X)-5,Math.Min(a.Y,b.Y)-5,Math.Abs(a.X-b.X)+10,Math.Abs(a.Y-b.Y)+10,"probe:"+net);
            }
        }
        void Tag(string net,float x,float y,int bit=-1)
        {
            var color=Tint(net);
            Box(x-32,y-16,64,32,net==PinNet?"392e21":"132832",6,color);
            Center(x-32,y+6,64,net+"   "+ValueOf(net),16,color);
            Zone(x-32,y-16,64,32,bit<0?"probe:"+net:"bit:"+bit);
        }
        void Nand(string id,int x,int y,string a,string b,string c)
        {
            var pts=new Vector2[27];pts[0]=new(x-48,y-34);
            for(int i=0;i<=24;i++)
            {
                float r=(i-12)*Mathf.Pi/24;
                pts[i+1]=new(x+5+34*Mathf.Cos(r),y+34*Mathf.Sin(r));
            }
            pts[^1]=new(x-48,y+34);
            DrawColoredPolygon(pts,new Color("19313b"));
            DrawPolyline([..pts,pts[0]],new Color("74919b"),2,true);
            Dot(x+46,y,7.5f,"9ab6be");Dot(x+46,y,5,RackInk);
            Center(x-48,y+6,80,id,17,Ink);
            bool Lit(string pin)=>schema.PinMap[PinNet].Contains(pin);
            Text(x-43,y-15,a,12,Lit(a)?Amber:Muted,true);Text(x-43,y+24,b,12,Lit(b)?Amber:Muted,true);
            Text(x+19,y-6,c,12,Lit(c)?Amber:Muted,true);
        }
        Tag("A",103,273,0);Tag("B",103,465,1);
        Tag("P",365,369);Tag("Q",587,273);Tag("R",587,465);Tag("Y",821,369);
        Wire("A",(135,273),(422,273));Wire("A",(165,273),(165,349),(207,349));
        Wire("B",(135,465),(422,465));Wire("B",(165,465),(165,389),(207,389));
        Wire("P",(308,369),(333,369));Wire("P",(365,353),(365,313),(422,313));
        Wire("P",(365,385),(365,425),(422,425));
        Wire("Q",(523,293),(549,293),(549,273),(555,273));Wire("Q",(619,273),(619,349),(648,349));
        Wire("R",(523,445),(549,445),(549,465),(555,465));Wire("R",(619,465),(619,389),(648,389));
        Wire("Y",(749,369),(789,369));
        Dot(165,273,4.5f,Tint("A"));Dot(165,465,4.5f,Tint("B"));
        Nand("U1A",255,369,"1","2","3");Nand("U1B",470,293,"4","5","6");
        Nand("U1C",470,445,"9","10","8");Nand("U1D",696,369,"12","13","11");
        Text(62,516,"U1.14   VCC       U1.7   GND",14,Muted,true);
        Text(560,516,"0   Low",14,Low);Text(631,516,"1   High",14,Teal);
        Text(704,516,"X   Unknown",14,Unknown);Text(805,516,"Z High impedance",13,Violet);
    }

    private void DrawModule()
    {
        var root=schema.Root;
        string help=root.Name switch
        {
            "Counter"=>"EN high increments on rising CLK",
            "Register"=>"EN high loads D on rising CLK",
            "Half"=>"Sum and carry from two bits",
            "Full"=>"Two half adders and an OR gate",
            "FlipFlop"=>"Rising CLK copies D into Q",
            "Latch"=>"Q follows D while EN is high",
            "Drivers"=>"EA and EB enable two bus drivers",
            "Floating"=>"Loose has no driver",
            "Loop"=>"EN high feeds an inverter into itself",
            _=>root.Formula??"Select Gates to inspect the wiring"
        };
        Box(258,240,412,263,"152b35",12,"4b6a77");
        Box(271,252,386,239,"10232d",9,Rule);Dot(289,269,4,Low);
        LabelText(305,315,332,KitName(root.Name),24,Ink);
        LabelText(305,351,332,help,16,Ice);
        Line(306,375,622,375);
        LabelText(305,409,330,$"{schema.Gates.Length} gates    /    {schema.Memory.Length} storage cells",15,Muted);
        string word=string.Concat(root.Outputs.Select(ValueOf));
        LabelText(305,452,330,"Output     "+word,20,Teal);
        void Ports(string[] names,bool input)
        {
            float spacing=Math.Min(48,263f/names.Length);
            for(int i=0;i<names.Length;i++)
            {
                string name=names[i];char bit=ValueOf(name);
                float y=371+(i-(names.Length-1)*.5f)*spacing;
                float x=input?70:722,h=Math.Min(35,spacing-2);
                string color=PinNet==name?Amber:BitColor(bit);
                Line(input?203:670,y,input?258:722,y,color,2);
                Box(input?248:670,y-6,10,12,"7e9197",2);
                Box(x,y-h/2,135,h,PinNet==name?"362c20":"182c34",5,color);
                LabelText(x+11,y+5,91,name,15,Ink);Text(x+110,y+5,bit.ToString(),16,color,true);
                Zone(x,y-h/2,135,h,input?"bit:"+i:"probe:"+name);
            }
        }
        Ports(root.Inputs,true);Ports(root.Outputs,false);
    }
}
