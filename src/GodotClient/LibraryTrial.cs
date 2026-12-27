using System;
using Godot;

namespace Workshop;

public partial class Lab
{
    private int shelfStage=-1;
    private void LibraryImage(string name)
    {
        if(!Has("--capture"))return;
        string path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("library.png",StringComparison.Ordinal))throw new Exception("Expected library.png");
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.SavePng(path[..^11]+name+".png")!=Error.Ok)throw new Exception("Image capture failed");
    }

    private void TestLibrary()
    {
        if(frames<6)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        var sheet=Session.View.Circuit!.Drawing;
        void Press(Key key)=>_Input(new InputEventKey{Pressed=true,Keycode=key});
        switch(shelfStage++)
        {
            case -1:ClickControl("menu/Tools");break;
            case 0:
                if(Session.Persistent && (Session.Title!="Library lab" || Session.Current.Revision!=0))
                    throw new Exception("Use a fresh library trial project");
                ClickControl("library");break;
            case 1:LibraryImage("library");ClickControl("use");break;
            case 2:ClickControl("card/Divider@2");break;
            case 3:ClickControl("use");break;
            case 4:ClickControl("pins/X1");break;
            case 5:LibraryImage("variants");ClickControl("upgrade");break;
            case 6:
                if(sheet.Symbols["X1"].Name!="Divider@2")throw new Exception("Upgrade");
                ClickControl("undo");break;
            case 7:
                if(sheet.Symbols["X1"].Name!="Divider@1" || sheet.Symbols["X2"].Name!="Divider@2")
                    throw new Exception("Rollback");
                ClickControl("draft/fork");break;
            case 8:ClickControl("keep");break;
            case 9:ClickControl("use");break;
            case 10:
                if(!sheet.Symbols["X3"].Name!.StartsWith("Local"))throw new Exception("Fork");
                ClickControl("draft/spice");break;
            case 11:ClickControl("gaps");break;
            case 12:LibraryImage("review");ClickControl("cancelDraft");break;
            case 13:ClickControl("clear");break;
            case 14:ClickControl("reindex");break;
            case 15:ClickControl("edit/query");break;
            case 16:
                foreach(char letter in "truth:0110")_Input(new InputEventKey{Pressed=true,Unicode=letter});
                Press(Key.Enter);break;
            case 17:ClickControl("card/Xor@1");break;
            case 18:ClickControl("card/Half@1");break;
            case 19:ClickControl("sheet");break;
            case 20:Press(Key.F10);break;
            case 21:
                if(!panel.LibraryOpen || Session.Current.Revision!=5)throw new Exception("Navigation");
                GD.Print("LIBRARY_INPUT_OK "+Session.Current.Revision);GetTree().Quit();break;
        }
    }
}
