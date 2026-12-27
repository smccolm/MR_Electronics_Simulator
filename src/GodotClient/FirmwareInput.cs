using Godot;
using System;
using System.Linq;
using Workshop.Core;
using Fw=Workshop.Firmware;

namespace Workshop;

public partial class PanelView
{
    internal bool FirmwareOpen {get;private set;}
    internal string FirmwareNote {get;private set;}="";
    internal CodeEdit SourceEditor {get;private set;}=null!;
    private Fw.ProgramPage fwPage=Fw.ProgramPage.New();
    private Fw.SourceFiles draft=Fw.Lessons.Example("Blink");
    private Fw.Capture? fwTrace;
    private string sourceFile="main.s",inspectMode="CPU";
    private bool settingSource,viewImage,sourceConflict;
    private long firmwareRevision=-1;
    private int listOffset,registerPage;
    private uint ramAddress=0x80000000;
    private int? selectedLine;
    private bool DirtySource=>draft!=fwPage.Files;
    private bool ImageSource=>fwPage.Active!=null && (viewImage || draft==fwPage.Active.Source);
    private const int WaveX=178,WaveW=1200;

    private void MakeEditor()
    {
        var editor=new CodeEdit{
            Position=new(35,204),Size=new(442,307),GuttersDrawLineNumbers=true,
            GuttersDrawBreakpointsGutter=true,GuttersDrawExecutingLines=true,HighlightCurrentLine=true,
            DrawTabs=false,ScrollSmooth=false,AutoBraceCompletionEnabled=false
        };
        editor.AddThemeFontOverride("font",mono);
        editor.AddThemeFontSizeOverride("font_size",16);
        editor.AddThemeConstantOverride("line_spacing",2);
        editor.AddThemeColorOverride("font_color",new Color(Ink));
        editor.AddThemeColorOverride("line_number_color",new Color("78939f"));
        editor.AddThemeColorOverride("caret_color",new Color(Teal));
        editor.AddThemeColorOverride("current_line_color",new Color("1a3541"));
        editor.AddThemeColorOverride("selection_color",new Color("315163"));
        editor.AddThemeColorOverride("breakpoint_color",new Color("ff8277"));
        editor.AddThemeColorOverride("executing_line_color",new Color(Amber));
        var style=new StyleBoxFlat{BgColor=new Color("0b1821")};
        foreach(string state in new[]{"normal","read_only","focus"})editor.AddThemeStyleboxOverride(state,style);
        var syntax=new CodeHighlighter{NumberColor=new Color(Amber),SymbolColor=new Color("82a5b6")};
        syntax.AddColorRegion("#","",new Color("8ca9b7"),true);
        foreach(var op in ("li la lui auipc add addi sub sll slli slt slti sltu sltiu xor xori srl srli "+
                 "sra srai or ori and andi j jal jalr call ret beq bne blt bge bltu bgeu lw lb lbu sw sb "+
                 "csrr csrw csrs csrc mret nop ebreak").Split(' '))
            syntax.AddKeywordColor(op,new Color(Teal));
        for(int n=0;n<32;n++)syntax.AddKeywordColor("x"+n,new Color("b8b4ff"));
        editor.SyntaxHighlighter=syntax;
        editor.AccessibilityName="Firmware source · Ctrl+Tab for controls";
        AddChild(editor);SourceEditor=editor;
        editor.TextChanged+=()=>{
            if(settingSource || viewImage || !FirmwareOpen)return;
            ReadDraft();TrackDraft(false);PaintSource(false);QueueRedraw();
        };
        editor.BreakpointToggled+=line=>{
            if(settingSource || !FirmwareOpen)return;
            ReadDraft();
            if(!ImageSource){FirmwareNote="Build this source before setting a breakpoint.";PaintSource(false);return;}
            IssueFirmware(new Fw.Command("break",File:sourceFile,Line:(int)line+1));
        };
    }

    internal void ToggleFirmware()
    {
        if(FirmwareOpen)
        {
            ReadDraft();
            if(GuardSource("leave firmware",ToggleFirmware))return;
            SourceEditor.ReleaseFocus();SourceEditor.Hide();FirmwareOpen=false;QueueRedraw();return;
        }
        if(!CanOpenLibrary || LibraryOpen)return;
        StopMeasurement();CancelGesture();CancelBoardDrag();
        if(SourceEditor==null)MakeEditor();
        FirmwareOpen=true;viewImage=false;sourceFile="main.s";sourceConflict=false;FirmwareNote="";
        fwPage=Design.Firmware??Fw.ProgramPage.New();draft=fwPage.Files;
        SourceEditor!.Show();firmwareRevision=-1;SyncFirmware(true);RestoreDraft(false);
    }

    private void ReadDraft()
    {
        if(viewImage || settingSource)return;
        draft=sourceFile=="main.s"?draft with {Main=SourceEditor.Text}:draft with {Io=SourceEditor.Text};
    }

    private void PaintSource(bool load)
    {
        settingSource=true;
        try
        {
            var files=viewImage && fwPage.Active!=null?fwPage.Active.Source:draft;
            SourceEditor.Editable=!viewImage;
            string source=sourceFile=="main.s"?files.Main:files.Io;
            if(load && SourceEditor.Text!=source)
            {
                SourceEditor.Text=source;
                SourceEditor.ClearUndoHistory();SourceEditor.ScrollVertical=0;
                selectedLine=null;
            }
            SourceEditor.ClearBreakpointedLines();
            SourceEditor.ClearExecutingLines();
            if(selectedLine is int old && old<SourceEditor.GetLineCount())
                SourceEditor.SetLineBackgroundColor(old,Colors.Transparent);
            selectedLine=null;
            if(ImageSource && fwTrace!=null)
            {
                foreach(var ins in fwTrace.Listing.Where(i=>i.Source.File==sourceFile))
                {
                    int index=ins.Source.Line-1;
                    if(fwPage.Control.Breakpoints.Contains(ins.Pc))SourceEditor.SetLineAsBreakpoint(index,true);
                    if(ins.Pc==fwTrace.Current.Pc)SourceEditor.SetLineAsExecuting(index,true);
                    if(ins.Pc==fwTrace.Cursor.Previous)selectedLine=index;
                }
                if(selectedLine is int highlight)SourceEditor.SetLineBackgroundColor(highlight,new Color("214942"));
            }
            if(!viewImage && !DirtySource && fwPage.Failed?.Error is {} error && error.At.File==sourceFile)
            {
                selectedLine=error.At.Line-1;
                SourceEditor.SetLineBackgroundColor(selectedLine.Value,new Color("552e30"));
            }
            if(load && selectedLine is int indexToShow)
            {
                SourceEditor.SetCaretLine(indexToShow);
                SourceEditor.AdjustViewportToCaret();
            }
        }
        finally{settingSource=false;}
    }

    internal void SyncFirmware(bool reload=false)
    {
        if(!FirmwareOpen || !reload && firmwareRevision==State.Revision)return;
        var next=Design.Firmware??Fw.ProgramPage.New();
        if(next.Files!=fwPage.Files)
        {
            if(!reload && DirtySource && draft!=next.Files)
            {
                sourceConflict=true;FirmwareNote="Newer source arrived. Save draft or reload explicitly.";
            }
            else {draft=next.Files;viewImage=false;reload=true;}
        }
        fwPage=next;
        if(fwPage.Active==null)viewImage=false;
        firmwareRevision=State.Revision;
        fwTrace=next.Active==null?null:Fw.Debugger.Inspect(next,ramAddress,64);
        if(fwTrace!=null)
        {
            uint focus=fwTrace.Cursor.Previous??fwTrace.Current.Pc;
            int at=Array.FindIndex(fwTrace.Listing,i=>i.Pc==focus);
            listOffset=Math.Clamp(at-4,0,Math.Max(0,fwTrace.Listing.Length-9));
        }
        PaintSource(reload);
        QueueRedraw();
    }

    private bool IssueFirmware(params Fw.Command[] commands)
    {
        bool success=Send(commands.Select(c=>new Edit(Change.Firmware,"workspace",Program:c)).ToArray());
        FirmwareNote=success?"":Desk.Status??"Firmware edit failed";
        if(!success){PaintSource(false);return false;}
        bool changesFiles=commands.Any(c=>c.Action is "build" or "save" or "example");
        if(changesFiles){viewImage=false;sourceConflict=false;draft=Design.Firmware!.Files;}
        SyncFirmware(changesFiles);
        if(changesFiles)TrackDraft(false);
        var error=fwPage.Failed?.Error;
        if(changesFiles && error!=null)
        {
            sourceFile=error.At.File;PaintSource(true);
            SourceEditor.SetCaretColumn(Math.Max(0,error.At.Column-1));
        }
        return true;
    }

    private bool PreviousBinary=>fwPage.Active!=null && (fwPage.Failed!=null || draft!=fwPage.Active.Source);

    private void FollowEvent(int tick)
    {
        if(!IssueFirmware(new Fw.Command("cursor",Tick:tick)) || fwTrace==null)return;
        var ins=fwTrace.Listing.FirstOrDefault(i=>i.Pc==fwTrace.Cursor.Previous);
        if(ins==null || !ImageSource)return;
        sourceFile=ins.Source.File;PaintSource(true);
    }

    private void FirmwareAction(string action)
    {
        ReadDraft();SourceEditor.ReleaseFocus();FirmwareNote="";
        if(action.StartsWith("decimal/"))
        {
            var fields=action.Split('/');
            ReadDetails("Register at cursor",$"{fields[1]}   0x{uint.Parse(fields[2]):X8} = {fields[2]} decimal");return;
        }
        if(action.StartsWith("demo/"))
        {
            if(DirtySource || sourceConflict){FirmwareNote="Save source or reload before loading an example.";return;}
            sourceFile="main.s";
            IssueFirmware(new("example",Name:action[5..]),new("build"));return;
        }
        if(action.StartsWith("file/")){sourceFile=action[5..];PaintSource(true);return;}
        if(action.StartsWith("cpu/")){inspectMode=action[4..];registerPage=0;QueueRedraw();return;}
        if(action.StartsWith("addr/")){IssueFirmware(new Fw.Command("break",Address:uint.Parse(action[5..])));return;}
        var control=fwPage.Control;
        switch(action)
        {
            case "closeFw":ToggleFirmware();return;
            case "activeSource":viewImage=!viewImage;PaintSource(true);break;
            case "reloadFw":
                if(!GuardSource("reload firmware",()=>ReloadSource(false)))ReloadSource(false);
                break;
            case "profile":
                if(!viewImage)draft=draft with {Profile=draft.Profile=="debug"?"fast":"debug"};
                TrackDraft(false);PaintSource(false);break;
            case "saveFw":
                if(sourceConflict)GuardSource("resolve firmware changes",()=>{});
                else SaveDraft(false);
                break;
            case "buildFw":
                if(sourceConflict){FirmwareNote="Choose Save source or Reload first.";break;}
                IssueFirmware(new Fw.Command("build",Files:draft));break;
            case "stepFw":case "runFw":case "resetFw":
                IssueFirmware(new Fw.Command(action=="stepFw"?"step":action=="runFw"?"run":"reset",Count:128));
                if(action=="stepFw" && ImageSource && fwTrace!=null)
                {
                    var ins=fwTrace.Listing.FirstOrDefault(i=>i.Pc==fwTrace.Current.Previous);
                    if(ins!=null){sourceFile=ins.Source.File;PaintSource(true);}
                }
                break;
            case "buttonFw":IssueFirmware(new Fw.Command("button",Enabled:fwTrace?.Current.Pins.Button==0));break;
            case "loopFw":IssueFirmware(new Fw.Command("loopback"));break;
            case "bindFw":
                var names=new[]{"Xor"}.Concat(Design.LogicLibrary.Keys.Where(name=>{
                    var net=LogicDesign.Flatten(Design,name);
                    return net.Memory.Length==0 && net.Root.Inputs.Length==2 && net.Root.Outputs.Length==1;
                })).ToArray();
                IssueFirmware(new Fw.Command("bind",Name:names[(Array.IndexOf(names,control.Module)+1)%names.Length]));break;
            case "rxFw":IssueFirmware(new Fw.Command("rx",Text:"B"));break;
            case "prevFw":case "nextFw":
                var ticks=fwTrace!.Events.Select(p=>p.Tick);
                FollowEvent(action=="prevFw"?ticks.LastOrDefault(t=>t<control.Cursor):
                    ticks.FirstOrDefault(t=>t>control.Cursor,control.Tick));break;
            case "nowFw":FollowEvent(control.Tick);break;
            case "pageUpFw":case "pageDownFw":
                int dir=action=="pageUpFw"?-1:1;
                if(inspectMode=="RAM")
                {
                    ramAddress=(uint)Math.Clamp((long)ramAddress+dir*64,0x80000000L,0x80003fc0L);
                    SyncFirmware(true);
                }
                else registerPage=Math.Clamp(registerPage+dir,0,inspectMode=="CPU"?3:1);
                break;
            case "undoFw":case "redoFw":
                if(DirtySource){FirmwareNote="Save changes before project undo.";break;}
                Act(action=="undoFw"?"undo":"redo");SyncFirmware(true);break;
        }
        QueueRedraw();
    }

    internal void FirmwareInput(InputEvent input)
    {
        QueueRedraw();
        if(input is InputEventKey {Pressed:true,Echo:false} key)
        {
            string cmd=key.Keycode switch
            {
                Key.F11 or Key.Escape=>"closeFw",Key.F4=>"buildFw",Key.F5=>"runFw",Key.F6=>"stepFw",
                Key.S when key.CtrlPressed=>"saveFw",_=>""
            };
            if(cmd!=""){GetViewport().SetInputAsHandled();FirmwareAction(cmd);}
        }
        if(input is not InputEventMouseButton {Pressed:true} mouse)return;
        if(SourceEditor.GetRect().HasPoint(mouse.Position))return;
        if(mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && fwTrace!=null &&
           new Rect2(506,203,445,240).HasPoint(mouse.Position))
            listOffset=Math.Clamp(listOffset+(mouse.ButtonIndex==MouseButton.WheelUp?-2:2),0,Math.Max(0,fwTrace.Listing.Length-9));
        if(mouse.ButtonIndex!=MouseButton.Left)return;
        var hit=Buttons.FirstOrDefault(b=>b.Zone.HasPoint(mouse.Position)).Command;
        if(hit!=null){FirmwareAction(hit);return;}
        if(fwTrace!=null && new Rect2(WaveX,700,WaveW,147).HasPoint(mouse.Position))
            FollowEvent(Mathf.RoundToInt((mouse.Position.X-WaveX)*fwTrace.Current.Tick/WaveW));
    }
}
