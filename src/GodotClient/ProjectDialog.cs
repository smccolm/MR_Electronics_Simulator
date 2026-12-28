using System;
using System.IO;
using System.Linq;
using Godot;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class PanelView
{
    internal LineEdit? ProjectField {get;private set;}
    internal bool ProjectDialog=>ProjectField!=null;
    private bool naming,creating,examples;
    private string? copyExample;
    private string ExampleFolder=>HomeProfile.Examples;
    private string HomeFolder=>Path.GetDirectoryName(Desk.File!)!;
    private string ListFolder=>examples?ExampleFolder:HomeFolder;

    private void ListProjects()
    {
        projectOffset=0;projectFiles=[];projectError="";
        try
        {
            projectFiles=Directory.EnumerateFiles(ListFolder,"*.mrlab")
                .Where(path=>!File.GetAttributes(path).HasFlag(System.IO.FileAttributes.ReparsePoint))
                .OrderByDescending(File.GetLastWriteTimeUtc).ThenBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException)
        {projectError=examples?"Examples are available in the desktop package.":"Could not read the project folder.";}
    }

    private void ProjectRecords()
    {
        string Records(string ext)
        {
            var folder=Desk.File+ext;
            try
            {
                var names=Directory.Exists(folder)?Directory.GetFiles(folder,$"{Desk.View.ProjectId:N}-*.json")
                    .OrderByDescending(File.GetLastWriteTimeUtc).Select(p=>$"{File.GetLastWriteTime(p):g}    {Path.GetFileName(p)}").ToList():[];
                return names.Count==0?"None":string.Join("\n",names);
            }
            catch(Exception){return "Folder unavailable";}
        }
        var origin=Desk.CopyOrigin==null?"":$"\nExisting automation connections still target {Desk.CopyOrigin}. Reconnect to edit this copy.";
        var info=$"{Desk.Title}   ·   {Desk.Identity}   ·   r{State.Revision}\n{Desk.File}{origin}\n"+
            $"{Design.Board.Seats.Count} placed items   ·   {Design.Drawing.Symbols.Count} schematic symbols   ·   {Design.Boards?.Active??"Main"}\n"+
            "Accepted edits save automatically. Save As includes project history and archived measurements. Editor drafts and temporary traces stay separate.\n"+
            $"Exercise checkpoint   ·   {(Design.ExerciseCopy==null?"None":"Learn → Restore")}\n"+
            $"Firmware F11   ·   {(Design.Firmware==null?0:2)} files    /    Computer F12   ·   {(Design.Computer==null?"No saved program":Design.Computer.Language+" · "+Design.Computer.Live.Board.Program.Hash[..8])}\n"+
            $"PCB views   ·   A {(Desk.View.Views?.First==null?"empty":"saved")}    B {(Desk.View.Views?.Second==null?"empty":"saved")}\n"+
            $"Board versions   ·   {string.Join(", ",Design.Boards?.Modules.Keys??[])}\n"+
            $"{Desk.ExternalSummary}\nUndo on the bench reverses the latest editable change.\n\nScope captures   ·   .captures\n{Records(".captures")}\n\nRack studies   ·   .studies\n{Records(".studies")}";
        ReadDetails("Project Properties",info);
    }

    private void ReadDetails(string title,string details)
    {
        var dialog=new AcceptDialog {Title=title,Exclusive=true};
        Lab.AttachDialog(this,dialog);
        var body=new TextEdit {Text=details,Editable=false,WrapMode=TextEdit.LineWrappingMode.Boundary,
            AccessibilityName=title,CustomMinimumSize=new(810,510)};
        StyleReadout(body);
        body.AddThemeFontSizeOverride("font_size",18);
        dialog.AddChild(body);
        dialog.Confirmed+=dialog.QueueFree;
        dialog.Canceled+=dialog.QueueFree;
        dialog.PopupCentered();
        body.GrabFocus();
    }
    private BreadboardType newBoard;
    private bool newLinks;
    private int projectOffset;
    private long projectRevision;
    private bool suspendedLead;
    private string projectError="";
    private string[] projectFiles=[];
    private const int PageRows=6;

    private void ShowProjects(bool saveAs,bool blank=false,string? example=null)
    {
        if(!Desk.Persistent || ProjectDialog)return;
        suspendedLead=placing && firstHole!=null;
        CancelGesture();
        if(!placing && clip==null)CancelBoardDrag();
        creating=blank;newBoard=BreadboardType.Compact;newLinks=false;
        naming=saveAs || blank;
        projectRevision=State.Revision;
        projectOffset=0;
        projectError="";
        Buttons.Clear();
        examples=false;copyExample=example;
        if(!naming)ListProjects();
        var field=new LineEdit {
            Position=new Vector2(401,creating?302:naming?387:250),Size=new Vector2(638,48),MaxLength=80,
            PlaceholderText=naming?"Enter a unique project name":"Find a project…",
            ContextMenuEnabled=false
        };
        field.AddThemeFontSizeOverride("font_size",19);
        field.AddThemeColorOverride("font_color",new Color(Ink));
        field.AddThemeColorOverride("caret_color",new Color(Teal));
        var style=new StyleBoxFlat {BgColor=new Color(Paper),BorderColor=new Color(Teal),
            ContentMarginLeft=13,ContentMarginRight=13};
        style.SetBorderWidthAll(1);style.SetCornerRadiusAll(6);
        field.AddThemeStyleboxOverride("normal",style);
        field.AddThemeStyleboxOverride("focus",style);
        field.TextChanged+=_=>{projectOffset=0;projectError="";QueueRedraw();};
        ProjectField=field;
        AddChild(field);
        field.GrabFocus();
        QueueRedraw();
    }

    private string[] MatchesFilter()=>projectFiles.Where(path=>Path.GetFileNameWithoutExtension(path)
        .Contains(ProjectField!.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();

    private void DrawProjectDialog()
    {
        Buttons.Clear();accessActions.Clear();
        DrawAt(Vector2.Zero);
        DrawRect(Workspace.Bounds,new Color("03090fc9"));
        int y=creating?173:naming?258:139;
        Box(369,y,702,creating?489:naming?384:622,Face,14,"42636a");
        Text(401,y+50,creating?"New Project":copyExample!=null?"Copy example to your project folder":naming?"Save Project As":"Open Project",25);
        if(!naming)
        {
            Button(610,155,124,"My folder","folder",!examples);
            Button(742,155,156,"Examples","examples",examples);
            Button(906,155,133,"Browse…","browse");
        }
        LabelText(401,y+83,637,naming?"Destination   /   "+HomeFolder:ListFolder,16,Muted);
        if(naming)
        {
            Text(401,y+117,"PROJECT NAME",14,Teal,true);
            if(creating)
            {
                bool large=newBoard==BreadboardType.Jameco3220;
                Text(401,387,"BREADBOARD",14,Teal,true);
                Button(401,402,270,"Compact  ·  420 sockets","pickCompact",!large,true,46);
                Button(682,402,357,"Jameco ValuePro  ·  3,220 sockets","pickJameco",large,true,46);
                if(large)
                    Button(401,462,638,newLinks?"Linked rails  ·  10 removable jumpers":"Link the five rail pairs with 10 removable jumpers","toggleLinks",newLinks,true,42);
                else Text(402,489,"30 rows  ·  four independent continuous power rails",16,Muted);
            }
            else
            {
                Text(402,463,"The new .mrlab file opens here. Your original stays unchanged.",16,Ink);
                Text(402,491,copyExample!=null?"The packaged example stays unchanged.":"Includes history, saved code and measurements. Clients stay on the original.",15,Muted);
            }
            LabelText(402,534,637,projectError,16,Amber);
            Button(702,568,129,"Cancel","dismissProject",false,true,43);
            Button(842,568,197,creating?"Create Project":"Save As","confirmProject",true,true,43);
            return;
        }
        var files=MatchesFilter();
        for(int i=0;i<PageRows && projectOffset+i<files.Length;i++)
        {
            string path=files[projectOffset+i];
            bool current=path==Desk.File;
            int row=316+i*49;
            bool hover=new Rect2(401,row,638,42).HasPoint(OwnerLab.Mouse);
            Box(401,row,638,42,current?"18463f":hover?"304853":"1d303a",6);
            LabelText(416,row+27,505,FitTip(Path.GetFileNameWithoutExtension(path),502,16),16,current?Teal:Ink);
            Text(940,row+26,current?"Current":examples?"Copy…":"Open  ›",15,current?Teal:Muted);
            if(!current)RegisterAction(new Rect2(401,row,638,42),"project/"+i,(examples?"Copy ":"Open ")+Path.GetFileNameWithoutExtension(path));
        }
        if(files.Length==0)Text(402,352,"No matching projects.",17,Muted);
        LabelText(402,643,637,projectError,16,Amber);
        Text(402,701,files.Length==0?"0 files":$"{projectOffset+1} – {Math.Min(projectOffset+PageRows,files.Length)}  /  {files.Length}",15,Muted);
        Button(542,674,121,"Previous","previousProject",false,projectOffset>0,41);
        Button(673,674,121,"Next","nextProject",false,projectOffset+PageRows<files.Length,41);
        Button(895,674,144,"Cancel","dismissProject",false,true,41);
    }

    private void DismissProject()
    {
        if(suspendedLead && State.Revision!=projectRevision)
        {
            CancelBoardDrag();message="Board changed. Choose the part and first socket again.";
        }
        suspendedLead=false;
        ProjectField!.Hide();
        ProjectField.QueueFree();
        ProjectField=null;
        Buttons.Clear();
        QueueRedraw();
    }

    private void ProjectCommand(string command)
    {
        QueueRedraw();
        switch(command)
        {
            case "folder":case "examples":
                examples=command=="examples";ProjectField!.Clear();ListProjects();return;
            case "browse":
                OwnerLab.BrowseProject(path=>
                {
                    if(string.Equals(path,Desk.File,StringComparison.OrdinalIgnoreCase)){DismissProject();return;}
                    if(string.Equals(Path.GetDirectoryName(path),ExampleFolder,StringComparison.OrdinalIgnoreCase))
                    {CopySelected(path);return;}
                    try{OwnerLab.SwitchProject(new Inspector(path,false),false);}
                    catch(Exception e){projectError="Could not open · "+e.Message;QueueRedraw();}
                });
                return;
            case "pickCompact":newBoard=BreadboardType.Compact;newLinks=false;return;
            case "pickJameco":newBoard=BreadboardType.Jameco3220;return;
            case "toggleLinks":newLinks=!newLinks;return;
            case "dismissProject":DismissProject();return;
            case "nextProject":projectOffset+=PageRows;return;
            case "previousProject":projectOffset-=PageRows;return;
        }
        Inspector next;
        try
        {
            if(copyExample!=null)next=new Inspector(ProjectFile.OpenCopy(copyExample,HomeFolder,ProjectField!.Text),false);
            else if(creating)next=Inspector.CreateProject(HomeFolder,ProjectField!.Text,newBoard,newLinks);
            else if(naming)next=Desk.SaveAs(ProjectField!.Text,projectRevision);
            else
            {
                var choices=MatchesFilter();
                int index=projectOffset+(command.StartsWith("project/")?int.Parse(command[8..]):0);
                if(index>=choices.Length)return;
                if(choices[index]==Desk.File){DismissProject();return;}
                if(examples){CopySelected(choices[index]);return;}
                next=new Inspector(choices[index],false);
            }
        }
        catch(DomainError e)
        {
            projectError=e.Code switch
            {
                "ALREADY_EXISTS"=>"That name is taken. Enter a different name.",
                "INVALID_PROJECT_NAME"=>"Enter a valid filename without a path or reserved characters.",
                "BUSY"=>"This file is open in another window.",
                "INVALID_ARCHIVE"=>"Could not copy the saved measurements. The original is unchanged.",
                "REVISION_CONFLICT"=>"Project changed. Cancel and reopen Save As to copy the latest revision.",
                _=>"Could not open or save this project.   "+e.Code
            };
            ProjectField!.GrabFocus();
            return;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException)
        {projectError="Cannot access that project. Check its name and folder permissions.";return;}
        OwnerLab.SwitchProject(next,naming && copyExample==null,creating);
    }

    private void CopySelected(string path)
    {
        DismissProject();ShowProjects(true,false,path);
        ProjectField!.Text=Path.GetFileNameWithoutExtension(path)+" copy";
        ProjectField.SelectAll();
    }

    internal void ProjectInput(InputEvent input)
    {
        if(input is InputEventKey {Pressed:true,Echo:false} key)
        {
            if(key.Keycode==Key.Escape)DismissProject();
            else if(key.Keycode is Key.Enter or Key.KpEnter && GetViewport().GuiGetFocusOwner() is not Godot.Button)
            {
                GetViewport().SetInputAsHandled();
                ProjectCommand("confirmProject");
            }
            return; // LineEdit handles text, selection, clipboard and caret.
        }
        if(input is InputEventMouseMotion)QueueRedraw();
        if(input is not InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} b)return;
        foreach(var (rect,cmd) in Buttons)
            if(rect.HasPoint(b.Position)){ProjectCommand(cmd);return;}
    }
}
