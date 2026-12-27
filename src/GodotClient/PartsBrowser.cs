using Godot;
using System;
using System.Linq;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private bool browseParts,browseSymbols;
    private PackagePin? drawingPin;
    private string partFilter="";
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
            CancelTool();partFilter=field.Text.Trim();
            var matches=PartCatalogue.Search(partFilter);
            selectedPart=matches.FirstOrDefault()??selectedPart;partTurns=0;
            message=matches.Length==0?"No matching parts.":$"{matches.Length} matches. Selected {selectedPart.Number}.";
        }
        field.Hide();field.QueueFree();PartSearch=null;
        if(!outside){focusAfterDraw="filterParts";GetViewport().SetInputAsHandled();}
        QueueRedraw();return !outside;
    }

    private StockPart selectedPart=PartCatalogue.All[0];
    private StockPart? mounting;
    private int partTurns;
    private static int NextOrientation(StockPart p,int turns)=>(turns+(p.AcrossGap?2:1))%4;

    private bool PartsCommand(string command)
    {
        if(command.StartsWith("details/"))
        {
            SelectItem(command[8..]);command="specs";
        }
        if(command.StartsWith("stock/"))
        {
            CancelTool();
            selectedPart=PartCatalogue.Search().Single(p=>p.Number==command[6..]);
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
            case "allParts":partFilter="";message="";return true;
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
                partFilter="";browseParts=true;Dock.Tab="Components";Dock.Hidden=false;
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
        foreach(var hole in BoardMap.Holes)
        {
            if(part.AcrossGap && hole.Id[0]!=(partTurns==0?'F':'E'))continue;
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

    private void PlaceStock(StockPart part,string first,int turns)
    {
        var edit=new Edit(Change.MountPart,benchId!,Definition:part.Number,Version:part.Version,
            First:first,Turns:turns);
        try { Placement.Apply(Design,edit); }
        catch(DomainError ex){Feedback(false,ex.Message+"   ·   "+PinExample(),first);return;}
        if(!Send(edit))return;
        var seat=part.Place(first,turns);
        if(!part.AcrossGap && BoardMap.Get(first).Strip==BoardMap.Get(seat.Second).Strip)
            Feedback(false,$"{first} and {seat.Second} share a strip. Part bypassed. Undo and rotate.",first);
        else Feedback(true,part.Number+"    ·    Pin 1 at "+first,first);
    }

    private void DrawParts(float w,float height)
    {
        var results=PartCatalogue.Search(partFilter);
        Text(0,90,"Parts catalogue",22);
        Button(w-146,64,146,"‹   Project parts","browse");
        if(PartSearch!=null)
        {
            PartSearch.Position=groupOffset+new Vector2(0,109);
            PartSearch.Size=new(w-81,34);
        }
        Button(0,109,w-81,partFilter==""?"Search by name, value or package…":FitTip(partFilter,(int)w-106,15),"filterParts",accessible:"Find parts "+partFilter);
        Button(w-74,109,74,"Clear","allParts",false,partFilter!="");
        if(results.Length==0)
        {
            Text(0,192,"No matching parts.",18);
            Text(0,219,"Try 10 uF, NAND, 14 pin or DO-35.",15,Muted);
            return;
        }

        float row=Math.Clamp((height-584)/5,42,57);
        float y=158;
        foreach(var entry in results)
        {
            bool active=entry==selectedPart;
            var zone=new Rect2(groupOffset+new Vector2(0,y),new Vector2(w,row-4));
            RegisterAction(zone,"stock/"+entry.Number,$"{entry.Name}, {entry.Rating}, {entry.Package}, {entry.Number}",active);
            Box(0,y,w,row-4,active?"18463f":zone.HasPoint(OwnerLab.Mouse)?"243f4b":Face,6,active?"469f91":Rule);
            if(active)Line(5,y+6,5,y+row-10,Teal,3);
            float mid=y+row/2-2;
            SymbolSample(31,mid,entry.Model,active?Teal:Muted);
            Text(63,mid+5,entry.Group,15,active?Teal:Ink);
            DrawString(font,new(158,mid+5),entry.Number,HorizontalAlignment.Right,w-173,16,new Color(active?Teal:Ink));
            y+=row;
        }
        y+=12;
        var p=selectedPart;
        var color="0a171e";
        float preview=Math.Clamp(height-y-314,96,175);
        Box(0,y,w,preview,color,8,Rule);
        DrawPinMap(w/2,y+preview/2,p,partTurns);
        Text(12,y+21,"TOP",12,Muted,true);
        Text(w-51,y+21,(partTurns*90)+"°",13,Teal,true);
        y+=preview+27;
        Text(0,y,p.Name,19);
        DrawString(font,new(w/2-12,y),p.Maker+"   ·   v"+p.Version,HorizontalAlignment.Right,w/2+12,15,new Color(Muted));
        Text(0,y+27,p.Rating,16,Teal);
        Text(0,y+53,$"{p.Package}    ·    {p.Length} × {p.Width} × {p.Height} mm",15);
        Text(0,y+77,(p.AcrossGap?"Pitch    ":"Fixed footprint    ·    ")+p.Pitch,15,Muted);
        Text(0,y+101,p.Marking,15,Ink);
        if(!Drawing && p.Model is "capacitor" or "resistor")
            LabelText(0,y+125,w,"Diagonal leads? Project parts → + "+(p.Model=="resistor"?"Resistor":"Capacitor"),15,Teal);
        else Text(0,y+125,p.Fidelity,15,Muted);
        Text(0,y+154,p.AcrossGap?partTurns==0?"Pin 1 on F    ·    extends right across the gap":
            "Pin 1 on E    ·    extends left across the gap":
            "Pin 1   "+p.Pins[0].Name+"      →      Pin 2   "+p.Pins[1].Name,15,Amber);
        Button(0,y+173,112,"Datasheet","datasheet",height:39);
        Button(120,y+173,115,p.AcrossGap?"Turn 180°":"Turn 90°","turnStock",height:39);
        Button(243,y+173,w-243,Drawing?"Place on sheet":mounting!=null?"Click pin 1":"Place on board","mountStock",true,height:39);
        if(height-y>254)
            LabelText(0,y+242,w,Drawing?"Click the grid after choosing Place on sheet.":PinExample()+"   ·   Esc cancels",14,Muted);
    }

    private void SymbolSample(float x,float y,string model,string color)
    {
        void L(float a,float b,float c,float d)=>Line(x+a,y+b,x+c,y+d,color,2);
        L(-19,0,-10,0);L(10,0,19,0);
        switch(model)
        {
            case "resistor":
                L(-10,-5,10,-5);L(-10,5,10,5);L(-10,-5,-10,5);L(10,-5,10,5);break;
            case "capacitor":
                L(-10,0,-4,0);L(4,0,10,0);L(-4,-10,-4,10);L(4,-10,4,10);
                L(-14,-7,-8,-7);L(-11,-10,-11,-4);break;
            case "diode":
                L(-10,0,-7,0);L(-7,-9,-7,9);L(-7,-9,7,0);L(-7,9,7,0);L(7,-9,7,9);L(7,0,10,0);break;
            case "switch":
                Dot(x-10,y,3,color);Dot(x+10,y,3,color);L(-10,0,8,-9);L(0,-12,0,-7);break;
            case "nand":
                Box(x-12,y-11,21,22,Dark,2,color);
                Center(x-12,y+5,21,"&",14,color);Dot(x+11,y,3,color);Dot(x+11,y,1,Dark);
                L(-19,5,-12,5);break;
        }
    }

    private void DrawPinMap(float x,float y,StockPart p,int turns)
    {
        float scale=p.AcrossGap?28:turns%2==0?32:15;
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
            float half=(float)p.Length*mm/2;
            Box(x-half,y-24,half*2,48,"293c49",5,"607c86");
            if(p.Model=="nand")
            {
                Center(x-56,y+5,112,p.Number,14,Ink);
                Dot(x+(turns==0?-1:1)*(half-10),y+(turns==0?13:-13),4,Amber);
            }
            else {Dot(x,y,20,"778d99");Dot(x,y,16,"f1ebcd");}
        }
        else
        {
            void Segment(float start,float end,float radius,string color)
            {
                var a=new Vector2(x,y)+axis*start;var b=new Vector2(x,y)+axis*end;
                DrawLine(a,b,new Color(color),radius,true);
            }
            Segment(-center.Length(),center.Length(),3,Muted);
            if(p.Model=="capacitor")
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
                    string[] bands=["72351b","1e2328","cd352b","d59931"];
                    for(int i=0;i<4;i++)Segment(h*(i*.4f-.7f),h*(i*.4f-.56f),d,bands[i]);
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
                Center(point.X-14,y+Math.Sign(point.Y-y)*36+4,28,p.Pins[i].Name,12,color);
            }
            if(i==0)Box(point.X-11,point.Y-11,22,22,Amber,2);
            Dot(point.X,point.Y,9,color);Dot(point.X,point.Y,7,Dark);
            Center(point.X-10,point.Y+4,20,(i+1).ToString(),11,Ink);
        }
    }
}
