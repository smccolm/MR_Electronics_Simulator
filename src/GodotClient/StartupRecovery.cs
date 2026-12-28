using System;
using System.IO;
using Godot;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class Lab
{
    private string? startupFile;

    internal static void AttachDialog(Node owner,Window dialog)
    {
        // One-shot embedded dialogs. Godot 4.8 restores parent focus before it
        // clears the exclusive child. Windows accessibility would otherwise
        // send focus back to a window the viewport has already removed.
        dialog.FocusExited+=()=>{if(!dialog.Visible)dialog.Exclusive=false;};
        owner.AddChild(dialog);
    }

    internal void BrowseProject(Action<string> open)
    {
        var picker=new FileDialog {FileMode=FileDialog.FileModeEnum.OpenFile,
            Access=FileDialog.AccessEnum.Filesystem,Title="Open Project",Exclusive=true,
            Filters=["*.mrlab ; Workshop projects"],CurrentDir=Path.GetDirectoryName(Session?.File??startupFile)??ProjectSettings.GlobalizePath("user://")};
        AttachDialog(this,picker);
        picker.FileSelected+=file=>{picker.QueueFree();open(Path.GetFullPath(file));};
        picker.Canceled+=picker.QueueFree;
        picker.PopupCenteredRatio(.78f);
    }

    internal void RecoverFromHome(string path,Exception error)
    {
        home!.Hide();home.QueueFree();home=null;
        startupFile=path;RecoverStartup(error);
    }

    private void RecoverStartup(Exception failure)
    {
        var file=startupFile;
        var box=new VBoxContainer {Position=new(90,120),Size=new(1040,630)};
        box.AddThemeConstantOverride("separation",16);
        AddChild(box);
        var text=new Label {AutowrapMode=TextServer.AutowrapMode.WordSmart};
        text.AddThemeFontSizeOverride("font_size",20);
        box.AddChild(text);
        var row=new HBoxContainer();
        box.AddChild(row);
        var name=new LineEdit {PlaceholderText="New project or recovery copy name",MaxLength=80,
            AccessibilityName="New project or recovery copy name"};
        box.AddChild(name);
        var error=new Label {AutowrapMode=TextServer.AutowrapMode.WordSmart};
        void Try(Func<Inspector> action)
        {
            Inspector next;
            try{next=action();}
            catch(Exception ex){error.Text="Could not open. "+ex.Message+"   ·   Try another file or a different name.";return;}
            Session=next;
            box.Hide();box.QueueFree();
            RememberProject();
            SetProcess(true);SetProcessInput(true);
            StartWorkshop();
        }
        Godot.Button Add(string title, Action action)
        {
            var button=new Godot.Button {Text=title,CustomMinimumSize=new(205,48)};
            row.AddChild(button);button.Pressed+=action;return button;
        }
        bool busy=failure is DomainError {Code:"BUSY"};
        var home=ProjectFolder;
        string reason=busy?"This project is open elsewhere. Close that copy before retrying.":
            "The project could not be read. Your original is unchanged.";
        text.Text=$"{reason}\n{file}    ·    {failure.Message}\nNew projects and recovered copies go to {home}";
        Add("Open another project…",()=>BrowseProject(path=>Try(()=>new Inspector(path,false)))).GrabFocus();
        Add("Home",()=>{box.Hide();box.QueueFree();Profile?.Closed();ShowHome();});
        if(file!=null)Add("Retry",()=>Try(()=>new Inspector(file,false)));
        Add("New Project",()=>Try(()=>Inspector.CreateProject(home,name.Text)));
        if(!busy && file!=null && File.Exists(file+".bak"))
        {
            try
            {
                var rev=ProjectFile.ValidateBackup(file);
                name.Text=Path.GetFileNameWithoutExtension(file)+" recovered";
                Add($"Restore r{rev} as copy",()=>Try(()=>new Inspector(ProjectFile.OpenCopy(file,home,name.Text,true),false)));
            }
            catch(Exception e){error.Text="Backup unavailable. "+e.Message;}
        }
        else if(!busy)error.Text="No backup found. Open another file or enter a project name.";
        box.AddChild(error);
    }
}
