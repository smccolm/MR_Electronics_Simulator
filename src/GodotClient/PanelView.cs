using Godot;
using System;
using System.Collections.Generic;
using Workshop.Core;

namespace Workshop;

public partial class PanelView : Control
{
    internal Lab OwnerLab = null!;
    internal readonly List<(Rect2 Zone,string Command)> Buttons = new();
    internal static Rect2 Plot => new(951,206,435,236);
    internal static Rect2 Track => new(605,573,165,5);
    internal static Rect2 BenchArea => new(25,150,848,400);
    private const string Ink = "e5efee", Muted = "9eb3ba", Teal = "68ebd3",
        Amber = "ffc16b", Dark = "0b161c", Face = "14252d", Rule = "2c424c";
    private readonly Dictionary<(string,int,string),StyleBoxFlat> styles = new();
    private readonly Font font = ThemeDB.FallbackFont;
    private readonly SystemFont mono = new() { FontNames = ["Cascadia Mono","Consolas","DejaVu Sans Mono","monospace"] };
    private Build State => OwnerLab.Session.Current;
    private string R1 => $"{State.R1Ohm/1000.0:0.#} kΩ";
    private string R2 => $"{State.R2Ohm/1000.0:0.#} kΩ";
    private string C1 => $"{State.C1uF:0.#} µF";
    private bool Healthy => State.Connected;
    private string Status => Healthy ? Teal : Amber;
    private Breadboard Board => OwnerLab.Board;
    private WorkspaceLayout Workspace => Board.Layout;
    private Rect2 Canvas => Drawing ? Workspace.Paper(ShowInspector) : Workspace.Canvas;
    private Vector2 groupOffset;

    // Use the same translation for each group and its input regions.
    private void DrawAt(Vector2 offset)
    {
        groupOffset=offset;
        DrawSetTransform(offset);
    }

    private void MaskCanvas()
    {
        var bounds=Workspace.Bounds;
        var dark=new Color(Dark);
        DrawRect(new Rect2(bounds.Position,new Vector2(bounds.Size.X,Canvas.Position.Y-bounds.Position.Y)),dark);
        DrawRect(new Rect2(bounds.Position.X,Canvas.End.Y,bounds.Size.X,bounds.End.Y-Canvas.End.Y),dark);
        DrawRect(new Rect2(bounds.Position.X,Canvas.Position.Y,14,Canvas.Size.Y),dark);
        DrawRect(new Rect2(Canvas.End.X,Canvas.Position.Y,bounds.End.X-Canvas.End.X,Canvas.Size.Y),dark);
    }

    private void Box(float x,float y,float w,float h,string fill,int radius=0,string edge="")
    {
        if (!styles.TryGetValue((fill,radius,edge),out var style))
        {
            style = new StyleBoxFlat { BgColor = new Color(fill) };
            style.SetCornerRadiusAll(radius);
            if (edge != "") { style.SetBorderWidthAll(1); style.BorderColor = new Color(edge); }
            styles[(fill,radius,edge)] = style;
        }
        DrawStyleBox(style,new Rect2(x,y,w,h));
    }

    private void Text(float x,float y,string s,int px=16,string color=Ink,bool digits=false) =>
        DrawString(digits ? mono : font,new(x,y),s,HorizontalAlignment.Left,-1,px,new Color(color));
    private void Center(float x,float y,float width,string s,int px,string color) =>
        DrawString(font,new(x,y),s,HorizontalAlignment.Center,width,px,new Color(color));
    private void Line(float x,float y,float xx,float yy,string color=Rule,float width=1) =>
        DrawLine(new(x,y),new(xx,yy),new Color(color),width,true);
    private void Dot(float x,float y,float radius,string color) =>
        DrawCircle(new(x,y),radius,new Color(color),true,-1,true);

    private void Button(float x,float y,float w,string title,string cmd,bool active=false,bool enabled=true,int height=34,string? accessible=null)
    {
        var rect = new Rect2(x+groupOffset.X,y+groupOffset.Y,w,height);
        enabled&=PreviewAllows(cmd);
        RegisterAction(rect,cmd,accessible??title,active,enabled);
        bool hover = enabled && rect.HasPoint(OwnerLab.Mouse);
        Box(x,y,w,height,active ? "18463f" : hover ? "304853" : "1d303a",6,active ? "469f91" : hover ? "88a5ae" : "607f8b");
        if(active && enabled)Line(x+w*.26f,y+height-3,x+w*.74f,y+height-3,Teal,2);
        Center(x,y+height/2f+5,w,title,15,!enabled?"72838a":active?Teal:Ink);
    }

    public override void _Draw()
    {
        if (OwnerLab == null) return;
        if(previewOf!=null){PaintDraft();return;}
        Buttons.Clear();
        BeginAccessFrame();
        UpdateMonitor();
        groupOffset=Vector2.Zero;
        if(modulesOpen){DrawModules();return;}
        if(boardsOpen){DrawBoards();return;}
        if(Review!=null){DrawSync();return;}
        if(Reviewing){DrawBoardReview();return;}
        // Fixed-size tool pages cover the bench even outside the reference frame.
        if(ComputerOpen || FirmwareOpen || LibraryOpen || PcbOpen || DigitalOpen || StationOpen)
            DrawRect(Workspace.Bounds,new Color(Dark));
        if(Advanced)
        {
            if(ComputerOpen)DrawComputer();
            else if(FirmwareOpen)DrawFirmware();
            else if(LibraryOpen)DrawLibrary();
            else if(PcbOpen)DrawPcb();
            else if(DigitalOpen)DrawLogic();
            else DrawStation();
            DrawReader();return;
        }
        if (Drawing || Board.IsWorkbench)
        {
            if(Drawing)DrawEditor();else DrawWorkbench();
            DrawWorkspaceHeader();
            DrawDock();
            DrawPinnedScope();
            DrawMenu();
            DrawEntry();
            if(ProjectDialog)DrawProjectDialog();
            return;
        }
        Box(0,0,1440,77,"102029");
        Line(0,76,1440,76);
        Box(25,17,43,43,"183f3e",9,"38766e");
        Line(33,39,40,39,Teal,2); Line(40,39,44,27,Teal,2);
        Line(44,27,50,49,Teal,2); Line(50,49,54,39,Teal,2); Line(54,39,60,39,Teal,2);
        Text(82,46,"MR Electronics",23);
        Line(264,22,264,54,"3f535c");
        var session=OwnerLab.Session;
        Button(282,21,134,"Schematic  ·  Tab","editor");
        DrawString(font,new(430,46),session.Title,HorizontalAlignment.Left,172,16,new Color(Ink));
        var notice=session.Status ?? (session.Persistent ? "Auto-save on" : "Scratch");
        Text(614,44,notice,14,notice==notice.ToUpperInvariant() ? Amber : Muted);
        if (session.Persistent) Button(805,21,78,"Save","save");
        Text(915,44,"REV "+State.Revision.ToString("D3"),15,Muted,true);
        Button(1015,21,75,"Undo","undo",false,OwnerLab.Session.CanUndo);
        Button(1098,21,75,"Redo","redo",false,OwnerLab.Session.CanRedo);
        Button(1190,19,226,OwnerLab.Running?"Solving…":"Verify with ngspice","spice",true,!OwnerLab.Running,38);
        DrawBoard();
        DrawSchematic();
        DrawScope();
        DrawDiagnosis();
    }

    private void DrawBoard()
    {
        Text(38,125,"Breadboard",23);
        Text(192,124,"20 strips   /   5 V step",15,Muted);
        Button(479,99,69,"Plan","plan",Board.Tilt==90);
        Button(556,99,71,"Orbit","orbit",Board.Tilt!=90 && Board.Tilt>0);
        Button(635,99,67,"Flip","flip",Board.Tilt<0);
        Button(710,99,70,"90°","turn");
        Button(788,99,73,"Reset","reset");
        Line(25,150,876,150);
        var sockets = new[] {"B10","B11"};
        if (Board.Tilt > 0)
        {
            if (Board.Tilt > 40 && Math.Abs(Board.Yaw) < 25)
            {
                foreach (char name in "ABCDE")
                {
                    var p = Board.Screen(new Vector3(-7.68f,.03f,(name-'C')*.74f));
                    Text(p.X-4,p.Y+5,name.ToString(),13,"1c3841",true);
                }
                foreach (int n in new[] {1,5,10,11,12,15,20})
                {
                    var p = Board.Screen(new Vector3((n-10.5f)*.74f,.04f,-1.92f));
                    Center(p.X-12,p.Y+4,24,n.ToString(),12,"1c3841");
                }
            }
            for (int i=0;i<sockets.Length;i++)
            {
                var p = Board.Screen(sockets[i]);
                bool selected = sockets[i]==State.Lead.ToString();
                DrawArc(p,12,0,Mathf.Tau,32,new Color(selected?Amber:Teal),2.6f,true);
                if (OwnerLab.Mouse.DistanceTo(p)<17) DrawArc(p,16,0,Mathf.Tau,32,new Color(Ink),2,true);
            }
        }
        if (Board.Yaw == -12 && Board.Tilt == 53 && Board.Separation == 0)
        {
            Callout(Board.Screen(new Vector3(-2.7f,.47f,-2.14f)),"R1   "+R1,-48,-61,Ink);
            Callout(Board.Screen(new Vector3(3.3f,.47f,1.75f)),"R2   "+R2,86,-70,Ink);
            Callout(Board.Screen(new Vector3(-2.52f,1.8f,1.13f)),"C1   "+C1,-95,67,Teal);
            Callout(Board.Screen("C12")+new Vector2(0,-18),"J1   "+State.Lead,53,-106,Amber);
        }
        else if (Board.Separation>.35f)
        {
            var p = Board.Contact("D10");
            DrawArc(p,9,0,Mathf.Tau,26,new Color(Teal),2,true);
        }
        Line(25,543,876,543);
        Text(38,581,"Drag to orbit   ·   Select B10 or B11",16,Muted);
        Button(429,558,152,"Show contacts","layers",Board.Separation>0);
        Box(Track.Position.X,Track.Position.Y,Track.Size.X,5,"34505d",2);
        float span = Track.Size.X*Board.Separation;
        if(span>1) Box(605,573,span,5,Teal,2);
        Dot(605+span,575,7,Teal);
        Text(791,580,(Board.Separation*100).ToString("0")+"%",15,Muted,true);
    }

    private void Callout(Vector2 p,string label,float dx,float dy,string color)
    {
        float x=p.X+dx,y=p.Y+dy;
        Line(p.X,p.Y,x,y,color,1.4f); Dot(p.X,p.Y,3,color);
        Box(x-55,y-14,110,28,"10242c",5,"44606b");
        Center(x-55,y+5,110,label,15,color);
    }

    private void DrawSchematic()
    {
        Box(24,612,853,265,Face,12,Rule);
        Text(46,651,"Schematic",21);
        var s=OwnerLab.Session;
        Button(199,626,128,"R1    "+R1,"R1",false,!s.Locked("R1"));
        Button(336,626,128,"R2    "+R2,"R2",false,!s.Locked("R2"));
        Button(473,626,128,"C1    "+C1,"C1",false,!s.Locked("C1"));
        Text(636,649,"J1   "+State.Lead+"  →  C12",16,Status,true);
        Line(45,669,854,669);
        const int y=740, g=835;
        Line(111,y,227,y,Amber,2.2f);
        Line(111,y,111,762,Amber,2.2f);
        DrawArc(new(111,785),23,0,Mathf.Tau,48,new Color(Amber),2.3f,true);
        Line(105,776,117,776,Amber,2); Line(111,770,111,782,Amber,2);
        Line(105,794,117,794,Amber,2); Line(111,808,111,g,Muted,2);
        Text(48,721,"VIN  5 V",16,Amber);
        Box(227,y-11,108,22,Dark,2,Ink);
        Text(230,712,"R1   "+R1,16);
        Line(335,y,561,y,Teal,2.2f);
        Dot(442,y,5,Teal); Text(411,711,"OUT",16,Teal);
        Line(442,y,442,781,Teal,2.2f);
        Line(412,781,472,781,Ink,3);Line(412,791,472,791,Ink,3);
        Line(442,791,442,g,Muted,2);
        Text(288,792,"C1   "+C1,16);
        Text(584,703,"J1",16,Status);
        Line(561,y,634,Healthy?y:y-26,Status,3);
        Dot(561,y,5,Status); Dot(634,y,5,Status);
        Line(634,y,747,y,Healthy?Teal:Muted,2.2f); Line(747,y,747,758,Healthy?Teal:Muted,2);
        Box(736,758,22,60,Dark,2,Ink); Text(771,786,"R2",16);Text(771,807,R2,15,Muted);
        Line(747,818,747,g,Muted,2); Line(111,g,747,g,Muted,2);
        Dot(442,g,4,Muted); Line(442,g,442,846,Muted,2);
        for (int i=0;i<3;i++) Line(425+i*5,846+i*6,459-i*5,846+i*6,Muted,2);
    }

    private void DrawScope()
    {
        Box(895,95,521,485,Face,12,Rule);
        Text(918,133,"Oscilloscope",22);
        Button(1270,107,124,"Compare","compare",OwnerLab.Compare);
        Dot(925,166,4,Amber);Text(939,171,"CH1   VIN",15,Amber,true);
        Dot(1050,166,4,Teal);Text(1064,171,"CH2   OUT",15,Teal,true);
        Text(1213,171,OwnerLab.SolverState,14,Muted);
        Box(912,188,487,294,"09151b",7,"334952");
        for(int i=0;i<=10;i++)
        {
            float x=Plot.Position.X+i*Plot.Size.X/10;
            Line(x,206,x,442,"223941");
            if (i%2==0) Text(x-(i==0?3:9),468,(i*5).ToString(),13,Muted,true);
        }
        for(int i=0;i<=5;i++)
        {
            float y=442-i*Plot.Size.Y/5;
            Line(951,y,1386,y,"29414a");
            Text(925,y+4,i.ToString(),13,Muted,true);
        }
        Vector2 Point(double ms,double volts) => new(951+(float)ms*435/50,442-(float)volts*236/5);
        Line(951,441,951,206,Amber,2);
        Line(951,206,1386,206,Amber,2);
        var rc = State.Response;
        var other = rc with { Loaded=!Healthy };
        if (OwnerLab.Compare)
            for(int i=0;i<50;i++)
                DrawLine(Point(i,other.At(i)),Point(i+.5,other.At(i+.5)),new Color("7c99a5"),1.7f,true);
        var wave = new Vector2[436];
        for (int i=0;i<wave.Length;i++)
        {
            double t=i*50d/435;
            wave[i]=Point(t,rc.At(t));
        }
        DrawPolyline(wave,new Color(Teal),2.8f,true);
        if(OwnerLab.Measurement is { } capture)
        {
            int k=0;
            foreach(double t in new[] {5d,10d,50d})
            {
                var pt=Point(t,capture.Samples[k++]);
                DrawArc(pt,6,0,Mathf.Tau,24,new Color(Ink),2,true);
            }
        }
        var ms=OwnerLab.CursorMs;
        var mark=Point(ms,rc.At(ms));
        Line(mark.X,202,mark.X,446,"94bbb9",1.5f);
        Dot(mark.X,mark.Y,6,Dark); Dot(mark.X,mark.Y,4,Teal);
        Text(920,511,$"{ms:F2} ms",18,Ink,true);
        Text(1090,511,$"{rc.At(ms):F3} V",18,Teal,true);
        Text(1242,511,$"τ {rc.TauMs:F1} ms",18,Ink,true);
        Text(920,548,"1 V/div   ·   5 ms/div",15,Muted);
        if(OwnerLab.Compare) Text(1131,548,Healthy?"Dashed   /   Open load":"Dashed   /   Healthy",15,Muted);
    }

    private void DrawDiagnosis()
    {
        Box(895,597,521,280,Face,12,Rule);
        var session=OwnerLab.Session;
        if (session.Findings>0) Text(1160,638,$"{session.Findings} {(session.Findings==1?"finding":"findings")}   /   {session.Issue}",14,Amber);
        Dot(926,632,5,Status);
        Text(943,639,Healthy?"Load connected":"Open load",21,Status);
        Text(919,679,Healthy?"J1 bridges row 10 to row 12 through B10.":"B11 leaves row 10 isolated from the load.",16);
        Text(919,706,Healthy?$"R1 and R2 divide the final voltage to {State.Response.FinalVolts:0.##} V.":"C1 charges through R1 alone, toward 5 V.",16);
        Text(919,733,Healthy?"Change R1, R2 or C1 to compare the curves.":"Move J1 back to B10 to reconnect R2.",16,Muted);
        Button(918,752,224,"B10    /    Connected","repair",Healthy,true,42);
        Button(1152,752,240,"B11    /    Misplaced","fault",!Healthy,true,42);
        Line(918,812,1391,812);
        Text(919,847,OwnerLab.Failure ?? (OwnerLab.Measurement is { } m
            ? $"ngspice    5 ms: {m.Samples[0]:F4} V    ·    τ {m.TauMs:F3} ms"
            : "1 / 2 / 3   Values      J   Jumper      Z   Undo      S   Verify"),15,OwnerLab.Failure==null?Muted:Amber);
    }
}
