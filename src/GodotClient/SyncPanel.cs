using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    internal SyncReview? Review {get;private set;}
    private bool toBoard,returnToSheet;
    private long reviewAt;
    private int row,finding;
    private string syncNote="";
    private bool Outdated=>reviewAt!=State.Revision;
    private SyncPlan Direction=>toBoard?Review!.ToBoard:Review!.ToDrawing;
    private int RowsPerPage=>Math.Max(1,(int)(Workspace.Dock.Size.Y-407)/74);
    private Issue[] Findings=>Direction.Conflicts.Concat(Review!.Findings).Distinct().ToArray();

    private void StartSync()
    {
        returnToSheet=Drawing;
        if(Drawing)ToggleSheet();
        StopMeasurement();DropLiveScope();
        overview=false;CancelTool();ClosePlan();
        toBoard=Page.Symbols.Count!=0;
        RefreshSync();
    }

    private void RefreshSync(string note="")
    {
        ClosePlan();
        syncNote=note;
        reviewAt=State.Revision;
        row=finding=0;
        try{Review=Synchronization.Review(Design);}
        catch(DomainError ex){EndSync(returnToSheet);Feedback(false,ex.Message);return;}
        OwnerLab.ResizeWorkspace();
        ShowSyncBoard();
    }

    private void ShowSyncBoard()
    {
        ClosePlan();
        if(toBoard && !Outdated && Direction.Board is { } proposed)
        {
            proposedAt=reviewAt;
            suggestion=new(true,Direction.Edits,[],Review!.Attempts,proposed);
            previewWiring=Continuity.Inspect(Design with {Board=proposed},Net);
            Board.Hint(Design,proposed);
        }
        QueueRedraw();
    }

    private void EndSync(bool sheet)
    {
        Review=null;
        CancelTool();ClosePlan();
        OwnerLab.ResizeWorkspace();
        if(sheet!=Drawing)ToggleSheet();
        QueueRedraw();
    }

    private void CommitSync(bool all)
    {
        if(Outdated || Direction.Steps.Length==0 || all && Direction.Conflicts.Length!=0)return;
        if(Direction.Steps.Any(s=>s.Edits.Any(e=>e.Kind==Change.Generate)))
        {
            EndSync(false);ReviewBoard();return;
        }
        var edits=all?Direction.Edits:Direction.Steps[row].Edits;
        if(!Send(edits))
        {
            syncNote=Outdated?"Project changed. Refresh before applying.":"Cannot apply separately. "+message;
            return;
        }
        if(all)
        {
            EndSync(!toBoard);
            Feedback(true,"Changes applied   ·   Undo restores this batch.");
        }
        else RefreshSync("Applied selection. Remaining steps recalculated.");
    }

    private void SyncAction(string command)
    {
        if(command=="syncClose"){EndSync(returnToSheet);return;}
        if(command=="syncRefresh"){RefreshSync();return;}
        if(Outdated)return;
        if(command.StartsWith("step/"))
        {
            row=int.Parse(command[5..]);return;
        }
        switch(command)
        {
            case "toBoard":case "toDrawing":
                toBoard=command=="toBoard";row=finding=0;syncNote="";ShowSyncBoard();break;
            case "syncNext":row=Math.Min(Direction.Steps.Length-1,(row/RowsPerPage+1)*RowsPerPage);break;
            case "syncPrev":row=Math.Max(0,(row/RowsPerPage-1)*RowsPerPage);break;
            case "syncIssue":
                var issues=Findings;
                if(issues.Length==0)break;
                var issue=issues[finding++%issues.Length];
                int match=Array.FindIndex(Direction.Steps,s=>issue.Target.Split('.')[0]==s.Target || issue.Target==s.Target);
                if(match>=0)row=match;
                else ReadDetails("Other issue · "+issue.Target,issue.Code+"   "+issue.Advice);
                break;
            case "syncOne":CommitSync(false);break;
            case "syncAll":CommitSync(true);break;
            case "syncLock" when Item!=null:
                var name=benchId!;
                var locked=Fixed;
                if(Send(new Edit(locked?Change.Unclamp:Change.Clamp,name)))
                    RefreshSync(name+(locked?" unlocked.":" locked. Its position will be kept."));
                break;
            default:BoardAction(command);break;
        }
    }

    private bool SyncInput(InputEvent e)
    {
        QueueRedraw();
        if(e is InputEventKey {Pressed:true,Echo:false} k)
        {
            if(k.Keycode==Key.Escape)EndSync(returnToSheet);
            else if(k.Keycode==Key.K)SyncAction("syncLock");
            else if(k.Keycode is Key.Up or Key.Down && Direction.Steps.Length>0)
                row=Math.Clamp(row+(k.Keycode==Key.Up?-1:1),0,Direction.Steps.Length-1);
            return true;
        }
        if(e is InputEventMouseButton {Pressed:true} b)
        {
            if(b.ButtonIndex==MouseButton.Left)
            {
                var hit=Buttons.FirstOrDefault(button=>button.Zone.HasPoint(b.Position));
                if(hit.Command!=null){SyncAction(hit.Command);return true;}
            }
            if(Workspace.Dock.HasPoint(b.Position))
            {
                if(b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && Direction.Steps.Length>0)
                    row=Math.Clamp(row+(b.ButtonIndex==MouseButton.WheelUp?-1:1),0,Direction.Steps.Length-1);
                return true;
            }
        }
        if(Outdated || e is not InputEventMouse)return true;
        // Use the regular snap, collision, drag, zoom and camera handlers.
        // Each hand edit is separate. External revisions require Refresh.
        if(!toBoard && e is InputEventMouseButton {ButtonIndex:MouseButton.Left})return true;
        var revision=State.Revision;
        HandleBoard(e);
        if(revision!=State.Revision && Desk.Status==null)RefreshSync("Hand edit saved. Remaining steps recalculated.");
        else if(pulse>0 && !valid)syncNote=message;
        return true;
    }

    private void DrawSync()
    {
        var review=Review!;
        var plan=Direction;
        var steps=plan.Steps;
        var dock=Workspace.Dock;
        float w=dock.Size.X-40,h=dock.Size.Y;
        var socket=Canvas.HasPoint(OwnerLab.Mouse)?Board.SocketAt(OwnerLab.Mouse):null;
        DrawBoardTargets(socket);
        if(!Outdated && toBoard && steps.Length>0 && plan.Board is { } board)
        {
            var id=steps[row].Target;
            var seats=steps[row].Action=="Probe"?null:board.Seats.GetValueOrDefault(id);
            var sockets=seats?.Sockets()??(board.Clips.TryGetValue(id,out var at)?[at]:Array.Empty<string>());
            foreach(string pin in sockets)
                DrawArc(Board.ProjectSocket(pin),14,0,Mathf.Tau,36,new Color(Amber),2.5f,true);
        }
        MaskCanvas();DrawBoardHints(socket);
        DrawAt(Canvas.Position);
        LabelText(8,52,Canvas.Size.X-20,Outdated?"Project changed. Refresh to review the new state.":
            toBoard?"Green shows the proposal. Drag installed parts to adjust the fit.":"Reading the installed parts and wires.",15,Outdated?Amber:Teal);
        DrawPartTips(socket);
        DrawAt(Workspace.TopLeft);
        Box(0,0,Workspace.Size.X,48,"10212a");
        Button(14,7,150,returnToSheet?"‹  Schematic":"‹  Breadboard","syncClose");
        Text(187,31,"Synchronize",20);
        LabelText(356,30,Workspace.Size.X-665,$"{Desk.Title}    /    r{reviewAt}",15,Muted);
        Text(Workspace.Size.X-255,30,Outdated?"OUTDATED PREVIEW":$"{Built.Locked.Count} LOCKED    /    {Built.Seats.Count} PLACED",14,Outdated?Amber:Teal,true);

        DrawAt(dock.Position);
        Box(0,0,dock.Size.X,h,"101f27");
        Line(0,0,0,h,"456679");
        DrawAt(dock.Position+new Vector2(20,0));
        float span=(w-10)/2;
        Button(0,17,span,"Schematic → Board","toBoard",toBoard,!Outdated,40);
        Button(span+10,17,span,"Board → Schematic","toDrawing",!toBoard,!Outdated,40);
        Text(0,95,toBoard?"Breadboard changes":"Schematic changes",21);
        int first=row/RowsPerPage*RowsPerPage,last=Math.Min(first+RowsPerPage,steps.Length);
        if(steps.Length>0)
        {
            Button(w-163,70,34,"‹","syncPrev",false,first>0,32);
            Center(w-129,92,95,$"{first+1}–{last} / {steps.Length}",14,Muted);
            Button(w-34,70,34,"›","syncNext",false,last<steps.Length,32);
        }
        for(int i=first;i<last;i++)
        {
            float y=116+74*(i-first);
            var step=steps[i];
            var rect=new Rect2(groupOffset+new Vector2(0,y),new Vector2(w,68));
            if(!Outdated)Buttons.Add((rect,"step/"+i));
            Box(0,y,w,68,i==row?"173c39":rect.HasPoint(OwnerLab.Mouse)?"203943":Face,8,i==row?"499989":Rule);
            LabelText(14,y+26,110,FitTip(step.Target,108,16),16,i==row?Teal:Ink);
            Text(14,y+50,step.Action,13,Muted);
            LabelText(134,y+25,w-149,FitTip(step.Before,(int)w-149,14),14,Muted);
            LabelText(134,y+50,w-149,FitTip("→  "+step.After,(int)w-149,15),15,Ink);
        }
        if(steps.Length==0)
        {
            Box(0,116,w,99,Face,8,Rule);
            Text(16,151,plan.Conflicts.Length!=0?"Review needed":review.Equivalent?"Electrically equivalent":"No changes needed",19,plan.Conflicts.Length!=0?Amber:Teal);
            LabelText(16,187,w-32,plan.Conflicts.Length!=0?"See the constraint below.":"The current layout will be kept.",15,Muted);
        }
        float top=h-277;
        Line(0,top,w,top);
        var issues=Findings;
        var target=steps.ElementAtOrDefault(row);
        var issue=target==null?issues.FirstOrDefault():issues.FirstOrDefault(i=>i.Target==target.Target || i.Target.Split('.')[0]==target.Target);
        string title=target!=null?target.Action+"   /   "+target.Target:issue==null?"No wiring conflicts":issue.Code+"   /   "+issue.Target;
        LabelText(0,top+32,w-136,FitTip(title,(int)w-142,16),16,issue==null || issue.Code=="EQUIVALENT"?Teal:Amber);
        if(issues.Length>0)Button(w-129,top+9,129,$"Other issues {issues.Length}","syncIssue",height:32);
        string advice=issue?.Advice??(target==null?"Review the changes before applying them.":target.Before+" → "+target.After);
        int cut=advice.Length;
        while(cut>1 && font.GetStringSize(advice[..cut],fontSize:15).X>w-4)cut--;
        if(cut<advice.Length && advice.LastIndexOf(' ',cut)>0)cut=advice.LastIndexOf(' ',cut);
        LabelText(0,top+65,w,advice[..cut],15,Muted);
        if(cut<advice.Length)LabelText(0,top+87,w,FitTip(advice[cut..].TrimStart(),(int)w-4,15),15,Muted);

        Box(0,h-172,w,54,Face,7,Rule);
        if(toBoard)
        {
            LabelText(13,h-139,w-178,Item==null?"Select a placed part to lock it.":benchId+"   ·   "+Item.First+" → "+Item.Second,15,Ink);
            Button(w-141,h-162,130,Fixed?"Unlock    K":"Lock    K","syncLock",false,Item!=null && !Outdated);
        }
        else LabelText(13,h-139,w-25,plan.ReplacesDrawing?"Requires a separate replacement preview.":"Keeps existing symbol positions where possible.",15,Ink);
        string note=Outdated?"Refresh required. No old steps can be applied.":syncNote!=""?syncNote:
            "Apply one row or commit all changes as one undo step.";
        LabelText(0,h-82,w,FitTip(note,(int)w-3,15),15,Outdated?Amber:Muted);
        Button(0,h-60,108,"Close","syncClose",height:42);
        if(Outdated)Button(w-200,h-60,200,"Refresh preview","syncRefresh",true,true,42);
        else if(steps.Any(s=>s.Edits.Any(e=>e.Kind==Change.Generate)))
            Button(w-220,h-60,220,"Review schematic…","syncAll",true,true,42);
        else
        {
            Button(w-313,h-60,161,target==null?"Apply selected":FitTip("Apply "+target.Target,151,15),"syncOne",false,steps.Length>0,42);
            Button(w-142,h-60,142,"Apply all","syncAll",true,steps.Length>0 && plan.Conflicts.Length==0,42);
        }
    }
}
