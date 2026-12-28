using System;
using System.IO;
using Godot;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class Lab
{
    private HomeScreen? home;
    private Node3D model=null!;
    internal HomeProfile? Profile {get;private set;}
    internal string ProjectFolder=>Profile?.Folder??ProjectSettings.GlobalizePath("user://");

    private void ShowHome(string error="")
    {
        GetWindow().Title="Home   —   MR Electronics Simulator";
        Profile??=new HomeProfile(ProjectFolder);
        home=new HomeScreen(this,Profile,error);
        AddChild(home);
        home.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        SetProcessInput(false);
        SetProcess(Has("--offline-test") || Has("--home-capture"));
    }

    internal void FromHome(Inspector next)
    {
        home!.Hide();home.QueueFree();home=null;
        Session=next;
        startupFile=next.File;
        Dock.Hidden=false;Dock.Tab="Components";
        SetProcess(true);SetProcessInput(true);
        StartWorkshop();
        RememberProject();
    }

    internal void CloseProject()
    {
        if(panel.ModuleBusy)return;
        if(panel.GuardSource("close this project",ReturnHome))return;
        ReturnHome();
    }

    private void ReturnHome()
    {
        GetViewport().SizeChanged-=ResizeWorkspace;
        GetWindow().MouseExited-=ClearHover;
        cancel?.Cancel();cancel?.Dispose();cancel=null;job=null;
        panel.EndProject();
        panel.Hide();panel.QueueFree();panel=null!;
        model.Hide();model.QueueFree();model=null!;Board=null!;
        Session.Dispose();Session=null!;
        startupFile=null;Measurement=null;Failure=null;
        orbit=cursor=slider=false;CursorMs=5;Compare=true;
        Mouse=new(-1,-1);
        Profile?.Closed();
        ShowHome();
    }

    private void UpdateProjectTitle()
    {
        if(Session.File==null)return;
        var board=Session.View.Circuit?.Boards;
        GetWindow().Title=Session.Title+(board==null?"":"   /   "+board.Active)+"   —   MR Electronics Simulator";
    }

    internal void SwitchProject(Inspector next,bool savedAs,bool blank=false)
    {
        // Recreate transient tools so an equal revision in another file
        // cannot reuse a proposal, measurement, selection or pending edit.
        bool drawing=!blank && panel.Drawing;
        if(blank){Dock.Tab="Components";Dock.Hidden=false;}
        panel.EndProject();
        panel.Hide();
        panel.QueueFree();
        if(savedAs && !blank)next.CopyOrigin=$"{Session.Title} · {Session.Identity}";
        Session.Dispose();
        Session=next;startupFile=next.File;
        UpdateProjectTitle();
        Board.Hint(Session.View.Circuit!,null);
        panel=new PanelView {OwnerLab=this,MouseFilter=Control.MouseFilterEnum.Ignore};
        AddChild(panel);panel.CheckDraftFiles();
        ResizeWorkspace();
        Changed();
        if(drawing)panel.ToggleSheet();
        else if(!savedAs)panel.ResumeUnplacedLab();

        // Explicit --lab-file launches never redirect the desktop shortcut.
        RememberProject();
    }

    private void RememberProject()
    {
        if(Session.File!=null)Profile?.Remember(Session.File);
    }
}

public partial class PanelView
{
    internal void EndProject()
    {
        StopMeasurement();StopStation();CloseScratchShelf();CloseScopeWindow();
    }
}
