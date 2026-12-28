using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private const string Copper="5cdac5", PinColor="9ebabf",Paper="0a171e";

    private void LabelText(float x,float y,float width,string caption,int pixels,string hex) =>
        DrawString(font,new(x,y),caption,HorizontalAlignment.Left,width,pixels,new Color(hex));

    private static string Rating(Symbol s)=>s.Shape switch
    {
        Shape.Resistor=>s.Value>=1000?$"{s.Value/1000:0.###} kΩ":$"{s.Value:0.###} Ω",
        Shape.Step=>$"{s.Value:0.###} V",Shape.Capacitor=>PartCatalogue.Farads(s.Value),
        Shape.Supply=>s.Supply!.Enabled?$"{s.Value:0.###} V / {s.Supply.Amps:0.###} A":"Off",
        Shape.Bjt or Shape.Mosfet or Shape.Regulator or Shape.Driver or Shape.Logic or Shape.Comparator or Shape.Sequence or Shape.Display or Shape.Layout or Shape.Timer or Shape.Opamp or Shape.Opto or Shape.Scr or Shape.Diode=>s.Package!.Number,Shape.Slot=>s.Package!.Pressed?"Blocked":"Clear",Shape.Switch=>s.Package!.Pressed?"Closed":"Open",
        Shape.Nand or Shape.And or Shape.Or or Shape.Xor=>s.Package!.Number,
        Shape.Ground=>"GND",Shape.Bus=>$"{s.Name}[0…{s.Width-1}]",
        _=>s.Name??""
    };

    private void PaintSymbol(string id,Symbol s,bool ghost=false)
    {
        var p=Screen(s.At);
        bool mark=selected.Contains(id);
        var ink=ghost?"709999":mark?Teal:Ink;
        if(previewOf==null && !Canvas.Grow(850).HasPoint(p))return;
        float x=p.X,y=p.Y;
        bool vertical=s.Turns%2!=0;
        float f=pitch;
        void Segment(float a,float b,float c,float d)
        { Line(a*f,b*f,c*f,d*f,ink,2.2f); }
        if(mark)
        {
            var r=vertical?new Vector2(1.3f,2.4f):new Vector2(2.4f,1.25f);
            if(s.TimerBlock==true)r=vertical?new Vector2(7,6):new Vector2(6,7);
            if(s.SegmentBlock==true)r=vertical?new Vector2(20,5):new Vector2(5,20);
            if(s.Shape is Shape.Dot or Shape.Ground) r=Vector2.One;
            var rect=new Rect2(p-r*f,r*f*2);
            DrawRect(rect,new Color("68ebd31a"));DrawRect(rect,new Color("39857e"),false,1.25f);
        }
        DrawSetTransform(p,s.Turns*Mathf.Pi/2,new Vector2(s.Mirror?-1:1,1));
        switch(s.Shape)
        {
            case Shape.Supply: case Shape.Step:
                Segment(-3,0,-1,0);Segment(1,0,3,0);
                Dot(0,0,f,Paper);DrawArc(Vector2.Zero,f,0,Mathf.Tau,48,new Color(ink),2.3f,true);
                Segment(-.42f,-.24f,-.42f,.24f);Segment(-.66f,0,-.18f,0);Segment(.43f,-.24f,.43f,.24f);
                break;
            case Shape.Diode:
                Segment(-3,0,-.75f,0);Segment(.75f,0,3,0);
                Segment(-.75f,-.8f,-.75f,.8f);Segment(-.75f,-.8f,.75f,0);Segment(-.75f,.8f,.75f,0);
                Segment(.75f,-.8f,.75f,.8f);
                if(s.Stock()?.Curve?.Reverse>0)
                {Segment(.75f,-.8f,.43f,-1.12f);Segment(.75f,.8f,1.07f,1.12f);}
                if(s.Stock()?.IsLed==true)
                    foreach(float start in new[]{-.45f,.14f})
                    {
                        Segment(start,-.92f,start+.57f,-1.49f);
                        Segment(start+.57f,-1.49f,start+.24f,-1.49f);
                        Segment(start+.57f,-1.49f,start+.57f,-1.16f);
                    }
                break;
            case Shape.Scr:
                // Pins 3 (anode), 1 (cathode) and 2 (gate).
                Segment(-3,0,-.9f,0);Segment(-.9f,-1,-.9f,1);
                Segment(-.9f,-1,.85f,0);Segment(-.9f,1,.85f,0);
                Segment(.85f,-1,.85f,1);Segment(.85f,0,3,0);
                Segment(.85f,.6f,-.55f,2);Segment(-.55f,2,-3,2);break;
            case Shape.Bjt:
                bool pnp=s.Stock()!.Polarity=="PNP";
                float e=pnp?-1:1;
                Segment(-3,0,-.75f,0);Segment(-.75f,-1.5f,-.75f,1.5f);
                foreach(int side in new[]{-1,1})
                {
                    Segment(-.75f,.6f*side,2,2*side);Segment(2,2*side,2,3*side);
                }
                // Emitter arrow points into the base on a PNP.
                float tip=pnp?-.38f:1.8f,level=pnp?-.79f:1.9f;
                Segment(tip,level,tip-.76f*e,level-.04f);
                Segment(tip,level,tip-.43f*e,level-.63f);
                break;
            case Shape.Mosfet:
                float direction=s.Stock()!.Polarity=="P"?-1:1;
                Segment(-3,0,-1,0);Segment(-1,-1.6f,-1,1.6f);
                foreach(int side in new[]{-1,1})
                {
                    Segment(-.55f,.9f*side,-.55f,1.85f*side);
                    Segment(-.55f,1.5f*side,2,1.5f*side);Segment(2,1.5f*side,2,3*side);
                }
                Segment(-.55f,-.45f,-.55f,.45f);Segment(-.55f,0,2,0);Segment(2,0,2,direction*1.5f);
                float arrow=.6f-.65f*direction;
                Segment(arrow,0,arrow+.7f*direction,-.35f);Segment(arrow,0,arrow+.7f*direction,.35f);
                break;
            case Shape.Regulator:
                Box(-1.95f*f,-1.35f*f,3.9f*f,2.7f*f,"18353d",4,ink);
                Segment(-3,0,-1.95f,0);Segment(1.95f,0,3,0);Segment(0,1.35f,0,3);
                if(f>=11)Center(-1.9f*f,4,3.8f*f,s.Value+" V",12,ink);
                break;
            case Shape.Display or Shape.Sequence when s.SegmentBlock==true:
                Box(-5*f,-20*f,10*f,40*f,"132b35",5,ink);
                var segments=s.Stock()!.Pins;
                var terminals=(s with {At=default,Turns=0,Mirror=false}).Pins(id,Design.Library);
                for(int i=0;i<segments.Length;i++)
                {
                    var (px,py)=terminals[id+"."+(i+1)];
                    bool left=px<0;
                    Segment(px,py,left?-5:5,py);
                    if(f<7)continue;
                    string name=segments[i].Name;
                    string pin=left?$"{i+1} {name}":$"{name} {i+1}";
                    DrawString(font,new((left?-4.7f:.1f)*f,py*f+4),pin,
                        left?HorizontalAlignment.Left:HorizontalAlignment.Right,4.6f*f,
                        Math.Clamp((int)f,9,15),new Color(ink));
                }
                if(s.Shape==Shape.Display)DigitIcon(0,-4*f,f,ink);
                break;
            case Shape.Timer when s.TimerBlock==true:
                Box(-6*f,-7*f,12*f,14*f,"132b35",5,ink);
                Segment(-3,-8,-3,-7);Segment(3,-8,3,-7);Segment(0,7,0,8);
                Segment(-7,-4,-6,-4);Segment(-7,4,-6,4);Segment(-7,6,-6,6);
                Segment(6,-4,7,-4);Segment(6,3,7,3);
                if(f>=7)
                {
                    int fs=Math.Clamp((int)f,9,16);
                    void Pin(float px,float py,string caption)=>Center((px-2.5f)*f,py*f+fs*.35f,5*f,caption,fs,ink);
                    Pin(-3,-6,"8 VCC");Pin(3,-6,f<11?"4 RST":"4 RESET");
                    Pin(-3.5f,-4,"7 DIS");Pin(-3.5f,4,"6 THR");Pin(-3.5f,6,"2 TRIG");
                    Pin(3.5f,-4,"OUT 3");Pin(3.5f,3,f<11?"CV 5":"CONT 5");Pin(.45f,6,"1 GND");
                    Center(-5.5f*f,0,11*f,Rating(s),Math.Clamp((int)(1.55f*f),10,24),ink);
                    Center(-5.5f*f,1.7f*f,11*f,id,fs,Muted);
                }
                break;
            case Shape.Driver: case Shape.Logic: case Shape.Comparator: case Shape.Sequence: case Shape.Display: case Shape.Layout: case Shape.Timer: case Shape.Opamp: case Shape.Opto: case Shape.Slot:
            case Shape.And: case Shape.Or: case Shape.Xor: case Shape.Nand: case Shape.Switch:
                var pads=s.Stock()!.Pins;
                int half=pads.Length/2;
                Box(-4*f,-half*f,8*f,2*half*f,"18353d",4,ink);
                bool display=s.Shape==Shape.Display;
                if(display)
                {
                    if(pads.Length==10)DigitIcon(0,0,f*.9f,ink);
                    else {DigitIcon(-.78f*f,0,f*.6f,ink);DigitIcon(.64f*f,0,f*.6f,ink);}
                }
                for(int i=0;i<half;i++)
                {
                    int row=2*i-half+1;
                    Segment(-5,row,-4,row);Segment(4,row,5,row);
                    if(f<9)continue;
                    int px=display?Math.Clamp((int)(f*.7f),8,12):Math.Clamp((int)f,9,14);
                    DrawString(font,new(-3.8f*f,row*f+4),$"{i+1} {pads[i].Name}",HorizontalAlignment.Left,3.7f*f,px,new Color(ink));
                    DrawString(font,new(.1f*f,row*f+4),$"{pads[^(i+1)].Name} {pads.Length-i}",
                        HorizontalAlignment.Right,3.7f*f,px,new Color(ink));
                }
                break;
            case Shape.Resistor:
                Segment(-3,0,-1.7f,0);Segment(1.7f,0,3,0);
                Box(-1.7f*f,-.54f*f,3.4f*f,1.08f*f,Paper,2,ink);
                Segment(-1.7f,-.54f,1.7f,-.54f);Segment(-1.7f,.54f,1.7f,.54f);
                Segment(-1.7f,-.54f,-1.7f,.54f);Segment(1.7f,-.54f,1.7f,.54f);
                break;
            case Shape.Capacitor:
                Segment(-3,0,-.21f,0);Segment(.21f,0,3,0);
                Segment(-.21f,-1,-.21f,1);Segment(.21f,-1,.21f,1);
                if(s.Package!=null && s.Stock()?.Ceramic!=true){Segment(-.95f,-.75f,-.55f,-.75f);Segment(-.75f,-.55f,-.75f,-.95f);}
                break;
            case Shape.Ground:
                Segment(0,0,0,.65f);Segment(-.85f,.65f,.85f,.65f);
                Segment(-.55f,.96f,.55f,.96f);Segment(-.27f,1.27f,.27f,1.27f);
                break;
            case Shape.Label:
                Segment(0,0,.65f,-.65f);Segment(.65f,-.65f,2,-.65f);break;
            case Shape.Bus:
                Line(0,0,0,(s.Width-1)*2*f,"739eee",5);
                for(int i=0;i<s.Width;i++)Segment(0,i*2,1,i*2);
                break;
            case Shape.Block:
                int count=Design.Library.TryGetValue(s.Name!,out var def)?def.Ports.Count:2;
                Box(-2*f,-f,5*f,2*count*f,"18353d",6,ink);
                for(int i=0;i<count;i++)Segment(-3,i*2,-2,i*2);
                break;
            case Shape.Dot: Dot(0,0,5,Copper);break;
            case Shape.Missing:Box(-2*f,-f,4*f,2*f,Paper,4,Amber);break;
        }
        DrawSetTransform(Vector2.Zero);
        bool generated=(previewOf?.Draft?.Sheet??Page).GeneratedVersion==2;
        if(pitch<(generated?7:previewOf==null?10:8) && !mark)return;
        if(previewOf==null && Page.Locked.Contains(id))Text(x+8,y+39,"LOCK",11,Amber,true);
        if(s.TimerBlock==true)return;
        if(s.Shape is Shape.Driver or Shape.Logic or Shape.Comparator or Shape.Sequence or Shape.Display or Shape.Layout or Shape.Timer or Shape.Opamp or Shape.Opto or Shape.Slot or Shape.Nand or Shape.And or Shape.Or or Shape.Xor or Shape.Switch)
        {
            int half=s.SegmentBlock==true?20:s.Stock()!.Pins.Length/2;
            Center(x-87,y-(vertical?5:half)*pitch-10,174,id+"   "+Rating(s),Math.Clamp((int)pitch,10,14),ink);
        }
        else if(s.Shape is Shape.Bjt or Shape.Mosfet or Shape.Regulator)
        {
            Center(x-90,y-3*pitch-13,180,id+"   "+Rating(s),14,ink);
            var pins=s.Pins(id,Design.Library);
            var names=s.Stock()!.Pins;
            for(int i=0;i<names.Length;i++)
            {
                var at=Screen(pins[id+"."+(i+1)]);
                Text(at.X+6,at.Y-5,names[i].Name,12,Muted);
            }
        }
        else if(s.Shape is Shape.Bus or Shape.Block)
        {
            if(s.Shape==Shape.Block && !Design.Library.ContainsKey(s.Name!))return;
            foreach(var (k,pt) in s.Pins(id,Design.Library))
            {
                var q=Screen(pt);
                string label=k.Split('.')[1];
                Text(q.X+9,q.Y-6,s.Shape==Shape.Bus?s.Name+label:label,13,Muted);
            }
            Text(x-34,y-1.45f*pitch,id+"   "+Rating(s),14,ink);
        }
        else if(s.Shape==Shape.Label)
        {
            int px=Math.Clamp((int)pitch,10,14);
            float width=font.GetStringSize(s.Name!,fontSize:px).X;
            Text(x+(s.Mirror?-width-6:6),y-.65f*pitch-5,s.Name!,px,Teal);
        }
        else if(s.Shape==Shape.Ground)Text(x+26,y+25,"GND",13,Muted,true);
        else if(s.Shape!=Shape.Dot)
        {
            string text=id+"   "+Rating(s);
            if(vertical)
            {
                float tx=s.Shape is Shape.Step or Shape.Supply?x-1.3f*f-65:x+(s.Stock()?.IsLed==true?1.95f:1.45f)*f;
                Text(tx,y-4,id,16,ink,true);
                if(s.Supply is {Enabled:true} ps)
                {
                    Text(tx,y+16,$"{ps.Volts} V",14,Muted);
                    Text(tx,y+35,$"{ps.Amps} A",14,Muted);
                }
                else Text(tx,y+18,Rating(s),15,Muted);
            }
            else Center(x-76,y-(s.Stock()?.IsLed==true?1.55f:.54f)*f-13,152,text,Math.Clamp((int)pitch,10,15),ink);
        }
    }

    private void PathLine(Grid a,Grid corner,Grid b,string hex,float width)
    {
        var u=Screen(a);var v=Screen(corner);var w=Screen(b);
        if(a!=corner)DrawLine(u,v,new Color(hex),width,true);
        if(b!=corner)DrawLine(v,w,new Color(hex),width,true);
    }

    private void PaperView()
    {
        Box(Canvas.Position.X,Canvas.Position.Y,Canvas.Size.X,Canvas.Size.Y,Paper,8);
        var first=Screen(Snap(Canvas.Position));
        for(float x=first.X;x<Canvas.End.X;x+=pitch)
        for(float y=first.Y;y<Canvas.End.Y;y+=pitch)
            if(x>Canvas.Position.X+1 && y>Canvas.Position.Y+1)
            {
                var g=Snap(new(x,y));
                bool major=g.X%5==0 && g.Y%5==0;
                Dot(x,y,major?1.65f:1,major?"3d5b64":"1c323d");
            }
        var display=new Dictionary<string,Grid>(pins);
        if(dragging)foreach(var pin in pins.Keys)
            if(selected.Contains(pin.Split('.')[0]))display[pin]+=offset;
        var hovered=PickPin(OwnerLab.Mouse);
        var focus=hovered??Page.Focus;
        foreach(var (id,w) in Page.Links)
        {
            var a=display[w.A];var b=display[w.B];
            var color=selected.Contains(id)?Amber:Net.Nets.GetValueOrDefault(w.A)==Net.Ground?"79a4ba":
                Net.Nets.GetValueOrDefault(w.A)==Net.A?Amber:Copper;
            bool light=focus!=null && Net.Nets.GetValueOrDefault(w.A)==Net.Nets.GetValueOrDefault(focus);
            PathLine(a,w.Corner(a,b),b,Paper,7);
            PathLine(a,w.Corner(a,b),b,light?Ink:color,light?3.6f:2.5f);
        }
        if(startPin!=null)
        {
            var a=display[startPin];var b=Snap(OwnerLab.Mouse);
            PathLine(a,new Link("","",bend).Corner(a,b),b,Amber,2);
        }
        foreach(var (id,s) in Page.Symbols)
            PaintSymbol(id,dragging && selected.Contains(id)?s with { At=s.At+offset }:s);
        var dangling=Net.Issues.Where(i=>i.Code=="DANGLING").Select(i=>i.Target).ToHashSet();
        foreach(var (id,pos) in display)
        {
            var p=Screen(pos);
            bool loose=dangling.Contains(id);
            Dot(p.X,p.Y,loose?4.5f:3.6f,loose?"ff8f77":PinColor);
            if(loose)Dot(p.X,p.Y,2,Paper);
            if(id==focus || id==startPin)
                DrawArc(p,11,0,Mathf.Tau,30,new Color(Teal),2,true);
        }
        void Badge(string? pin,string letter,string color,bool below)
        {
            if(pin==null || !display.TryGetValue(pin,out var pos))return;
            var p=Screen(pos);
            float dx=below?-32:letter=="A"?-17:17,dy=below?24:-17;
            if(Page.GeneratedVersion==2 && !below && Page.Symbols[pin.Split('.')[0]] is {Turns:1 or 3} s &&
                pos.Y<s.At.Y)
            {
                // Stay clear of horizontal branches directly above a vertical part.
                dx=letter=="A"?-27:27;
                dy=-3;
            }
            Line(p.X,p.Y,p.X+dx,p.Y+dy,color,1.6f);
            Dot(p.X,p.Y,4,color);Dot(p.X+dx,p.Y+dy,10,color);
            Center(p.X+dx-10,p.Y+dy+4,20,letter,12,Dark);
        }
        Badge(Page.ChannelA,"A",Amber,false);Badge(Page.ChannelB,"B",Teal,false);Badge(Page.ChannelC,"C",SignalColor("C"),false);
        Badge(Page.Reference,"R","9abad4",true);
        if(Canvas.HasPoint(OwnerLab.Mouse) && Enum.TryParse<Shape>(tool,out var shape))
            PaintSymbol(Prefix(shape),NewSymbol(shape,Snap(OwnerLab.Mouse)),true);
        if(boxSelect)
        {
            var box=new Rect2(press,OwnerLab.Mouse-press).Abs();
            DrawRect(box,new Color("68ebd31a"));DrawRect(box,new Color(Teal),false,1);
        }
        // Mask the surrounding chrome after zoom and pan.
        MaskCanvas();
        DrawRect(Canvas,new Color(Rule),false,1);
        if(Page.Symbols.Count==0 && tool=="Select")
        {
            Center(Canvas.Position.X,355,Canvas.Size.X,"Draw your first circuit",25,Ink);
            Center(Canvas.Position.X,390,Canvas.Size.X,"Pick a component above, then click the grid.   W starts a wire.",16,Muted);
            Button(Canvas.GetCenter().X-103,418,206,"Load RC example","example",true,true,41);
        }
        var here=Snap(OwnerLab.Mouse);
        var position=hovered??(Canvas.HasPoint(OwnerLab.Mouse)?$"X {here.X}   Y {here.Y}":"");
        DrawAt(Canvas.Position);
        LabelText(14,24,370,position,14,Muted);
        Text(Canvas.Size.X-174,24,$"{pitch/23*100:0}%",13,Muted,true);
        Button(Canvas.Size.X-98,7,87,"Recenter","home",false,true,26);
        LabelText(14,Canvas.Size.Y-14,Canvas.Size.X-28,message!=""?message:Hint(),15,message!=""?Amber:Muted);
    }

    private string Hint() => tool switch
    {
        "Select"=>"Drag to select or move   ·   Double-click to edit   ·   Wheel zoom   ·   Middle drag to pan",
        "Wire"=>startPin==null?"Click the first terminal. Crossings stay separate unless you place a junction.":
            "Click a terminal to finish or the grid to bend   ·   Space flips the elbow   ·   Esc cancels",
        "Dot"=>"Click a wire or crossing to join every passing segment. Undo removes the whole junction.",
        "A" or "B" or "C" or "Ref"=>"Click a terminal to bind "+tool+". Delete detaches the probe.",
        "Block"=>"Place "+BlockName()+"   ·   Press 9 again to cycle through pinned definitions",
        _=>"Click the grid to place   ·   R rotate   ·   M mirror   ·   Esc cancel"
    };

    private void DrawLesson()
    {
        Box(24,668,Canvas.Size.X,208,Face,12,Rule);
        string[] title=["Predict the output","Draw the divider","Set up the probes","Change one value","Explain the difference"];
        string[] first=[
            "A 5 V step drives two equal resistors. C1 starts empty and sits across the load.",
            "Place a 5 V step, two 1 kΩ resistors, a 10 µF capacitor and ground. Use R to rotate.",
            "A goes on V1.1, B on C1.1, Ref on ground. F5 starts a run and F6 checks with ngspice.",
            "Read B at 5 ms and compare the DC meter. Double-click R1, enter 1500 Ω and run again.",
            "Why did the final voltage fall while the charge time grew? Check your prediction."];
        string[] secondLine=[
            "Predict the final output voltage and how long it takes to reach 63% of that value.",
            "Join R1, C1 and R2 at a junction. Wire the source return, C1 and R2 to ground.",
            "A rising edge starts the scope. Drag the two cursors to compare times.",
            "The steady output changes from 2.5 V to 2 V. The 63% time grows from 5 to 6 ms.",
            "The divider sets the final voltage. R1 in parallel with R2 sets the resistance seen by C1."];
        Text(45,699,$"LAB A    /    {lesson+1} OF 5",13,Teal,true);
        Text(45,731,title[lesson],21);
        DrawAt(Workspace.BottomLeft+new Vector2(Canvas.Size.X-948,0));
        Button(759,683,85,"Back","back",false,lesson>0);
        Button(852,683,99,lesson==4?"Restart":"Next","next",true);
        DrawAt(Workspace.BottomLeft);
        LabelText(45,766,Canvas.Size.X-46,first[lesson],16,Ink);
        LabelText(45,794,Canvas.Size.X-46,secondLine[lesson],15,Muted);
        Line(44,810,Canvas.Size.X+3,810);
        if(lesson is 0 or 4)
        {
            Button(45,824,185,lesson==0?"Write prediction":"Write explanation","note");
            LabelText(249,847,Canvas.Size.X-246,(lesson==0?Page.Prediction:Page.Explanation)??"Optional notes are saved with the drawing.",15,Muted);
        }
        else
        {
            LabelText(45,847,Canvas.Size.X-248,lesson==1?"1 Step    2 Resistor    3 Capacitor    4 Ground    5 Junction    W Wire":
                "A    Input probe       B    Output probe       G    Reference       F5    Run",15,Muted);
            DrawAt(Workspace.BottomLeft+new Vector2(Canvas.Size.X-948,0));
            if(Page.Symbols.Count==0) Button(765,824,184,"Load example","example");
        }
    }

    private void DrawEditor()
    {
        DrawRect(Workspace.Bounds,new Color(Dark));
        PaperView();
        DrawAt(Workspace.TopLeft);
        string[] tools=["Select","Step","Resistor","Capacitor","Ground","Dot","Wire","Label","Bus","Block"];
        int[] sizes=[73,61,86,94,80,86,59,64,52,62];
        int x=14;
        for(int i=0;i<tools.Length;i++)
        {
            string name=tools[i];
            Button(x,59,sizes[i],name=="Dot"?"Junction":name,name,tool==name,true,33);
            x+=sizes[i]+5;
        }
        Button(x,59,92,"Lesson","lesson",guided,height:33);
        DrawAt(Workspace.BottomLeft);
        if(selected.Count>0)DrawSelection();
        else if(guided)DrawLesson();
    }

    private void DrawEntry()
    {
        if(activeEntry!=null)
        {
            DrawAt(Vector2.Zero);
            DrawRect(Workspace.Bounds,new Color("041117ac"));
            Box(310,324,820,220,Face,13,"497373");
            var unit=Page.Symbols.GetValueOrDefault(activeEntry)?.Unit??"";
            Text(341,370,activeEntry+(unit!=""?"   /   "+unit:""),22);
            Box(340,391,760,63,Paper,6,Teal);
            LabelText(359,431,724,(buffer.Length>54?"…"+buffer[^54..]:buffer)+"│",19,replaceText?Teal:Ink);
            LabelText(341,498,754,message!=""?message:"Enter saves    ·    Esc cancels    ·    Type to replace",16,message!=""?Amber:Muted);
        }
    }

    private void DrawSelection()
    {
        Box(24,668,Canvas.Size.X,208,Face,12,Rule);
        var id=selected.First();
        var s=Page.Symbols.GetValueOrDefault(id);
        bool single=selected.Count==1;
        Text(45,705,"INSPECTOR",14,Teal,true);
        LabelText(45,742,Canvas.Size.X-42,single?id+"    /    "+(s==null?"Wire":s.Shape+"     "+Rating(s)):$"{selected.Count} items",21,Ink);
        bool editable=single && s!=null && s.Supply==null && s.Package==null && (s.Value>0 || s.Shape is Shape.Label or Shape.Bus);
        Button(45,757,148,"Edit value   E","value",editable,editable);
        Button(202,757,128,"Rotate   R","rotate",false,s!=null);
        Button(339,757,128,"Mirror   M","mirror",false,s!=null);
        Button(476,757,125,Page.Locked.Contains(id)?"Unlock":"Lock","lock");
        Button(610,757,125,"Delete","delete");
        Button(744,757,120,"Close   Esc","SelectLab");
        LabelText(45,839,Canvas.Size.X-42,"Ctrl + C / X / V    Copy, cut, paste       ·       Shift + click    Add or remove selection",16,Muted);
    }
}
