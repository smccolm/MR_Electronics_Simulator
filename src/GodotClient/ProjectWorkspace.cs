using System;
using System.IO;
using Godot;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class Lab
{
    private string? lastProject;

    private Inspector OpenProfile()
    {
        var home=ProjectSettings.GlobalizePath("user://");
        lastProject=Path.Combine(home,"last-project.txt");
        try
        {
            if(System.IO.File.Exists(lastProject))
            {
                var name=ProjectFile.ProjectName(System.IO.File.ReadAllText(lastProject));
                var file=Path.Combine(home,name+".mrlab");
                if(System.IO.File.Exists(file))return new Inspector(file,false);
            }
        }
        catch(Exception e) when(e is DomainError or IOException or UnauthorizedAccessException)
        {GD.PushWarning("Could not resume last project. Opening Lab A. "+e.Message);}
        return new Inspector(Path.Combine(home,"LabA.mrlab"),true);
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
        panel.StopMeasurement();
        panel.StopStation();
        panel.CloseScratchShelf();
        panel.Hide();
        panel.QueueFree();
        Session.Dispose();
        Session=next;
        UpdateProjectTitle();
        Board.Hint(Session.View.Circuit!,null);
        panel=new PanelView {OwnerLab=this,MouseFilter=Control.MouseFilterEnum.Ignore};
        AddChild(panel);
        ResizeWorkspace();
        Changed();
        if(drawing)panel.ToggleSheet();
        else if(!savedAs)panel.ResumeUnplacedLab();

        // Explicit --lab-file launches never redirect the desktop shortcut.
        if(lastProject!=null)
        {
            try
            {
                System.IO.File.WriteAllText(lastProject+".tmp",Path.GetFileNameWithoutExtension(next.File));
                System.IO.File.Move(lastProject+".tmp",lastProject,true);
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException)
            {GD.PushWarning("Project open. Unable to remember it for next launch.");}
        }
    }
}
