using System;
using Godot;

namespace Workshop;

public partial class PanelView
{
    private Window? scopeWindow;
    private Control? monitor;
    private bool pinned;
    private Rect2 pinBox=new(new(24,124),new(440,296));
    private string pinDrag="",windowDrag="";
    private Vector2 pinGrab;
    private bool ShowPin=>pinned && !ScopeVisible && !EditingField && !ProjectDialog && menu=="";
    internal bool ScopeDetached=>scopeWindow!=null && !scopeWindow.IsEmbedded();
    internal Image DetachedImage()=>scopeWindow!.GetTexture().GetImage();
    private static Rect2 MonitorPlot(Vector2 size)=>new(18,59,size.X-36,size.Y-154);
    private static readonly string[] MonitorCommands=["scope/live","scope/single","scope/time","scope/volts","scope/dock"];

    private void OpenScopeWindow()
    {
        if(DisplayServer.GetName()=="headless" || !DisplayServer.HasFeature(DisplayServer.Feature.Subwindows))
        {
            pinned=true;scopeNote="Native windows unavailable   ·   scope pinned.";return;
        }
        pinned=false;
        var window=new Window{Title=Desk.Title+"   —   Oscilloscope",Visible=false,ForceNative=true,
            Size=new Vector2I(760,490),MinSize=new Vector2I(440,296),Transient=true};
        scopeWindow=window;
        AddChild(window);
        var view=new Control{MouseFilter=MouseFilterEnum.Stop};
        monitor=view;
        window.AddChild(view);
        view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        view.Draw+=()=>DrawMonitor(view,view.Size,false);
        view.GuiInput+=e=>
        {
            if(e is InputEventMouse m && OnWorkspace && !ProjectDialog && !EditingField)
                MonitorInput(e,m.Position,view.Size,false,ref windowDrag);
        };
        window.CloseRequested+=CloseScopeWindow;
        window.Show();
    }

    private void CloseScopeWindow()
    {
        scopeWindow?.Hide();
        scopeWindow?.QueueFree();
        scopeWindow=null;monitor=null;windowDrag="";
        QueueRedraw();
    }

    private void UpdateMonitor()
    {
        monitor?.QueueRedraw();
    }

    private void DrawPinnedScope()
    {
        if(!ShowPin)return;
        var bounds=Workspace.Canvas;
        pinBox.Size=pinBox.Size.Clamp(new Vector2(440,296),bounds.Size);
        pinBox.Position=pinBox.Position.Clamp(bounds.Position,bounds.End-pinBox.Size);
        DrawAt(pinBox.Position);
        DrawMonitor(this,pinBox.Size,true);
    }

    private void DrawMonitor(Control surface,Vector2 size,bool floating)
    {
        var plot=MonitorPlot(size);
        void Label(float x,float y,string title,string color,int px=14,float width=-1)=>
            surface.DrawString(font,new(x,y),title,HorizontalAlignment.Left,width,px,new Color(color));
        void Stroke(float x,float y,float x2,float y2,string color)=>
            surface.DrawLine(new(x,y),new(x2,y2),new Color(color),1,true);
        surface.DrawRect(new Rect2(Vector2.Zero,size),new Color(Face));
        surface.DrawRect(new Rect2(Vector2.Zero,size),new Color("517682"),false,2);
        Label(16,23,ScopeState,PreviousResult?Amber:Ink,PreviousResult?14:16,size.X-42);
        if(floating)Label(size.X-28,23,"×",Muted,20);
        if(PreviousResult)Label(16,46,CurrentPins,Amber,14,size.X-32);
        else if(trace!=null)
        {
            float column=(size.X-(comparison==null?32:104))/4;
            for(int i=0;i<4;i++)
            {
                string ch=i<3?SignalNames[i]:"Ref";
                Label(16+i*column,46,ProbeTitle(ch),SignalColor(ch),13,column-3);
            }
            if(comparison!=null)Label(size.X-86,46,(CompareChannel??"—")+" r"+comparison.Revision,Violet);
        }
        surface.DrawRect(plot,new Color("09151b"));
        for(int i=0;i<=10;i++)
        {
            float x=plot.Position.X+plot.Size.X*i/10;
            Stroke(x,plot.Position.Y,x,plot.End.Y,"233b44");
        }
        for(int i=0;i<=8;i++)
        {
            float y=plot.End.Y-plot.Size.Y*i/8;
            Stroke(plot.Position.X,y,plot.End.X,y,i==1?"55717a":"233b44");
        }
        if(trace==null)Label(30,plot.GetCenter().Y,scopeNote!=""?scopeNote:"Connect probes and choose Live or Single.",Muted,15,size.X-60);
        else DrawWaveforms(surface,plot);
        foreach(bool first in new[]{true,false})
        {
            double t=first?cursorX:cursorY;
            float y=plot.End.Y+(first?21:42);
            Label(15,y,$"{(first?"T1":"T2")} {t:0.00} ms",Muted,13);
            for(int i=0;i<3;i++)
                Label(111+i*(size.X-192)/3,y,CursorValue(t,SignalNames[i]),SignalColor(SignalNames[i]),13);
        }
        Label(size.X-78,plot.End.Y+21,"Δt   ms",Muted);
        Label(size.X-78,plot.End.Y+42,$"{Math.Abs(cursorY-cursorX):0.00}",Ink);
        string[] labels=[RunLabel,"Single",Times[timeIndex]+" ms/div",Volts[voltIndex]+" V/div","Dock"];
        for(int i=0;i<labels.Length;i++)
        {
            var box=MonitorButton(i,size);
            surface.DrawRect(box,new Color(i==0?"1b514a":"243a44"));
            surface.DrawString(font,box.Position+new Vector2(0,21),labels[i],HorizontalAlignment.Center,
                box.Size.X,14,new Color(i==0?Teal:Ink));
        }
        if(floating)Stroke(size.X-13,size.Y-3,size.X-3,size.Y-13,Muted);
    }

    private static Rect2 MonitorButton(int i,Vector2 size)
    {
        float w=(size.X-26)/5;
        return new(13+i*w,size.Y-42,w-4,31);
    }

    private bool HandlePin(InputEvent e)
    {
        if(!ShowPin || e is not InputEventMouse m || orbiting || boardPanning || movingBody || dragHole!=null ||
            dragClip!=null || cursorDrag || dragging || panning || boxSelect)return false;
        if(pinDrag=="" && !pinBox.HasPoint(m.Position))return false;
        MonitorInput(e,m.Position-pinBox.Position,pinBox.Size,true,ref pinDrag);
        return true;
    }

    private void MonitorInput(InputEvent e,Vector2 p,Vector2 size,bool floating,ref string drag)
    {
        var plot=MonitorPlot(size);
        if(e is InputEventMouseButton {ButtonIndex:MouseButton.Left} click)
        {
            drag="";
            if(!click.Pressed)return;
            for(int i=0;i<MonitorCommands.Length;i++)
                if(MonitorButton(i,size).HasPoint(p)){ScopeAction(MonitorCommands[i]);return;}
            if(plot.HasPoint(p))
            {
                var t=(p.X-plot.Position.X)/plot.Size.X*Duration;
                drag=click.ShiftPressed || Math.Abs(cursorY-t)<Math.Abs(cursorX-t)?"Y":"X";
            }
            else if(floating)
            {
                if(p.Y<36 && p.X>size.X-36){pinned=false;QueueRedraw();return;}
                drag=p.X>size.X-20 && p.Y>size.Y-20?"resize":"move";
                pinGrab=p;
            }
        }
        if(drag=="")return;
        double time=Math.Clamp((p.X-plot.Position.X)/plot.Size.X,0,1)*Duration;
        if(drag=="X")cursorX=time;
        if(drag=="Y")cursorY=time;
        if(drag=="move")pinBox.Position+=p-pinGrab;
        if(drag=="resize")pinBox.Size=p;
        QueueRedraw();
    }
}
