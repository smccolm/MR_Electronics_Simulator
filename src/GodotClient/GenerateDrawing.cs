using System;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    internal DrawingDraft? Draft {get;private set;}
    internal bool Reviewing=>Draft!=null || Review!=null;
    private PanelView? previewOf,miniature;
    private Control? clipping;
    private bool framedBoardSheet,confirmReplace,dragDraft;
    private int pathIndex,warningIndex,detailIndex;
    private long previewRevision;
    private string reviewError="";
    private Rect2 DraftArea=>new(Workspace.Dock.Position+new Vector2(16,90),
        Workspace.Dock.Size-new Vector2(32,476));
    private bool Obsolete=>State.Revision!=previewRevision;
    private NetPath Highlight=>Draft!.Paths[pathIndex];

    private void FrameSheet(Sheet page,Rect2 area,float maxPitch)
    {
        var points=page.Pins(Design.Library).Values.Concat(page.Symbols.Values.Select(s=>s.At)).ToArray();
        if(points.Length==0)return;
        int x=points.Min(p=>p.X),right=points.Max(p=>p.X),y=points.Min(p=>p.Y),bottom=points.Max(p=>p.Y);
        pitch=Math.Clamp(Math.Min((area.Size.X-185)/Math.Max(1,right-x),
            (area.Size.Y-92)/Math.Max(1,bottom-y)),1,maxPitch);
        origin=area.GetCenter()-new Vector2(x+right,y+bottom)*pitch/2;
    }

    private void FitDrawing()
    {
        if(Page.GeneratedVersion==null){origin=Canvas.GetCenter();pitch=23;return;}
        FrameSheet(Page,Canvas.Grow(-24),25);
        framedBoardSheet=true;
    }

    private void ReviewBoard()
    {
        try
        {
            Draft=BoardDrawing.Preview(Design);
            previewRevision=State.Revision;
            confirmReplace=dragDraft=false;
            warningIndex=detailIndex=0;
            pathIndex=Math.Max(0,Array.FindIndex(Draft.Paths,p=>p.Name=="OUT"));
            reviewError="";
            CancelTool();ClosePlan();
            OwnerLab.ResizeWorkspace();
            if(clipping==null)
            {
                clipping=new Control{ClipContents=true,MouseFilter=MouseFilterEnum.Ignore};
                miniature=new PanelView{OwnerLab=OwnerLab,previewOf=this,MouseFilter=MouseFilterEnum.Ignore};
                AddChild(clipping);
                clipping.AddChild(miniature);
            }
            miniature!.FrameSheet(Draft.Sheet,new(Vector2.Zero,DraftArea.Size),22);
            QueueRedraw();
        }
        catch(DomainError e){Feedback(false,e.Message);}
    }

    private void CloseReview()
    {
        Draft=null;
        clipping?.Hide();clipping?.QueueFree();clipping=null;miniature=null;
        OwnerLab.ResizeWorkspace();
    }

    private void CommitDrawing()
    {
        if(Obsolete || Draft?.Edit==null)return;
        if(Draft.Edit.Member=="replace" && !confirmReplace){confirmReplace=true;return;}
        if(!Send(Draft.Edit)){reviewError=message;return;}
        CloseReview();
        guided=false;selected.Clear();Mode("Select");framedBoardSheet=false;
        ToggleSheet();
        message="Schematic generated from the board   ·   Undo restores the previous drawing.";
    }

    private void ReviewCommand(string command)
    {
        var draft=Draft!;
        switch(command)
        {
            case "dismissDraft":CloseReview();break;
            case "applyDraft":CommitDrawing();break;
            case "refreshDraft":ReviewBoard();break;
            case "fitDraft":miniature!.FrameSheet(draft.Sheet,new(Vector2.Zero,DraftArea.Size),22);break;
            case "previousNet":case "nextNet":
                SelectPath((pathIndex+draft.Paths.Length+(command=="nextNet"?1:-1))%draft.Paths.Length);break;
            case "nextContact":detailIndex++;break;
            case "nextDifference":warningIndex++;break;
            default:BoardAction(command);break;
        }
        QueueRedraw();
    }

    private void SelectPath(int index)
    {
        pathIndex=index;detailIndex=0;
        var m=miniature!;
        var p=Draft!.Sheet.Pins(Design.Library)[Highlight.Anchor];
        if(!new Rect2(Vector2.Zero,DraftArea.Size).HasPoint(m.Screen(p)))
            m.origin=DraftArea.Size/2-new Vector2(p.X,p.Y)*m.pitch;
    }

    private bool ReviewInput(InputEvent e)
    {
        if(e is InputEventKey {Pressed:true,Echo:false} k)
        {
            if(k.Keycode==Key.Escape)ReviewCommand("dismissDraft");
            if(k.Keycode is Key.Left or Key.Right)ReviewCommand(k.Keycode==Key.Left?"previousNet":"nextNet");
        }
        if(e is InputEventMouseMotion motion && dragDraft)
        {
            miniature!.origin+=motion.Relative;miniature.QueueRedraw();
        }
        if(e is not InputEventMouseButton b)return true;
        if(!b.Pressed){dragDraft=false;return true;}
        if(b.ButtonIndex==MouseButton.Left)
        {
            var hit=Buttons.FirstOrDefault(p=>p.Zone.HasPoint(b.Position));
            if(hit.Command!=null){ReviewCommand(hit.Command);return true;}
        }
        if(DraftArea.HasPoint(b.Position))
        {
            var m=miniature!;
            var p=b.Position-DraftArea.Position;
            if(b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                float next=Math.Clamp(m.pitch*(b.ButtonIndex==MouseButton.WheelUp?1.2f:1/1.2f),1,55);
                m.origin=p+(m.origin-p)*next/m.pitch;m.pitch=next;m.QueueRedraw();
            }
            if(b.ButtonIndex is MouseButton.Middle or MouseButton.Left)dragDraft=true;
            if(b.ButtonIndex==MouseButton.Left)
            {
                var page=Draft!.Sheet;
                var all=page.Pins(Design.Library);
                var near=all.MinBy(pair=>m.Screen(pair.Value).DistanceTo(p));
                if(m.Screen(near.Value).DistanceTo(p)<14)
                {
                    int index=Array.FindIndex(Draft.Paths,n=>Draft.Network.Nets[n.Anchor]==Draft.Network.Nets[near.Key]);
                    if(index>=0)SelectPath(index);
                }
            }
        }
        else if(Canvas.HasPoint(b.Position) && !Obsolete)
        {
            if(b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)HandleBoard(b);
            if(b.ButtonIndex==MouseButton.Left && Board.SocketAt(b.Position) is string socket)
            {
                int index=Array.FindIndex(Draft!.Paths,path=>path.Strips.Contains(BoardMap.Get(socket).Strip));
                if(index>=0)SelectPath(index);
            }
        }
        QueueRedraw();
        return true;
    }

    private void PaintDraft()
    {
        var parent=previewOf!;
        if(parent.Draft is not { } draft)return;
        var page=draft.Sheet;
        var all=page.Pins(Design.Library);
        var nets=draft.Network.Nets;
        string focus=nets[parent.Highlight.Anchor];
        string ColorOf(string pin)=>nets[pin]==focus?Teal:nets[pin]==draft.Network.Ground?"7795aa":
            nets[pin]==draft.Network.A?Amber:"6fabb6";
        Box(0,0,Size.X,Size.Y,Paper);
        if(pitch>=8)
            for(float x=origin.X%pitch;x<Size.X;x+=pitch)
                for(float y=origin.Y%pitch;y<Size.Y;y+=pitch)Dot(x,y,1,"1f3540");
        foreach(var w in page.Links.Values)
        {
            var a=all[w.A];var b=all[w.B];
            PathLine(a,w.Corner(a,b),b,ColorOf(w.A),nets[w.A]==focus?3:2);
        }
        foreach(var (id,s) in page.Symbols)PaintSymbol(id,s);
        foreach(var (id,pos) in all)
        {
            var p=Screen(pos);
            if(nets[id]==focus)DrawArc(p,8,0,Mathf.Tau,22,new Color(Ink),1.6f,true);
            Dot(p.X,p.Y,nets[id]==focus?4:3,ColorOf(id));
        }
    }

    private void DrawBoardReview()
    {
        var draft=Draft!;
        var net=Highlight;
        var findings=draft.Changes.Concat(draft.Warnings).ToArray();
        var finding=findings.Length>0?findings[warningIndex%findings.Length]:null;
        var rail=finding?.Code=="RAIL_BREAK"?finding.Target:null;
        DrawBoardTargets(null);
        if(!Obsolete)
        {
            foreach(var hole in BoardMap.Holes)
                if(net.Strips.Contains(hole.Strip))
                    DrawArc(Board.ProjectSocket(hole.Id),6,0,Mathf.Tau,20,new Color("168474"),2,true);
            foreach(var p in net.Contacts)
            {
                var point=Board.ProjectSocket(p.Socket);
                DrawArc(point,11,0,Mathf.Tau,28,new Color("081c25"),5,true);
                DrawArc(point,10,0,Mathf.Tau,28,new Color(Teal),2.5f,true);
            }
            if(rail!=null)
            {
                foreach(int n in new[]{15,16})
                {
                    string hole=rail+n;
                    var point=Board.ProjectSocket(hole);
                    var label=point+new Vector2(n==15?-37:37,n==15?-32:32);
                    DrawLine(point,label,new Color(Amber),2,true);
                    DrawRect(new Rect2(point-new Vector2(12,12),new(24,24)),new Color(Amber),false,2);
                    Box(label.X-21,label.Y-12,42,24,Dark,5,Amber);
                    Center(label.X-21,label.Y+5,42,hole,14,Amber);
                }
            }
        }
        MaskCanvas();DrawBoardHints(null);
        DrawAt(Canvas.Position);
        Box(0,33,Math.Min(680,Canvas.Size.X),rail!=null && !Obsolete?95:72,Dark,6);
        LabelText(8,51,Canvas.Size.X-24,Obsolete?"Board changed since preview":
            $"Selected   {net.Name}    ·    Click a connected socket to trace its net",15,Teal);
        Text(8,75,"Matching net names connect without a line. VIN = input   ·   OUT = output   ·   GND = reference",14,Ink);
        Text(8,97,"N1 = a numbered net   ·   AE8 = A8 through E8   ·   PL / PR = left / right halves of the P rail",14,Muted);
        if(rail!=null && !Obsolete)
            Text(8,120,$"{rail}15 and {rail}16 are separate. Bridge the split if they should share a net.",15,Amber);
        DrawAt(Workspace.TopLeft);
        Box(0,0,Workspace.Size.X,48,"10212a");
        Button(14,7,158,"‹  Back to board","dismissDraft");
        Text(198,31,"Generate schematic",19);
        LabelText(422,30,Workspace.Size.X-725,$"{Desk.Title}   /   r{previewRevision}",15,Muted);
        Text(Workspace.Size.X-230,30,"PREVIEW   /   NO EDITS",14,Teal,true);

        var dock=Workspace.Dock;
        float w=dock.Size.X-32,h=dock.Size.Y;
        DrawAt(dock.Position);
        Box(0,0,w+32,h,"101f27");
        Line(0,0,0,h,"456679");
        DrawAt(dock.Position+new Vector2(16,0));
        Text(4,32,"From the breadboard",21);
        Button(w-72,10,72,"Fit","fitDraft",height:31);
        int count=Built.Seats.Values.Count(s=>s.Model!="jumper");
        string probes=string.Join("     ",new[]{"A","B","C","Ref"}.Select(ch=>ch+"  "+
            (draft.Paths.FirstOrDefault(p=>p.Probes.Contains(ch))?.Name??"—")));
        Text(4,66,$"{count} parts    ·    {draft.Paths.Length} nets",15,Muted);
        Text(192,66,probes,14,Teal,true);
        clipping!.Position=DraftArea.Position;
        clipping.Size=miniature!.Size=DraftArea.Size;
        miniature.QueueRedraw();
        DrawRect(new(new Vector2(-1,89),DraftArea.Size+new Vector2(2,2)),new Color(Rule),false,1);
        float y=h-368;
        Text(4,y+4,"Drag to pan    ·    Wheel to zoom    ·    Click a pin to trace",14,Muted);
        y+=20;
        Box(0,y,w,147,Face,9,Rule);
        Text(14,y+27,net.Name,18,Teal,true);
        LabelText(99,y+27,w-259,FitTip(string.Join("   +   ",net.Strips), (int)w-263,15),15,Ink);
        Button(w-143,y+7,37,"‹","previousNet",height:28);
        Center(w-106,y+26,61,$"{pathIndex+1}/{draft.Paths.Length}",14,Muted);
        Button(w-45,y+7,37,"›","nextNet",height:28);
        var details=net.Contacts.Where(p=>!p.Pin.StartsWith("wire/")).Select(p=>
            (p.Pin.StartsWith("clip/")?"Probe "+p.Pin[5..]:p.Pin)+"   ·   "+p.Socket)
            .Concat(net.Jumpers.Select(j=>j.Id+"   "+j.First+" → "+j.Second)).ToArray();
        int pages=(details.Length+5)/6;
        detailIndex%=Math.Max(1,pages);
        for(int i=0;i<6 && detailIndex*6+i<details.Length;i++)
        {
            var s=details[detailIndex*6+i];
            LabelText(14+i%2*(w/2-30),y+63+28*(i/2),w/2-44,FitTip(s,(int)(w/2-52),14),14,Ink);
        }
        if(pages>1)Button(w-77,y+101,66,"More","nextContact",height:29);
        y+=161;
        bool existing=Page.Symbols.Count!=0;
        var color=finding==null?Teal:Amber;
        string status=finding!=null?finding.Code+"   /   "+finding.Target:
            existing?"Connections match the current drawing":"All board nets mapped";
        LabelText(4,y+15,w-144,FitTip(status,(int)w-146,16),16,color);
        if(findings.Length>1)Button(w-131,y-8,131,$"Next   {warningIndex%findings.Length+1}/{findings.Length}","nextDifference",height:31);
        string advice=finding?.Advice??"Lead and probe connections verified against the drawing preview.";
        int cut=advice.Length;
        while(cut>1 && font.GetStringSize(advice[..cut],fontSize:14).X>w-14)cut--;
        LabelText(4,y+45,w-8,advice[..cut],14,Muted);
        if(cut<advice.Length)LabelText(4,y+66,w-8,FitTip(advice[cut..],(int)w-14,14),14,Muted);
        string note=Obsolete?"Project changed. Refresh to review the new board.":reviewError!=""?reviewError:
            draft.Edit==null?"Locked drawing. Unlock before replacing.":confirmReplace?"Replace all current symbols and routes? Undo restores them.":
            existing?"Your current layout stays intact until you confirm.":"Creates an editable drawing. Your board stays in place.";
        LabelText(4,h-75,w-8,FitTip(note,(int)w-10,15),15,confirmReplace || Obsolete?Amber:Ink);
        Button(0,h-56,132,"Cancel","dismissDraft",height:40);
        Button(w-238,h-56,238,Obsolete?"Refresh preview":!existing?"Create schematic":
            confirmReplace?"Confirm replacement":"Replace drawing…",Obsolete?"refreshDraft":"applyDraft",
            !confirmReplace,Obsolete || draft.Edit!=null,40);
    }
}
