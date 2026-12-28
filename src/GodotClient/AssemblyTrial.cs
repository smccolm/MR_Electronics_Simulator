using Godot;
using System;
using System.Linq;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

internal sealed partial class Breadboard
{
    internal void TrialShadows(bool enabled)=>keyLight.ShadowEnabled=enabled;
}

public partial class Lab
{
    private int assemblyStage;
    private int layoutStep;
    private void CheckBuildPanel()
    {
        var layout=Board.Layout;
        var grip=layout.Dock.Position+new Vector2(0,300);
        void Drag(float dx)
        {
            PressAt(grip,true);
            HoverAt(grip+new Vector2(dx,0));
            PressAt(grip+new Vector2(dx,0),false);
        }
        if(Session.Current.Revision!=0)throw new Exception("Window controls changed the circuit");
        switch(layoutStep++)
        {
            case 0:
                if(layout.DockWidth!=460 || panel.ScopePlot.HasArea())throw new Exception("Unexpected initial dock");
                ClickControl("tab/Power");break;
            case 1:
                if(!panel.Buttons.Any(b=>b.Command=="sourceRack"))throw new Exception("Missing source setup");
                ClickControl("tab/Jumpers");break;
            case 2:
                CaptureAssembly("jumpers");
                ClickControl("jumper");
                _Input(new InputEventKey{Pressed=true,Keycode=Key.Escape});
                Drag(-60);break;
            case 3:
                if(layout.DockWidth!=520 || layout.Canvas.Size.X!=layout.Size.X-548)throw new Exception("Drag failed");
                ClickControl("dock");break;
            case 4:
                if(layout.DockWidth!=0 || layout.Canvas.Size.X!=layout.Size.X-28 ||
                    panel.Buttons.Any(b=>b.Command=="jumper"))throw new Exception("Hidden dock intercepted the canvas");
                CaptureAssembly("expanded");
                ClickControl("dock");break;
            case 5:
                if(layout.DockWidth!=520)throw new Exception("Width lost on collapse");
                ClickControl("tab/Oscilloscope");break;
            case 6:
                var plot=panel.ScopePlot;
                ClickAt(plot.Position+new Vector2(plot.Size.X*.05f,40));
                if(Math.Abs(panel.ScopeCursorMs-2.5)>.01)throw new Exception("Wide scope cursor drifted");
                ClickAt(plot.Position+new Vector2(plot.Size.X*.1f,40));
                Drag(60);break;
            case 7:
                if(layout.DockWidth!=460)throw new Exception("Dock failed to shrink");
                CheckBenchCamera();
                panel.QueueRedraw();
                GD.Print("BUILD_DOCK_OK");
                checkedCamera=true;
                break;
        }
    }
    private long assemblyRevision;
    private int readyFrame;
    private bool checkedCamera;
    private int previewStep;
    // Synthetic clicks enter at viewport coordinates, just like native input.
    private void Pointer(InputEventMouse input)
    {
        input.Position+=panel.Position;
        _Input(input);
    }
    private void PressAt(Vector2 pos,bool down)=>Pointer(new InputEventMouseButton
        {ButtonIndex=MouseButton.Left,Position=pos,Pressed=down});
    private void ClickAt(Vector2 pos){PressAt(pos,true);PressAt(pos,false);}
    private void HoverAt(Vector2 pos)=>Pointer(new InputEventMouseMotion{Position=pos});
    private PanelView.PartTip CheckTip(string layer,string name,params string[] sockets)
    {
        var tip=panel.PartTips.SingleOrDefault(t=>t.Layer==layer && t.Name==name);
        if(tip==null || !tip.Leads.Select(p=>p.Socket).SequenceEqual(sockets))
            throw new Exception($"Expected {layer} {name} at {Mouse}, found "+Wire.Encode(panel.PartTips));
        return tip;
    }

    private void CheckHoverGeometry()
    {
        var original=Board.Orientation;
        var resistor=new Seat("P5","A10","resistor");
        foreach(var view in new BenchView[]{new(0,90,0),new(180,39,0),new(24,56,1)})
        {
            Board.Frame(view);
            // At 24° the raised radial can is in front of the middle of R1.
            // Test both the nearer can and the exposed P5 end of the body.
            void ZoomHit(float along,string expected)
            {
                Board.Frame(view);
                var target=Board.ProjectBody(resistor,along);
                Board.Frame(Board.ZoomAt(target,12));
                var hit=Board.PartsAt(Board.ProjectBody(resistor,along));
                if(hit.Built!=null || hit.Preview?.Id!=expected)
                    throw new Exception($"Zoomed blueprint {view} at {along} mm expected {expected}, got {hit}");
            }
            ZoomHit(0,view.Separation==0?"R1":"C1");
            ZoomHit(-2.65f,"R1");
        }
        Board.Frame(new(0,90,0));
        foreach(string socket in new[]{"P1","N1"})
            if(Board.PartsAt(Board.ProjectSocket(socket)).Preview?.Id!="V1")
                throw new Exception("Missed supply plug "+socket);
        if(Board.PartsAt(Board.ProjectSocket("H20"))!=default)throw new Exception("Hit an empty socket");
        Board.Frame(original);
    }
    private void ActivateWithKeys(string title)
    {
        for(int i=0;i<120;i++)
        {
            if(GetViewport().GuiGetFocusOwner()?.AccessibilityName?.StartsWith(title,StringComparison.Ordinal)==true)
            {_Input(new InputEventKey{Pressed=true,Keycode=Key.Space});return;}
            _Input(new InputEventKey{Pressed=true,Keycode=Key.Tab});
        }
        throw new Exception("No keyboard action for "+title);
    }

    private void ClickControl(string name)
    {
        var rect=panel.Buttons.FirstOrDefault(p=>p.Command==name).Zone;
        if(rect.Size.X==0)throw new Exception("Missing control "+name+" / "+panel.Notice);
        ClickAt(rect.GetCenter());
    }
    private void DragTo(string socket,Vector2 pos)
    {
        var a=Board.ProjectSocket(socket);
        PressAt(a,true);
        Pointer(new InputEventMouseMotion{Position=pos,Relative=pos-a});
        PressAt(pos,false);
    }
    private void CheckReadout(bool connected)
    {
        var result=panel.Displayed ?? throw new Exception("Missing capture / "+panel.Notice);
        var expected=new RcResponse(connected);
        if(result.Target!="assembly" || result.Revision!=Session.Current.Revision ||
            Math.Abs(result.Raw.DcB-expected.FinalVolts)>.00001 || result.T63Ms==null ||
            Math.Abs(result.T63Ms.Value/expected.TauMs-1)>.01 || Math.Abs(result.Raw.At(5)-expected.At(5))>.005)
            throw new Exception("Wrong contact measurement: "+Wire.Encode(result.Summary()));
        GD.Print("PHYSICAL_CAPTURE "+Wire.Encode(new{connected,result.Revision,result.Raw.DcB,result.T63Ms,v5=result.Raw.At(5)}));
    }

    private void CaptureAssembly(string name)
    {
        if(!Has("--capture"))return;
        using var image=GetViewport().GetTexture().GetImage();
        if(image.GetSize()!=GetWindow().Size)
            throw new Exception($"Scaled framebuffer {image.GetSize()} in window {GetWindow().Size}");
        if(name=="assembly")GD.Print($"NATIVE_FRAME_OK pixels={image.GetSize()} layout={Board.Layout.Size}");
        var path=OS.GetEnvironment("BENCH_SCREENSHOT");
        if(!path.EndsWith("assembly.png",StringComparison.Ordinal))throw new Exception("Test output must end in assembly.png");
        if(image.SavePng(path[..^12]+name+".png")!=Error.Ok)throw new Exception("Cannot capture "+name);
    }

    // Compare identical frames with and without the key's shadows. A screen
    // full of well-lit geometry can pass a camera or exposure check while
    // every caster is outside the light's range.
    private Image? shadowFrame;
    private int shadowStep;
    private void CheckBenchShadows()
    {
        int index=shadowStep/3;
        string name=index switch {0=>"top",1=>"orbit",_=>"corner"};
        switch(shadowStep++%3)
        {
            case 0:
                Board.Frame(index switch
                {
                    0=>new(105,90,0,1.23f),
                    1=>new(59,85.5f,0,1.23f),
                    _=>new(0,85.5f,0,BenchView.MaxZoom)
                });
                if(index==2)
                {
                    var delta=Board.Layout.BoardArea.GetCenter()-Board.ProjectSocket("N8");
                    Board.Frame(Board.Orientation with {PanX=delta.X,PanY=delta.Y});
                }
                panel.QueueRedraw();
                break;
            case 1:
                CaptureAssembly("shadows-"+name);
                shadowFrame=GetViewport().GetTexture().GetImage();
                Board.TrialShadows(false);
                break;
            case 2:
                using(var lit=GetViewport().GetTexture().GetImage())
                using(var shaded=shadowFrame!)
                {
                    Board.TrialShadows(true);
                    var area=Board.Layout.BoardArea;
                    var scale=(Vector2)lit.GetSize()/Board.Layout.Size;
                    var start=(area.Position+panel.Position)*scale;
                    var end=(area.End+panel.Position)*scale;
                    int darker=0;
                    for(int y=(int)start.Y;y<end.Y;y+=3)
                    for(int x=(int)start.X;x<end.X;x+=3)
                        if(lit.GetPixel(x,y).G-shaded.GetPixel(x,y).G>.12f)darker++;
                    if(darker<40)throw new Exception($"Missing {name} shadows ({darker} samples)");
                    GD.Print($"BENCH_SHADOW_OK {name} {darker}");
                }
                shadowFrame=null;
                break;
        }
    }

    private void CheckBenchCamera()
    {
        var layout=Board.Layout;
        var area=layout.Canvas;
        if((area.Position+panel.Position).DistanceTo(new(14,54))>.01f ||
           (layout.Size-area.End-panel.Position).DistanceTo(new(474,12))>.01f ||
           Math.Abs(panel.Buttons.First(b=>b.Command=="clipA").Zone.Position.X+panel.Position.X-(layout.Size.X-446))>.01f)
            throw new Exception("Workbench edges out of alignment");
        // Both the rendered socket centre and pointer hit region must move with the canvas.
        Board.Frame(new(0,90,0));
        var centre=(Board.ProjectSocket("E15")+Board.ProjectSocket("F16"))*.5f;
        if(centre.DistanceTo(layout.BoardArea.GetCenter())>.1f)
            throw new Exception("Board is not centred in the work area");
        var plotLeft=new Vector2(layout.Size.X-400,342)-panel.Position;
        ClickAt(plotLeft+new Vector2(17.75f,0));
        if(Math.Abs(panel.ScopeCursorMs-2.5)>.01)throw new Exception("Scope cursor drifted");
        ClickAt(plotLeft+new Vector2(35.5f,0));
        GD.Print($"WORKSPACE_LAYOUT_OK viewport={layout.Size} canvas={area.Size}");
        foreach(int yaw in new[]{-7,0,72,90,180,270})
        foreach(int tilt in new[]{1,10,20,35,56,89,90})
        {
            Board.Frame(new(yaw,tilt,0));
            foreach(var hole in BoardMap.Holes)
                if(Board.SocketAt(Board.ProjectSocket(hole.Id))!=hole.Id)
                    throw new Exception($"Socket drift at {yaw}/{tilt} on {hole.Id}");
            Board.Frame(Board.Fit());
            foreach(var hole in BoardMap.Holes)
                if(!layout.BoardArea.HasPoint(Board.ProjectSocket(hole.Id)))
                    throw new Exception("Fit clipped "+hole.Id);
            var fitted=Board.Orientation;
            foreach(string corner in new[]{"P1","P30","S1","S30"})
            {
                Board.Frame(fitted);
                var cursor=Board.ProjectSocket(corner);
                Board.Frame(Board.ZoomAt(cursor,32));
                Board.Orientation.Validate();
                if(Board.Zoom!=12 || Board.ProjectSocket(corner).DistanceTo(cursor)>.1f || Board.SocketAt(cursor)!=corner)
                    throw new Exception($"Close-up drift at {yaw}/{tilt} on {corner}");
            }
        }

        float PitchAt(string a,string b)=>Board.ProjectSocket(a).DistanceTo(Board.ProjectSocket(b));
        Board.Frame(new(0,90,0));
        var pitch=PitchAt("P1","P2");
        if(Math.Abs(pitch-PitchAt("A1","B1"))>.01f)throw new Exception("Plan grid is not square");
        foreach(int angle in new[]{20,45,72,89})
        {
            Board.Frame(new(0,angle,0));
            float far=PitchAt("P1","P2"),near=PitchAt("S1","S2");
            if(near<=far || near>far*1.35f || Math.Abs(PitchAt("E15","E16")-pitch)>.5f)
                throw new Exception("Orbit perspective or scale changed unexpectedly at "+angle);
        }
        Board.Frame(new(72,20,1,1.2f,47,-36));
        var focus=Board.ProjectSocket("B10");
        Board.Frame(Board.ZoomAt(focus,1.1f));
        if(Board.ProjectSocket("B10").DistanceTo(focus)>.05f || Board.SocketAt(focus)!="B10")
            throw new Exception("Cursor zoom drifted on the separated deck");
        var seat=new Seat("B10","B14","resistor");
        var target=seat with {First="G20",Second="G24"};
        if(Board.MoveBody(seat,Board.ProjectBody(seat),Board.ProjectBody(target))!="G20")
            throw new Exception("Body translation lost socket alignment");
        Board.Frame(new(72,-20,0));
        if(Board.SocketAt(Board.ProjectSocket("B10"))!=null)throw new Exception("Underside accepted a drop");
        CheckSideView();
        Board.Frame(new(72,20,0));
        GD.Print("BENCH_CAMERA_OK");
    }

    private void CheckSelectionFocus(Placement placed)
    {
        void KeyPress(Key key,bool shift=false)=>_Input(new InputEventKey{Keycode=key,Pressed=true,ShiftPressed=shift});
        var original=Board.Orientation;
        long revision=Session.View.Revision;
        KeyPress(Key.Escape);
        KeyPress(Key.F);
        if(Board.Orientation!=original)throw new Exception("F without a selection moved the camera");
        foreach(var id in new[]{"C1","J1"})
        {
            var seat=placed.Seats[id];
            Board.Frame(new(0,90,0));
            ClickAt(Board.ProjectSocket(seat.First));
            var view=id=="C1"?new BenchView(27,42,1,1.6f,90,-28):new BenchView(-68,90,0,12,230,-310);
            Board.Frame(view);
            KeyPress(Key.F);
            void Check()
            {
                if(Board.ProjectBody(seat).DistanceTo(Board.Layout.BoardArea.GetCenter())>.1f ||
                   Board.Orientation!=Session.View.Camera || Board.Zoom!=view.Zoom || Board.Separation!=view.Separation ||
                   Session.View.Revision!=revision)throw new Exception("Focus lost "+id+" / "+Board.Orientation);
            }
            Check();
            if(Board.Yaw!=view.Yaw || Board.Tilt!=view.Tilt)throw new Exception("Focus changed angle");
            if(id=="C1")
            {
                for(int i=0;i<2;i++)
                {
                    var start=Board.Layout.BoardArea.Position+new Vector2(42,250);
                    var delta=new Vector2(46,17);
                    var yaw=Board.Yaw;
                    PressAt(start,true);
                    Pointer(new InputEventMouseMotion{Position=start+delta,Relative=delta});
                    PressAt(start+delta,false);
                    if(Board.Yaw==yaw)throw new Exception("Focus orbit did not turn");
                    Check();
                }
            }
            KeyPress(Key.T);
            Check();
            KeyPress(Key.F,true);
            if(Board.Tilt>=0)throw new Exception("Shift+F did not flip");
            Check();
            var saved=Board.Orientation;
            KeyPress(Key.Key0);
            if(Board.OrbitPoint!=null || Board.Orientation.PanX!=0 || Board.Orientation.PanY!=0)
                throw new Exception("Fit did not restore the board pivot");
            Board.Frame(saved);
            if(Board.ProjectBody(seat).DistanceTo(Board.Layout.BoardArea.GetCenter())>.1f)
                throw new Exception("Saved pan did not restore selection framing");
            KeyPress(Key.Escape);
        }
        Board.Frame(original);Session.Orient(original);
        GD.Print("SELECTION_FOCUS_OK");
    }

    private void CheckSideView()
    {
        void Drag(float dy)
        {
            var start=new Vector2(65,385);
            var delta=new Vector2(0,dy);
            PressAt(start,true);
            Pointer(new InputEventMouseMotion{Position=start+delta,Relative=delta});
            PressAt(start+delta,false);
        }
        Board.Frame(new(0,20,0));
        Drag(-100);
        var near=Board.ProjectSocket("S15");
        var far=Board.ProjectSocket("P15");
        if(Board.Tilt!=0 || Session.View.Camera?.Tilt!=0 || Math.Abs(near.Y-far.Y)>.01f ||
            Board.SocketAt(near)!=null || Board.CanPick)throw new Exception("Edge-on view failed");
        Drag(20);
        if(Board.Tilt!=7 || Board.SocketAt(Board.ProjectSocket("S15"))!="S15")
            throw new Exception("Could not leave the horizon");
        _Input(new InputEventKey{Keycode=Key.V,Pressed=true});
        if(Board.Tilt!=0)throw new Exception("Side shortcut failed");
        ClickControl("invert");
        Drag(20);
        if(Board.Tilt!=-7 || Board.CanPick)throw new Exception("Flip at zero failed");
        Drag(-100);
        Drag(20);
        if(Board.Tilt!=-7)throw new Exception("Underside drag lost its direction");
        ClickControl("orbitView");
        GD.Print("SIDE_VIEW_OK");
    }

    private void PlaceCloseUp(string socket)
    {
        var cursor=Board.ProjectSocket(socket);
        void Wheel(float ticks,bool fine=false)=>Pointer(new InputEventMouseButton
            {Position=cursor,Pressed=true,ButtonIndex=MouseButton.WheelUp,Factor=ticks,ShiftPressed=fine});
        var before=Board.Zoom;
        Wheel(1,true);
        if(Math.Abs(Board.Zoom-before*1.05f)>.001f)throw new Exception("Fine zoom failed");
        Wheel(16);
        if(Board.Zoom!=12 || Board.SocketAt(cursor)!=socket || Session.View.Camera!=Board.Orientation)
            throw new Exception("Zoom lost the placement target "+socket);
        ClickAt(cursor);
    }

    private void CheckPreviewNavigation()
    {
        void RightClick()=>Pointer(new InputEventMouseButton{
            ButtonIndex=MouseButton.Right,Pressed=true,Position=Board.ProjectSocket("C10")});
        bool Enabled(string name)=>panel.Buttons.Any(b=>b.Command==name);
        if(Session.Current.Revision!=1 || Session.View.Circuit!.Board.Seats.Count!=0)
            throw new Exception("Preview navigation edited the exercise");
        switch(previewStep++)
        {
            case 0:
                ClickControl("tab/Components");break;
            case 1:
                CheckHoverGeometry();
                RightClick();
                ClickControl("part:C1");
                ClickAt(Board.ProjectSocket("C10"));
                RightClick();
                break;
            case 2:
                if(!Board.HasPreview || !Enabled("accept") || Enabled("cancel") || Enabled("proposeRepair"))
                    throw new Exception("Right-click lost preview or left a placement active");
                CaptureAssembly("proposal");
                ClickControl("tab/Oscilloscope");break;
            case 3:
                ClickControl("clipA");
                _Input(new InputEventKey{Keycode=Key.Escape,Pressed=true});
                break;
            case 4:
                if(!Board.HasPreview || Enabled("cancel"))throw new Exception("Escape lost preview or kept clip");
                ClickControl("hidePreview");break;
            case 5:
                if(Board.HasPreview || Enabled("accept"))throw new Exception("Preview still active after hiding");
                ClickControl("blueprint");break;
            case 6:
                if(!Board.HasPreview)throw new Exception("Plan did not restore the blueprint");
                ClickControl("menu/Learn");break;
            case 7:ClickControl("overview");break;
            case 8:
                CaptureAssembly("overview");
                ClickControl("resume");break;
            case 9:
                if(!Board.HasPreview || !Enabled("nextFit"))throw new Exception("Resume lost the proposal");
                HoverAt(Board.ProjectBody(new Seat("P5","A10","resistor")));break;
            case 10:
                var r=CheckTip("Plan","R1","P5","A10");
                if(r.Type!="Resistor" || r.Value!="1 kΩ" || !r.Leads[0].Peers.Contains("V1.1") ||
                    !r.Leads[1].Peers.Contains("R2.1"))throw new Exception("Incorrect planned resistor connections");
                CaptureAssembly("hover-plan");
                HoverAt(Board.ProjectClip("A","P3"));break;
            case 11:
                var a=CheckTip("Plan","Clip A","P3");
                if(!a.Leads[0].Peers.Contains("R1.1"))throw new Exception("Probe missed input strip");
                CaptureAssembly("hover-probe");
                HoverAt(Board.ProjectBody(new Seat("B10","C12","jumper")));break;
            case 12:
                var wire=CheckTip("Plan","J1","B10","C12");
                if(!wire.Leads[0].Peers.Contains("C1.1") || wire.Leads[0].Peers.Contains("R2.1") ||
                    !wire.Leads[1].Peers.Contains("R2.1"))throw new Exception("Jumper ends mixed together");
                HoverAt(Board.ProjectSocket("H20"));break;
            case 13:
                if(panel.PartTips.Count!=0 || Enabled("cancel"))throw new Exception("Hover stuck or selected a part");
                ClickControl("tab/Components");
                GD.Print("PREVIEW_NAVIGATION_OK");
                assemblyStage++;
                break;
        }
    }

    private int repairStep;
    private BenchView beforePlan=null!;
    private void CheckBlueprintAndRepair()
    {
        bool Enabled(string command)=>panel.Buttons.Any(b=>b.Command==command);
        if(Session.Current.Revision!=assemblyRevision || Board.Orientation!=beforePlan ||
            Session.View.Circuit!.Board.Seats["J1"].First!="B11")
            throw new Exception("Preview changed the wiring or camera");
        if(!Enabled("blueprint") || !Enabled("proposeRepair"))
            throw new Exception("Both controls must remain available");
        switch(repairStep++)
        {
            case 0:
                if(!Board.HasPreview || Enabled("accept") || Enabled("nextFit"))
                    throw new Exception("A blueprint must not offer to reroute J1");
                CaptureAssembly("blueprint");
                ClickControl("blueprint");break;
            case 1:
                if(Board.HasPreview)throw new Exception("Plan did not toggle off");
                ClickControl("proposeRepair");break;
            case 2:
                if(!Board.HasPreview || !Enabled("accept"))throw new Exception("Repair missing");
                CaptureAssembly("repair");
                HoverAt(Board.ProjectSocket("C12"));break;
            case 3:
                CheckTip("Built","J1","B11","C12");
                CheckTip("Repair","J1","B10","C12");
                CaptureAssembly("hover-compare");
                ClickControl("blueprint");break;
            case 4:
                if(!Board.HasPreview || Enabled("accept"))throw new Exception("Repair leaked into Plan");
                ClickControl("proposeRepair");break;
            case 5:
                if(!Enabled("accept"))throw new Exception("Could not switch directly to repair");
                GD.Print("COMPONENT_HOVER_OK");
                GD.Print("BLUEPRINT_AND_REPAIR_OK");
                DragTo("D12",Board.ProjectSocket("E12"));
                assemblyStage++;
                break;
        }
    }

    private void TestAssembly()
    {
        if(frames<6 || panel.Measuring || panel.StationBusy)return;
        if(readyFrame==0){readyFrame=frames+3;return;}
        if(frames<readyFrame)return;
        readyFrame=0;
        var view=Session.View;
        var placed=view.Circuit!.Board;
        var report=view.Assembly!;
        if(Has("--resume-test"))
        {
            if(panel.Drawing || Board.Tilt!=90 || Board.Orientation.PanX!=36 || Board.Orientation.PanY!=12 ||
                Session.Title!="Lab A   /   RC assembly" || view.Circuit.ExerciseCopy==null ||
                placed.Seats["R2"].First!="E12" || !placed.Locked.Contains("R2"))
                throw new Exception("Saved workspace did not reopen");
            switch(assemblyStage++)
            {
                case 0:ClickControl("tab/Jumpers");break;
                case 1:ClickControl("part:J1");break;
                case 2:ClickControl("reverse");break;
                case 3:
                    if(placed.Seats["J1"].First!="C12")throw new Exception("Reopened jumper was not editable");
                    ClickControl("undo");break;
                case 4:
                    if(!report.Matches || placed.Seats["J1"].First!="B10")throw new Exception("Reopened undo failed");
                    GD.Print("REOPEN_AND_EDIT_OK");GetTree().Quit();break;
            }
            return;
        }
        if(!checkedCamera){CheckBuildPanel();return;}
        if(assemblyStage==1){CheckPreviewNavigation();return;}
        if(assemblyStage==18){CheckBlueprintAndRepair();return;}
        if(assemblyStage==37 && Has("--capture") && shadowStep<9){CheckBenchShadows();return;}
        switch(assemblyStage++)
        {
            case 0:
                if(Session.Persistent && Session.Title!="Lab A   /   RC assembly" || view.Revision!=0)
                    throw new Exception("Must start with an empty test project");
                CaptureAssembly("orbit");
                Board.Frame(Breadboard.DefaultView);
                ClickControl("lab");break;
            case 2:ClickControl("part:C1");break;
            case 3:
                PlaceCloseUp("C10");
                ClickControl("fitBoard");
                PlaceCloseUp("N8");
                break;
            case 4:
                if(placed.Seats["C1"].First!="C10" || placed.Seats["C1"].Second!="N8")throw new Exception("Manual placement");
                if(!Board.HasPreview || !panel.Buttons.Any(b=>b.Command=="blueprint") ||
                    !panel.Buttons.Any(b=>b.Command=="proposeRepair"))
                    throw new Exception("Manual placement lost the blueprint or repair control");
                CaptureAssembly("placement");
                GD.Print("CLOSE_PLACEMENT_OK");
                ClickControl("orbitView");break;
            case 5:ClickControl("nextFit");break;
            case 6:ClickControl("accept");break;
            case 7:
                if(!report.Matches)throw new Exception(Wire.Encode(report));
                HoverAt(Board.ProjectBody(placed.Seats["C1"]));
                break;
            case 8:
                var cap=CheckTip("Built","C1","C10","N8");
                if(cap.Value!="10 µF" || !cap.Leads[0].Peers.Contains("Clip B") ||
                    !cap.Leads[1].Peers.Contains("Reference") || panel.PartTips.Count!=1)
                    throw new Exception("Installed capacitor details");
                CaptureAssembly("hover-built");
                ClickControl("run");break;
            case 9:
                CheckReadout(true);
                CaptureAssembly("assembly");
                CheckSelectionFocus(placed);
                assemblyRevision=view.Revision;
                DragTo("B10",new Vector2(45,220));
                if(Session.Current.Revision!=assemblyRevision)throw new Exception("Near miss changed the circuit");
                DragTo("B10",Board.ProjectSocket("B11"));
                break;
            case 10:
                if(placed.Seats["J1"].First!="B11" || !report.Differences.Any(d=>d.Code=="OPEN"))throw new Exception("Missing fault");
                var explanation=panel.ExplainIssue(report.Differences.First(d=>d.Code=="OPEN"));
                if(!explanation.Contains("J1") || !explanation.Contains("Move B11") || !explanation.Contains("to B10"))
                    throw new Exception("Missing wiring help "+explanation);
                ClickControl("run");break;
            case 11:
                CheckReadout(false);CaptureAssembly("misplaced");ClickControl("rack");break;
            case 12:
                if(panel.Shot is not {ChannelB:"D10"} bench || Math.Abs(bench.Raw.B[^1]-5)>.06 ||
                   bench.Revision!=view.Revision || bench.Diagnosis.Finding!="Open connection")
                    throw new Exception("Rack missed the misplaced jumper");
                ClickControl("lab/Drawing");break;
            case 13:
                if(panel.Shot is not {ChannelB:"C1.1"} plan || Math.Abs(plan.Raw.B[^1]-2.5)>.001 ||
                   plan.Revision!=view.Revision)throw new Exception("Rack changed the schematic");
                GD.Print("RACK_BOARD_AND_SHEET_OK");
                ClickControl("closeRack");break;
            case 14:ClickControl("sheet");break;
            case 15:ClickControl("run");break;
            case 16:
                if(panel.Displayed is not {Target:"drawing"} drawing || Math.Abs(drawing.Raw.DcB-2.5)>.00001 ||
                    drawing.Revision!=view.Revision)throw new Exception("Physical fault changed the drawing");
                ClickControl("bench");break;
            case 17:
                if(panel.Displayed is not {Target:"assembly"} physical || Math.Abs(physical.Raw.DcB-5)>.00001 ||
                    physical.Revision!=view.Revision)throw new Exception("Switch lost the physical trace");
                GD.Print("SEPARATE_TRACES_OK");
                assemblyRevision=view.Revision;
                beforePlan=Board.Orientation;
                ClickControl("blueprint");break;
            case 19:ClickControl("fix");break;
            case 20:
                if(!placed.Locked.Contains("R2"))throw new Exception("Part did not lock");
                if(panel.Buttons.Any(b=>b.Command=="accept") || Board.HasPreview || report.Matches)
                    throw new Exception("Stale repair still available");
                ClickControl("tab/Components");break;
            case 21:ClickControl("part:R1");break;
            case 22:ClickControl("fix");break;
            case 23:ClickControl("part:C1");break;
            case 24:ClickControl("fix");break;
            case 25:ClickControl("menu/Learn");break;
            case 26:ClickControl("keep");break;
            case 27:ClickControl("proposeRepair");break;
            case 28:ClickControl("accept");break;
            case 29:
                if(!report.Matches || placed.Seats["R2"].First!="E12" || placed.Locked.Count!=3)
                    throw new Exception("Locked repair changed a pin");
                ClickControl("run");break;
            case 30:CheckReadout(true);ClickControl("menu/Learn");break;
            case 31:ClickControl("restore");break;
            case 32:
                if(report.Matches || placed.Seats["J1"].First!="B11")throw new Exception("Exercise missing");
                ClickControl("undo");break;
            case 33:
                if(!report.Matches)throw new Exception("Restore undo failed");
                ClickControl("explode");break;
            case 34:
                CaptureAssembly("contacts");
                ClickControl("sideView");break;
            case 35:
                if(Board.Tilt!=0 || Board.Separation!=1)throw new Exception("Side view lost separated contacts");
                CaptureAssembly("side");
                ClickControl("topView");break;
            case 36:
                var start=new Vector2(400,320);var delta=new Vector2(36,12);
                var original=Board.ProjectSocket("B10");
                Pointer(new InputEventMouseButton{Position=start,ButtonIndex=MouseButton.Middle,Pressed=true});
                Pointer(new InputEventMouseMotion{Position=start+delta,Relative=delta});
                Pointer(new InputEventMouseButton{Position=start+delta,ButtonIndex=MouseButton.Middle,Pressed=false});
                if(Board.Orientation.PanX!=36 || Board.Orientation.PanY!=12 ||
                    Board.ProjectSocket("B10").DistanceTo(original+delta)>.05f)throw new Exception("Pan failed");
                break;
            case 37:
                GD.Print("ASSEMBLY_INPUT_OK");
                GetTree().Quit();break;
        }
    }
}
