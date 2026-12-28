using Godot;
using System;
using System.Linq;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private bool browseParts,browseSymbols;
    private PackagePin? drawingPin;
    private string partFilter="",stockCategory="";
    private int stockPage;
    private const int PageSize=6;
    private static readonly string[] Families=PartCatalogue.All.Where(p=>p.Simulated).Select(p=>p.Group).Distinct().Order(StringComparer.Ordinal).ToArray();
    private static readonly StockPart[] Featured=PartCatalogue.All.DistinctBy(p=>p.Group).Take(PageSize).ToArray();
    private (string Filter,string Category)? cachedQuery;
    private StockPart[] matches=[];
    private StockPart[] Results()
    {
        if(cachedQuery!=(partFilter,stockCategory))
        {
            matches=stockCategory=="" && partFilter==""?Featured:
                PartCatalogue.Search(partFilter).Where(p=>stockCategory=="" || p.Group==stockCategory).ToArray();
            cachedQuery=(partFilter,stockCategory);
        }
        return matches;
    }
    private void Browse(string filter="",string group="",int page=0)
    {
        CancelTool();partFilter=filter;stockCategory=group;partTurns=0;
        stockPage=Math.Clamp(page,0,Math.Max(0,(Results().Length-1)/PageSize));
        selectedPart=Results().ElementAtOrDefault(stockPage*PageSize)??selectedPart;
    }
    internal LineEdit? PartSearch {get;private set;}
    private void OpenPartSearch()
    {
        if(PartSearch!=null)return;
        var anchor=Buttons.First(b=>b.Command=="filterParts").Zone;
        PartSearch=new LineEdit {AccessibilityName="Find parts by name, number, value, pins or package",
            Text=partFilter,Position=anchor.Position,Size=anchor.Size,MaxLength=100,ClearButtonEnabled=true};
        PartSearch.AddThemeFontSizeOverride("font_size",16);
        AddChild(PartSearch);PartSearch.GrabFocus();PartSearch.SelectAll();
    }

    internal bool SearchInput(InputEvent e)
    {
        if(PartSearch is not { } field)return false;
        bool submit=e is InputEventKey {Pressed:true,Keycode:Key.Enter or Key.KpEnter or Key.Tab};
        bool cancel=e is InputEventKey {Pressed:true,Keycode:Key.Escape};
        bool outside=e is InputEventMouseButton {Pressed:true} b && !field.GetRect().HasPoint(b.Position);
        if(!submit && !cancel && !outside)return true; // Native text editing, including clipboard and IME.
        if(submit)
        {
            Browse(field.Text.Trim());
            message=matches.Length==0?"No matching parts.":$"{matches.Length} matches. Selected {selectedPart.Number}.";
        }
        field.Hide();field.QueueFree();PartSearch=null;
        if(!outside){focusAfterDraw="filterParts";GetViewport().SetInputAsHandled();}
        QueueRedraw();return !outside;
    }

    private StockPart selectedPart=PartCatalogue.All[0];
    private StockPart? mounting;
    private int partTurns;
    private static int NextOrientation(StockPart p,int turns)=>(turns+(p.Rigid?2:1))%4;

    private bool PartsCommand(string command)
    {
        if(command.StartsWith("details/"))
        {
            SelectItem(command[8..]);command="specs";
        }
        if(command.StartsWith("family/"))
        {
            Browse(group:command[7..]);return true;
        }
        if(command.StartsWith("stock/"))
        {
            CancelTool();
            selectedPart=Results().Single(p=>p.Number==command[6..]);
            partTurns=0;
            return true;
        }
        switch(command)
        {
            case "browse":
                if(Drawing){Mode("Select");browseSymbols=!browseSymbols;}
                else {CancelTool();browseParts=!browseParts;}
                return true;
            case "filterParts":
                OpenPartSearch();return true;
            case "allParts":Browse();return true;
            case "prevStock":Browse(partFilter,stockCategory,stockPage-1);return true;
            case "nextStock":Browse(partFilter,stockCategory,stockPage+1);return true;
            case "turnStock" or "mountStock" when !selectedPart.Placeable:return true;
            case "turnStock":
                partTurns=NextOrientation(selectedPart,partTurns);message="";return true;
            case "datasheet":
                OS.ShellOpen(selectedPart.Datasheet);return true;
            case "mountStock" when Drawing:
                Mode(Enum.Parse<Shape>(selectedPart.Model,true).ToString());
                drawingPin=new(selectedPart.Number,selectedPart.Version,partTurns);
                browseSymbols=false;
                message=selectedPart.Number+"   ·   Click the grid to add a symbol.";
                return true;
            case "mountStock":
                int n=1;
                var prefix=selectedPart.Prefix;
                while(Built.Seats.ContainsKey(prefix+n) || Page.Symbols.ContainsKey(prefix+n) ||
                    Page.Links.ContainsKey(prefix+n))n++;
                SelectItem(prefix+n);
                mounting=selectedPart;
                return true;
            case "push" when Item?.Package is { } p:
                Send(new Edit(Change.Actuate,benchId!,Text:p.Pressed?"release":"press"));return true;
            case "specs" when Item?.Stock() is { } entry:
                selectedPart=entry;partTurns=Item.Package!.Turns;
                partFilter=entry.Number;stockCategory="";stockPage=0;browseParts=true;Dock.Tab="Components";Dock.Hidden=false;
                OwnerLab.ResizeWorkspace();return true;
            default:return false;
        }
    }

    // Try the actual collision checks once per board, part and orientation.
    private (Placement Board,StockPart Part,int Turns,string Id)? fitKey;
    private string fitExample="";
    private string PinExample()
    {
        var board=Built;
        var part=selectedPart;
        var id=mounting!=null?benchId!:"/example";
        var key=(board,part,partTurns,id);
        if(fitKey==key)return fitExample;
        fitKey=key;
        fitExample="No clear fit. Rotate or make space.";
        foreach(var hole in board.Layout.Holes)
        {
            if(part.AcrossGap && !part.FirstRows(partTurns).Contains(hole.Id[0]))continue;
            if(part.WideDisplay && hole.Id[0] is not ('G' or 'H' or 'C' or 'D'))continue;
            if(hole.Id[0] is <'A' or >'J')continue;
            try
            {
                var seat=part.Place(hole.Id,partTurns);
                if(!part.AcrossGap && hole.Strip==BoardMap.Get(seat.Second).Strip)continue;
                board.Insert(id,seat);
                fitExample="Try pin 1 at "+hole.Id+"   ·   R rotates";
                break;
            }
            catch(DomainError){continue;}
        }
        return fitExample;
    }

    private void PlaceStock(StockPart part,string first,int turns,string? second=null)
    {
        var edit=new Edit(Change.MountPart,benchId!,Definition:part.Number,Version:part.Version,
            First:first,Turns:turns,Second:second);
        try { Placement.Apply(Design,edit); }
        catch(DomainError ex){Feedback(false,ex.Message+(part.AcrossGap?"   ·   "+PinExample():""),second??first);return;}
        if(!Send(edit))return;
        var seat=part.Place(first,turns,second:second);
        if(!part.AcrossGap && BoardMap.Get(first).Strip==BoardMap.Get(seat.Second).Strip)
            Feedback(false,$"{first} and {seat.Second} share a strip. Part bypassed. Move one lead.",first);
        else Feedback(true,part.Number+"    ·    Pin 1 at "+first,first);
    }

    private void DrawParts(float w,float height)
    {
        var results=Results();
        Text(0,90,$"Catalogue   ·   {PartCatalogue.All.Length:N0}",20);
        Button(w-146,64,146,"‹   Project parts","browse");
        if(PartSearch!=null)
        {
            PartSearch.Position=groupOffset+new Vector2(0,109);
            PartSearch.Size=new(w-81,34);
        }
        Button(0,109,w-81,partFilter==""?"Search by name, value or package…":FitTip(partFilter,(int)w-106,15),"filterParts",accessible:"Find parts "+partFilter);
        Button(w-74,109,74,"Reset","allParts",false,partFilter!="" || stockCategory!="");
        for(int i=0;i<Families.Length;i++)
        {
            const int cols=4;
            float tab=(w-4*(cols-1))/cols;
            string title=Families[i] switch
            {
                "Optoelectronics"=>"Optical","Capacitors" when tab<93=>"Caps",
                "Rectifiers" when tab<80=>"Rectify","Regulators" when tab<89=>"Reg. ICs",
                "Thyristors" when tab<85=>"SCRs","Transistors" when tab<91=>"BJTs",
                "MOSFETs" when tab<73=>"FETs","Op-amps" when tab<73=>"Amps",
                _=>Families[i]
            };
            Button(i%4*(tab+4),148+i/4*27,tab,title,"family/"+Families[i],stockCategory==Families[i],
                height:25,accessible:Families[i]);
        }
        if(results.Length==0)
        {
            Text(0,280,"No matching parts.",18);
            Text(0,308,"Try 100 nF, LM358, Zener or SCR.",15,Muted);
            return;
        }

        bool featured=stockCategory=="" && partFilter=="";
        int start=stockPage*PageSize,count=Math.Min(PageSize,results.Length-start);
        int row=(int)Math.Clamp((height-650)/PageSize,28,47);
        float y=257;
        if(featured)
        {
            Button(0,y,w/2-3,"Pin layouts","family/Layouts",height:28);
            Button(w/2+3,y,w/2-3,"References","family/References",height:28);
        }
        else
        {
            Button(0,y,59,"‹ Prev","prevStock",false,start>0,28);
            Center(60,y+20,w-120,$"{start+1}–{start+count}  of  {results.Length}",15,Muted);
            Button(w-59,y,59,"Next ›","nextStock",false,start+count<results.Length,28);
        }
        y+=34;
        foreach(var entry in results.Skip(start).Take(count))
        {
            bool active=entry==selectedPart;
            var zone=new Rect2(groupOffset+new Vector2(0,y),new Vector2(w,row-3));
            RegisterAction(zone,"stock/"+entry.Number,$"{entry.Name}, {entry.Rating}, {entry.Package}, {entry.Number}",active);
            Box(0,y,w,row-3,active?"18463f":zone.HasPoint(OwnerLab.Mouse)?"243f4b":Face,5,active?"469f91":Rule);
            if(active)Line(4,y+5,4,y+row-8,Teal,3);
            float mid=y+row/2-2;
            if(!entry.Simulated)Center(10,mid+5,32,entry.Placeable?"DIP":"i",14,Amber);
            else if(entry.Model=="display")DigitIcon(26,mid,6,entry.Tint!);
            else if(entry.IsLed)Dot(26,mid,8,entry.Tint!);
            else if(entry.Model=="capacitor")CapacitorIcon(26,mid,entry);
            else SymbolSample(26,mid,entry.Model,active?Teal:Muted);
            string label=entry.Model switch
            {
                "resistor"=>PartCatalogue.Ohms(entry.Value),
                "capacitor"=>$"{(entry.Ceramic?"Ceramic":"Can")}  {PartCatalogue.Farads(entry.Value)}  {entry.Volts} V",
                "display"=>entry.Name+" · "+entry.Polarity,
                "layout"=>"Layout · "+entry.Name,"reference"=>"Ref · "+entry.Name,
                "switch"=>$"NO  {entry.Height} mm",_=>entry.Name
            };
            float numberWidth=entry.Model=="capacitor"?font.GetStringSize(entry.Number,fontSize:14).X+3:173;
            LabelText(54,mid+5,w-66-numberWidth,label,14,active?Teal:Ink);
            DrawString(font,new(w-10-numberWidth,mid+5),entry.Number,HorizontalAlignment.Right,numberWidth,14,new Color(active?Teal:Ink));
            y+=row;
        }
        y+=4;
        var p=selectedPart;
        var color="0a171e";
        bool compact=height<792;
        string document=p.Lookup?"Find part":p.Simulated?"Datasheet":"Source";
        if(!p.Placeable)
        {
            LabelText(0,y+27,w,p.Number+"   ·   Reference only",18,Amber);
            LabelText(0,y+58,w,p.Name,16,Ink);
            LabelText(0,y+85,w,p.Rating,15,Teal);
            LabelText(0,y+112,w,p.Package,15,Muted);
            LabelText(0,y+143,w,"No placement or electrical model",15,Amber);
            Button(0,y+161,135,document,"datasheet",height:39);
            return;
        }
        float preview=Math.Clamp(height-y-252,88,148);
        Box(0,y,w,preview,color,8,Rule);
        DrawPinMap(w/2,y+preview/2,p,partTurns);
        Text(12,y+21,"TOP",12,Muted,true);
        Text(w-51,y+21,(partTurns*90)+"°",13,Teal,true);
        y+=preview+(compact?21:27);
        float LineY(int offset)=>y+offset*(compact?.81f:1f);
        LabelText(0,y,w/2+14,p.Name,17,Ink);
        DrawString(font,new(w/2-12,y),p.Simulated?p.Maker+"   ·   v"+p.Version:"Layout only",HorizontalAlignment.Right,w/2+12,15,new Color(Muted));
        LabelText(0,LineY(27),w,p.Rating,16,Teal);
        LabelText(0,LineY(53),w,(p.Simulated?"":"Nominal  ")+$"{p.Package}    ·    {p.Length} × {p.Width} × {p.Height} mm",15,Ink);
        Text(0,LineY(77),p.Rigid?"Pitch    "+p.Pitch:$"Lead span   {p.MinSpan:0.##}–{p.MaxSpan:0.##} mm    ·    {p.Pitch}",14,Muted);
        Text(0,LineY(101),p.Marking,15,Ink);
        LabelText(0,LineY(125),w,p.Fidelity,14,p.Simulated?Muted:Amber);
        LabelText(0,LineY(154),w,p.WideDisplay?$"Pin 1 on {p.FirstRows(partTurns)[1]} or {p.FirstRows(partTurns)[2]} for clearance   ·   {(partTurns==0?"right":"left")}":p.Pins.Length==3?$"Pin 1 ({p.Pins[0].Name})   ·   extends {(partTurns==0?"right":"left")} along the row":p.AcrossGap?partTurns==0?"Pin 1 on F    ·    extends right across the gap":
            "Pin 1 on E    ·    extends left across the gap":
            (firstHole==null?$"Click 1 ({p.Pins[0].Name}), then 2 ({p.Pins[1].Name})   ·   diagonals OK":
             $"{firstHole}   →   choose pin 2 ({p.Pins[1].Name})"),15,Amber);
        Button(0,LineY(173),112,document,"datasheet",height:39);
        Button(120,LineY(173),115,p.Rigid?"Turn 180°":"Turn 90°","turnStock",false,p.Rigid || Drawing,39);
        Button(243,LineY(173),w-243,Drawing?"Place on sheet":mounting!=null?firstHole==null?"Click pin 1":"Click pin 2":"Place on board","mountStock",true,height:39);
        if(height-y>254)
            LabelText(0,y+242,w,Drawing?"Click the grid after choosing Place on sheet.":
                !p.Rigid?"Pick two free sockets   ·   Esc cancels":PinExample()+"   ·   Esc cancels",14,Muted);
    }

    private void CapacitorIcon(float x,float y,StockPart part)
    {
        for(int side=-1;side<=1;side+=2)Line(x+side*4,y+3,x+side*4,y+10,"b6cbd4",1.5f);
        if(part.Ceramic)
        {
            Box(x-10,y-8,20,13,"d7a839",4,"f6d27b");
            return;
        }
        float top=y-(part.Height>part.Width*1.5?10:7);
        Box(x-8,top,16,y+6-top,"21628b",3,"52a5d6");
        Box(x+3,top+2,3,y+3-top,"c3deea",1);
        Box(x-7,top,14,3,"b6cbd4",2);
    }

    private void DigitIcon(float x,float y,float unit,string color)
    {
        float t=Math.Max(1,unit*.29f);
        for(int j=-1;j<=1;j++)
            Line(x-.57f*unit,y+1.4f*j*unit,x+.57f*unit,y+1.4f*j*unit,color,t);
        for(int side=-1;side<=1;side+=2)
            for(int j=-1;j<=1;j+=2)
                Line(x+.78f*side*unit,y+.2f*j*unit,x+.78f*side*unit,y+1.2f*j*unit,color,t);
        Dot(x+1.25f*unit,y+unit*1.33f,t*.65f,color);
    }

    private void SymbolSample(float x,float y,string model,string color)
    {
        void L(float a,float b,float c,float d)=>Line(x+a,y+b,x+c,y+d,color,2);
        if(model=="display"){DigitIcon(x,y,7,color);return;}
        if(model is "bjt" or "mosfet")
        {
            L(-17,0,-6,0);L(-6,-8,-6,8);
            int k=model=="bjt"?-6:-2;
            if(k==-2)L(k,-7,k,7);
            L(k,-3,8,-9);L(k,3,8,9);L(8,-9,8,-12);L(8,9,8,12);
            if(k==-6){L(6,8,1,8);L(6,8,3,4);}
            return;
        }
        L(-19,0,-10,0);L(10,0,19,0);
        switch(model)
        {
            case "resistor":
                L(-10,-5,10,-5);L(-10,5,10,5);L(-10,-5,-10,5);L(10,-5,10,5);break;
            case "scr":L(7,4,-2,12);L(-2,12,-13,12);goto case "diode";
            case "slot":case "opto":
                Box(x-12,y-10,24,20,Dark,2,color);Center(x-10,y+4,20,"»",16,color);break;
            case "timer":
                Box(x-12,y-10,24,20,Dark,2,color);
                L(-8,4,-4,4);L(-4,4,-4,-4);L(-4,-4,4,-4);L(4,-4,4,4);L(4,4,8,4);break;
            case "comparator": case "opamp":
                L(-10,-10,-10,10);L(-10,-10,10,0);L(-10,10,10,0);L(-19,6,-10,6);break;
            case "ceramic":
                L(-10,0,-4,0);L(4,0,10,0);L(-4,-10,-4,10);L(4,-10,4,10);break;
            case "capacitor":
                L(-10,0,-4,0);L(4,0,10,0);L(-4,-10,-4,10);L(4,-10,4,10);
                L(-14,-7,-8,-7);L(-11,-10,-11,-4);break;
            case "led":
                foreach(int i in new[]{-3,4})
                {
                    L(i,-7,i+6,-13);L(i+6,-13,i+2,-13);L(i+6,-13,i+6,-9);
                }
                goto case "diode";
            case "diode":
                L(-10,0,-7,0);L(-7,-9,-7,9);L(-7,-9,7,0);L(-7,9,7,0);L(7,-9,7,9);L(7,0,10,0);break;
            case "switch":
                Dot(x-10,y,3,color);Dot(x+10,y,3,color);L(-10,0,8,-9);L(0,-12,0,-7);break;
            case "and": case "or": case "xor":
                Box(x-12,y-11,23,22,Dark,2,color);
                Center(x-12,y+5,23,model=="and"?"&":model=="or"?"≥1":"=1",13,color);
                L(-19,5,-12,5);break;
            case "regulator": case "driver": case "sequence": case "layout": case "logic":
                Box(x-12,y-10,24,20,Dark,2,color);Center(x-12,y+4,24,"IC",12,color);break;
            case "nand":
                Box(x-12,y-11,21,22,Dark,2,color);
                Center(x-12,y+5,21,"&",14,color);Dot(x+11,y,3,color);Dot(x+11,y,1,Dark);
                L(-19,5,-12,5);break;
        }
    }

    private void DrawPinMap(float x,float y,StockPart p,int turns)
    {
        float scale=p.Pins.Length==3?44:p.AcrossGap?Math.Min(28,(2*x-30)/(p.Pins.Length/2f)):turns%2==0?32:15;
        Vector2 At(int i)
        {
            var (dx,dz)=p.Offset(i,turns);
            return new Vector2(dx,dz)*scale;
        }
        Vector2 center=Vector2.Zero;
        for(int i=0;i<p.Pins.Length;i++)center+=At(i)/p.Pins.Length;
        Vector2 origin=new Vector2(x,y)-center;
        var axis=(At(1)-At(0)).Normalized();
        float mm=scale/2.54f;
        if(p.AcrossGap)
        {
            float half=Math.Max(61,(float)p.Length*mm/2);
            Box(x-half,y-24,half*2,48,"293c49",5,"607c86");
            if(p.Model=="display")
            {
                if(p.SingleDigit)DigitIcon(x,y,7,p.Tint!);
                else {DigitIcon(x-13,y,7,p.Tint!);DigitIcon(x+13,y,7,p.Tint!);}
            }
            else if(p.Model!="switch")
            {
                Center(x-56,y+5,112,p.Number,14,Ink);
                Dot(x+(turns==0?-1:1)*(half-10),y+(turns==0?13:-13),4,Amber);
            }
            else {Dot(x,y,20,"778d99");Dot(x,y,16,p.Tint!);}
        }
        else
        {
            void Segment(float start,float end,float radius,string color)
            {
                var a=new Vector2(x,y)+axis*start;var b=new Vector2(x,y)+axis*end;
                DrawLine(a,b,new Color(color),radius,true);
            }
            Segment(-center.Length(),center.Length(),3,Muted);
            if(p.IsLed){Dot(x,y,24,p.Tint!);Segment(21,24,24,Dark);}
            else if(p.Pins.Length==3)Box(x-49,y-27,98,54,"282f37",16,Rule);
            else if(p.Ceramic)Box(x-28,y-17,56,34,"d7a839",8);
            else if(p.Model=="capacitor")
            {
                Dot(x,y,31,"226593");Dot(x,y,24,"b6cbd4");
                Segment(26,30,16,Ink);
            }
            else
            {
                float h=(float)p.Length*mm/2,d=(float)p.Width*mm;
                Segment(-h,h,d,p.Model=="diode"?"de7342":"d9b981");
                if(p.Model=="diode")Segment(h*.4f,h*.75f,d,"28232c");
                else
                {
                    string[] bands=Breadboard.Bands(p.Value,p.Maker=="Vishay");
                    for(int i=0;i<bands.Length;i++)Segment(h*(i*.32f-.7f),h*(i*.32f-.56f),d,bands[i]);
                }
            }
        }
        for(int i=0;i<p.Pins.Length;i++)
        {
            var point=origin+At(i);
            string color=i==0?Amber:Teal;
            if(p.AcrossGap)
            {
                point.Y=y+Math.Sign(point.Y-y)*21;
                if(scale>=22)Center(point.X-scale/2,y+Math.Sign(point.Y-y)*36+4,scale,p.Pins[i].Name,12,color);
                if(scale<22)
                {
                    Dot(point.X,point.Y,scale*.46f,color);Dot(point.X,point.Y,scale*.38f,Dark);
                    Center(point.X-scale/2,point.Y+3,scale,(i+1).ToString(),9,Ink);
                    continue;
                }
            }
            if(p.Pins.Length==3)Center(point.X-18,y+22,36,p.Pins[i].Name,13,color);
            if(i==0)Box(point.X-11,point.Y-11,22,22,Amber,2);
            Dot(point.X,point.Y,9,color);Dot(point.X,point.Y,7,Dark);
            Center(point.X-10,point.Y+4,20,(i+1).ToString(),11,Ink);
        }
    }
}
