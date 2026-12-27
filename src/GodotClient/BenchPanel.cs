using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private void DrawWorkspaceHeader()
    {
        DrawAt(Workspace.TopLeft);
        Box(0,0,Workspace.Size.X,76,"102029");
        if(Drawing)Button(24,21,152,"‹   Bench   ·   Tab","bench");
        else
        {
            Button(24,21,96,"‹   Back","overview",false,!EmptyBench && !overview);
            Button(128,21,153,"Schematic  ·  Tab","sheet");
        }
        if(Board.IsWorkbench)
        {
            int x=Drawing?184:289;
            Button(x,21,79,"Logic F8","logic");
            Button(x+86,21,72,"PCB F9","pcb");
            Button(x+165,21,87,"Library F10","library");
            Button(x+259,21,82,"Code F11","firmware");
            Button(x+348,21,80,"CPU F12","computer");
        }
        else Text(625,44,"REV "+State.Revision.ToString("D3"),14,Muted,true);
        DrawAt(Workspace.TopRight);
        Button(733,21,58,"Undo","undo",false,Desk.CanUndo);
        Button(798,21,58,"Redo","redo",false,Desk.CanRedo);
        Button(866,21,57,"Open","openProject",false,Desk.Persistent);
        Button(930,21,57,"Save","save",false,Desk.Persistent);
        Button(994,21,83,"Save As…","saveAs",false,Desk.Persistent);
        Button(1088,18,148,running!=null?"Stop":Drawing?"▶  Run circuit  F5":"▶  Run build  F5","run",true,true,40);
        Button(1246,18,170,"Verify ngspice   F6","spice",false,running==null,40);
    }

    private void DrawWorkbench()
    {
        // Mask off-screen leads and placement guides along with the zoomed geometry.
        string? socket=Canvas.HasPoint(OwnerLab.Mouse)?Board.SocketAt(OwnerLab.Mouse):null;
        DrawBoardTargets(socket);
        MaskCanvas();
        DrawWorkspaceHeader();
        DrawAt(Workspace.TopLeft);
        Button(24,92,86,"Top view","topView",Board.Tilt==90,true,39);
        Button(117,92,70,"Orbit","orbitView",Board.Tilt>0 && Board.Tilt<90,true,39);
        Button(194,92,60,"Flip","invert",float.IsNegative(Board.Tilt),true,39);
        Button(261,92,55,"90°","quarter",false,true,39);
        Button(323,92,93,"Contacts","explode",Board.Separation>0,true,39);
        DrawAt(Workspace.TopRight);
        bool canPlan=Page.Symbols.Count>0 && !overview;
        bool hasWiring=Built.Seats.Count>0 || Built.Clips.Count>0;
        Button(438,92,76,"Plan","blueprint",showingPlan,canPlan,39);
        Button(521,92,142,"Propose repair","proposeRepair",PreviewVisible && !showingPlan,canPlan && hasWiring,39);
        Button(670,92,99,"Fit next","nextFit",false,CanApply,39);
        Button(776,92,106,"Apply all","accept",CanApply,CanApply,39);
        Button(889,92,83,"Cancel","cancel",false,CanCancel,39);
        Button(989,92,133,"Clip A","clipA",clip=="A",true,39);
        Button(1131,92,133,"Clip B","clipB",clip=="B",true,39);
        Button(1273,92,143,"Reference","clipRef",clip=="Ref",true,39);
        DrawBoardHints(socket);
        DrawAt(Workspace.BottomLeft);
        DrawTray();
        DrawInstruments();
        DrawPartTips(socket);
        DrawEntry();
    }

    private void DrawBoardTargets(string? socket)
    {
        if(Board.Tilt>=40 && Math.Abs(Board.Yaw)<18 && Board.Separation<.1f)
        {
            Vector2 along=(Board.ProjectSocket("A2")-Board.ProjectSocket("A1"))*.82f;
            foreach(char name in BoardMap.Banks)
            foreach(bool end in new[]{false,true})
            {
                var q=Board.ProjectSocket(name+(end?"30":"1"))+(end?along:-along);
                if(Canvas.HasPoint(q))Center(q.X-8,q.Y+4,16,name.ToString(),11,"18323b");
            }
            foreach(int row in new[]{1,5,10,11,12,15,16,20,25,30})
            {
                var p=(Board.ProjectSocket("E"+row)+Board.ProjectSocket("F"+row))*.5f;
                if(Canvas.HasPoint(p)) Center(p.X-10,p.Y+4,20,row.ToString(),11,"1b3a44");
            }
        }
        void Ring(string where,string hex,float r=9)
        {
            var q=Board.ProjectSocket(where);
            // Keep the centre of the socket visible when its opening is larger than the marker.
            r*=Math.Max(1,Board.Zoom*.65f);
            if(!Canvas.Grow(r).HasPoint(q))return;
            DrawArc(q,r,0,Mathf.Tau,32,new Color(hex),2.2f,true);
        }
        if(Board.CanPick)
        {
            if(suggestion?.Preview is { } ghost && !Stale)
            {
                foreach(var (id,part) in ghost.Seats)
                {
                    if(!showingPlan && Built.Seats.GetValueOrDefault(id)==part)continue;
                    Ring(part.First,"168474");Ring(part.Second,"168474");
                }
                foreach(var (name,at) in ghost.Clips)
                    if(showingPlan || Built.Clips.GetValueOrDefault(name)!=at)Ring(at,"168474",7);
            }
            if(Item!=null)
            {
                Ring(Item.First,"b76718",11);Ring(Item.Second,"146c64",11);
                foreach(var pin in new[]{Item.First,Item.Second})
                {
                    var pos=Board.ProjectSocket(pin);
                    if(Board.Separation>.25f)DrawLine(pos,Board.ProjectStrip(pin),new Color(Teal),1.7f,true);
                }
            }
            if(firstHole!=null)
            {
                Ring(firstHole,"106f64",11);
                if(Canvas.HasPoint(OwnerLab.Mouse))DrawLine(Board.ProjectSocket(firstHole),OwnerLab.Mouse,new Color("178976"),2,true);
            }
            if((dragHole!=null || movingBody) && Item!=null)
            {
                var (a,b)=Candidate(OwnerLab.Mouse);
                if(a!=null && b!=null)
                {
                    string tint="168577";
                    try {Built.Insert(benchId!,Item with {First=a,Second=b});}
                    catch(DomainError){tint="e64f35";}
                    Ring(a,tint,12);Ring(b,tint,12);
                    DrawLine(Board.ProjectSocket(a),Board.ProjectSocket(b),new Color(tint),3,true);
                }
                else if(Canvas.HasPoint(OwnerLab.Mouse))DrawArc(OwnerLab.Mouse,12,0,Mathf.Tau,24,new Color("e04b34"),2,true);
            }
            if(socket!=null)
            {
                var strip=BoardMap.Get(socket).Strip;
                foreach(var h in BoardMap.Holes)
                    if(h.Strip==strip)Ring(h.Id,"21748d",6);
                Ring(socket,"e18c2e",10);
            }
            if(lastSnap!=null && pulse>0)Ring(lastSnap,valid?"10aa84":"e44931",11+(1-pulse/.55f)*12);
            foreach(var (name,at) in Built.Clips)
            {
                var p=Board.ProjectClip(name,at);
                if(!Canvas.Grow(-15).HasPoint(p))continue;
                Dot(p.X,p.Y,9,Dark);
                Center(p.X-9,p.Y+4,18,name=="Ref"?"R":name,11,name=="A"?Amber:name=="B"?Teal:Ink);
            }
        }
    }

    private void DrawBoardHints(string? socket)
    {
        var what=Board.Tilt==0?"EDGE ON   /   Drag down to tilt away from 0°":
            Board.Tilt<0?"UNDERSIDE   /   inspection only":
            !Board.CanPick?"BELOW DECK   /   Drag down to reveal sockets":
            socket==null?"420 sockets    ·    2.54 mm pitch    ·    Rails split at 15 / 16":
            socket+"   /   "+BoardMap.Get(socket).Strip+"   /   "+(Built.Occupant(socket)??"empty");
        if(socket!=null && showingPlan && suggestion?.Preview is { } plan)
        {
            if(plan.Occupant(socket) is string part)what+="   ·   Plan   "+part;
            foreach(var (name,at) in plan.Clips)
                if(at==socket)what+="   ·   Plan   "+name;
        }
        DrawAt(Workspace.TopLeft);
        Box(24,147,467,28,"102029",5);
        LabelText(36,167,440,what,14,Muted);
        DrawAt(Workspace.TopRight);
        Button(594,147,82,"Side   ·   V","sideView",Board.Tilt==0,height:28);
        Button(684,147,82,"Fit   ·   0","fitBoard",height:28);
        Box(774,147,198,28,"102029",5);
        string tilt=Board.Tilt==0?"0":Board.Tilt.ToString("0.#");
        Text(788,167,$"{Board.Zoom*100:0}%  ·  {tilt}° tilt",14,Muted,true);
    }

    private void DrawTray()
    {
        Box(24,668,Canvas.Size.X,208,Face,12,Rule);
        if(overview)
        {
            Text(46,704,"EXERCISE",14,Teal,true);
            LabelText(46,742,Canvas.Size.X-44,Desk.Title,23,Ink);
            Text(46,772,"Your drawing and wiring are unchanged. Resume to continue placing parts.",16,Muted);
            Button(46,800,208,"Resume exercise","resume",true,true,48);
            Button(268,800,211,"Open schematic","sheet",false,true,48);
            return;
        }
        if(EmptyBench)
        {
            Text(46,704,"START HERE     /     LAB A",14,Teal,true);
            Text(46,742,"Build a loaded RC circuit",23);
            LabelText(46,772,Canvas.Size.X-44,message!=""?message:"Predict the output, place the parts and test a misplaced jumper.",16,message!=""?Amber:Muted);
            Button(46,800,208,"Start Lab A","lab",true,true,48);
            Button(268,800,211,"Draw from scratch","sheet",false,true,48);
            return;
        }
        var stock=Stock();
        shelf=Math.Min(shelf,Math.Max(0,(stock.Length-1)/7));
        Text(45,698,"PARTS",14,Teal,true);
        int x=116;
        foreach(string id in stock.Skip(shelf*7).Take(7))
        {
            var caption=(Built.Locked.Contains(id)?"▣ ":"")+id;
            Button(x,679,83,caption,"part:"+id,benchId==id,true,32);
            if(Built.Seats.ContainsKey(id))Line(x+23,710,x+60,710,Teal,2);
            x+=89;
        }
        DrawAt(Workspace.BottomRight);
        if(stock.Length>7)Button(743,679,73,"More","shelf",false,true,32);
        Button(824,679,127,"+ Jumper","jumper",false,true,32);
        if(PreviewVisible)Button(824,731,127,"Hide preview","hidePreview",height:32);
        DrawAt(Workspace.BottomLeft);
        Line(45,723,951+Workspace.Offset.X*2,723);
        string detail;
        if(benchId==null)
        {
            bool fresh=Built.Seats.Count==0;
            Text(45,754,showingPlan?"Blueprint":PreviewVisible?"Repair preview":fresh?"Place parts on the board":"Inspect the wiring",20);
            if(CanApply)
            {
                var next=suggestion!.Edits[0];
                string action=next.Kind switch {
                    Change.Unseat=>"Remove "+next.Target,
                    Change.Clip=>$"Clip {next.Target} to {next.First}",
                    _=>$"{next.Target}   {next.First}   {next.Second}"};
                detail=$"Next   {action}     ·     Fit next or Apply all";
            }
            else if(showingPlan)detail=suggestion!.Complete?"Wiring matches the drawing. Green rings mark the planned sockets.":
                suggestion.Constraints[0].Advice;
            else detail=fresh?"Select a part and click two sockets, or choose Plan to see the blueprint.":
                Built.Seats.TryGetValue("J1",out var link) && link is {Model:"jumper",First:"B10",Second:"C12"}?
                "Select a part to inspect or lock it. Drag J1 from B10 to B11 to try the fault.":
                "Select a part to inspect or lock it. Hover over a socket to see its strip.";
        }
        else
        {
            string value=Page.Symbols.TryGetValue(benchId,out var symbol) && Placement.Model(symbol.Shape)!=null ? Rating(symbol) : "Jumper";
            LabelText(45,755,694,benchId+"    /    "+value+(Fixed?"    ·    Locked":""),19,Ink);
            detail=placing?$"Choose lead {(firstHole==null?1:2)} for {benchId}   ·   Esc cancels":
                Item==null?"Not seated":$"1  {Item.First}       2  {Item.Second}       {BoardMap.Get(Item.First).Distance(BoardMap.Get(Item.Second))*2.54:0.00} mm span";
            if(showingPlan && suggestion?.Preview?.Seats.GetValueOrDefault(benchId) is { } target)
                detail+=$"     ·     Plan   {target.First}   {target.Second}";
        }
        if(message!="")detail=message;
        LabelText(45,784,Canvas.Size.X-42,detail,16,suggestion is {Complete:false} || pulse>0 && !valid?Amber:message!=""?Teal:Muted);
        var present=Item!=null;
        bool edit=present && !Fixed;
        Button(45,810,108,"Rotate","rotatePart",false,edit,40);
        Button(161,810,110,"Reverse","reverse",false,edit,40);
        Button(279,810,108,"Reroute","again",false,edit,40);
        Button(395,810,108,Fixed?"Unlock":"Lock","fix",Fixed,present,40);
        Button(511,810,110,"Remove","unseat",false,edit,40);
        DrawAt(Workspace.BottomRight);
        Button(653,810,155,"Save exercise","keep",false,true,40);
        Button(816,810,135,"Restore","restore",false,Design.ExerciseCopy!=null,40);
    }

    private void DrawDifference()
    {
        if(Page.Symbols.Count==0 && Built.Seats.Count==0)
        {
            Text(1009,805,"Your physical build starts here.",17,Teal);
            Text(1009,833,"Each group of five sockets shares a strip.",14,Muted);
            Text(1009,856,"The center gap separates the two banks.",14,Muted);
            return;
        }
        var problems=Report.Actual.Issues.Concat(Report.Differences).ToArray();
        if(issueIndex>=problems.Length)issueIndex=0;
        var issue=problems.ElementAtOrDefault(issueIndex);
        string color=issue==null?Teal:Amber;
        Dot(1015,795,4,color);
        LabelText(1029,801,361,issue==null?"Wiring matches the drawing":issue.Code+"   /   "+issue.Target,16,color);
        string match=Report.EquivalentNets!=null?"Electrically equivalent. Values and probes agree.":
            "All component pins and probe nets agree.";
        LabelText(1009,829,383,issue?.Advice??match,14,Muted);
        int count=Report.Differences.Length,blocked=Report.Actual.Issues.Length;
        string summary=count+(count==1?" difference":" differences")+"   ·   "+blocked+(blocked==1?" run blocker":" run blockers");
        LabelText(1009,855,problems.Length>1?264:381,issue==null?"Use F5 to measure the occupied contacts.":summary,14,Muted);
        if(problems.Length>1)Button(1277,834,119,$"Next  {issueIndex+1}/{problems.Length}","nextIssue",false,true,30);
    }
}
