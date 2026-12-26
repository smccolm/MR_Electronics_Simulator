using System;
using System.Linq;
using Godot;
using Workshop.Core;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class PanelView
{
    internal bool ComputerOpen {get;private set;}
    internal string CpuNote {get;private set;}="";
    internal CodeEdit CpuEditor {get;private set;}=null!;
    private Cpu.Page cpuPage=null!;
    private Cpu.Capture cpuTrace=null!;
    private long cpuRevision=-1;
    private int cpuBit=4,cpuOutput=4,cpuSlot=1,cpuRam,cpuOffset,cpuGate=-1;
    private string cpuTab="Source",cpuDraft="";
    private bool cpuPainting,cpuConflict;
    private bool CpuDirty=>cpuDraft!=cpuPage.Source;
    private Cpu.RunState RunCpu=>cpuPage.Live;
    private Cpu.Blueprint CpuBoard=>RunCpu.Board;
    private const int WaveLeft=616,WaveLength=769;

    private void MakeCpuEditor()
    {
        var edit=new CodeEdit{
            Position=new(36,198),Size=new(332,298),GuttersDrawLineNumbers=true,GuttersDrawExecutingLines=true,
            HighlightCurrentLine=true,ScrollSmooth=false,DrawTabs=false,AutoBraceCompletionEnabled=false
        };
        edit.AddThemeFontOverride("font",mono);
        edit.AddThemeFontSizeOverride("font_size",16);
        edit.AddThemeConstantOverride("line_spacing",2);
        edit.AddThemeColorOverride("font_color",new Color(Ink));
        edit.AddThemeColorOverride("line_number_color",new Color("8099a8"));
        edit.AddThemeColorOverride("caret_color",new Color(Teal));
        edit.AddThemeColorOverride("executing_line_color",new Color(Amber));
        edit.AddThemeColorOverride("current_line_color",new Color("1a3541"));
        var style=new StyleBoxFlat{BgColor=new Color("0b1821")};
        foreach(string key in new[]{"focus","normal","read_only"})edit.AddThemeStyleboxOverride(key,style);
        var syntax=new CodeHighlighter{NumberColor=new Color(Amber),SymbolColor=new Color("a4c3d3")};
        foreach(string mnemonic in Cpu.Assembler.Ops)
        {
            syntax.AddKeywordColor(mnemonic,new Color(Teal));
            syntax.AddKeywordColor(mnemonic.ToLowerInvariant(),new Color(Teal));
        }
        foreach(string prefix in new[]{";","#"})syntax.AddColorRegion(prefix,"",new Color("8ca9b7"),true);
        edit.SyntaxHighlighter=syntax;
        edit.TextChanged+=()=>{
            if(cpuPainting || !ComputerOpen || cpuTab!="Source")return;
            cpuDraft=edit.Text;edit.ClearExecutingLines();QueueRedraw();
        };
        AddChild(edit);CpuEditor=edit;
    }

    internal void ToggleComputer()
    {
        if(ComputerOpen)
        {
            if(CpuDirty && (cpuConflict || !CpuSend(new Cpu.Command("save",Source:cpuDraft))))
            {if(cpuConflict)CpuNote="Choose Save or Reload to resolve the draft.";return;}
            CpuEditor.ReleaseFocus();CpuEditor.Hide();ComputerOpen=false;QueueRedraw();return;
        }
        if(!CanOpenLibrary || FirmwareOpen || LibraryOpen)return;
        StopMeasurement();CancelGesture();CancelBoardDrag();
        if(CpuEditor==null)MakeCpuEditor();
        ComputerOpen=true;cpuRevision=-1;cpuTab="Source";cpuConflict=false;CpuNote="";
        cpuPage=Design.Computer??Cpu.Computer.New(Design);
        cpuDraft=cpuPage.Source;cpuGate=-1;SyncComputer(true);
    }

    private void ShowCpuSource(bool scroll=true)
    {
        cpuPainting=true;
        try
        {
            bool active=cpuTab=="Active";
            CpuEditor.Visible=cpuTab=="Source" || active;
            CpuEditor.Editable=!active;
            string text=active?CpuBoard.Program.Source:cpuDraft;
            if(CpuEditor.Text!=text)
            {
                CpuEditor.Text=text;
                CpuEditor.ClearUndoHistory();CpuEditor.ScrollVertical=0;
            }
            CpuEditor.ClearExecutingLines();
            var current=cpuTrace.Cursor;
            int pc=current.Bus?.Pc??current.Registers.Pc;
            int row=-1;
            if(!active && !CpuDirty && cpuPage.Error is {} error)row=error.Line-1;
            else if(text==CpuBoard.Program.Source && pc<CpuBoard.Program.Words.Length)
            {
                row=CpuBoard.Program.Lines[pc]-1;
                CpuEditor.SetLineAsExecuting(row,true);
            }
            if(scroll && row>=0 && row<CpuEditor.GetLineCount())
            {
                CpuEditor.SetCaretLine(row);CpuEditor.AdjustViewportToCaret();
            }
            cpuOffset=Math.Clamp(cpuTab=="Trace"?
                Array.FindLastIndex(cpuTrace.History,h=>h.Edge<=current.Edge)-5:pc-5,
                0,Math.Max(0,(cpuTab=="Trace"?cpuTrace.History.Length:cpuTrace.Listing.Length)-11));
        }
        finally{cpuPainting=false;}
        QueueRedraw();
    }

    internal void SyncComputer(bool force=false)
    {
        if(!ComputerOpen || !force && cpuRevision==State.Revision)return;
        var next=Design.Computer??Cpu.Computer.New(Design);
        if(next.Source!=cpuPage.Source)
        {
            if(!force && CpuDirty && cpuDraft!=next.Source)
            {
                CpuNote="Source changed remotely. Choose Save to keep your draft or Reload to accept the saved source.";
                cpuConflict=true;
            }
            else{cpuDraft=next.Source;cpuConflict=false;}
        }
        cpuPage=next;cpuRevision=State.Revision;
        cpuTrace=Cpu.Computer.Inspect(next,cpuBit,cpuOutput);
        ShowCpuSource(!CpuDirty);
    }

    private bool CpuSend(params Cpu.Command[] commands)
    {
        bool ok=Send(commands.Select(command=>new Edit(Change.Computer,"workspace",Cpu:command)).ToArray());
        if(!ok){CpuNote=Desk.Status??"Computer command failed.";QueueRedraw();return false;}
        bool replace=commands.Any(c=>c.Action is "save" or "build" or "example" or "recall");
        if(replace){cpuConflict=false;cpuDraft=Design.Computer!.Source;cpuTab="Source";}
        CpuNote=cpuConflict?"Source changed remotely. Save or reload before building.":"";
        SyncComputer(replace);return true;
    }

    private void CpuAct(string id)
    {
        CpuEditor.ReleaseFocus();CpuNote="";QueueRedraw();
        if(id.StartsWith("tab/")){cpuTab=id[4..];ShowCpuSource();return;}
        if(id.StartsWith("bit/"))
        {
            cpuBit=int.Parse(id[4..]);cpuGate=-1;
            cpuTrace=Cpu.Computer.Inspect(cpuPage,cpuBit,cpuOutput);QueueRedraw();return;
        }
        if(id.StartsWith("output/"))
        {
            cpuOutput=int.Parse(id[7..]);
            cpuTrace=Cpu.Computer.Inspect(cpuPage,cpuBit,cpuOutput);QueueRedraw();return;
        }
        if(id.StartsWith("key/"))
        {
            if(RunCpu.Stop is "DIVERGED" or "HALT" or "TRACE_LIMIT"){CpuNote="Reset before sending more keys.";return;}
            CpuSend(new("keys",Text:id[4..]),new("run"));return;
        }
        if(id.StartsWith("edge/")){CpuSend(new Cpu.Command("cursor",Edge:int.Parse(id[5..])));return;}
        if(id=="saveCpu"){CpuSend(new Cpu.Command("save",Source:cpuDraft));return;}
        if(id=="reloadCpu")
        {
            cpuConflict=false;cpuTab="Source";cpuDraft=cpuPage.Source;ShowCpuSource();return;
        }
        if(cpuConflict){CpuNote="Save or reload to resolve the draft.";return;}
        if(id=="assemble" && cpuTab=="Active"){CpuNote="Choose Source to build the draft.";return;}
        if(id=="assemble"){CpuSend(new Cpu.Command("build",Source:cpuDraft));return;}
        if(CpuDirty && (id.StartsWith("program/") || id is "storeCpu" or "recallCpu" or "undoCpu" or "redoCpu"))
        {CpuNote="Save your changes or reload first.";return;}
        if(id.StartsWith("program/")){CpuSend(new Cpu.Command("example",Name:id[8..]));return;}
        switch(id)
        {
            case "closeCpu":ToggleComputer();break;
            case "clock":case "cycle":case "step":case "reset":case "run":
                CpuSend(new Cpu.Command(id));break;
            case "liveCpu":CpuSend(new Cpu.Command("cursor",Edge:RunCpu.Edge));break;
            case "prevCpu":case "nextCpu":
                CpuSend(new Cpu.Command("cursor",Edge:Math.Clamp(RunCpu.Cursor+(id=="nextCpu"?1:-1),0,RunCpu.Edge)));break;
            case "ram-":case "ram+":cpuRam=Math.Clamp(cpuRam+(id=="ram+"?1:-1),0,3);break;
            case "slotCpu":cpuSlot=cpuSlot%3+1;break;
            case "storeCpu":case "recallCpu":
                CpuSend(new Cpu.Command(id=="storeCpu"?"store":"recall",Slot:cpuSlot));break;
            case "undoCpu":case "redoCpu":
                Act(id=="undoCpu"?"undo":"redo");SyncComputer(true);break;
            case "wire":CpuSend(new Cpu.Command("wire",Bit:cpuBit));break;
            case "cell":
                var names=new[]{"Full","Direct"}.Concat(Design.LogicLibrary.Values
                    .Where(b=>b.Inputs.Length==3 && b.Outputs.Length==2 && b.Name!="Direct").Select(b=>b.Name)).ToArray();
                string current=CpuBoard.Hardware.Adder.Name;
                cpuGate=-1;CpuSend(new Cpu.Command("adder",Name:names[(Array.IndexOf(names,current)+1)%names.Length]));break;
            case "gateNext":case "gatePrev":
                int count=CpuBoard.Hardware.Adder.Gates.Length;
                cpuGate=((cpuGate<0?count-1:cpuGate)+count+(id=="gateNext"?1:-1))%count;break;
        }
    }

    internal void ComputerInput(InputEvent input)
    {
        QueueRedraw();
        if(input is InputEventKey {Pressed:true,Echo:false} key)
        {
            string cmd=key.Keycode switch
            {
                Key.F12 or Key.Escape=>"closeCpu",Key.F4=>"assemble",Key.F2=>"clock",Key.F3=>"cycle",
                Key.F5=>"run",Key.F6=>"step",Key.S when key.CtrlPressed=>"saveCpu",_=>""
            };
            if(cmd=="" && !CpuEditor.HasFocus() && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed)
            {
                if(key.Unicode is >=32 and <=126)cmd="key/"+char.ToUpperInvariant((char)key.Unicode);
                else if(key.Keycode==Key.Enter)cmd="key/\n";
            }
            if(cmd!=""){GetViewport().SetInputAsHandled();CpuAct(cmd);}
        }
        if(input is not InputEventMouseButton {Pressed:true} mouse)return;
        if(CpuEditor.Visible && CpuEditor.GetRect().HasPoint(mouse.Position))return;
        if(mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown &&
           new Rect2(34,196,335,300).HasPoint(mouse.Position))
        {
            int total=cpuTab=="Trace"?cpuTrace.History.Length:cpuTrace.Listing.Length;
            cpuOffset=Math.Clamp(cpuOffset+(mouse.ButtonIndex==MouseButton.WheelUp?-2:2),0,Math.Max(0,total-11));
        }
        if(mouse.ButtonIndex!=MouseButton.Left)return;
        var hit=Buttons.FirstOrDefault(b=>b.Zone.HasPoint(mouse.Position)).Command;
        if(hit!=null){CpuAct(hit);return;}
        CpuEditor.ReleaseFocus();
        if(new Rect2(WaveLeft,697,WaveLength,148).HasPoint(mouse.Position))
        {
            var (start,end)=CpuSpan();
            int edge=start+Mathf.RoundToInt((mouse.Position.X-WaveLeft)*(end-start)/WaveLength);
            CpuAct("edge/"+Math.Min(RunCpu.Edge,edge));
        }
    }
}
