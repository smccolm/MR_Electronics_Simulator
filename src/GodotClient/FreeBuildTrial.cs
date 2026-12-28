using Godot;
using System;
using Workshop.Core;
using Workshop.Projects;
using System.Linq;

namespace Workshop;

public partial class Lab
{
    private int freeStage;
    private bool firstLeadTest;
    private long firstReading;
    private Guid dividerId;
    private long sweepTick,scopeRevision;

    // Runs only inside the disposable --project-test after testing the old lab.
    private void TestFreeBuild()
    {
        void Hit(Key code,bool ctrl=false,bool shift=false)=>
            _Input(new InputEventKey{Keycode=code,Pressed=true,CtrlPressed=ctrl,ShiftPressed=shift});
        void TextEntry(string value)
        {
            foreach(char c in value)_Input(new InputEventKey{Pressed=true,Unicode=c});
            Hit(Key.Enter);
        }
        void SocketClick(string socket)=>ClickAt(Board.ProjectSocket(socket));
        void Pair(string a,string b){SocketClick(a);SocketClick(b);}
        void Measure()
        {
            if(!panel.CurrentReading || panel.Displayed is not {Target:"assembly"} result ||
               Math.Abs(result.Raw.DcA-5)>.00001 || Math.Abs(result.Raw.DcB-2.5)>.00001)
                throw new Exception("Expected a 5 V / 2.5 V divider. "+panel.Notice);
        }
        var view=Session.View;
        var circuit=view.Circuit!;
        var seats=circuit.Board.Seats;
        if(freeStage==6 && !firstLeadTest)
        {
            firstLeadTest=true;
            ClickControl("add/resistor");Hit(Key.E);TextEntry("1500");SocketClick("A3");Hit(Key.O,true);
            if(!panel.ProjectDialog)throw new Exception("Open during placement");
            Hit(Key.Escape);return;
        }
        switch(freeStage++)
        {
            case 0:ClickControl("menu/File");break;
            case 1:ClickControl("newProject");break;
            case 2:panel.ProjectField!.Text="Free divider";Hit(Key.Enter);break;
            case 3:
                if(panel.Drawing || seats.Count!=0 || circuit.Drawing.Symbols.Count!=0 || view.Revision!=0 ||
                    view.Title!="Free divider")throw new Exception("New project reused the old project");
                dividerId=view.ProjectId!.Value;
                ClickControl("topView");ClickControl("tab/Power");break;
            case 4:ClickControl("add/step");Pair("P1","N1");break;
            case 5:ClickControl("tab/Components");break;
            case 6:CaptureAssembly("first-lead");SocketClick("A8");break;
            case 7:
                if(seats["R1"].Value!=1500)throw new Exception("Pre-placement rating");
                ClickControl("boardValue");TextEntry("1000");break;
            case 8:
                ClickControl("add/resistor");Hit(Key.L,true);
                if(GetViewport().GuiGetFocusOwner() is not LineEdit field || field.AccessibilityName!="Socket address")
                    throw new Exception("Socket entry did not get focus");
                foreach(string hole in new[]{"Z0","d9","D14"})
                    field.EmitSignal(LineEdit.SignalName.TextSubmitted,hole);
                Hit(Key.Escape);break;
            case 9:
                if(seats["R2"].First!="D9" || seats["R2"].Second!="D14")throw new Exception("Address entry failed");
                GD.Print("SOCKET_ENTRY_OK");ClickControl("tab/Jumpers");break;
            case 10:ClickControl("color/e84836");Hit(Key.W);Pair("P3","B3");break;
            case 11:ClickControl("color/297ada");SocketClick("B8");HoverAt(Board.ProjectSocket("B9"));break;
            case 12:CaptureAssembly("wire-preview");SocketClick("B9");break;
            case 13:ClickControl("color/191f28");Pair("B14","N14");Hit(Key.Escape);break;
            case 14:
                if(seats["J1"].Color!="e84836" || seats["J2"].Color!="297ada" || seats["J3"].Color!="191f28")
                    throw new Exception("Sticky wires lost colors");
                CaptureAssembly("wire-palette");ClickControl("tab/Oscilloscope");break;
            case 15:
                ClickControl("clipA");SocketClick("P2");
                ClickControl("clipB");SocketClick("C8");
                ClickControl("clipRef");SocketClick("N2");
                ClickControl("run");break;
            case 16:
                Measure();firstReading=view.Revision;
                if(view.Assembly!.HasDrawing || circuit.Drawing.Symbols.Count!=0)throw new Exception("Invented drawing");
                CaptureAssembly("free-divider");ClickControl("tab/Jumpers");break;
            case 17:ActivateWithKeys("Select J1 for recoloring");ActivateWithKeys("Select J2 for recoloring");break;
            case 18:CaptureAssembly("wire-checks");ClickControl("wireCustom");TextEntry("#F034AB");break;
            case 19:ActivateWithKeys("Recolor 2 wires");break;
            case 20:
                Measure();
                if(seats.Count!=6 || seats["J1"] is not {First:"P3",Second:"B3"} ||
                    seats["J2"] is not {First:"B8",Second:"B9"} || seats["J3"].Color!="191f28")
                    throw new Exception("Recolor changed wiring or an unselected wire");
                if(seats["J1"].Color!="f034ab" || seats["J2"].Color!="f034ab" ||
                   view.ElectricalRevision!=firstReading || view.Revision!=firstReading+1)
                    throw new Exception("Batch color changed measurement or history");
                ClickControl("undo");break;
            case 21:
                Measure();
                if(seats["J1"].Color!="e84836" || seats["J2"].Color!="297ada")throw new Exception("Color undo");
                ClickControl("part:J2");break;
            case 22:ClickControl("color/9556d8");ClickControl("paint");break;
            case 23:
                Measure();
                ClickControl("again");Pair("B8","C9");break;
            case 24:
                if(seats["J2"].Color!="9556d8" || seats["J2"].Second!="C9" || panel.CurrentReading || !panel.PreviousResult || !panel.ScopeState.Contains("Previous result"))
                    throw new Exception("Reroute should preserve color and invalidate the reading");
                Hit(Key.S,true,true);break;
            case 25:panel.ProjectField!.Text="Divider copy";Hit(Key.Enter);break;
            case 26:
                if(view.ProjectId==dividerId || view.Title!="Divider copy" || seats["J2"].Color!="9556d8")
                    throw new Exception("Board copy did not retain jumper colors");
                ClickControl("dock");Hit(Key.F5);break;
            case 27:Measure();CaptureAssembly("hidden-run");ClickControl("scope/dock");Hit(Key.O,true);break;
            case 28:panel.ProjectField!.Text="Free divider";Hit(Key.Enter);break;
            case 29:
                if(view.ProjectId!=dividerId || seats["J2"].Second!="C9")throw new Exception("Open lost build");
                ClickControl("run");break;
            case 30:
                Measure();GD.Print("FREE_BUILD_OK   5.000 V / 2.500 V   independent reload");
                Hit(Key.N,true);break;
            case 31:panel.ProjectField!.Text="Parts trial";Hit(Key.Enter);break;
            case 32:ClickControl("menu/Find");break;
            case 33:CaptureAssembly("find-menu");ClickControl("findParts");break;
            case 34:
                ClickControl("filterParts");
                if(panel.PartSearch is not { } search || !search.HasFocus())throw new Exception("Missing native parts search");
                search.Text="SN74HC00N";Hit(Key.Enter);break;
            case 35:ClickControl("stock/SN74HC00N");ClickControl("turnStock");break;
            case 36:CaptureAssembly("pinout");ClickControl("mountStock");SocketClick("A13");break;
            case 37:
                if(seats.Count!=0 || !panel.Notice.Contains("row E") || !panel.Notice.Contains("Try pin 1 at E"))throw new Exception("Expected gap explanation / "+panel.Notice);
                CaptureAssembly("package-guidance");SocketClick("E13");break;
            case 38:
                if(seats["U1"].Sockets()[13]!="F13")throw new Exception("IC rotation");
                ClickControl("allParts");break;
            case 39:ClickControl("stock/B3F-1000");break;
            case 40:ClickControl("mountStock");SocketClick("F18");break;
            case 41:ClickControl("push");break;
            case 42:
                if(seats["S1"].Package?.Pressed!=true)throw new Exception("Actuation");
                ClickControl("stock/1N4148-TAP");break;
            case 43:ClickControl("mountStock");SocketClick("H14");SocketClick("H17");break;
            case 44:ClickControl("stock/CFR-25JB-52-1K");break;
            case 45:ClickControl("mountStock");SocketClick("B15");SocketClick("D19");break;
            case 46:ClickControl("stock/ECEA1EKS100");break;
            case 47:ClickControl("mountStock");SocketClick("B21");SocketClick("A22");break;
            case 48:
                if(seats.Count!=5)throw new Exception("Package placement / "+panel.Notice);
                HoverAt(Board.ProjectBody(seats["U1"]));break;
            case 49:
                if(panel.PartTips.Count==0 || panel.PartTips[0].Leads.Length!=14)throw new Exception("Package hover");
                CaptureAssembly("packages");ClickControl("browse");break;
            case 50:CaptureAssembly("stock");Hit(Key.O,true);break;
            case 51:panel.ProjectField!.Text="Free divider";Hit(Key.Enter);break;
            case 52:Hit(Key.O,true);break;
            case 53:panel.ProjectField!.Text="Parts trial";Hit(Key.Enter);break;
            case 54:
                if(seats.Count!=5 || seats["U1"].Package is not {Version:1,Turns:2} || seats["S1"].Package?.Pressed!=true)
                    throw new Exception("Package replay");
                GD.Print("PART_CATALOGUE_OK   five packages / rotation / hover / offline replay");
                Hit(Key.N,true);break;
            case 55:panel.ProjectField!.Text="Power test";Hit(Key.Enter);break;
            case 56:ClickControl("topView");ClickControl("tab/Components");break;
            case 57:ClickControl("add/resistor");Hit(Key.E);TextEntry("10");Pair("D4","D9");break;
            case 58:ClickControl("tab/Power");break;
            case 59:ClickControl("ps/add");Pair("A4","A9");break;
            case 60:
                if(seats["PS1"].Supply is not {Enabled:false})throw new Exception("New output must be off");
                ClickControl("ps/output");break;
            case 61:
                if(view.Assembly!.Actual.Power![0] is not {Mode:"CV",Volts:5,Amps:0.5})throw new Exception("CV readback");
                CaptureAssembly("power-cv");
                ClickControl("ps/amps");TextEntry("0.2");break;
            case 62:
                if(view.Assembly!.Actual.Power![0] is not {Mode:"CC",Volts:2,Amps:0.2})throw new Exception("Current limit");
                CaptureAssembly("power-cc");
                ClickControl("ps/uvl");TextEntry("3");break;
            case 63:
                if(!seats["PS1"].Supply!.Enabled)throw new Exception("UVL must check the loaded voltage");
                ClickControl("ps/27");break;
            case 64:
                if(seats["PS1"].Supply is not {Enabled:false,Range:27,Uvl:3})throw new Exception("Range interlock");
                ClickControl("ps/amps");TextEntry("1");ClickControl("ps/output");break;
            case 65:
                if(seats["PS1"].Supply is not {Enabled:false,Alarm:true})throw new Exception("Expected UVL alarm");
                CaptureAssembly("power-alarm");ClickControl("ps/volts");TextEntry("2.5");break;
            case 66:
                if(seats["PS1"].Supply is not {Enabled:false,Alarm:true,Volts:2.5m})throw new Exception("Alarm cleared early");
                ClickControl("ps/output");
                if(Session.View.Circuit!.Board.Seats["PS1"].Supply is not {Enabled:false,Alarm:false})
                    throw new Exception("Reset must leave output off");
                ClickControl("ps/output");break;
            case 67:ClickControl("ps/add");Pair("B4","B9");break;
            case 68:ClickControl("ps/output");break;
            case 69:
                if(view.Assembly!.Actual.Issues[0].Code!="SOURCE_CONFLICT")throw new Exception("Expected power conflict");
                CaptureAssembly("power-conflict");ClickControl("ps/output");break;
            case 70:ClickControl("ps/prev");break;
            case 71:ClickControl("tab/Oscilloscope");break;
            case 72:
                ClickControl("clipA");SocketClick("E4");ClickControl("clipB");SocketClick("D4");
                ClickControl("clipRef");SocketClick("E9");ClickControl("run");break;
            case 73:
                if(panel.Displayed is not {Engine:"DC"} dc || Math.Abs(dc.Raw.DcB-2.5)>1e-8 ||
                    dc.Raw.A[0]!=dc.Raw.A[100])throw new Exception("DC rail was treated as a step. "+panel.Notice);
                CaptureAssembly("power-scope");Hit(Key.S,true,true);break;
            case 74:panel.ProjectField!.Text="Power copy";Hit(Key.Enter);break;
            case 75:
                if(view.Title!="Power copy")throw new Exception("Save As failed");
                Hit(Key.O,true);break;
            case 76:panel.ProjectField!.Text="Power test";Hit(Key.Enter);break;
            case 77:
                if(view.Title!="Power test" || seats["PS1"].Supply is not {Range:27,Volts:2.5m,Uvl:3,Enabled:true}
                    || seats["PS2"].Supply!.Enabled || view.Assembly!.Actual.Power![0].Amps!=.25)
                    throw new Exception("DC settings were not restored.");
                GD.Print("POWER_PANEL_OK   CV / CC / range / UVL / conflict / DC scope / replay");
                Hit(Key.O,true);break;
            case 78:panel.ProjectField!.Text="Original";Hit(Key.Enter);break;
            case 79:Hit(Key.S,true,true);break;
            case 80:panel.ProjectField!.Text="Scope test";Hit(Key.Enter);break;
            case 81:
                if(view.Title!="Scope test" || !view.Assembly!.Matches)throw new Exception("Wrong scope fixture");
                ClickControl("topView");ClickControl("tab/Oscilloscope");break;
            case 82:ClickControl("clipC");SocketClick("N4");ClickControl("scope/live");break;
            case 83:
                if(panel.ScopeTick==0)throw new Exception("Live did not start. "+panel.Notice);
                if(panel.ScopeTick<3000){freeStage--;break;}
                sweepTick=panel.ScopeTick;
                ClickControl("clipB");SocketClick("E10");break;
            case 84:
                if(panel.ScopeTick<=sweepTick || panel.Displayed is not {ChannelB:"E10"} probe ||
                    probe.Frame?.StartTick!=sweepTick || probe.Raw.B[0]<=0)throw new Exception("Probe reset the circuit");
                ClickControl("scope/live");sweepTick=panel.ScopeTick;break;
            case 85:
                if(panel.ScopeTick!=sweepTick || panel.CurrentReading)throw new Exception("Hold moved");
                ClickControl("scope/live");break;
            case 86:
                if(panel.ScopeTick<=sweepTick || !panel.CurrentReading)throw new Exception("Resume stalled");
                ClickControl("scope/single");break;
            case 87:
                if(panel.ScopeTick<5000){freeStage--;break;}
                if(panel.ScopeTick!=5000 || panel.CurrentReading || panel.Displayed is not {Frame:{Hertz:20}} shot ||
                   shot.ChannelC!="N4" || shot.Raw.At(25,"C")!=0 || shot.Raw.At(25)<2.48 || shot.Raw.At(50)>.02)throw new Exception("Single did not stop after one sweep");
                scopeRevision=shot.Revision;
                CaptureAssembly("live-scope");ClickControl("record");ClickControl("scope/pin");break;
            case 88:ClickControl("tab/Components");break;
            case 89:CaptureAssembly("scope-pin");ClickControl("tab/Oscilloscope");break;
            case 90:ClickControl("scope/pin");ClickControl("scope/hz");break;
            case 91:
                if(!panel.ScopeState.Contains("20 Hz") || !panel.ScopeState.Contains("Held"))throw new Exception("Changed the held trace label");
                ClickControl("scope/live");ClickControl("scope/compare");break;
            case 92:
                if(!panel.Comparing)throw new Exception("Comparison failed. "+panel.Notice);
                if(panel.ScopeTick<5100){freeStage--;break;}
                ClickControl("scope/live");break;
            case 93:
                CaptureAssembly("scope-compare");ClickControl("scope/style");ClickControl("scope/style");
                GD.Print("P2_WORKBENCH_OK   leads / keyboard recolor / hidden run / package fit / reset / reference");
                if(Has("--capture") && OS.GetName()=="Windows")ClickControl("scope/detach");
                break;
            case 94:
                if(Has("--capture") && OS.GetName()=="Windows")
                {
                    if(!panel.ScopeDetached)throw new Exception("Native scope missing");
                    var path=OS.GetEnvironment("BENCH_SCREENSHOT");
                    using var image=panel.DetachedImage();
                    if(image.SavePng(path[..^12]+"scope-window.png")!=Error.Ok)throw new Exception("Scope image");
                    ClickControl("scope/detach");
                }
                Hit(Key.O,true);break;
            case 95:panel.ProjectField!.Text="Power test";Hit(Key.Enter);break;
            case 96:Hit(Key.O,true);break;
            case 97:panel.ProjectField!.Text="Scope test";Hit(Key.Enter);break;
            case 98:ClickControl("tab/Oscilloscope");break;
            case 99:ClickControl("recall");break;
            case 100:
                if(panel.Displayed is not {Frame:{HeadTick:5000,Hertz:20},ChannelB:"E10"} saved ||
                    saved.ChannelC!="N4" || saved.Raw.At(25,"C")!=0 || saved.Revision!=scopeRevision || panel.CurrentReading || saved.Raw.At(25)<2.48)
                    throw new Exception("Scope reload failed. "+panel.Notice);
                GD.Print("LIVE_SCOPE_OK   live / probe move / hold / resume / single / pin / compare / reload");
                Hit(Key.O,true);break;
            case 101:panel.ProjectField!.Text="Free divider";Hit(Key.Enter);break;
            case 102:Hit(Key.S,true,true);break;
            case 103:panel.ProjectField!.Text="Board drawing";Hit(Key.Enter);break;
            case 104:ClickControl("topView");ClickControl("tab/Components");break;
            case 105:ClickControl("add/capacitor");Pair("C8","N8");Hit(Key.Escape);break;
            case 106:ClickControl("generate");break;
            case 107:
                if(panel.Draft is not {Paths.Length:3,Edit.Member:"create"} || circuit.Drawing.Symbols.Count!=0)
                    throw new Exception("Missing or destructive preview. "+panel.Notice);
                SocketClick("P3");break;
            case 108:
                CaptureAssembly("drawing-preview");ClickControl("applyDraft");break;
            case 109:
                if(!panel.Drawing || !view.Assembly!.Matches || !seats.ContainsKey("C1"))
                    throw new Exception("Created schematic lost board connectivity. "+panel.Notice);
                CaptureAssembly("generated-sheet");ClickControl("run");break;
            case 110:
                if(panel.Displayed is not { } trace || Math.Abs(trace.Raw.At(5)-1.57938)>.001 ||
                   Math.Abs(trace.Raw.DcB-2.5)>.00001)throw new Exception("Generated RC trace. "+panel.Notice);
                ClickControl("bench");break;
            case 111:
                Session.Send(Operation.Apply,new Edit(Change.Jumper,"J1",First:"P16",Second:"B3"));Changed();break;
            case 112:ClickControl("generate");break;
            case 113:
                if(panel.Draft==null || !panel.Draft.Changes.Any(i=>i.Code=="RAIL_BREAK"))
                    throw new Exception("Split input rail missed. "+panel.Notice);
                CaptureAssembly("rail-break");ClickControl("applyDraft");break;
            case 114:
                if(!panel.Reviewing || view.Assembly!.Matches)throw new Exception("Replacement skipped confirmation");
                ClickControl("dismissDraft");break;
            case 115:ClickControl("undo");break;
            case 116:
                if(!view.Assembly!.Matches)throw new Exception("Cancel changed the drawing");
                ClickControl("undo");break;
            case 117:
                if(circuit.Drawing.Symbols.Count!=0 || seats.Count!=7)throw new Exception("Undo altered board");
                ClickControl("redo");break;
            case 118:
                if(!view.Assembly!.Matches)throw new Exception("Redo did not restore schematic");
                GD.Print("GENERATE_DRAWING_OK   preview / create / measure / split rail / cancel / undo / redo");
                Hit(Key.N,true);break;
            case 119:panel.ProjectField!.Text="Reverse build";Hit(Key.Enter);break;
            case 120:ClickControl("topView");ClickControl("sheet");break;
            case 121:
                Session.Send(Operation.Apply,[..Exercise.LoadedRc(),new(Change.Rate,"R2",2000,"ohm")]);Changed();break;
            case 122:ClickControl("sync");break;
            case 123:
                if(panel.Review?.ToBoard.Steps[1].Target!="R1" || seats.Count!=0)throw new Exception("Expected R1 in board preview");
                ClickControl("step/1");break;
            case 124:CaptureAssembly("generate-board");ClickControl("syncOne");break;
            case 125:
                if(seats.Count!=1 || !seats.ContainsKey("R1"))throw new Exception("Selected placement failed");
                DragTo(seats["R1"].First,Board.ProjectSocket("P14"));break;
            case 126:
                if(seats["R1"].First!="P14")throw new Exception("Hand adjustment lost. "+panel.Notice);
                ClickControl("syncLock");break;
            case 127:
                if(!circuit.Board.Locked.Contains("R1") || panel.Review!.ToBoard.Edits.Any(e=>e.Target=="R1"))
                    throw new Exception("Lock was ignored");
                CaptureAssembly("sync-locked");ClickControl("syncAll");break;
            case 128:
                if(!view.Assembly!.Matches || seats["R1"].First!="P14")throw new Exception("Board did not match");
                ClickControl("undo");break;
            case 129:
                if(seats.Count!=1 || !circuit.Board.Locked.Contains("R1"))throw new Exception("Batch undo");
                ClickControl("redo");break;
            case 130:ClickControl("run");break;
            case 131:
                if(panel.Displayed is not {Target:"assembly"} output || Math.Abs(output.Raw.DcB-10.0/3)>.00001)
                    throw new Exception("Reverse build voltage");
                Session.Send(Operation.Apply,new Edit(Change.BoardRate,"R2",1000,"ohm"));Changed();break;
            case 132:ClickControl("sync");break;
            case 133:ClickControl("toDrawing");break;
            case 134:
                CaptureAssembly("sync-values");
                Session.Send(Operation.Apply,new Edit(Change.Layout,"R2",At:new(12,0),Turns:1));Changed();break;
            case 135:
                if(panel.Buttons.Any(b=>b.Command is "syncOne" or "syncAll"))throw new Exception("Stale controls");
                ClickControl("syncRefresh");break;
            case 136:ClickControl("syncAll");break;
            case 137:
                if(!panel.Drawing || !view.Assembly!.Matches || circuit.Drawing.Symbols["R2"].Value!=1000 ||
                   circuit.Drawing.Symbols["R2"].At.X!=12)throw new Exception("Drawing update discarded layout");
                ClickControl("tab/Components");break;
            case 138:ClickControl("browse");break;
            case 139:ClickControl("stock/SN74HC00N");break;
            case 140:ClickControl("mountStock");break;
            case 141:ClickAt(Board.Layout.Paper(false).GetCenter()+new Vector2(155,15));break;
            case 142:
                if(!circuit.Drawing.Symbols.Values.Any(s=>s.Shape==Shape.Nand))throw new Exception("Missing catalogue symbol");
                ClickControl("undo");break;
            case 143:
                if(!view.Assembly!.Matches)throw new Exception("Catalogue undo changed assembly");
                GD.Print("SYNC_BOARD_OK   reverse / hand placement / lock / apply / undo / measurement / stale / preserve routes / catalogue");
                Hit(Key.N,true);break;
            case 144:panel.ProjectField!.Text="Linked stages";Hit(Key.Enter);break;
            case 145:ClickControl("boards");break;
            case 146:ActivateWithKeys("Two-stage demo");break;
            case 147:ClickControl("mapMeasure");break;
            case 148:
                if(!panel.CurrentReading || panel.Displayed is not { } connected ||
                    Math.Abs(connected.Raw.DcA-2)>.00001 || Math.Abs(connected.Raw.DcB-2)>.00001)
                    throw new Exception("Linked measurement failed / "+panel.Notice);
                CaptureAssembly("linked-boards");ClickControl("toggleWire/K3");break;
            case 149:Hit(Key.F5);break;
            case 150:
                if(!panel.CurrentReading || panel.Displayed is not { } opened ||
                    Math.Abs(opened.Raw.DcA-2.5)>.00001 || Math.Abs(opened.Raw.DcB)>.00001)
                    throw new Exception("Cable was not isolated / "+panel.Notice);
                CaptureAssembly("cable-open");ClickControl("toggleWire/K3");break;
            case 151:ClickControl("linkTab/Probes");break;
            case 152:ClickControl("linkProbe/B");break;
            case 153:ClickControl("mapPort/B/OUT");break;
            case 154:ClickControl("mapPick/B");break;
            case 155:ClickControl("mapScope");break;
            case 156:ClickControl("run");break;
            case 157:
                if(!panel.CurrentReading || panel.Displayed is not { } final || Math.Abs(final.Raw.DcB-1)>.00001 ||
                   circuit.Boards?.Active!="B" || seats.Count!=2 || final.ChannelB!="B/OUT")
                    throw new Exception("Reconnected scope failed / "+panel.Notice);
                CaptureAssembly("linked-scope");
                GD.Print("LINKED_BOARDS_OK   demo / open cable / reconnect / retap / active board / 1 V");
                Hit(Key.N,true);break;
            case 158:panel.ProjectField!.Text="Module copies";Hit(Key.Enter);break;
            case 159:
                Hit(Key.Z);Hit(Key.Y);
                if(Session.Current.Revision!=0)throw new Exception("Plain history shortcut");
                Hit(Key.M,true);break;
            case 160:ClickControl("modEdit/search");panel.TrialModuleText("search","Linked stages");break;
            case 161:ClickControl("modResult/1");break;
            case 162:CaptureAssembly("module-library");ClickControl("modTab/Parts");break;
            case 163:CaptureAssembly("module-parts");ClickControl("modTab/Connections");break;
            case 164:CaptureAssembly("module-nets");ClickControl("modEdit/alias");panel.TrialModuleText("alias","Pair",false);
                Hit(Key.Up);
                if(panel.ModuleBusy)throw new Exception("Arrow left a name field");
                break;
            case 165:ClickControl("modEdit/instance");panel.TrialModuleText("instance","Lab");break;
            case 166:ClickControl("modPlace");break;
            case 167:
                if(circuit.Boards?.Modules["Pair@5"].Pin?.Title!="Linked stages" ||
                   circuit.Boards.Cables.Count!=4 || circuit.Boards.Others["Lab.A"].Content.Board.Seats.Count!=2)
                    throw new Exception("Missing pinned assembly");
                ClickControl("undo");break;
            case 168:
                if(circuit.Boards!=null)throw new Exception("Undo must remove the entire import and placement");
                ClickControl("redo");break;
            case 169:ClickControl("linkTab/Probes");break;
            case 170:ClickControl("linkProbe/A");ClickControl("mapPort/Lab.A/OUT");break;
            case 171:ClickControl("linkProbe/B");ClickControl("mapPort/Lab.B/OUT");break;
            case 172:ClickControl("linkProbe/Ref");ClickControl("mapPort/Lab.Main/GND");break;
            case 173:Hit(Key.F5);break;
            case 174:
                if(!panel.CurrentReading || panel.Displayed is not { } copy ||
                   Math.Abs(copy.Raw.DcA-2)>.00001 || Math.Abs(copy.Raw.DcB-1)>.00001)
                    throw new Exception("Module voltage mismatch / "+panel.Notice);
                CaptureAssembly("module-placed");
                ClickControl("modules");break;
            case 175:ClickControl("modEdit/search");panel.TrialModuleText("search","Stage@1");break;
            case 176:ClickControl("modImport");break;
            case 177:
                if(circuit.Boards?.Modules.Count!=2 || circuit.Boards.Others.Count!=3)
                    throw new Exception("Import only changed the physical build");
                GD.Print("MODULE_LIBRARY_OK   search / preview / alias / place / undo / redo / probes / import only");
                GetTree().Quit();break;
        }
    }
}
