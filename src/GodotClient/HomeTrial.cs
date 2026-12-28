using System;
using System.IO;
using Godot;
using Workshop.Projects;
using Workshop.Core;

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
                        case "Jameco":home!.Activate("new");home.Activate("jameco");home.Activate("railLinks");break;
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
                    Verify(Session==null);
                    home.Activate("jameco");home.Activate("railLinks");home.Submit("Second");break;
                case 5:
                    Verify(Session.Title=="Second" && Session.View.Circuit!.Board.Breadboard==BreadboardType.Jameco3220 &&
                        Session.View.Circuit.Board.Seats.Count==10);
                    foreach(var view in new[]{Board.InitialView,new BenchView(-90,90,0),new BenchView(0,56,0)})
                    {
                        Board.Frame(view);
                        Board.Frame(Board.Fit());
                        foreach(var socket in BoardMap.Jameco.Points)
                        {
                            var point=Board.ProjectSocket(socket.Id);
                            if(!Board.Layout.BoardArea.HasPoint(point) || Board.SocketAt(point)!=socket.Id)
                                throw new Exception($"Jameco picking at {socket.Id} ({view.Yaw}, {view.Tilt})");
                        }
                        var corner=Board.ProjectSocket("J63-4");
                        Board.Frame(Board.ZoomAt(corner,32));
                        Board.Orientation.Validate();
                        Verify(Board.SocketAt(corner)=="J63-4");
                    }
                    // Even the jumpers at the far ends of the station must
                    // stay within the saved pan bounds at full magnification.
                    foreach(var wire in Session.View.Circuit!.Board.Seats.Values)
                    foreach(var angle in new[]{new BenchView(43,0,1,12),new BenchView(-90,90,0,12)})
                    {
                        Board.Frame(angle,Board.Center(wire));
                        Board.Orientation.Validate();
                        Verify(Board.ProjectBody(wire).DistanceTo(Board.Layout.BoardArea.GetCenter())<.1f);
                    }
                    Board.Frame(Board.InitialView);
                    GD.Print("JAMECO_PICKING_OK");
                    ClickControl("menu/File");break;
                case 6:ClickControl("recent");break;
                case 7:ClickControl("recent/0");break;
                case 8:
                    Verify(Session.View.ProjectId==homeOriginal && Session.View.Revision==1 && Session.View.Circuit!.Board.Layout==BoardMap.Compact);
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
                    break;
                case 15:
                    // Source builds may have no packaged examples and still be
                    // showing the Examples page. Start from a known workspace.
                    home!.Activate("new");home.Submit("Workbench");break;
                case 16:
                    _Input(new InputEventKey {Keycode=Key.N,CtrlPressed=true,Pressed=true});break;
                case 17:
                    ClickControl("pickJameco");break;
                case 18:
                    panel.ProjectField!.Text="Large blank";
                    ClickControl("confirmProject");break;
                case 19:
                    Verify(Session.Title=="Large blank" && Session.View.Circuit!.Board.Layout==BoardMap.Jameco &&
                        Session.View.Circuit.Board.Seats.Count==0 && Session.View.Revision==0);
                    CloseProject();
                    GD.Print("HOME_PROJECTS_OK");
                    GD.Print("FRESH_LAUNCH_OK");
                    GetTree().Quit();break;
            }
        }
        catch(Exception e){GD.PrintErr("Home stage "+homeStep+": "+e);GetTree().Quit(1);}
    }
}
