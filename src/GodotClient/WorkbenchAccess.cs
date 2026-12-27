using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    // The canvas paints the buttons. Native controls carry the same bounds,
    // names and commands for focus, keyboard input and AccessKit invocation.
    private readonly record struct ActionInfo(Rect2 Area,string Command,string Title,bool Selected);
    private readonly List<ActionInfo> accessActions=new();
    private readonly Dictionary<string,Godot.Button> accessButtons=new();
    private readonly StyleBoxEmpty clearButton=new();
    private readonly StyleBoxFlat focusRing=new(){DrawCenter=false,BorderColor=new Color("ffe599")};
    private Label? announcement;
    private bool syncingAccess;
    private string? focusAfterDraw;
    private bool WorkbenchAccess=>Board.IsWorkbench && OnWorkspace && !boardsOpen && !modulesOpen &&
        !Reviewing && !EditingField && !ProjectDialog && connections==null;
    private bool RackAccess=>StationOpen && !DigitalOpen && !PcbOpen && editKey==null && !LibraryOpen;

    private void BeginAccessFrame()
    {
        accessActions.Clear();
        if(!Board.IsWorkbench || syncingAccess)return;
        syncingAccess=true;
        Callable.From(SyncAccess).CallDeferred();
    }

    private void RegisterAction(Rect2 area,string command,string title,bool selected=false)
    {
        Buttons.Add((area,command));
        if(!WorkbenchAccess && !RackAccess && !modulesOpen && !ProjectDialog)return;
        string name=command switch
        {
            "zoomOut"=>"Zoom out","zoomIn"=>"Zoom in",
            "dock"=>Dock.Hidden?"Show panel":"Hide panel",
            "run"=>running!=null?"Stop measurement":Drawing?"Run circuit F5":"Run build F5",
            "moreParts"=>"Next parts","prevParts"=>"Previous parts",
            "scope/pin"=>pinned?"Unpin scope":"Keep scope visible",
            _ when command.StartsWith("check/")=>"Select "+command[6..]+" for recoloring, "+ColorName(Built.Seats[command[6..]].Color??Seat.Orange),
            _ when command.StartsWith("details/")=>"Inspect "+command[8..],
            _=>string.Join(" ",title.Trim(' ','▶','‹','›','+').Split(' ',StringSplitOptions.RemoveEmptyEntries))
        };
        if(name.Length==0)name=command;
        accessActions.Add(new(area,command,name,selected));
    }

    private Godot.Button NewAccessButton(string command)
    {
        var button=new Godot.Button {MouseFilter=MouseFilterEnum.Ignore,FocusMode=FocusModeEnum.All,
            Flat=true,ClipText=true};
        foreach(var style in new[]{"normal","hover","pressed","hover_pressed","disabled"})
            button.AddThemeStyleboxOverride(style,clearButton);
        focusRing.SetBorderWidthAll(3);
        focusRing.SetCornerRadiusAll(6);
        button.AddThemeStyleboxOverride("focus",focusRing);
        button.Pressed+=()=>InvokeAccess(command);
        AddChild(button);
        return button;
    }

    private void SyncAccess()
    {
        syncingAccess=false;
        if(!IsInsideTree() || IsQueuedForDeletion())return;
        if(!WorkbenchAccess && !RackAccess && !modulesOpen && !ProjectDialog)accessActions.Clear();
        // Update in place. Rebuilding on each redraw loses screen-reader focus
        // during hover, camera movement and live acquisition.
        var seen=new HashSet<string>();
        foreach(var action in accessActions)
        {
            if(!seen.Add(action.Command))continue;
            if(!accessButtons.TryGetValue(action.Command,out var button))
                accessButtons[action.Command]=button=NewAccessButton(action.Command);
            button.Position=action.Area.Position;
            button.Size=action.Area.Size;
            if(button.AccessibilityName!=action.Title)button.AccessibilityName=action.Title;
            bool selectable=action.Command.StartsWith("tab/") || action.Command.StartsWith("lab/") ||
                action.Command is "bench" or "sheet" or "clipA" or "clipB" or "clipRef" ||
                action.Command.StartsWith("stock/") || action.Command.StartsWith("add/") || action.Command.StartsWith("color/") || action.Command.StartsWith("check/");
            if(button.ToggleMode!=selectable)button.ToggleMode=selectable;
            if(selectable)button.SetPressedNoSignal(action.Selected);
        }
        foreach(var id in accessButtons.Keys.Where(id=>!seen.Contains(id)).ToArray())
        {
            var old=accessButtons[id];
            old.Hide();old.QueueFree();accessButtons.Remove(id);
        }
        if(announcement==null)
        {
            announcement=new Label {Position=new Vector2(4,4),Size=new Vector2(1,1),ClipText=true,
                VisibleCharacters=0,MouseFilter=MouseFilterEnum.Ignore,
                AccessibilityLive=AccessibilityServer.AccessibilityLiveMode.Polite};
            AddChild(announcement);
        }
        announcement.Visible=seen.Count!=0;
        if(announcement.Visible)
        {
            var status=modulesOpen?$"Module {resultPage*ResultsPerPage+moduleRow+1} of {moduleTotal}. {Highlighted?.Pin.Title} {moduleNotice}":ProjectDialog?projectError: RackAccess ? RackSignal(Shot?.Setup??config)+" "+stationNote :
                (Drawing?"Schematic. ":"Breadboard. ")+PlacementPrompt()+" "+message+" "+ReadingText();
            if(announcement.Text!=status){announcement.Text=status;announcement.AccessibilityName=status;}
        }
        if(focusAfterDraw!=null && accessButtons.TryGetValue(focusAfterDraw,out var focus))focus.GrabFocus();
        focusAfterDraw=null;
    }

    private void InvokeAccess(string command)
    {
        if(!accessButtons.ContainsKey(command) || !Buttons.Any(b=>b.Command==command))return;
        if(RackAccess)
        {
            try{StationCommand(command);}
            catch(Exception e){StationError(e);}
        }
        else if(modulesOpen)ModuleCommand(command);
        else if(ProjectDialog)ProjectCommand(command);
        else if(WorkbenchAccess)
        {
            var prior=menu;
            WorkspaceAction(command);
            if(menu!="")focusAfterDraw="menu/"+menu;
            else if(prior!="")focusAfterDraw="menu/"+prior;
        }
        QueueRedraw();
    }

    internal bool AccessInput(InputEvent e)
    {
        if(connections!=null)
        {
            if(e is InputEventKey {Pressed:true,Keycode:Key.Escape})
            {CloseConnections();GetViewport().SetInputAsHandled();}
            // Let Godot deliver other input only to the native dialog.
            return true;
        }
        if(!WorkbenchAccess && !RackAccess)return false;
        var focused=GetViewport().GuiGetFocusOwner() as Godot.Button;
        if(e is InputEventMouseButton {Pressed:true}){focused?.ReleaseFocus();return false;}
        if(e is not InputEventKey {Pressed:true} key)return false;
        bool Handle(){GetViewport().SetInputAsHandled();return true;}
        if(WorkbenchAccess && key.CtrlPressed && key.Keycode==Key.L)
        {
            if(!key.Echo){menu="";OpenConnections();}
            return Handle();
        }
        if(WorkbenchAccess && key.CtrlPressed && key.Keycode==Key.Tab)
        {
            if(!key.Echo){menu="";ToggleSheet();}
            return Handle();
        }
        if(key.CtrlPressed || key.AltPressed || key.MetaPressed)return false;
        string? current=focused==null?null:accessButtons.FirstOrDefault(p=>p.Value==focused).Key;
        if(menu!="" && key.Keycode==Key.Escape)
        {
            focusAfterDraw="menu/"+menu;menu="";QueueRedraw();return Handle();
        }
        if(current!=null && key.Keycode is Key.Enter or Key.KpEnter or Key.Space)
        {
            if(!key.Echo)InvokeAccess(current);
            return Handle();
        }
        if(key.Keycode!=Key.Tab && (menu=="" || key.Keycode is not (Key.Down or Key.Up)))return false;
        var order=accessActions.Where(a=>accessButtons.ContainsKey(a.Command) &&
                (menu=="" || key.Keycode==Key.Tab || !a.Command.StartsWith("menu/")))
            .OrderBy(a=>a.Area.Position.Y).ThenBy(a=>a.Area.Position.X).Select(a=>a.Command).Distinct().ToList();
        if(order.Count==0)return Handle();
        bool back=key.ShiftPressed || key.Keycode==Key.Up;
        int index=current==null?-1:order.IndexOf(current);
        if(index<0 && back)index=0;
        accessButtons[order[(index+(back?-1:1)+order.Count)%order.Count]].GrabFocus();
        return Handle();
    }
}
