using System;
using System.IO;
using Godot;
using Workshop.Projects;

namespace Workshop;

internal sealed partial class HomeScreen
{
    internal void Activate(string key)=>actions[key].EmitSignal(BaseButton.SignalName.Pressed);
    internal void Submit(string title)
    {
        field!.Text=title;
        field.EmitSignal(LineEdit.SignalName.TextSubmitted,title);
    }
}

public partial class Lab
{
    private int homeStep,homeWait;
    private Guid? homeOriginal;

    private void HomeTrial()
    {
        try
        {
            if(++homeWait%5!=0)return;
            if(Has("--home-capture"))
            {
                int page=Array.IndexOf(args,"--page");
                if(homeWait==5 && page>=0 && page+1<args.Length)
                {
                    switch(args[page+1])
                    {
                        case "Examples":home!.Activate("examples");break;
                        case "Guides":home!.Activate("lessons");break;
                        case "Settings":home!.Activate("settings");break;
                        case "New":home!.Activate("new");break;
                    }
                }
                if(!home!.ThumbnailsReady || homeWait<15)return;
                using var shot=GetViewport().GetTexture().GetImage();
                var status=shot.SavePng(OS.GetEnvironment("BENCH_SCREENSHOT"));
                GD.Print("BENCH_CAPTURE");GetTree().Quit(status==Error.Ok?0:1);return;
            }
            if(!Has("--offline-test"))return;
            if(home!=null && !home.ThumbnailsReady)return;
            string folder=Profile!.Folder;
            string first=Path.Combine(folder,"First.mrlab");
            void Verify(bool value){if(!value)throw new Exception("Unexpected project or screen");}
            switch(homeStep++)
            {
                case 0:
                    Verify(home!=null && Session==null && Profile.Resume==null && !File.Exists(first));
                    home!.Activate("new");home.Submit("First");break;
                case 1:
                    Verify(Session.Persistent && Board.IsWorkbench && Session.Title=="First" &&
                        Session.View.Revision==0 && !panel.Drawing);
                    homeOriginal=Session.View.ProjectId;
                    ClickControl("lab");break;
                case 2:
                    Verify(Session.View.Revision==1);ClickControl("menu/File");break;
                case 3:
                    if(OS.GetEnvironment("BENCH_SCREENSHOT") is {Length:>0} path && DisplayServer.GetName()!="headless")
                    {
                        using var menu=GetViewport().GetTexture().GetImage();
                        menu.SavePng(path);
                    }
                    PressAt(panel.Buttons.Find(p=>p.Command=="closeProject").Zone.GetCenter(),true);break;
                case 4:
                    Verify(home!=null && Session==null && panel==null && Board==null);
                    using(var lease=new Workshop.Projects.Owner(first)){}
                    home!.Activate("settings");home.Activate("startup");
                    Verify(new HomeProfile(folder).Resume==first);
                    home.Activate("new");home.Submit("First");
                    Verify(Session==null);home.Submit("Second");break;
                case 5:
                    Verify(Session.Title=="Second");
                    ClickControl("menu/File");break;
                case 6:ClickControl("recent");break;
                case 7:ClickControl("recent/0");break;
                case 8:
                    Verify(Session.View.ProjectId==homeOriginal && Session.View.Revision==1);
                    _Input(new InputEventKey {Keycode=Key.W,CtrlPressed=true,Pressed=true});break;
                case 9:
                    Verify(home!=null && new HomeProfile(folder).Resume==null);
                    home!.Activate("project/"+first);break;
                case 10:
                    Verify(Session.View.ProjectId==homeOriginal && new HomeProfile(folder).Resume==first);
                    CloseProject();break;
                case 11:
                    home!.Activate("lessons");home.Activate("guide/01");home.Submit("Lesson");break;
                case 12:
                    Verify(Session.View.Revision==1 && Session.Title=="Lesson" && Session.View.Circuit!.Drawing.Symbols.Count>0);
                    CloseProject();break;
                case 13:
                    home!.Activate("examples");
                    string counter=Path.Combine(HomeProfile.Examples,"555-CD4026-counter.mrlab");
                    if(File.Exists(counter))
                    {
                        home.Activate("sample/"+counter);home.Submit("Counter");
                        Verify(Session.Title=="Counter" && Session.View.Assembly!.Matches &&
                            Session.View.ProjectId!=ProjectFile.Read(counter).ProjectId);
                    }
                    break;
                case 14:
                    if(home==null)CloseProject();
                    GD.Print("HOME_PROJECTS_OK");
                    GD.Print("FRESH_LAUNCH_OK");
                    GetTree().Quit();break;
            }
        }
        catch(Exception e){GD.PrintErr("Home stage "+homeStep+": "+e);GetTree().Quit(1);}
    }
}
