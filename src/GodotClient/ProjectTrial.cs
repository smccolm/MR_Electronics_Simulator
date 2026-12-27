using Godot;
using System;
using System.IO;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

public partial class Lab
{
    private int projectStage;
    private Guid originalId;
    private string originalCircuit="";
    private void TestProjects()
    {
        if(frames<6 || panel.ModuleBusy || panel.Measuring || panel.StationBusy)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        const string name="Capacitor study";
        void Shortcut(Key key,bool ctrl=false,bool shift=false)=>
            _Input(new InputEventKey{Pressed=true,CtrlPressed=ctrl,ShiftPressed=shift,Keycode=key});
        var view=Session.View;
        switch(projectStage++)
        {
            case 0:
                if(Session.Title!="Save As trial" || view.Revision!=0 ||
                    Path.GetFileName(Session.File)!="Original.mrlab")throw new Exception("Requires blank project trial");
                originalId=view.ProjectId!.Value;
                ClickControl("lab");break;
            case 1:ClickControl("accept");break;
            case 2:
                if(!view.Assembly!.Matches)throw new Exception("Assembly incomplete");
                originalCircuit=Wire.Encode(view.Circuit);
                CaptureAssembly("components");
                ClickControl("menu/Build");break;
            case 3:CaptureAssembly("build-menu");ClickControl("saveAs");break;
            case 4:panel.ProjectField!.Text=name;break;
            case 5:CaptureAssembly("save-as");ClickControl("confirmProject");break;
            case 6:
                if(Session.Title!=name || view.ProjectId==originalId || Wire.Encode(view.Circuit)!=originalCircuit)
                    throw new Exception("Wrong project copy");
                ClickControl("sheet");break;
            case 7:Shortcut(Key.S,true,true);break;
            case 8:panel.ProjectField!.Text="Original";Shortcut(Key.Enter);break;
            case 9:
                if(!panel.ProjectDialog || Session.Title!=name)throw new Exception("Duplicate allowed");
                Shortcut(Key.Escape);
                Session.Send(Operation.Apply,new Edit(Change.Rate,"C1",22,"uF"));Changed();break;
            case 10:ClickControl("menu/Build");break;
            case 11:ClickControl("openProject");break;
            case 12:panel.ProjectField!.Text="Original";break;
            case 13:Shortcut(Key.Enter);break;
            case 14:
                if(!panel.Drawing || view.ProjectId!=originalId || Wire.Encode(view.Circuit)!=originalCircuit)
                    throw new Exception("Original changed");
                Shortcut(Key.O,true);break;
            case 15:CaptureAssembly("open-project");panel.ProjectField!.Text=name;break;
            case 16:ClickControl("project/0");break;
            case 17:
                if(Session.Title!=name || view.Circuit!.Drawing.Symbols["C1"].Value!=22)
                    throw new Exception("Edit lost");
                ClickControl("undo");break;
            case 18:
                if(!Session.CanRedo || Wire.Encode(view.Circuit)!=originalCircuit)throw new Exception("History lost");
                GD.Print("PROJECT_SAVE_AS_OK");
                ClickControl("run");break;
            case 19:
                if(panel.Displayed?.Target!="drawing" || Math.Abs(panel.Displayed.Raw.At(5)-1.58)>.01)
                    throw new Exception("Expected charging curve");
                CaptureAssembly("capacitor-step");ClickControl("rack");break;
            case 20:ClickControl("lab/Drawing");break;
            case 21:ClickControl("sect/Meter");break;
            case 22:RackEntry("count","8192");break;
            case 23:ClickControl("sect/Scope");break;
            case 24:RackEntry("ms","10");break;
            case 25:ClickControl("sect/Source");break;
            case 26:RackEntry("hz","20");break;
            case 27:RackEntry("dc","2.5");break;
            case 28:RackEntry("peak","2.5");break;
            case 29:ClickControl("shape");break;
            case 30:ClickControl("shape");break;
            case 31:
                var run=panel.Shot!;
                if(run.Setup.Drive!.Shape!=Workshop.Instruments.ShapeKind.Square ||
                   run.TriggerMs==null || run.Raw.B[819]<2.47 || run.Raw.B[1638]>.03 ||
                   run.Raw.B[2457]<2.47 || run.Raw.B[3276]>.03)
                    throw new Exception("Missing repeated charge and discharge");
                CaptureAssembly("capacitor-cycles");
                GD.Print($"CAPACITOR_CYCLES_OK   {run.Raw.B[819]:0.000} V   {run.Raw.B[1638]:0.000} V");
                ClickControl("closeRack");break;
            default:TestFreeBuild();break;
        }
    }
}
