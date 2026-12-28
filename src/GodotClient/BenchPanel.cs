using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private void DrawWorkbench()
    {
        string? socket=Canvas.HasPoint(OwnerLab.Mouse)?Board.SocketAt(OwnerLab.Mouse):null;
        if(socket==null || !Board.CanPick)Board.ShowDraft(null);
        DrawBoardTargets(socket);
        MaskCanvas();
        DrawBoardHints(socket);
        DrawBenchTools();
        DrawPartTips(socket);
    }

    private bool StationBoard=>Built.Breadboard==BreadboardType.Jameco3220;
    private bool ExampleResistor=>!StationBoard && placing && pendingModel=="resistor" && firstHole is null or "A3" &&
        Built.Seats.Count==0 && Page.Symbols.Count==0;
    private void DrawBoardTargets(string? socket)
    {
        if(!StationBoard && Board.Tilt>=40 && Math.Abs(Board.Yaw)<18 && Board.Separation<.1f)
        {
            // Printing on the board should disappear under raised packages.
            var covers=Built.Seats.Values.Where(seat=>seat.Stock()?.AcrossGap==true).Select(Board.PackageBounds).ToArray();
            bool Covered(Vector2 at)=>covers.Any(box=>box.HasPoint(at));
            Vector2 along=(Board.ProjectSocket("A2")-Board.ProjectSocket("A1"))*.82f;
            foreach(char name in BoardMap.Banks)
            foreach(bool end in new[]{false,true})
            {
                var q=Board.ProjectSocket(name+(end?"30":"1"))+(end?along:-along);
                if(Canvas.HasPoint(q) && !Covered(q))Center(q.X-8,q.Y+4,16,name.ToString(),11,"18323b");
            }
            foreach(int row in new[]{1,5,10,11,12,15,16,20,25,30})
            {
                var p=(Board.ProjectSocket("E"+row)+Board.ProjectSocket("F"+row))*.5f;
                if(Canvas.HasPoint(p) && !Covered(p)) Center(p.X-10,p.Y+4,20,row.ToString(),11,"1b3a44");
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
            if(ExampleResistor)
            {
                foreach(string address in firstHole==null?new[]{"A3","A8"}:new[]{"A8"})
                {
                    var p=Board.ProjectSocket(address);
                    if(!Canvas.Grow(-36).HasPoint(p))continue;
                    Ring(address,"075249",9);
                    var tag=p+(address=="A3"?new Vector2(-18,-36):new Vector2(-18,14));
                    Box(tag.X,tag.Y,36,21,"10483f",5);
                    Center(tag.X,tag.Y+16,36,address,14,"ffffff");
                }
            }
            if(suggestion?.Preview is { } ghost && !Stale)
            {
                foreach(var (id,part) in ghost.Seats)
                {
                    if(!showingPlan && Built.Seats.GetValueOrDefault(id)==part)continue;
                    foreach(var hole in part.Sockets())Ring(hole,"168474");
                }
                foreach(var (name,at) in ghost.Clips)
                    if(showingPlan || Built.Clips.GetValueOrDefault(name)!=at)Ring(at,"168474",7);
            }
            if(Item!=null)
            {
                Ring(Item.First,"b76718",11);Ring(Item.Second,"146c64",11);
                foreach(var pin in Item.Sockets())
                {
                    if(Item.Package!=null)Ring(pin,pin==Item.First?"b76718":"146c64",8);
                    var pos=Board.ProjectSocket(pin);
                    if(Board.Separation>.25f)DrawLine(pos,Board.ProjectStrip(pin),new Color(Teal),1.7f,true);
                }
            }
            void MarkOne(string hole)
        {
            var p=Board.ProjectSocket(hole)+new Vector2(0,-19);
            Dot(p.X,p.Y,11,Dark);Dot(p.X,p.Y,9,Amber);
            Center(p.X-10,p.Y+5,20,"1",14,Dark);
        }
        if(mounting!=null && socket!=null && (mounting.Rigid || firstHole!=null))
            {
                string[] pins=[socket];string color="e04b34";
                try
                {
                    var seat=mounting.Place(firstHole??socket,partTurns,second:firstHole==null?null:socket);
                    pins=seat.Sockets();Built.Insert(benchId!,seat);
                    if(firstHole!=null)Board.ShowDraft(seat);
                    color="108274";
                }
                catch(DomainError){Board.ShowDraft(null);}
                foreach(var pin in pins)Ring(pin,color,11);
            if(firstHole==null)MarkOne(socket);
            }
            if(firstHole!=null)
            {
                Ring(firstHole,"106f64",11);
                if(Canvas.HasPoint(OwnerLab.Mouse))
                {
                    if(repeatingWire || Item?.Model=="jumper")
                    {
                        var color=repeatingWire?Dock.WireColor:Item?.Color??Seat.Orange;
                        var points=socket!=null && socket!=firstHole
                            ?Board.ProjectWire(firstHole,socket):new[]{Board.ProjectSocket(firstHole),OwnerLab.Mouse};
                        DrawPolyline(points,new Color("516671"),7,true);
                        DrawPolyline(points,new Color(color),4,true);
                    }
                    else DrawLine(Board.ProjectSocket(firstHole),OwnerLab.Mouse,new Color("178976"),2,true);
                }
            }
            if(firstHole!=null)MarkOne(firstHole);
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
                foreach(var h in Built.Layout.Points)
                    if(h.Strip==strip)Ring(h.Id,"21748d",6);
                Ring(socket,"e18c2e",10);
            }
            if(lastSnap!=null && pulse>0)Ring(lastSnap,valid?"10aa84":"e44931",11+(1-pulse/.55f)*12);
            foreach(var (name,at) in Built.Clips)
            {
                var p=Board.ProjectClip(name,at);
                if(!Canvas.Grow(-15).HasPoint(p))continue;
                Dot(p.X,p.Y,9,Dark);
                Center(p.X-9,p.Y+4,18,name=="Ref"?"R":name,11,name=="Ref"?Ink:SignalColor(name));
            }
        }
    }

    private void DrawBoardHints(string? socket)
    {
        float tools=Page.Symbols.Count==0?0:PreviewVisible?470:225;
        int available=(int)(Canvas.Size.X-tools-215);
        const string full="420 sockets    ·    2.54 mm pitch    ·    Continuous rails 1–30";
        const string compact="420 sockets  ·  Rails 1–30 continuous";
        string BoardInfo()=>StationBoard?(available>445?"Jameco ValuePro    ·    3,220 sockets    ·    Continuous rails":"Jameco    ·    3,220 sockets"):
            font.GetStringSize(full,fontSize:14).X<=available?full:
            font.GetStringSize(compact,fontSize:14).X<=available?compact:"Rails 1–30 continuous";
        var what=Board.Tilt==0?"EDGE ON   /   Drag down to tilt away from 0°":
            Board.Tilt<0?"UNDERSIDE   /   inspection only":
            !Board.CanPick?"BELOW DECK   /   Drag down to reveal sockets":
            socket==null?BoardInfo():
            socket+"   /   "+BoardMap.Get(socket).Strip+"   /   "+(Built.Occupant(socket)??"empty");
        if(StationBoard && socket!=null && !placing && !showingPlan)
        {
            var hole=Built.Layout.Get(socket);
            var address=socket.Split('-');
            string description=BoardMap.IsPost(hole)?hole.Strip+" post and lug":
                socket[0] is 'P' or 'N'?$"Rail {address[1]}  ·  {(socket[0]=='P'?"red":"blue")}  ·  1–50":
                $"Section {address[1]}  ·  {address[0]}  ·  {(socket[0]<='E'?"A–E":"F–J")}";
            what=$"{socket}   /   {description}   /   {Built.Occupant(socket)??"empty"}";
        }
        if(socket!=null && showingPlan && suggestion?.Preview is { } plan)
        {
            if(plan.Occupant(socket) is string part)what+="   ·   Plan   "+part;
            foreach(var (name,at) in plan.Clips)
                if(at==socket)what+="   ·   Plan   "+name;
        }
        if(panTool || boardPanning)what="Pan · drag anywhere · Esc to exit";
        else if(orbiting)what="Orbit board";
        else if(movingBody)what="Move body · "+benchId;
        else if(dragHole!=null)what="Move lead · "+benchId+" from "+dragHole;
        else if(dragClip!=null)what="Move probe "+dragClip;
        DrawAt(Canvas.Position);
        var label=FitTip(what,available,14);
        if(StationBoard && (socket!=null || Board.Zoom>1 || Board.Orientation.PanX!=0 || Board.Orientation.PanY!=0))
            Box(0,5,Math.Min(available,font.GetStringSize(label,fontSize:14).X)+16,28,"10212af5",5);
        LabelText(8,25,available,label,14,Muted);
        float y=Canvas.Size.Y-36;
        Button(0,y,88,"Top view","topView",Board.Tilt==90,height:31);
        Button(94,y,68,"Orbit","orbitView",Board.Tilt>0 && Board.Tilt<90,height:31);
        Button(168,y,62,"Flip","invert",float.IsNegative(Board.Tilt),height:31);
        Button(236,y,54,"90°","quarter",height:31);
        Button(296,y,88,"Contacts","explode",Board.Separation>0,height:31);
        Button(390,y,74,"Side  V","sideView",Board.Tilt==0,height:31);
        Button(470,y,70,"Fit  0","fitBoard",height:31);
        Button(546,y,39,"−","zoomOut",height:31);
        Button(591,y,39,"+","zoomIn",height:31);
        Button(636,y,60,"Pan","panTool",panTool,height:31);
        Text(Canvas.Size.X-155,y+21,$"{Board.Zoom*100:0}% · {Board.Tilt:0.#}°",14,Muted,true);
    }

    private void DrawBenchTools()
    {
        float w=Canvas.Size.X;
        if(Built.Seats.Count>0 && !overview)
        {
            float right=w-(Page.Symbols.Count==0?0:PreviewVisible?478:233);
            Button(right-184,2,184,"Generate schematic","generate",true,height:32);
        }
        if(Page.Symbols.Count>0 && !overview)
        {
            float x=w-225-(PreviewVisible?245:0);
            Button(x,2,73,"Plan","blueprint",showingPlan,height:32);
            Button(x+80,2,145,"Propose repair","proposeRepair",PreviewVisible && !showingPlan,
                Built.Seats.Count>0 || Built.Clips.Count>0,32);
            if(PreviewVisible)
            {
                Button(x+232,2,86,"Fit next","nextFit",false,CanApply,32);
                Button(x+325,2,86,"Apply all","accept",CanApply,CanApply,32);
                Button(x+418,2,52,"Hide","hidePreview",height:32);
            }
        }
        if(overview)
        {
            Box(w/2-204,58,408,126,Face,10,Rule);
            Center(w/2-196,96,392,"Your drawing and wiring are unchanged.",16,Ink);
            Button(w/2-178,119,174,"Resume exercise","resume",true);
            Button(w/2+4,119,174,"Open schematic","sheet");
            return;
        }
        if(EmptyBench && !CanCancel)
        {
            Button(w-150,2,150,"Start Lab A","lab",height:32);
        }
        float y=Canvas.Size.Y-84;
        if(benchId!=null || clip!=null)
        {
            Box(0,y-48,w,84,Face,8,Rule);
            var stock=mounting??Item?.Stock();
            string value=pendingModel=="supply"?"Extech 382260":
                Item?.Supply is { } unit?$"Extech 382260    ·    {unit.Volts} V    ·    {unit.Amps} A":
                stock!=null?stock.Number+"    ·    "+stock.Name:LocalPart is { } part?Rating(part):
                repeatingWire?"Jumper    ·    "+ColorName(Dock.WireColor):
                Item?.Model=="jumper"?"Jumper    ·    "+ColorName(Item.Color??Seat.Orange):
                benchId!=null && Page.Symbols.TryGetValue(benchId,out var symbol)?Rating(symbol):"Jumper";
            string detail=clip!=null?"Clip "+clip:benchId+"    "+value;
            if(mounting is {Rigid:false})detail+=firstHole==null?"   ·   Choose pin 1":"   ·   "+firstHole+" → choose pin 2";
            else if(mounting!=null)detail+="    ·    Click pin 1"+(mounting.AcrossGap?(" on "+mounting.FirstRows(partTurns)):"")+"    ·    R to rotate";
            else if(placing)detail+=pendingModel is "step" or "supply" or "capacitor" ?
                firstHole==null?"    ·    Choose positive (+)":"    ·    Choose negative (−)":
                $"    ·    Choose lead {(firstHole==null?1:2)}";
            if(Item?.Stock()?.Rigid==true && !placing)detail+=$"    ·    Pin 1 at {Item.First}    ·    {stock!.Pins.Length} pins";
            else if(Item!=null && !placing)detail+=$"    ·    {Item.First} → {Item.Second}    ·    {BoardMap.Get(Item.First).Distance(BoardMap.Get(Item.Second))*2.54:0.##} mm";
            if(benchId!=null && showingPlan && suggestion?.Preview?.Seats.GetValueOrDefault(benchId) is { } target)
                detail+=$"    ·    Plan   {target.First} → {target.Second}";
            bool canFocus=Item!=null || SelectedPoint()!=null;
            LabelText(14,y-20,w-(canFocus?232:130),detail,16,Ink);
            if(canFocus)Button(w-206,y-40,94,"Focus  F","focusSelection",height:29);
            Button(w-104,y-40,94,"Cancel","cancel",height:29);
            if(Item!=null)
            {
                Button(12,y-2,90,"Rotate","rotatePart",false,!Fixed,30);
                if(Item.Model=="slot")Button(108,y-2,90,Item.Package!.Pressed?"Clear":"Block","push",Item.Package.Pressed,!Fixed,30);
                else if(Item.Model=="switch")Button(108,y-2,90,Item.Package!.Pressed?"Release":"Press","push",Item.Package.Pressed,!Fixed,30);
                else if(Item.Stock()?.Rigid!=true)Button(108,y-2,90,"Reverse","reverse",false,!Fixed,30);
                else Button(108,y-2,90,"Pinout","specs",height:30);
                Button(204,y-2,90,"Reroute","again",false,!Fixed,30);
                Button(300,y-2,88,Fixed?"Unlock":"Lock","fix",Fixed,true,30);
                Button(394,y-2,88,"Remove","unseat",false,!Fixed,30);
            }
            float noteX=Item==null?14:494;
            if(Item?.Supply!=null){Button(noteX,y-2,86,"Power","ps/open",height:30);noteX+=96;}
            if(Item?.Package!=null && Item.Stock()?.Group!="Chips"){Button(noteX,y-2,86,"Specs","specs",height:30);noteX+=96;}
            if(LocalPart!=null || Item?.Model=="jumper")
            {
                bool wire=Item?.Model=="jumper";
                Button(noteX,y-2,104,wire?"Color…":"Value   E",wire?"wireEdit":"boardValue",false,!Fixed,30);
                noteX+=114;
            }
            if(message!="")LabelText(noteX,y+19,w-noteX-12,message,14,valid?Teal:Amber);
            return;
        }
        string note=message;
        if(note=="" && CanApply)
        {
            var next=suggestion!.Edits[0];
            note=next.Kind switch {
                Change.Unseat=>"Next   ·   Remove "+next.Target,
                Change.Clip=>next.First==null?"Detach probe "+next.Target:$"Next   ·   Clip {next.Target} to {next.First}",
                Change.MountPart=>$"Next   ·   {next.Target}   {next.Definition}   ·   Pin 1 at {next.First}",
                Change.Actuate=>$"Next   ·   {next.Text} {next.Target}",
                _=>$"Next   ·   {next.Target}   {next.First} → {next.Second}"};
        }
        if(note=="" && showingPlan && !suggestion!.Complete)note=suggestion.Constraints[0].Advice;
        if(note=="")return;
        float width=Math.Min(w,font.GetStringSize(note,fontSize:15).X+28);
        Box(0,y,width,34,"10242cf2",6);
        LabelText(14,y+22,width-24,note,15,pulse>0 && valid?Teal:Muted);
    }

    private void DrawDifference()
    {
        if(Linked)
        {
            var report=Desk.View.Linked!;
            var first=report.Network.Issues.FirstOrDefault()??report.Network.ProbeIssues.FirstOrDefault()??report.Warnings.FirstOrDefault();
            LabelText(1009,801,385,first==null?"Linked boards    /    Ready":first.Code+"   /   "+first.Target,16,first==null?Teal:Amber);
            LabelText(1009,829,385,first?.Advice??"Probes span the connected boards.",14,Muted);
            Button(1009,836,160,"Boards","boards",height:30);
            return;
        }
        if(Page.Symbols.Count==0 && Built.Seats.Count==0)
        {
            Text(1009,805,"Start with the breadboard.",17,Teal);
            Text(1009,833,"Each group of five sockets shares a strip.",14,Muted);
            Text(1009,856,"The center gap separates the two banks.",14,Muted);
            return;
        }
        var problems=Report.Actual.Issues.Concat(Report.Actual.ProbeIssues).Concat(Report.Differences).ToArray();
        if(issueIndex>=problems.Length)issueIndex=0;
        var issue=problems.ElementAtOrDefault(issueIndex);
        bool blocked=Report.Actual.Issues.Length!=0;
        string status=NoSignal(Report.Actual.Issues.FirstOrDefault()?.Code)??(blocked?"Run blocked":Report.Actual.ProbeIssues.Length>0?"Can run · partial signal":Report.Differences.Length>0?"Can run · differs from drawing":
            Report.HasDrawing?"Can run · wiring matches drawing":"Can run · occupied sockets");
        LabelText(1009,792,302,status,16,blocked?Amber:Teal);
        if(problems.Length>1)Button(1306,773,91,$"Next {issueIndex+1}/{problems.Length}","nextIssue",height:27);
        if(issue==null)LabelText(1009,821,388,"F5 measures this board.",14,Muted);
        else Button(1009,801,388,FitTip(issue.Target+"   "+issue.Advice,277,14)+"    Details…","issueDetails",
            height:28,accessible:"Wiring details "+issue.Target+" "+issue.Advice);
        if(issue!=null)
        {
            Button(1009,832,83,"Locate","locate",false,Built.Seats.Count>0 || Built.Clips.Count>0,32);
            Button(1098,832,141,showingPlan?"Hide intended":"Show intended","blueprint",showingPlan,Report.HasDrawing,32);
            Button(1245,832,152,"Preview repair","proposeRepair",false,Report.HasDrawing && (Built.Seats.Count>0 || Built.Clips.Count>0),32);
        }
    }
}
