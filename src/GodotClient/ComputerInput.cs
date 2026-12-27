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
    private string draftLanguage="asm",draftProfile="learn";
    private bool OsMode=>CpuBoard.Os!=null;
    private bool ByteMode=>draftLanguage=="byte" && !OsMode;
    private Cpu.ByteCheck? byteCheck;
    private int valuePage;
    private bool watchValues=true;
    private string[] assemblyLines=[];
    private bool CpuDirty=>cpuDraft!=cpuPage.Source || draftLanguage!=cpuPage.Language || draftProfile!=cpuPage.Profile;
    private Cpu.RunState RunCpu=>cpuPage.Live;
    private Cpu.Blueprint CpuBoard=>RunCpu.Board;
    private const int WaveLeft=616,WaveLength=769;

    private CodeHighlighter cpuAssemblySyntax=null!,cpuByteSyntax=null!;
    private void MakeCpuEditor()
    {
        var edit=new CodeEdit{
            Position=new(36,198),Size=new(332,298),GuttersDrawLineNumbers=true,GuttersDrawExecutingLines=true,
            HighlightCurrentLine=true,DeselectOnFocusLossEnabled=false,ScrollSmooth=false,DrawTabs=false,AutoBraceCompletionEnabled=false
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
        cpuAssemblySyntax=syntax;
        foreach(string prefix in new[]{";","#"})syntax.AddColorRegion(prefix,"",new Color("8ca9b7"),true);
        cpuByteSyntax=new CodeHighlighter{NumberColor=new Color(Amber),SymbolColor=new Color("b8cbdb")};
        foreach(string word in new[]{"out","print","key","while","if","else"})
            cpuByteSyntax.AddKeywordColor(word,new Color(Teal));
        foreach(string prefix in new[]{"//","#"})cpuByteSyntax.AddColorRegion(prefix,"",new Color("8ca9b7"),true);
        edit.AddThemeColorOverride("selection_color",new Color("375e68"));
        edit.SyntaxHighlighter=syntax;
        edit.TextChanged+=()=>{
            if(cpuPainting || !ComputerOpen || cpuTab!="Source")return;
            cpuDraft=edit.Text;TrackDraft(true);byteCheck=null;edit.ClearExecutingLines();QueueRedraw();
        };
        edit.AccessibilityName="Computer source · Ctrl+Tab for controls";
        AddChild(edit);CpuEditor=edit;
    }

    internal void ToggleComputer()
    {
        if(ComputerOpen)
        {
            if(GuardSource("leave the computer",ToggleComputer))return;
            CpuEditor.ReleaseFocus();CpuEditor.Hide();ComputerOpen=false;QueueRedraw();return;
        }
        if(!CanOpenLibrary || FirmwareOpen || LibraryOpen)return;
        StopMeasurement();CancelGesture();CancelBoardDrag();
        if(CpuEditor==null)MakeCpuEditor();
        ComputerOpen=true;cpuRevision=-1;cpuTab="Source";cpuConflict=false;CpuNote="";
        cpuPage=Design.Computer??Cpu.Computer.New(Design);
        cpuDraft=cpuPage.Source;cpuGate=-1;watchValues=true;valuePage=0;SyncComputer(true);RestoreDraft(true);
    }

    private void ShowCpuSource(bool scroll=true)
    {
        cpuPainting=true;
        try
        {
            bool active=cpuTab=="Active",assembly=cpuTab=="ASM";
            var built=CpuBoard.Compiled;
            bool client=cpuTab=="Client" && OsMode;
            bool byteText=client || (active?built!=null:ByteMode && !assembly);
            CpuEditor.Visible=client || cpuTab=="Source" || active || assembly;
            CpuEditor.Size=new(332,ByteMode && !assembly?151:298);
            CpuEditor.Editable=!active && !assembly && !OsMode;
            var syntax=byteText?cpuByteSyntax:cpuAssemblySyntax;
            if(CpuEditor.SyntaxHighlighter!=syntax)CpuEditor.SyntaxHighlighter=syntax;
            string text=client?CpuBoard.Os!.Client.Source:assembly?CpuBoard.Program.Source:active?CpuBoard.SourceText():cpuDraft;
            if(CpuEditor.Text!=text)
            {
                CpuEditor.Text=text;
                CpuEditor.ClearUndoHistory();CpuEditor.ScrollVertical=0;
            }
            CpuEditor.ClearExecutingLines();
            if(scroll)CpuEditor.Deselect();
            var current=cpuTrace.Cursor;
            int pc=current.Bus?.Pc??current.Registers.Pc;
            int row=-1,column=0,length=0;
            if(!active && !assembly && !CpuDirty && cpuPage.Error is {} error)
            {
                row=error.Line-1;column=(error.Column??1)-1;length=error.Length??0;
            }
            else if((assembly || active || !CpuDirty && !cpuPage.Dirty) && pc<CpuBoard.Program.Words.Length)
            {
                if(client)
                {
                    if(cpuTrace.System?.Source?.At is {} location)
                    {
                        row=location.Line-1;column=location.Column-1;length=location.Length;
                    }
                }
                else if(byteText && built!=null)
                {
                    var site=built.Map[pc].At;
                    row=site.Line-1;column=site.Column-1;length=site.Length;
                }
                else row=CpuBoard.Program.Lines[pc]-1;
                if(row>=0 && row<CpuEditor.GetLineCount())CpuEditor.SetLineAsExecuting(row,true);
            }
            if(scroll && row>=0 && row<CpuEditor.GetLineCount())
            {
                int last=CpuEditor.GetLine(row).Length;
                column=Math.Clamp(column,0,last);
                CpuEditor.SetCaretLine(row);CpuEditor.SetCaretColumn(column);
                if(length>0 && column<last)CpuEditor.Select(row,column,row,Math.Min(last,column+length));
                CpuEditor.AdjustViewportToCaret();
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
        if(force || next.Source!=cpuPage.Source || next.Language!=cpuPage.Language || next.Profile!=cpuPage.Profile)
        {
            if(!force && CpuDirty && (cpuDraft!=next.Source || next.Language!=draftLanguage || next.Profile!=draftProfile))
            {
                CpuNote="Source changed remotely. Choose Save to keep your draft or Reload to accept the saved source.";
                cpuConflict=true;
            }
            else
            {
                if(next.Language!=draftLanguage){cpuTab="Source";watchValues=true;}
                cpuDraft=next.Source;draftLanguage=next.Language;draftProfile=next.Profile;cpuConflict=false;
            }
        }
        if(cpuConflict)cpuTab="Source";
        if(next.Live.Board.Os!=null && cpuTab=="Source"){cpuTab="Desk";watchValues=true;}
        if(next.Live.Board.Os==null && cpuTab is "Desk" or "Client")cpuTab="Source";
        cpuPage=next;cpuRevision=State.Revision;
        assemblyLines=CpuBoard.Program.Source.Split('\n');
        valuePage=Math.Min(valuePage,Math.Max(0,((CpuBoard.Compiled?.Variables.Count??0)-1)/4));
        byteCheck=null;
        cpuTrace=Cpu.Computer.Inspect(next,cpuBit,cpuOutput);
        ShowCpuSource(!CpuDirty);
    }

    private bool CpuSend(params Cpu.Command[] commands)
    {
        bool ok=Send(commands.Select(command=>new Edit(Change.Computer,"workspace",Cpu:command)).ToArray());
        if(!ok){CpuNote=Desk.Status??"Computer command failed.";QueueRedraw();return false;}
        bool replace=commands.Any(c=>c.Action is "save" or "build" or "compile" or "example" or "recall");
        if(replace){cpuConflict=false;cpuDraft=Design.Computer!.Source;cpuTab="Source";}
        CpuNote=cpuConflict?"Source changed remotely. Save or reload before building.":"";
        SyncComputer(replace);
        if(replace)TrackDraft(true);
        if(commands.Any(c=>c.Action=="recover"))RestoreDraft(true);
        return true;
    }

    private bool PreviousRom=>!OsMode && (CpuDirty || cpuPage.Dirty || cpuPage.Error!=null);
    private static string SlotDescription(Cpu.RunState run)
    {
        var board=run.Board;
        var name=board.Os!=null?"Bench OS":board.Compiled!=null?
            Cpu.ByteCompiler.Examples.FirstOrDefault(s=>Cpu.ByteCompiler.Example(s)==board.SourceText())??"Byte":
            Cpu.Programs.Names.FirstOrDefault(s=>Cpu.Programs.Get(s)==board.SourceText())??"ASM";
        return $"{name} · ROM {board.Program.Hash[..8]} · edge {run.Edge}";
    }
    private void StoreSlot(int number)
    {
        if(!CpuSend(new Cpu.Command("store",Slot:number)))return;
        cpuSlot=number;CpuNote=$"Saved in {Desk.Title} · slot {number}. Undo restores the previous slot.";
    }
    private void CpuAct(string id)
    {
        CpuEditor.ReleaseFocus();CpuNote="";QueueRedraw();
        if(id=="closeCpu"){ToggleComputer();return;}
        if(id.StartsWith("register/"))
        {
            inspectedRegister=inspectedRegister==id[9..]?null:id[9..];return;
        }
        if(id=="fixByte"){cpuTab="Source";ShowCpuSource();CpuEditor.GrabFocus();return;}
        if(PreviousRom && (id is "clock" or "cycle" or "step" or "run" || id.StartsWith("key/")))
        {CpuNote="ROM differs from source. Rebuild or explicitly run the previous ROM.";return;}
        if(id.StartsWith("previous/"))id=id[9..];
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
        if(id=="boot")
        {
            if(CpuDirty || cpuConflict){CpuNote="Save or reload the draft before booting.";return;}
            CpuSend(new Cpu.Command("boot"));return;
        }
        if(OsMode)
        {
            if(id is "recover" or "reboot"){CpuSend(new Cpu.Command(id));return;}
            if(cpuConflict && id=="closeCpu"){CpuNote="Resume the workspace to resolve the local draft.";return;}
            if(id.StartsWith("launch/")){CpuSend(new Cpu.Command("launch",Name:id[7..]));return;}
            if(id is "saveCpu" or "assemble" or "reloadCpu" || id.StartsWith("language/"))
            {CpuNote="The operating system is read only. Resume to edit the original source.";return;}
        }
        if(id.StartsWith("key/"))
        {
            if(RunCpu.Stop is "DIVERGED" or "HALT" or "TRACE_LIMIT" or "STACK_OVERFLOW" or "STACK_UNDERFLOW"){CpuNote="Reset before sending more keys.";return;}
            CpuSend(new("keys",Text:id[4..]),new("run",Count:OsMode?Cpu.Computer.MaxInstructions:null));return;
        }
        if(id.StartsWith("edge/")){CpuSend(new Cpu.Command("cursor",Edge:int.Parse(id[5..])));return;}
        if(id=="saveCpu" && cpuTab is "ASM" or "Active")return;
        if(id=="saveCpu")
        {
            if(cpuConflict)GuardSource("resolve computer changes",()=>{});
            else SaveDraft(true);
            return;
        }
        if(id=="reloadCpu")
        {
            if(!GuardSource("reload source",()=>ReloadSource(true)))ReloadSource(true);return;
        }
        if(cpuConflict){CpuNote="Save or reload to resolve the draft.";return;}
        if(id=="valuePage"){watchValues=!watchValues;return;}
        if(id=="values-" || id=="values+"){valuePage=Math.Max(0,valuePage+(id=="values+"?1:-1));return;}
        if(id=="byteCheck" && ByteMode)
        {
            byteCheck=Cpu.ByteVerifier.Check(cpuDraft,cpuPage.Profile,CpuBoard.Hardware,RunCpu.Keys);
            watchValues=true;
            CpuNote=byteCheck.Build.Error?.Detail??(byteCheck.Matched==true?
                "Source and hardware agree from reset, including repeated writes. Live execution is unchanged.":
                "Check stopped   /   "+byteCheck.Difference);
            return;
        }
        if(id=="profile" && ByteMode)
        {
            CpuSend(new Cpu.Command("compile",Source:cpuDraft,Profile:cpuPage.Profile=="learn"?"compact":"learn"));return;
        }
        if(id=="byteSeek" && (ByteMode || OsMode))
        {
            if(CpuDirty || cpuPage.Dirty){CpuNote="Build your source before tracing.";return;}
            if(cpuTab is not ("Source" or "Active" or "Client")){CpuNote="Select a token in Source first.";return;}
            int line=CpuEditor.HasSelection()?CpuEditor.GetSelectionFromLine():CpuEditor.GetCaretLine();
            int col=CpuEditor.HasSelection()?CpuEditor.GetSelectionFromColumn():CpuEditor.GetCaretColumn();
            CpuSend(new Cpu.Command("seek",Line:line+1,Column:col+1));
            return;
        }
        if(id=="assemble" && cpuTab is "Active" or "ASM"){CpuNote="Choose Source to build the draft.";return;}
        if(id=="assemble"){CpuSend(new Cpu.Command("build",Source:cpuDraft,Language:draftLanguage,Profile:draftProfile));return;}
        if(CpuDirty && (id.StartsWith("language/") || id.StartsWith("program/") || id is "storeCpu" or "recallCpu" or "undoCpu" or "redoCpu"))
        {CpuNote="Save your changes or reload first.";return;}
        if(id.StartsWith("language/"))
        {
            string mode=id[9..];
            if(mode!=cpuPage.Language)CpuSend(new Cpu.Command("example",Name:"Carry",Language:mode,Profile:"learn"));
            return;
        }
        if(id.StartsWith("program/")){CpuSend(new Cpu.Command("example",Name:id[8..],Language:cpuPage.Language));return;}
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
            case "storeCpu":
                var existing=cpuPage.Slots.FirstOrDefault(s=>s.Number==cpuSlot);
                int slot=cpuSlot;
                if(existing==null){StoreSlot(slot);break;}
                int free=Enumerable.Range(1,3).FirstOrDefault(n=>cpuPage.Slots.All(s=>s.Number!=n));
                long rev=State.Revision;
                ConfirmChange($"Replace slot {slot}?",SlotDescription(existing.Run)+"\nReplace with "+SlotDescription(RunCpu)+"?","Replace slot",
                    free==0?null:$"Use empty slot {free}",answer=>{
                        if(rev!=State.Revision){CpuNote="Project changed. Review the slot again.";return;}
                        StoreSlot(answer==2?free:slot);
                    });
                break;
            case "recallCpu":CpuSend(new Cpu.Command("recall",Slot:cpuSlot));break;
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
                Key.F1 when ByteMode || OsMode && cpuTab=="Client"=>"byteSeek",Key.F12 or Key.Escape=>"closeCpu",Key.F4=>"assemble",Key.F2=>"clock",Key.F3=>"cycle",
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
