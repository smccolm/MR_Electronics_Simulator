using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using Godot;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class PanelView
{
    internal bool Drawing { get; private set; }
    private Inspector Desk => OwnerLab.Session;
    private Circuit Design => Desk.View.Circuit!;
    private Sheet Page => Design.Drawing;
    private Network Net => Desk.View.Schematic!;
    private Vector2 origin=new(498,397);
    private float pitch=23;
    private string tool="Select",message="";
    private string? startPin,activeEntry;
    private string buffer="";
    private bool replaceText;
    private int facing,lesson,blockIndex;
    private bool flipped,bend,panning,boxSelect,dragging;
    private Vector2 press;
    private Grid offset;
    private readonly HashSet<string> selected=new();
    private readonly Dictionary<string,Symbol> copied=new();
    private readonly List<Link> copiedLinks=new();
    private Dictionary<string,Grid> pins=new();
    private string? observedFocus;
    internal bool EditingField => activeEntry!=null;

    private Vector2 Screen(Grid p) => origin+new Vector2(p.X,p.Y)*pitch;
    private Grid Snap(Vector2 p) => new(Mathf.RoundToInt((p.X-origin.X)/pitch),Mathf.RoundToInt((p.Y-origin.Y)/pitch));
    private string? PickPin(Vector2 p) => pins.Keys.FirstOrDefault(pin=>Screen(pins[pin]).DistanceTo(p)<=Math.Min(13,pitch*.55f));
    private string? PickPart(Vector2 p)
    {
        foreach(var (id,s) in Page.Symbols.Reverse())
        {
            var q=(p-Screen(s.At)).Rotated(-s.Turns*Mathf.Pi/2)/pitch;
            if (s.Mirror) q.X=-q.X;
            if (s.TimerBlock==true && Math.Abs(q.X)<=6 && Math.Abs(q.Y)<=7)return id;
            if (s.SegmentBlock==true && Math.Abs(q.X)<=5 && Math.Abs(q.Y)<=20)return id;
            if (s.Shape==Shape.Bus && Math.Abs(q.X)<.9 && q.Y>=-.5 && q.Y<=s.Width*2-1) return id;
            if (s.Shape==Shape.Block && Math.Abs(q.X)<2.9 && q.Y>=-1 && q.Y<2*Design.Library[s.Name!].Ports.Count) return id;
            if (s.Shape is Shape.Comparator or Shape.Sequence or Shape.Display or Shape.Layout or Shape.Timer or Shape.Opamp or Shape.Slot or Shape.Opto or Shape.Nand or Shape.And or Shape.Or or Shape.Xor or Shape.Switch && Math.Abs(q.X)<=4 && Math.Abs(q.Y)<=s.Stock()!.Pins.Length/2)return id;
            if (Math.Abs(q.X)<(s.Shape==Shape.Dot ? .55 : 1.85) && Math.Abs(q.Y)<1.1) return id;
        }
        return null;
    }

    internal void ToggleSheet()
    {
        StopMeasurement();
        DropLiveScope();
        comparison=null;
        (trace,otherTrace)=(otherTrace,trace);
        held=trace?.Frame!=null;
        if(Board.IsWorkbench)
        {
            overview=false;
            if(Drawing && selected.Count==1)
            {
                var id=selected.First();
                benchId=Built.Seats.ContainsKey(id) || Placement.Model(Page,id)!=null?id:null;
            }
            if(!Drawing && benchId!=null && Page.Symbols.ContainsKey(benchId))
            {
                Mode("Select");selected.Clear();selected.Add(benchId);
            }
            if(pendingModel!=null || repeatingWire)benchId=null;
            CancelBoardDrag();
            paintSelection.Clear();
        }
        Drawing=!Drawing;
        message="";
        CancelGesture();
        if (Drawing)
        {
            RefreshDrawing();
            if(Page.GeneratedVersion!=null && !framedBoardSheet)FitDrawing();
        }
        QueueRedraw();
    }

    private void CancelGesture()
    {
        startPin=activeEntry=null;
        dragging=boxSelect=panning=cursorDrag=false;
        offset=default;
    }

    internal void RefreshDrawing()
    {
        CheckScopeRevision();
        if(!ValidReading(runRevision))StopMeasurement();
        CancelGesture();
        selected.RemoveWhere(id=>!Page.Symbols.ContainsKey(id) && !Page.Links.ContainsKey(id));
        pins=Page.Pins(Design.Library);
        if (Page.Focus!=observedFocus)
        {
            observedFocus=Page.Focus;
            if (Page.Focus!=null && pins.TryGetValue(Page.Focus,out var pos))
                origin=Canvas.GetCenter()-new Vector2(pos.X,pos.Y)*pitch;
        }
        QueueRedraw();
    }

    private bool Send(params Edit[] edits)
    {
        if (edits.Length==0) return false;
        var before=State.Revision;
        Desk.Send(Operation.Apply,edits);
        message=Desk.Status ?? "";
        if (before!=State.Revision) OwnerLab.Changed();
        return before!=State.Revision && message=="";
    }

    private void Mode(string name)
    {
        CancelGesture();
        if (name=="Block" && tool==name) blockIndex++;
        drawingPin=null;
        tool=name; facing=name is "Step" or "Capacitor" ? 1 : 0;
        flipped=bend=false; message="";
        if (name!="Select") selected.Clear();
    }

    private string NextId(string prefix,ISet<string>? pending=null)
    {
        for(int i=1;;i++)
        {
            var id=prefix+i;
            if (Page.Symbols.ContainsKey(id)||Page.Links.ContainsKey(id)||pending?.Contains(id)==true ||
                Built.Seats.GetValueOrDefault(id)?.Value!=null) continue;
            if (new[]{Page.ChannelA,Page.ChannelB,Page.ChannelC,Page.Reference,Page.Focus}.Any(p=>p?.StartsWith(id+".",StringComparison.Ordinal)==true)) continue;
            pending?.Add(id);
            return id;
        }
    }

    private static string Prefix(Shape shape) => shape switch
    {
        Shape.Resistor=>"R", Shape.Capacitor=>"C", Shape.Step=>"V", Shape.Ground=>"G",
        Shape.Dot=>"J", Shape.Bus=>"Bus", Shape.Label=>"L", _=>"X"
    };

    private string BlockName() => Design.Library.Keys.Where(k=>Design.Library[k].Ports.Count is >=1 and <=16)
        .ToArray() is {Length:>0} keys ? keys[blockIndex%keys.Length] : "Shunt@1";

    private Symbol NewSymbol(Shape shape,Grid at)
    {
        if(drawingPin is { } package)
        {
            var part=PartCatalogue.Resolve(package.Number,package.Version);
            string unit=shape switch{Shape.Capacitor=>"uF",Shape.Resistor=>"ohm",Shape.Diode=>"V",_=>""};
            return new(shape,at,facing,flipped,part.Value,unit,Package:package);
        }
        return shape switch
        {
            Shape.Resistor=>new(shape,at,facing,flipped,1000,"ohm"),
            Shape.Capacitor=>new(shape,at,facing,flipped,10,"uF"),
            Shape.Step=>new(shape,at,facing,flipped,5,"V"),
            Shape.Bus=>new(shape,at,facing,flipped,Name:"D",Width:4),
            Shape.Label=>new(shape,at,facing,flipped,Name:"OUT"),
            Shape.Block=>new(shape,at,facing,flipped,Name:BlockName()),
            _=>new(shape,at,facing,flipped)
        };
    }

    private IEnumerable<string> AtSegment(Grid at) => Page.Links.Where(pair=>
        pair.Value.Contains(at,pins[pair.Value.A],pins[pair.Value.B])).Select(p=>p.Key);

    private void Place(Shape shape,Grid at)
    {
        if(shape!=Shape.Dot && (PickPin(Screen(at))!=null || Page.Symbols.Values.Any(s=>s.At==at)))
        {
            message="Choose a free grid point, then connect terminals with Wire.";return;
        }
        var id=NextId(drawingPin==null?Prefix(shape):PartCatalogue.Resolve(drawingPin.Number,drawingPin.Version).Prefix);
        var steps=new List<Edit>();
        var s=NewSymbol(shape,at);
        if (shape==Shape.Block && !Design.Library.ContainsKey(s.Name!))
            steps.Add(new(Change.Extract,"Shunt",Selection:["R2","C1"],
                Ports:new(){{"IN","out"},{"RET","gnd"}},Text:"RC shunt"));
        if (shape==Shape.Dot && PickPin(Screen(at))!=null) {message="Use Wire to connect an existing pin.";return;}
        steps.Add(new(Change.Draw,id,Symbol:s));
        if (shape==Shape.Dot)
        {
            var pending=new HashSet<string>();
            foreach(string line in AtSegment(at))
            {
                var old=Page.Links[line];
                steps.Add(new(Change.Erase,line));
                steps.Add(new(Change.Route,line,Link:old with {B=id+".1"}));
                steps.Add(new(Change.Route,NextId("W",pending),Link:old with {A=id+".1"}));
            }
        }
        if (Send(steps.ToArray()))
        {
            Mode("Select"); selected.Add(id);
            if (shape is Shape.Label or Shape.Bus) EditSelected();
        }
    }

    private void Connect(string? pin,Grid point)
    {
        if(pin==null && AtSegment(point).Any())
        {
            message="Place a junction with 5 before tapping a wire. Esc cancels the current wire.";
            return;
        }
        if (startPin==null)
        {
            if (pin==null) { message="Start at a terminal. Use Junction to tap a wire.";return; }
            startPin=pin;message="";return;
        }
        if (startPin==pin) {startPin=null;return;}
        var edits=new List<Edit>();
        bool more=pin==null;
        if (more)
        {
            string joint=NextId("J");
            edits.Add(new(Change.Draw,joint,Symbol:new(Shape.Dot,point)));
            pin=joint+".1";
        }
        edits.Add(new(Change.Route,NextId("W"),Link:new(startPin,pin!,bend)));
        if (Send(edits.ToArray())) startPin=more?pin:null;
    }

    private void TransformSelection(int rotate,bool mirror,Grid delta)
    {
        var edits=selected.Where(Page.Symbols.ContainsKey).Select(id=>
        {
            var s=Page.Symbols[id];
            return new Edit(Change.Layout,id,At:s.At+delta,Turns:(s.Turns+rotate)%4,Mirror:s.Mirror^mirror);
        }).ToArray();
        Send(edits);
    }

    private void Copy()
    {
        copied.Clear(); copiedLinks.Clear();
        foreach(var id in selected) if(Page.Symbols.TryGetValue(id,out var s)) copied.Add(id,s);
        foreach(var l in Page.Links.Values)
            if (copied.ContainsKey(l.A.Split('.')[0]) && copied.ContainsKey(l.B.Split('.')[0])) copiedLinks.Add(l);
        message=copied.Count+" symbols copied";
    }

    private void Paste()
    {
        if (copied.Count==0) return;
        var ids=new Dictionary<string,string>();
        var pending=new HashSet<string>();
        var edits=new List<Edit>();
        var delta=Snap(Canvas.HasPoint(OwnerLab.Mouse) ? OwnerLab.Mouse : Canvas.GetCenter())-copied.Values.First().At;
        if(delta==default) delta=new(2,2);
        foreach(var (id,s) in copied)
        {
            var next=NextId(Prefix(s.Shape),pending);
            ids[id]=next;
            edits.Add(new(Change.Draw,next,Symbol:s with {At=s.At+delta}));
        }
        string Map(string p) => ids[p.Split('.')[0]]+p[p.IndexOf('.')..];
        foreach(var l in copiedLinks) edits.Add(new(Change.Route,NextId("W",pending),Link:l with { A=Map(l.A),B=Map(l.B) }));
        if (Send(edits.ToArray())) { Mode("Select");selected.Clear();selected.UnionWith(ids.Values); }
    }

    private void DeleteSelected() => Send(selected.OrderByDescending(Page.Links.ContainsKey)
        .Select(id=>new Edit(Change.Erase,id)).ToArray());

    private void BeginField(string name,string value)
    { activeEntry=name; buffer=value; replaceText=true; message=""; }

    private void EditSelected()
    {
        if (selected.Count!=1 || !Page.Symbols.TryGetValue(selected.First(),out var s)) return;
        if(s.Supply!=null || s.Package!=null){message="Fixed part   ·   Change it on the board and generate again.";return;}
        if (s.Shape is Shape.Label or Shape.Bus) BeginField(selected.First(),s.Name!);
        else if (s.Value>0) BeginField(selected.First(),s.Value.ToString(CultureInfo.InvariantCulture));
    }

    private void Type(InputEventKey key)
    {
        if(key.Keycode==Key.Escape) {activeEntry=null;return;}
        if(key.Keycode is Key.Enter or Key.KpEnter)
        {
            var id=activeEntry!;
            if(Physical && AcceptBuildField(id))return;
            if(id is "Prediction" or "Explanation") Send(new Edit(Change.Note,id,Text:buffer));
            else if(id=="Trigger")
            {
                if(double.TryParse(buffer,NumberStyles.Float,CultureInfo.InvariantCulture,out double t) && double.IsFinite(t))
                {
                    trigger=t;activeEntry=null;
                    if(live!=null)
                    {
                        if(edgeIndex==0)edgeIndex=1;
                        RefreshSweep();
                    }
                    else BeginRun(false);
                }
                else message="Enter a trigger level in volts.";
            }
            else if (Page.Symbols.TryGetValue(id,out var s))
            {
                if(s.Shape is Shape.Label or Shape.Bus) Send(new Edit(Change.Rate,id,Text:buffer));
                else if(decimal.TryParse(buffer,NumberStyles.Float,CultureInfo.InvariantCulture,out var value))
                    Send(new Edit(Change.Rate,id,value,s.Unit));
                else message="Enter a number in "+s.Unit;
            }
            return;
        }
        if (key.Keycode==Key.Backspace)
        {buffer=replaceText||buffer.Length==0 ? "" : buffer[..^1];replaceText=false;}
        else if(key.Unicode is >=32 and <65535 && !key.CtrlPressed)
        {
            if(replaceText)buffer="";
            replaceText=false;
            if(buffer.Length<150) buffer+=(char)key.Unicode;
        }
    }

    private void Zoom(float amount,Vector2 point)
    {
        float next=Math.Clamp(pitch*amount,Design.Drawing.GeneratedVersion!=null?1:10,54);
        origin=point+(origin-point)*(next/pitch);
        pitch=next;
    }

    private void Act(string command)
    {
        switch(command)
        {
            case "SelectLab": Mode("Select");selected.Clear();break;
            case "bench": ToggleSheet(); break;
            case "rack":ToggleStation();break;
            case "logic":ToggleLogic();break;
            case "pcb":TogglePcb();break;
            case "library":ToggleLibrary();break;
            case "computer":ToggleComputer();break;
            case "firmware":ToggleFirmware();break;
            case "openProject":case "saveAs":ShowProjects(command=="saveAs");break;
            case "undo": case "redo": case "save":
                Desk.Send(command=="undo"?Operation.Undo:command=="redo"?Operation.Redo:Operation.Save);
                message=Desk.Status ?? ""; OwnerLab.Changed();break;
            case "home":FitDrawing();break;
            case "rotate": if(tool=="Select")TransformSelection(1,false,default);else facing=(facing+1)%4;break;
            case "mirror": if(tool=="Select")TransformSelection(0,true,default);else flipped=!flipped;break;
            case "delete" when tool is "A" or "B" or "C" or "Ref":
                if(CurrentPin(tool)!=null)Send(new Edit(Change.Probe,tool));
                Mode("Select");break;
            case "delete":DeleteSelected();break;
            case "value":EditSelected();break;
            case "lock":
                Send(selected.Select(id=>new Edit(Page.Locked.Contains(id)?Change.Release:Change.Protect,id)).ToArray());break;
            case "example":
                if(Page.Symbols.Count==0) {Send(Exercise.LoadedRc());Mode("Select");guided=true;lesson=2;}
                else message="The example requires a blank sheet.";
                break;
            case "next":lesson=(lesson+1)%5;break;
            case "back":lesson=(lesson+4)%5;break;
            case "note":BeginField(lesson==4?"Explanation":"Prediction",lesson==4?Page.Explanation??"":Page.Prediction??"");break;
            case "run":if(running!=null)StopMeasurement();else BeginRun(false);break;
            case "spice":BeginRun(true);break;
            case "record":SaveTrace();break;
            case "recall":RecallTrace();break;
            case "time":
                timeIndex=(timeIndex+1)%Times.Length;
                if(cursorY>Duration || cursorX>Duration){cursorX=Duration*.1;cursorY=Duration*.2;}
                RefreshSweep();
                break;
            case "volts":voltIndex=(voltIndex+1)%Volts.Length;break;
            case "gate":BeginField("Trigger",(trigger??trace?.Threshold??2.5).ToString(CultureInfo.InvariantCulture));break;
            default: Mode(command);break;
        }
    }

    private void Shortcut(InputEventKey key)
    {
        if(activeEntry!=null){Type(key);return;}
        if(key.CtrlPressed)
        {
            switch(key.Keycode)
            {
                case Key.A: Mode("Select");selected.UnionWith(Page.Symbols.Keys);break;
                case Key.C:Copy();break;
                case Key.X:Copy();DeleteSelected();break;
                case Key.V:Paste();break;
                case Key.S:Act(key.ShiftPressed?"saveAs":"save");break;
                case Key.O:ShowProjects(false);break;
                case Key.Z:Act(key.ShiftPressed?"redo":"undo");break;
                case Key.Y:Act("redo");break;
            }
            return;
        }
        switch(key.Keycode)
        {
            case Key.Escape: Mode("Select");selected.Clear();break;
            case Key.Space:bend=!bend;break;
            case Key.Left:origin.X+=pitch*2;break;
            case Key.Right:origin.X-=pitch*2;break;
            case Key.Down:origin.Y-=pitch*2;break;
            case Key.Up:origin.Y+=pitch*2;break;
            case Key.Equal:Zoom(1.2f,Canvas.GetCenter());break;
            case Key.Minus:Zoom(1/1.2f,Canvas.GetCenter());break;
            default:
                var cmd=key.Keycode switch
                {
                    Key.Key1=>"Step",Key.Key2=>"Resistor",Key.Key3=>"Capacitor",Key.Key4=>"Ground",
                    Key.Key5=>"Dot",Key.Key6 or Key.W=>"Wire",Key.Key7=>"Label",Key.Key8=>"Bus",Key.Key9=>"Block",
                    Key.A=>"A",Key.B=>"B",Key.C=>"C",Key.G=>"Ref",Key.Q=>"Select",Key.Delete=>"delete",
                    Key.R=>"rotate",Key.M=>"mirror",Key.Home=>"home",Key.Enter or Key.E=>"value",
                    Key.F5=>"run",Key.F6=>"spice",_=>""
                };
                if(cmd!="")Act(cmd);
                break;
        }
    }

    internal void HandleDrawing(InputEvent e)
    {
        QueueRedraw();
        if (e is InputEventKey {Pressed:true} key)
        {
            if(!key.Echo || key.Keycode is Key.Left or Key.Right or Key.Up or Key.Down or Key.Backspace) Shortcut(key);
            return;
        }
        if(activeEntry!=null)return;
        var p=OwnerLab.Mouse;
        if(e is InputEventMouseMotion motion)
        {
            if(panning) origin+=motion.Relative;
            if(dragging) offset=Snap(p)-Snap(press);
            if(cursorDrag) SetCursor(p);
            return;
        }
        if(e is not InputEventMouseButton b)return;
        if(b.ButtonIndex==MouseButton.Middle){panning=b.Pressed && Canvas.HasPoint(p);return;}
        if(!b.Pressed)
        {
            if(b.ButtonIndex!=MouseButton.Left)return;
            if(boxSelect)
            {
                var box=new Rect2(press,p-press).Abs();
                foreach(var (id,s) in Page.Symbols) if(box.HasPoint(Screen(s.At)))selected.Add(id);
            }
            if(dragging && offset!=default) TransformSelection(0,false,offset);
            dragging=boxSelect=cursorDrag=false;offset=default;
            return;
        }
        if (b.ButtonIndex==MouseButton.Right){Mode("Select");selected.Clear();return;}
        if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            if(Canvas.HasPoint(p))Zoom(b.ButtonIndex==MouseButton.WheelUp?1.15f:1/1.15f,p);
            return;
        }
        if (b.ButtonIndex!=MouseButton.Left)return;
        if(ScopePlot.HasPoint(p)){StartCursor(p,b.ShiftPressed);return;}
        if(!Canvas.HasPoint(p))return;
        var pin=PickPin(p);
        var at=Snap(p);
        if(tool=="Wire"){Connect(pin,at);return;}
        if(tool is "A" or "B" or "C" or "Ref")
        {
            if(pin==null){message="Click a terminal to attach the probe.";return;}
            Send(new Edit(Change.Probe,tool,Member:pin));Mode("Select");return;
        }
        if(Enum.TryParse<Shape>(tool,out var shape)){Place(shape,at);return;}
        press=p;
        var hit=PickPart(p) ?? pin?.Split('.')[0] ?? AtSegment(at).FirstOrDefault();
        if(!b.ShiftPressed && (hit==null || !selected.Contains(hit)))selected.Clear();
        if(hit==null){boxSelect=true;return;}
        if(b.ShiftPressed && selected.Contains(hit)){selected.Remove(hit);return;}
        selected.Add(hit);
        if(b.DoubleClick) EditSelected();
        else dragging=Page.Symbols.ContainsKey(hit);
    }
}
