using System;
using System.Linq;
using Godot;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class PanelView
{
    internal bool PcbOpen {get;private set;}
    internal bool CanOpenPcb=>CanOpenLogic && digitalField==null;
    private PcbStage? stage;
    private readonly PcbView defaultView=new();
    private PcbView Lens=>Desk.View.Views?.Current??defaultView;
    private PcbLayout Layout=>Design.Layout;
    private PcbView? renderedView;
    private long copperRev=-1;
    private CopperBoard copper=null!;
    internal BoardCheck CheckBoard {get;private set;}=null!;
    private DigitalTrace xorTrace=null!;
    private string pcbPanel="Layers",pcbNote="",chosenRoute="Back";
    private BoardPlan[] options=null!;
    private bool previewPackage=>Lens.Mode=="Package" && Layout.Footprint!=Layout.Package;
    private bool pcbModified;

    internal void ResizePcb()
    {
        if(!PcbOpen || stage==null || DisplayServer.GetName()=="headless")return;
        var pixels=(Vector2)GetWindow().Size;
        if(pixels.X>0 && pixels.Y>0)stage.Resize(pixels/Workspace.Size);
    }

    internal void TogglePcb()
    {
        if(PcbOpen)
        {
            PcbOpen=false;
            if(DigitalOpen && !analogMode && program.Module=="Xor" && Pcb.Nets.Take(6).Contains(Lens.Net)
               && pcbModified && PinNet!=Lens.Net)
                CommitLogic(program with {Probe=Lens.Net});
            QueueRedraw();return;
        }
        if(!CanOpenPcb)return;
        StopMeasurement();CancelGesture();CancelBoardDrag();
        PcbOpen=true;pcbNote="";pcbModified=false;
        pcbPanel="Layers";chosenRoute=Layout.Route;
        stage??=new PcbStage(this);
        ResizePcb();
        string? source=DigitalOpen && !analogMode && program.Module=="Xor"?PinNet:
            Desk.View.Views==null && Design.Digital?.Module=="Xor"?Design.Digital.Probe:null;
        if(source!=null && Lens.Net!=source)Desk.BoardView(Lens with {Net=source},null);
        copperRev=-1;SyncPcb();QueueRedraw();
    }

    internal void SyncPcb()
    {
        if(copperRev==State.Revision && Lens==renderedView)return;
        if(copperRev!=State.Revision)
        {
            copper=Pcb.Build(Layout);CheckBoard=CopperCheck.Inspect(Layout,copper);
            options=CopperCheck.Plans(Layout);
            var logic=Design.Digital?.Module=="Xor"?Design.Digital:LogicDesign.Demo(Design,"Xor");
            xorTrace=DigitalEngine.Run(Design,logic);
            copperRev=State.Revision;
            if(DigitalOpen)LoadLogic();
        }
        renderedView=Lens;
        if(Lens.Mode!="Section")
        {
            if(previewPackage)
            {
                var sample=Layout with {Footprint=Layout.Package};
                var board=Pcb.Build(sample);
                stage!.Render(sample,board,CopperCheck.Inspect(sample,board),Lens);
            }
            else stage!.Render(Layout,copper,CheckBoard,Lens);
        }
        QueueRedraw();
    }
    private void ViewPcb(PcbView v,string? mark=null)
    {
        if(v.Net!=Lens.Net)pcbModified=true;
        Desk.BoardView(v,mark);pcbNote=Desk.Status??(mark==null?"":"Saved view "+mark+"   ·   Camera and probe only");
    }
    private void StepPcb(PcbStep step)
    {
        if(!Send(new Edit(Change.Pcb,"U1",BoardEdit:step)))pcbNote=Desk.Status??"Board update rejected";
        else
        {
            pcbNote="";
            if(step.Action=="stack")ViewPcb(Lens with {Depth=0,Solo=0,Visible=15});
        }
    }
    private void ChangeDepth(int offset)
    {
        int[] order=[0,..copper.Stack.Select(f=>f.Layer)];
        int n=Array.IndexOf(order,Lens.Depth);
        ViewPcb(Lens with {Depth=order[(Math.Max(n,0)+order.Length+offset)%order.Length],Solo=0});
    }
    private void PcbAction(string command)
    {
        var k=command.Split(':');var v=Lens;pcbNote="";
        string arg=k.Length>1?k[1]:"";
        int.TryParse(arg,out int n);
        int bit=n is >=1 and <=4?1<<(n-1):0;
        switch(k[0])
        {
            case "exit":TogglePcb();break;
            case "logic":
                PcbOpen=false;
                if(!DigitalOpen)ToggleLogic();
                analogMode=false;SwitchModule("Xor");logicView="Circuit";
                if(Pcb.Nets.Take(6).Contains(v.Net) && PinNet!=v.Net)CommitLogic(program with {Probe=v.Net});
                break;
            case "undo":case "redo":case "save":Act(k[0]);pcbNote=Desk.Status??"";break;
            case "page":pcbPanel=arg;break;
            case "mode":
                ViewPcb(v with {Mode=arg,Components=arg=="Package" || v.Components});
                if(arg=="Package")pcbPanel="Build";break;
            case "flip":ViewPcb(v with {Back=!v.Back});break;
            case "turn":ViewPcb(v with {Turns=(v.Turns+1)%4});break;
            case "gap":ViewPcb(v with {Gap=Math.Clamp(v.Gap+n,0,100)});break;
            case "reveal":
                var opacity=v.Opacity?.ToArray()??[100,100,100,100];
                opacity[n-1]=100;
                ViewPcb(v with {Visible=v.Visible|bit,Solo=0,Depth=0,Opacity=opacity});
                pcbNote="Layer visible. Connectivity unchanged.";break;
            case "show":ViewPcb(v with {Visible=v.Visible^bit,Solo=0});break;
            case "solo":ViewPcb(v with {Solo=v.Solo==n?0:n,Visible=v.Visible|bit,Depth=0});break;
            case "opacity":
                var o=v.Opacity?.ToArray()??[100,100,100,100];
                o[n-1]=Math.Clamp(o[n-1]+int.Parse(k[2]),0,100);
                ViewPcb(v with {Opacity=o});break;
            case "lock":StepPcb(new("lock",Layer:n));break;
            case "depth":ChangeDepth(n);break;
            case "parts":ViewPcb(v with {Components=!v.Components});break;
            case "labels":ViewPcb(v with {Labels=!v.Labels});break;
            case "home":ViewPcb(new(Net:v.Net));break;
            case "store":ViewPcb(v,arg);break;
            case "recall":
                var stored=arg=="A"?Desk.View.Views?.First:Desk.View.Views?.Second;
                if(stored!=null)ViewPcb(stored);
                break;
            case "datasheet":
                DisplayServer.ClipboardSet(Pcb.Datasheet);pcbNote="TI datasheet link copied.";break;
            case "net":ViewPcb(v with {Net=arg});break;
            case "sku":StepPcb(new("package",arg));break;
            case "place":StepPcb(new("place"));break;
            case "layers":StepPcb(new("stack",Layer:n));break;
            case "fault":StepPcb(new("fault",arg));break;
            case "select":chosenRoute=arg;break;
            case "accept":StepPcb(new("plan",chosenRoute));break;
            case "move":StepPcb(new("move",X:Layout.OffsetX+n*Pcb.Mm,Y:Layout.OffsetY));break;
            case "via":StepPcb(new("via",X:Layout.ViaX,Y:Layout.ViaY+n*Pcb.Mm));break;
        }
    }
    internal void PcbInput(InputEvent e)
    {
        QueueRedraw();
        if(State.Revision!=copperRev || renderedView!=Lens){SyncPcb();return;}
        if(e is InputEventKey {Pressed:true,Echo:false} k)
        {
            string cmd=k.Keycode switch
            {
                Key.F9 or Key.Escape=>"exit",Key.F8=>"logic",Key.F=>"flip",Key.R=>"turn",
                Key.Home=>"home",Key.Z when k.CtrlPressed=>k.ShiftPressed?"redo":"undo",Key.Y when k.CtrlPressed=>"redo",
                Key.S when k.CtrlPressed=>"save",Key.Pageup=>"depth:-1",Key.Pagedown=>"depth:1",_=>""
            };
            if(cmd!="")PcbAction(cmd);
        }
        if(e is InputEventMouseButton {Pressed:true} mouse)
        {
            if(mouse.ButtonIndex==MouseButton.Left)
            {
                string? hit=Buttons.FirstOrDefault(b=>b.Zone.HasPoint(mouse.Position)).Command;
                if(hit!=null)PcbAction(hit);
                else if(Lens.Mode!="Section" && stage!.TrackAt(mouse.Position) is {} net)PcbAction("net:"+net);
            }
            else if(mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                ChangeDepth(mouse.ButtonIndex==MouseButton.WheelUp?-1:1);
        }
        if(PcbOpen)SyncPcb();
    }
}
