using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class PanelView
{
    private Edit ClipEdit(string id,string? at=null)=>Linked?
        new(Change.Assembly,"boards",Assembly:new("tap",id,at==null?null:Design.Boards!.Active+"/#"+at)):
        new(Change.Clip,id,First:at);
    private Placement Built=>LinkedCircuit.Visible(Design);
    private Inspection Report=>Desk.View.Assembly!;
    private string? benchId,firstHole,clip,dragHole,dragClip;
    private string? lastSnap;
    private Vector2 dragPoint;
    private bool panTool;
    private bool boardPanning,orbiting,movingBody,placing;
    private float pulse;
    private bool valid;
    private int shelf,issueIndex;
    private Proposal? suggestion;
    private Inspection? previewWiring;
    private bool showingPlan;
    private long proposedAt;
    private bool overview;
    private bool EmptyBench=>Page.Symbols.Count==0 && Built.Seats.Count==0;
    private bool PreviewVisible=>suggestion!=null && !Stale;
    private bool CanApply=>PreviewVisible && suggestion!.Edits.Length>0 && !overview;
    private bool CanCancel=>benchId!=null || clip!=null || dragClip!=null || orbiting || boardPanning || cursorDrag;
    private bool Stale=>suggestion!=null && proposedAt!=State.Revision;
    private Seat? Item=>benchId==null?null:Built.Seats.GetValueOrDefault(benchId);
    private bool Fixed=>benchId!=null && Built.Locked.Contains(benchId);

    private string[] Stock()=>Page.Symbols.Where(p=>Placement.Model(p.Value.Shape)!=null).Select(p=>p.Key)
        .Concat(Built.Seats.Keys).Distinct().Order(StringComparer.Ordinal).ToArray();

    internal void Pulse(double delta)
    {
        if(pulse<=0)return;
        pulse-=(float)delta;
        if(Physical)QueueRedraw();
    }

    private void Feedback(bool ok,string detail,string? socket=null)
    {
        valid=ok;message=detail;lastSnap=socket;pulse=.55f;
    }

    private void CancelBoardDrag()
    {
        boardPanning=orbiting=movingBody=placing=cursorDrag=false;
        if(firstHole!=null)Board.ShowDraft(null);
        firstHole=clip=dragHole=dragClip=null;
        mounting=null;pendingModel=null;repeatingWire=false;
    }

    private void CancelTool()
    {
        CancelBoardDrag();
        benchId=lastSnap=null;
        paintSelection.Clear();
        pulse=0;
        message="";
    }

    // Early Lab A saves contain only the drawing. Recreate the preview from
    // that exact exercise without adding placements or a journal entry.
    internal bool ResumeUnplacedLab()
    {
        if(!Board.IsWorkbench || Built.Seats.Count!=0 || Built.Clips.Count!=0 || Page.Symbols.Count==0)
            return false;
        var example=Exercise.LoadedRc().Aggregate(Sheet.Empty,(sheet,edit)=>sheet.Apply(edit,Design.Library));
        if(!Page.Symbols.SequenceEqual(example.Symbols) || !Page.Links.SequenceEqual(example.Links) ||
           Page.ChannelA!=example.ChannelA || Page.ChannelB!=example.ChannelB || Page.ChannelC!=example.ChannelC || Page.Reference!=example.Reference)
            return false;
        ShowPreview(blueprint:true);
        return true;
    }

    internal void SyncBoard()
    {
        if(visibleBoard!=(Design.Boards?.Active??"Main"))
        {
            visibleBoard=Design.Boards?.Active??"Main";
            CancelTool();ClosePlan();Mode("Select");selected.Clear();overview=false;
            framedBoardSheet=false;DropLiveScope();trace=otherTrace=null;comparison=null;
        }
        CancelBoardDrag();
        issueIndex=0;
        paintSelection.RemoveWhere(id=>Built.Locked.Contains(id) || Built.Seats.GetValueOrDefault(id)?.Model!="jumper");
        if(EmptyBench){overview=false;ClosePlan();}
        else if(Stale)
        {
            // The drawing stays available as the learner builds. A repair,
            // however, only applies to the wiring it was requested for.
            if(showingPlan)RefreshPreview(blueprint:true,automatic:true);
            else ClosePlan();
        }
        if(benchId!=null && Item==null && !Page.Symbols.ContainsKey(benchId))benchId=null;
        if(Desk.Status=="External edit")message="External change · File → Project Properties for details.";
    }

    private Vector3? SelectedPoint()
    {
        if(clip!=null)return Built.Clips.TryGetValue(clip,out var socket)?Breadboard.ClipTop(clip,socket):null;
        if(Item is { } seat)return Board.Center(seat);
        if(benchId!=null && PreviewVisible && suggestion?.Preview?.Seats.GetValueOrDefault(benchId) is { } plan)
            return Board.Center(plan,preview:true);
        if(paintSelection.Count==1 && Built.Seats.GetValueOrDefault(paintSelection.Single()) is { } wire)
            return Board.Center(wire);
        return null;
    }

    private void Camera(BenchView view,bool save=true,Vector3? pivot=null)
    {
        Board.Frame(view,pivot);
        if(!save)return;
        Desk.Orient(Board.Orientation);
        if(Desk.Status!=null)Feedback(false,Desk.Status);
    }

    private void ShowPreview(bool blueprint)
    {
        overview=false;
        CancelTool();
        RefreshPreview(blueprint);
    }

    private void RefreshPreview(bool blueprint,bool automatic=false)
    {
        var proposal=blueprint?Planner.Blueprint(Design):Planner.Propose(Design);
        showingPlan=blueprint && proposal.Preview!=null;
        suggestion=showingPlan || proposal.Edits.Length>0 ? proposal : null;
        proposedAt=State.Revision;
        previewWiring=suggestion?.Preview is { } board ? Continuity.Inspect(Design with {Board=board},Net) : null;
        Board.Hint(Design,suggestion?.Preview);
        if(suggestion!=null || automatic)return;
        if(!proposal.Complete)
        {
            var e=proposal.Constraints[0];
            Feedback(false,e.Code+"  /  "+e.Target+"  ·  "+e.Advice);
        }
        else Feedback(true,"All contacts match the drawing.");
    }

    private void ClosePlan()
    {
        showingPlan=false;suggestion=null;previewWiring=null;Board.Hint(Design,null);
    }

    private void Accept(bool one)
    {
        if(!CanApply)return;
        bool blueprint=showingPlan;
        var edits=suggestion!.Edits;
        // Inspector.Send submits the displayed revision even if a pipe edit
        // reaches the owner after the check above. No implicit rebasing.
        if(Send(one?[edits[0]]:edits))
        {
            if(one)
            {
                // SyncBoard already advanced the blueprint after the edit.
                if(!blueprint)ShowPreview(blueprint:false);
            }
            else
            {
                ClosePlan();
                Feedback(true,blueprint?"Placement applied as one undo step.":"Repair applied as one undo step.");
            }
        }
    }

    private void SelectItem(string id,bool reroute=false)
    {
        overview=false;
        CancelBoardDrag();
        paintSelection.Clear();
        benchId=id;message="";
        if(Item?.Supply!=null)supplyId=id;
        placing=Item==null || reroute;
        if(!placing && Item?.Model=="jumper" && !Fixed)paintSelection.Add(id);
        if(reroute && Item?.Stock() is { } entry)
        {
            mounting=selectedPart=entry;partTurns=Item.Package!.Turns;partFilter=entry.Number;stockCategory="";stockPage=0;
        }
        if(Fixed && reroute){placing=false;mounting=null;Feedback(false,id+" is locked.");}
    }

    private void SetSeat(string id,string a,string b)
    {
        bool repeat=repeatingWire;
        var cmd=Built.Seats.GetValueOrDefault(id)?.Value!=null || Placement.Model(Page,id)!=null?Change.Fit:Change.Jumper;
        var e=pendingModel=="supply"?new Edit(Change.AddSupply,id,First:a,Second:b,Supply:draftSupply):pendingModel!=null
            ? new Edit(Change.AddPart,id,pendingValue,LocalPart!.Unit,Member:pendingModel,First:a,Second:b)
            : new Edit(cmd,id,First:a,Second:b,Color:repeat?Dock.WireColor:null);
        try {Placement.Apply(Design,e);}
        catch(DomainError ex){Feedback(false,ex.Code+"  /  "+ex.Message,b);return;}
        if(Send(e))
        {
            if(repeat)NewJumper();
            else benchId=id;
            if(e.Kind==Change.AddSupply){supplyId=id;draftSupply=new();}
            Feedback(true,$"{id}   ·   {a} → {b}   /   seated",b);
        }
    }

    private void NewJumper()
    {
        int n=1;
        while(Built.Seats.ContainsKey("J"+n) || Placement.Model(Page,"J"+n)!=null)n++;
        if(!Dock.Hidden)Dock.Tab="Jumpers";
        SelectItem("J"+n);
        repeatingWire=true;
    }

    private void SnapClip(string name,string at)
    {
        if(Send(ClipEdit(name,at)))Feedback(true,name+" clipped to "+at,at);
    }

    private void PickManual(string? socket)
    {
        if(socket==null){Feedback(false,"Near miss   ·   Click the center of a socket.");return;}
        if(clip!=null){SnapClip(clip,socket);return;}
        if(benchId==null)return;
        if(mounting is {Rigid:true}){PlaceStock(mounting,socket,partTurns);return;}
        var occupant=Built.Occupant(socket);
        if(occupant!=null && occupant!=benchId){Feedback(false,"Occupied by "+occupant,socket);return;}
        if(firstHole==null){firstHole=socket;Feedback(true,"Lead 1   /   "+socket+"     ·     Choose lead 2.",socket);return;}
        if(mounting!=null){PlaceStock(mounting,firstHole,partTurns,socket);return;}
        SetSeat(benchId,firstHole,socket);
    }

    private void BoardAction(string command)
    {
        var cam=Board.Orientation;
        var item=Item;
        if(command.StartsWith("part:")){SelectItem(command[5..]);return;}
        switch(command)
        {
            case "overview":CancelTool();overview=true;break;
            case "resume":
                overview=false;
                if(!PreviewVisible)ResumeUnplacedLab();
                break;
            case "sheet":ToggleSheet();break;
            case "rack":ToggleStation();break;
            case "logic":ToggleLogic();break;
            case "pcb":TogglePcb();break;
            case "library":ToggleLibrary();break;
            case "computer":ToggleComputer();break;
            case "firmware":ToggleFirmware();break;
            case "nextIssue":issueIndex++;break;
            case "issueDetails":
                if(Report.Actual.Issues.Concat(Report.Actual.ProbeIssues).Concat(Report.Differences).ElementAtOrDefault(issueIndex) is { } fault)
                    ReadDetails("Wiring comparison",ExplainIssue(fault));
                break;
            case "locate":
                var issue=Report.Actual.Issues.Concat(Report.Actual.ProbeIssues).Concat(Report.Differences).ElementAtOrDefault(issueIndex);
                var id=issue?.Target.Split('.')[0];
                if(id!=null && Built.Seats.ContainsKey(id)){SelectItem(id);Camera(Board.Fit());}
                if(issue!=null)Feedback(false,issue.Target+" · "+issue.Advice);
                break;
            case "focusSelection":
                if(SelectedPoint() is Vector3 point)Camera(cam,pivot:point);
                else Feedback(false,"Select a part or jumper on the board to focus.");
                break;
            case "zoomIn":case "zoomOut":Camera(Board.ZoomAt(Canvas.GetCenter(),command=="zoomIn"?1.2f:1/1.2f),pivot:Board.OrbitPoint);break;
            case "panTool":panTool=!panTool;break;
            case "lab":
                if(Page.Symbols.Count==0 && Send(Exercise.LoadedRc()))ShowPreview(blueprint:true);
                break;
            case "blueprint":
                if(showingPlan)ClosePlan();
                else if(placing || clip!=null)RefreshPreview(blueprint:true);
                else ShowPreview(blueprint:true);
                break;
            case "proposeRepair":ShowPreview(blueprint:false);break;
            case "hidePreview":ClosePlan();break;
            case "nextFit":Accept(true);break;
            case "accept":Accept(false);break;
            case "cancel" when CanCancel:CancelTool();break;
            case "topView":Camera(cam with {Tilt=90,Yaw=StationBoard?-90:0,Separation=0,PanX=0,PanY=0,Zoom=1});break;
            case "sideView":Camera(new BenchView(cam.Yaw,0,cam.Separation));break;
            case "orbitView":Camera(Board.InitialView);break;
            case "fitBoard":Camera(Board.Fit());break;
            case "invert":Camera(cam with {Tilt=-cam.Tilt},pivot:Board.OrbitPoint);break;
            case "quarter":Camera(cam with {Yaw=cam.Yaw+90},pivot:Board.OrbitPoint);break;
            case "explode":Camera(cam with {Tilt=cam.Separation>0?56:32,Separation=cam.Separation>0?0:1},pivot:Board.OrbitPoint);break;
            case "clipA":case "clipB":case "clipC":case "clipRef":overview=false;CancelTool();clip=command[4..];message="Click a socket for "+clip+"   ·   Delete detaches the clip";break;
            case "jumper":NewJumper();break;
            case "again" when benchId!=null:SelectItem(benchId,true);break;
            case "rotatePart" when mounting!=null:PartsCommand("turnStock");break;
            case "rotatePart" or "reverse" when item?.Stock() is { } part:
                int turns=item.Package!.Turns;
                if(part.Rigid)
                    PlaceStock(part,item.Sockets()[part.Model is "switch" or "scr"?part.Pins.Length-1:part.Pins.Length/2],(turns+2)%4);
                else if(command=="reverse")PlaceStock(part,item.Second,(turns+2)%4,item.First);
                else if(BoardMap.Rotate(item.First,item.Second) is string rotated)
                    PlaceStock(part,item.First,NextOrientation(part,turns),rotated);
                else Feedback(false,"No socket after rotation. Choose Reroute.");
                break;
            case "reverse" when item!=null:SetSeat(benchId!,item.Second,item.First);break;
            case "rotatePart" when item!=null:
                var tip=BoardMap.Rotate(item.First,item.Second);
                if(tip==null)Feedback(false,"Rotation ends outside a socket. Choose Reroute.");
                else SetSeat(benchId!,item.First,tip);
                break;
            case "unseat" when item!=null:Send(new Edit(Change.Unseat,benchId!));break;
            case "fix" when item!=null:Send(new Edit(Fixed?Change.Unclamp:Change.Clamp,benchId!));break;
            case "keep":if(Send(new Edit(Change.KeepBuild,"lesson"))) Feedback(true,"Exercise saved   ·   Learn → Restore in "+Desk.Title);break;
            case "restore":
                ClosePlan();
                if(Send(new Edit(Change.RecallBuild,"lesson")))Feedback(true,"Saved exercise restored. Undo returns to the previous board.");
                break;
            case "openProject":case "saveAs":
            case "undo":case "redo":case "save":case "record":case "recall":
            case "time":case "volts":case "gate":case "run":case "spice":Act(command);break;
        }
    }

    private void Down(Vector2 p)
    {
        dragPoint=p;
        string? hole=Board.SocketAt(p);
        if(Board.CanPick)
        {
            if(placing || clip!=null){PickManual(hole);return;}
            if(hole!=null && Built.Occupant(hole) is string id)
            {SelectItem(id);if(Item?.Stock()?.Rigid==true)movingBody=true;else dragHole=hole;return;}
            foreach(var (name,socket) in Built.Clips)
                if(Board.ProjectClip(name,socket).DistanceTo(p)<10)
                {overview=false;CancelBoardDrag();dragClip=name;return;}
            if(Board.PartsAt(p).Built is {Probe:false} hit)
            {SelectItem(hit.Id);movingBody=true;return;}
            foreach(var (key,seat) in Built.Seats)
                if(Board.ProjectBody(seat).DistanceTo(p)<20)
                {SelectItem(key);movingBody=true;return;}
        }
        orbiting=true;
    }

    private (string? A,string? B) Candidate(Vector2 p)
    {
        if(Item==null)return (null,null);
        if(movingBody)
        {
            var tip=Board.MoveBody(Item,dragPoint,p);
            if(tip==null)return (null,null);
            var a=BoardMap.Get(Item.First);var b=BoardMap.Get(tip);
            return (tip,BoardMap.Shift(Item.Second,b.X-a.X,b.Z2-a.Z2));
        }
        var end=Board.SocketAt(p);
        return dragHole==Item.First ? (end,Item.Second):(Item.First,end);
    }

    private void Up(Vector2 p)
    {
        cursorDrag=false;
        if(orbiting)
        {
            orbiting=false;
            if(p.DistanceTo(dragPoint)<3) {benchId=null;message="";}
            else Camera(Board.Orientation,pivot:Board.OrbitPoint);
            return;
        }
        if(dragClip!=null)
        {
            if(Board.SocketAt(p) is string socket) SnapClip(dragClip,socket);
            else Feedback(false,"Near miss   ·   Probe unchanged.");
            dragClip=null;return;
        }
        if(!movingBody && dragHole==null)return;
        if(p.DistanceTo(dragPoint)>4 && benchId!=null)
        {
            var (a,b)=Candidate(p);
            if(a==null || b==null)Feedback(false,"Near miss   ·   Leads returned to their original sockets.");
            else if(Item?.Stock() is { } stock)PlaceStock(stock,a,Item.Package!.Turns,stock.Rigid?null:b);
            else SetSeat(benchId,a,b);
        }
        movingBody=false;dragHole=null;
    }

    internal void HandleBoard(InputEvent e)
    {
        QueueRedraw();
        var p=OwnerLab.Mouse;
        if(e is InputEventKey {Pressed:true,Echo:false} k)
        {
            if(EditingField){Type(k);return;}
            if(k.Keycode is Key.Left or Key.Right or Key.Up or Key.Down)
            {
                var view=Board.Orientation;
                int step=k.ShiftPressed?4:32;
                Camera(view with {PanX=view.PanX+(k.Keycode==Key.Left?-step:k.Keycode==Key.Right?step:0),
                    PanY=view.PanY+(k.Keycode==Key.Up?-step:k.Keycode==Key.Down?step:0)});
                return;
            }
            if(k.Keycode==Key.Escape && panTool){panTool=false;return;}
            if(k.Keycode==Key.E && Item?.Supply!=null && !Fixed){PowerAction("ps/volts");return;}
            if(k.Keycode==Key.E && LocalPart!=null && !Fixed){FreeBuildAction("boardValue");return;}
            if(clip!=null && k.Keycode==Key.Delete)
            {
                var channel=clip;
                CancelBoardDrag();
                if(Built.Clips.ContainsKey(channel) && Send(ClipEdit(channel)))
                    Feedback(true,"Detached "+channel);
                return;
            }
            if(k.CtrlPressed && (k.Keycode==Key.O || k.Keycode==Key.S && k.ShiftPressed))
            {ShowProjects(k.Keycode==Key.S);return;}
            BoardAction(k.Keycode switch
            {
                Key.Escape=>"cancel",Key.F5=>"run",Key.F6=>"spice",Key.Home=>"orbitView",
                Key.P=>"topView",Key.V when !k.CtrlPressed=>"sideView",Key.L=>"explode",
                Key.F when !k.CtrlPressed && !k.AltPressed && !k.MetaPressed=>k.ShiftPressed?"invert":"focusSelection",
                Key.R=>"rotatePart",Key.T=>"quarter",Key.Key0=>"fitBoard",
                Key.Z when k.CtrlPressed=>k.ShiftPressed?"redo":"undo",Key.Y when k.CtrlPressed=>"redo",Key.Delete=>"unseat",Key.K=>"fix",
                Key.W=>"jumper",Key.A=>"clipA",Key.B=>"clipB",Key.C when !k.CtrlPressed=>"clipC",Key.G=>"clipRef",Key.S when k.CtrlPressed=>"save",_=>""
            });
            return;
        }
        if(EditingField)return;
        if(e is InputEventMouseMotion motion)
        {
            if(boardPanning)
            {
                var cam=Board.Orientation;
                Camera(cam with {PanX=cam.PanX+motion.Relative.X,PanY=cam.PanY+motion.Relative.Y},false);
                return;
            }
            if(cursorDrag)SetCursor(p);
            if(orbiting)
            {
                var v=Board.Orientation;
                // Stop at the horizon. CopySign lets a new drag leave zero on
                // the same side of the board, including the flipped underside.
                float angle=Math.Clamp(Math.Abs(v.Tilt)+motion.Relative.Y*.35f,0,90);
                Camera(v with {Yaw=v.Yaw-motion.Relative.X*.4f,Tilt=MathF.CopySign(angle,v.Tilt)},false,Board.OrbitPoint);
            }
            return;
        }
        if(e is not InputEventMouseButton b)return;
        if(b.ButtonIndex==MouseButton.Middle || b.ButtonIndex==MouseButton.Left && (panTool || boardPanning || Input.IsKeyPressed(Key.Space)))
        {
            if(!b.Pressed && boardPanning)Camera(Board.Orientation);
            boardPanning=b.Pressed && Canvas.HasPoint(p);
            return;
        }
        if(b.ButtonIndex==MouseButton.Right && b.Pressed){BoardAction("cancel");return;}
        if(b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            if(Canvas.HasPoint(p) && b.Pressed)
            {
                float step=b.ShiftPressed?1.05f:1.2f;
                float ticks=b.Factor>0?b.Factor:1;
                var view=Board.ZoomAt(p,Mathf.Pow(step,b.ButtonIndex==MouseButton.WheelUp?ticks:-ticks));
                if(view.Zoom!=Board.Zoom)Camera(view);
            }
            return;
        }
        if(b.ButtonIndex!=MouseButton.Left)return;
        if(!b.Pressed){Up(p);return;}
        if(ScopePlot.HasPoint(p)){StartCursor(p,b.ShiftPressed);return;}
        if(Canvas.HasPoint(p))Down(p);
    }
}
