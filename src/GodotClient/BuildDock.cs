using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private void DrawDock()
    {
        if(Dock.Hidden)return;
        var dock=Workspace.Dock;
        DrawAt(dock.Position);
        float width=dock.Size.X,height=dock.Size.Y;
        bool hot=resizing || Grip.HasPoint(OwnerLab.Mouse);
        Box(0,0,width,height,"101f27");
        Line(0,0,0,height,hot?Teal:Rule,hot?2:1);
        Box(-2,height/2-30,5,60,hot?Teal:"53717b",2);
        float left=12;
        foreach(var name in Tabs)
        {
            float span=(width-24)/4+(name switch{"Power"=>-23,"Jumpers"=>-9,_=>16});
            bool active=Dock.Tab==name;
            var zone=new Rect2(groupOffset+new Vector2(left,6),new Vector2(span,42));
            RegisterAction(zone,"tab/"+name,name,active);
            if(zone.HasPoint(OwnerLab.Mouse))Box(left,6,span,40,"1a323c",5);
            Center(left,32,span,name,15,active?Teal:Muted);
            if(active)Line(left+5,48,left+span-5,48,Teal,3);
            left+=span;
        }
        Line(0,50,width,50);
        if(ScopeVisible)
        {
            float span=(width-46)/4;
            void Probe(int index,string name,string title) =>
                Button(14+index*(span+6),59,span,title,Drawing?name:"clip"+name,Drawing?tool==name:clip==name,height:33);
            Probe(0,"A",Drawing?"Probe A":"Clip A");
            Probe(1,"B",Drawing?"Probe B":"Clip B");
            Probe(2,"C",Drawing?"Probe C":"Clip C");
            Probe(3,"Ref","Reference");
            DrawInstruments();
            return;
        }

        float w=width-40;
        DrawAt(dock.Position+new Vector2(20,0));
        bool jumpers=Dock.Tab=="Jumpers",power=Dock.Tab=="Power";
        if(Physical && power){DrawPowerPanel(w,height);return;}
        if(!power && !jumpers)
        {
            if(Drawing?browseSymbols:browseParts){DrawParts(w,height);return;}
            Button(w-151,64,151,"Catalogue   ›","browse",true);
        }
        Text(0,92,jumpers?"Jumper wires":power?"Power sources":"Project components",22);
        if(jumpers)
        {
            if(Drawing)
            {
                Text(0,126,"Jumpers connect physical sockets on the board.",15,Muted);
                Button(0,146,w,"View breadboard","bench",true,height:40);
                Button(0,196,w,"Draw a schematic wire    W","Wire",tool=="Wire",height:40);
                return;
            }
            Text(0,124,repeatingWire?"Click two sockets per wire. Esc finishes.":"Check existing wires to recolor, or add a new wire.",15,Muted);
            DrawWirePalette(w);
        }
        else if(power)
        {
            Text(0,124,Drawing?"Add a step source or select one to edit its value.":"Place positive first, then negative. E sets volts.",15,Muted);
            Button(0,145,(w-8)/2,Drawing?"Add step source":"+   5 V step",Drawing?"Step":"add/step",true,height:39);
            if(Board.IsWorkbench)Button((w+8)/2,145,(w-8)/2,"Rack source settings","sourceRack",height:39);
        }
        else
        {
            string tip=Drawing?"Choose a symbol, then click the grid.":placing?PlacementPrompt():
                "Ideal parts · click a part, then two sockets. F1 for help.";
            LabelText(0,124,w,FitTip(tip,(int)w,15),15,placing?Teal:Muted);
            if(Drawing)
            {
                Button(0,145,(w-8)/2,"+   Capacitor","Capacitor",tool=="Capacitor",height:39);
                Button((w+8)/2,145,(w-8)/2,"+   Resistor","Resistor",tool=="Resistor",height:39);
            }
            else
            {
                Button(0,145,(w-8)/2,"+   Capacitor    10 µF","add/capacitor",pendingModel=="capacitor",height:39);
                Button((w+8)/2,145,(w-8)/2,"+   Resistor    1 kΩ","add/resistor",pendingModel=="resistor",height:39);
            }
        }
        string Model(string id)=>Drawing?Page.Symbols[id].Shape.ToString().ToLowerInvariant():
            Built.Seats.GetValueOrDefault(id)?.Model??Placement.Model(Page,id)??"";
        var list=Drawing?Page.Symbols.Where(p=>Placement.Model(p.Value.Shape)!=null || p.Value.Supply!=null ||
            p.Value.Package!=null).Select(p=>p.Key):Stock();
        var ids=list.Where(id=>Model(id) switch
        {
            "jumper"=>jumpers,"step" or "supply"=>power,_=>!power && !jumpers
        }).OrderBy(Model,StringComparer.Ordinal).ToArray();
        float bottom=height-146;
        float shift=jumpers?96:0;
        int rows=Math.Max(1,(int)((bottom-245-shift)/66));
        int pages=Math.Max(1,(ids.Length+rows-1)/rows);
        shelf=Math.Clamp(shelf,0,pages-1);
        string caption=jumpers?"ON THE BOARD":power?"SOURCES":"PROJECT PARTS";
        Text(0,222+shift,caption+"    "+ids.Length,13,Muted,true);
        if(pages>1)
        {
            Button(w-152,200+shift,46,"‹","prevParts",false,shelf>0,30);
            Center(w-106,220+shift,60,$"{shelf+1}/{pages}",13,Muted);
            Button(w-46,200+shift,46,"›","moreParts",false,shelf+1<pages,30);
        }
        float y=242+shift;
        foreach(var id in ids.Skip(shelf*rows).Take(rows))
        {
            var seat=Built.Seats.GetValueOrDefault(id);
            bool active=Drawing?selected.Contains(id):benchId==id;
            if(jumpers)
            {
                bool marked=paintSelection.Contains(id);
                bool locked=Built.Locked.Contains(id);
                var check=new Rect2(groupOffset+new Vector2(w-47,y+7),new Vector2(44,44));
                if(!locked)RegisterAction(check,"check/"+id,id,marked);
                Box(w-38,y+16,26,26,marked?"18463f":Dark,4,locked?Rule:marked?Teal:Muted);
                if(locked)Center(w-39,y+34,28,"–",17,Muted);
                else if(marked)
                {
                    Line(w-33,y+29,w-27,y+35,Ink,3);
                    Line(w-27,y+35,w-17,y+22,Ink,3);
                }
            }
            float rowWidth=w-(jumpers?52:0);
            var zone=new Rect2(groupOffset+new Vector2(0,y),new Vector2(rowWidth-(!Drawing && seat?.Package!=null?96:0),59));
            if(!Drawing || Page.Symbols.ContainsKey(id))
                RegisterAction(zone,(Drawing?"inspect/":"part:")+id,id+" "+Model(id)+
                    (seat==null?"":" "+seat.First+" to "+seat.Second),active);
            Box(0,y,rowWidth,59,active?"18463f":zone.HasPoint(OwnerLab.Mouse)?"243f4b":Face,7,active?"469f91":Rule);
            if(active)Line(4,y+10,4,y+49,Teal,3);
            var model=Model(id);
            if(Drawing && Page.Symbols[id].Stock() is { } drawn)
            {
                SymbolSample(31,y+29,model,Teal);
                LabelText(66,y+24,w-72,FitTip($"{id}   {drawn.Name} · {drawn.Rating}",(int)w-76,15),15,active?Teal:Ink);
                Text(66,y+45,drawn.Number+"   ·   "+drawn.Package,14,Muted);
                y+=66;continue;
            }
            if(seat?.Stock() is { } stock)
            {
                SymbolSample(31,y+29,stock.IsLed?"led":stock.Ceramic?"ceramic":model,stock.Tint??Teal);
                LabelText(66,y+24,rowWidth-162,FitTip($"{id}   {stock.Name} · {stock.Rating}",(int)rowWidth-166,15),15,active?Teal:Ink);
                Button(rowWidth-90,y+12,80,"Inspect","details/"+id);
                LabelText(66,y+45,rowWidth-162,stock.Number+"  ·  "+
                    (stock.Rigid?seat.Package!.Turns*90+"°  ·  "+seat.First:seat.First+" → "+seat.Second)+
                    (seat.Package!.Pressed?model=="slot"?"    ·    Blocked":"    ·    Held":""),14,Muted);
                y+=66;continue;
            }
            PartIcon(y+29,model=="supply"?"step":model,seat?.Color??Seat.Orange);
            string type=model switch{"jumper"=>"Jumper","step"=>"Step source","supply"=>"DC supply","capacitor"=>"Capacitor",_=>"Resistor"};
            string rating=jumpers?ColorName(seat?.Color??Seat.Orange):!Drawing && seat?.Part() is { } part?Rating(part):
                Page.Symbols.TryGetValue(id,out var symbol)?Rating(symbol):"";
            LabelText(66,y+24,rowWidth-196,id+"   ·   "+type,16,active?Teal:Ink);
            DrawString(font,new(rowWidth-138,y+24),rating,HorizontalAlignment.Right,122,16,new Color(Ink));
            string pair=seat==null?"Unplaced":seat.First+"   →   "+seat.Second+
                (seat.Value!=null && !Page.Symbols.ContainsKey(id)?"    ·    Board only":"");
            Text(66,y+45,pair+(Built.Locked.Contains(id)?"    ·    Locked":""),14,seat==null?Muted:Teal);
            y+=66;
        }
        if(ids.Length==0)
        {
            Line(0,240+shift,w,240+shift);
            Text(0,276+shift,jumpers?"No jumpers yet.":power?"No sources in this project.":"No components yet.",17);
            if(!Drawing && !jumpers)
                {
                Text(0,304,power?"Add a step source above.":ExampleResistor?"Try A3 → A8. A3–E3 share a strip.":placing?"Use different strips. Ctrl+L accepts socket names.":
                    StationBoard?"Try A3-1 to A8-1 on section 1. Ctrl+L for sockets.":"Try a resistor from A3 to A8 on an empty board.",15,Muted);
                Button(0,326,164,"Controls   F1","controls",height:36);
            }
        }

        if(Physical)
        {
            Box(0,bottom,w,124,Face,8,Rule);
            DrawAt(Workspace.BottomRight+new Vector2(-ScopeExtra/2,0));
            DrawDifference();
        }
        else if(selected.Count==1)
        {
            Text(0,bottom+22,"SELECTION",13,Teal,true);
            LabelText(0,bottom+54,w,selected.First(),18,Ink);
            Button(0,bottom+76,w,"Center on selection","inspect/"+selected.First(),false,Page.Symbols.ContainsKey(selected.First()));
        }
    }

    private void PartIcon(float y,string model,string insulation)
    {
        if(model=="jumper")
        {
            Line(15,y+12,15,y-3,Muted,3);Line(49,y+12,49,y-3,Muted,3);
            DrawArc(new(32,y+2),17,Mathf.Pi,Mathf.Tau,24,new Color(Ink),6,true);
            DrawArc(new(32,y+2),17,Mathf.Pi,Mathf.Tau,24,new Color(insulation),4,true);
        }
        else if(model=="step")
        {
            DrawArc(new(32,y),16,0,Mathf.Tau,32,new Color(Amber),2,true);
            Line(27,y-6,37,y-6,Amber,2);Line(32,y-11,32,y-1,Amber,2);
            Line(27,y+7,37,y+7,Muted,2);
        }
        else if(model=="capacitor")
        {
            Line(11,y,27,y,Muted,2);Line(37,y,53,y,Muted,2);
            Line(27,y-12,27,y+12,Teal,3);Line(37,y-12,37,y+12,Teal,3);
        }
        else
        {
            Line(9,y,55,y,Muted,2);Box(17,y-7,30,14,Face,2,Amber);
        }
    }
}
