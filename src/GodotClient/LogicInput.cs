using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using Godot;
using Workshop.Core;
using Workshop.Projects;
using Workshop.Instruments;

namespace Workshop;

public partial class PanelView
{
    internal bool DigitalOpen {get;private set;}
    internal bool CanOpenLogic=>!EditingField && !Busy && editKey==null;
    internal double CursorY=>yTime;
    internal int SelectedLogicRow=>activeRow;
    private double logicX,logicY;
    private double MarkerX{get=>analogMode?xTime:logicX;set{if(analogMode)xTime=value;else logicX=value;}}
    private double MarkerY{get=>analogMode?yTime:logicY;set{if(analogMode)yTime=value;else logicY=value;}}
    private long computedAt=-1;
    private LogicPage? xorPreview;
    internal string LogicProbe=>PinNet;
    private bool PreviewAllows(string cmd)=>xorPreview==null || !DigitalOpen || PcbOpen ||
        cmd.Split(':')[0] is "return" or "pcb" or "useXor" or "probe" or "page" or "row" or "view" or "signals" or "vectors" or "precision" or "gates";

    private void PreviewXor(string net)
    {
        var page=Design.Digital is {Module:"Xor"} saved?saved:LogicDesign.Demo(Design,"Xor");
        xorPreview=Pcb.Nets.Take(6).Contains(net)?page with {Probe=net}:page;
        analogMode=false;digitalField=null;digitalNote="";computedAt=-1;LoadLogic();logicView="Circuit";
    }

    private void AcceptXor()
    {
        if(xorPreview is not { } page)return;
        var before=Design.Digital;
        string summary=before==null?"Create a logic test":
            $"Replace {KitName(before.Module)} ({before.Vectors!.Length} vectors, probe {before.Probe??"default"})";
        var revision=State.Revision;
        ConfirmChange("Use XOR in project?",summary+$" with XOR ({Pattern.Length} vectors, probe {PinNet})?\nUndo restores the previous test.","Use XOR",null,answer=>{
            if(answer!=1)return;
            if(revision!=State.Revision){digitalNote="Project changed. Review again.";return;}
            xorPreview=null;computedAt=-1;LoadLogic();CommitLogic(page);
        });
    }
    private LogicPage program=null!;
    private LogicNetlist schema=null!;
    internal DigitalTrace HistoryTrace {get;private set;}=null!;
    private LogicTable? truth;
    private string logicView="Circuit",digitalNote="",tableNote="",digitalText="";
    private string? digitalField;
    private bool digitalFresh,digitalDrag,markerY,analogMode;
    private int activeRow=-1,tableOffset,gateOffset,vectorOffset,signalOffset,editVector;
    private Channel analogChannel=Channel.A;
    private double lowV=.8,highV=2;
    private int bridgeNs=1,edgeOffset;
    internal ThresholdTrace? Boundary {get;private set;}
    private string PinNet=>program.Probe??schema.Root.Outputs[0];
    private LogicVector[] Pattern=>program.Vectors!;
    private static readonly Rect2 TimingRect=new(159,629,789,201);
    private long LastNs=>analogMode?Boundary!.EndNs:HistoryTrace.EndNs;
    private long Slot=>Math.Max(40,(schema.Gates.Length+3)*program.DelayNs);
    private static string KitName(string module)=>module switch
    {
        "Xor"=>"XOR","Half"=>"Half adder","Full"=>"Full adder","FlipFlop"=>"D flip-flop",
        "Drivers"=>"Bus drivers","Loop"=>"Feedback",_=>module
    };

    internal void ToggleLogic()
    {
        if(!DigitalOpen && !CanOpenLogic)return;
        xorPreview=null;DigitalOpen=!DigitalOpen;digitalDrag=false;digitalField=null;
        StopMeasurement();CancelGesture();CancelBoardDrag();
        if(DigitalOpen)
        {
            digitalNote="";computedAt=-1;LoadLogic();
            analogMode=StationOpen && Shot!=null;
            if(analogMode)ConvertShot();
            else SetLogicCursors();
        }
        QueueRedraw();
    }

    private void SetLogicCursors()
    {
        logicX=HistoryTrace.EndNs*.25e-6;logicY=HistoryTrace.EndNs*.75e-6;
    }

    private void ConvertShot()
    {
        edgeOffset=0;
        Boundary=Threshold.Convert(Threshold.SamplesOf(Shot!,analogChannel),lowV,highV,bridgeNs);
    }

    private void LoadLogic()
    {
        if(computedAt==State.Revision)return;
        inspectedRow=-1;logicInputPin=0;
        if(digitalField!=null && digitalField!="threshold")
        {
            digitalField=null;digitalNote="Project changed. Review inputs before editing.";
        }
        var next=xorPreview??Design.Digital??LogicDesign.Demo(Design,"Xor");
        bool different=program==null || program.Module!=next.Module;
        if(different)
        {
            tableOffset=gateOffset=vectorOffset=signalOffset=0;logicView="Circuit";
        }
        program=next;
        schema=LogicDesign.Flatten(Design,program.Module);
        HistoryTrace=DigitalEngine.Run(Design,program);
        if(different || Math.Max(logicX,logicY)>HistoryTrace.EndNs*1e-6)SetLogicCursors();
        vectorOffset=Math.Clamp(vectorOffset,0,(Pattern.Length-1)/6*6);
        computedAt=State.Revision;
        activeRow=ActiveRow();
        if(activeRow>=0)tableOffset=activeRow/8*8;
        LoadTable();
    }
    // A trailing low clock releases the button. The preceding edge is the
    // transition the learner just performed, including its prior memory word.
    private int ActiveRow()
    {
        if(!HistoryTrace.Complete)return -1;
        int drive=Pattern.Length-1;
        int clk=schema.Gates.Any(g=>g.Type=="Dff")?Array.IndexOf(schema.Root.Inputs,"CLK"):-1;
        if(clk>=0)
        {
            while(drive>0 && (Pattern[drive].Bits[clk]!='1' || Pattern[drive-1].Bits[clk]!='0'))drive--;
            if(drive==0)return -1;
        }
        var before=drive==0?program.Initial:HistoryTrace.Samples[drive-1].State;
        string binary=before+string.Concat(Pattern[drive].Bits.Where((_,j)=>j!=clk));
        return binary.Length is 0 or >10 || binary.Any(c=>c is not ('0' or '1'))?-1:Convert.ToInt32(binary,2);
    }

    private void LoadTable()
    {
        truth=null;tableNote="";
        if(!HistoryTrace.Complete)
        {tableNote="Run stopped before settling. See the diagnostic.";return;}
        try{truth=LogicTables.Generate(Design,program.Module,PinNet,tableOffset,8);}
        catch(DomainError ex){tableNote=ex.Message;}
    }

    private void CommitLogic(LogicPage next,Edit? definition=null)
    {
        if(computedAt!=State.Revision){LoadLogic();digitalNote="Project changed. Review the new inputs.";return;}
        var e=new Edit(Change.Logic,"workspace",Logic:next);
        Edit[] batch=definition==null?[e]:[definition,e];
        if(!Send(batch)){digitalNote=Desk.Status??"Edit failed";LoadLogic();return;}
        digitalNote="";LoadLogic();
    }

    private void SwitchModule(string name)
    {
        analogMode=false;
        if(program.Module!=name || Design.Digital==null)CommitLogic(LogicDesign.Demo(Design,name));
        SetLogicCursors();
    }

    private void AppendLogic(string bits,bool clock=false)
    {
        var rows=Pattern.ToList();
        void Add(string value)
        {
            if(rows.Count>=LogicDesign.MaxVectors)throw new DomainError("VECTOR_LIMIT","Clear the vector list or undo before appending.");
            rows.Add(new(rows[^1].Ns+Slot,value));
        }
        if(clock)
        {
            int i=Array.IndexOf(schema.Root.Inputs,"CLK");
            if(i<0)return;
            string Level(char c)=>bits[..i]+c+bits[(i+1)..];
            if(bits[i]!='0')Add(Level('0'));
            Add(Level('1'));Add(Level('0'));
        }
        else Add(bits);
        CommitLogic(program with {Vectors=[..rows]});
        vectorOffset=(Pattern.Length-1)/6*6;
    }

    private int inspectedRow=-1,logicInputPin;
    private void UseRow(int i)
    {
        if(truth==null)return;
        var row=truth.Rows[i];
        if(truth.Memory.Length==0){AppendLogic(row.Inputs);return;}
        string Word(char level)=>new(schema.Root.Inputs.Select(p=>p==truth.Clock?
            level:row.Inputs[Array.IndexOf(truth.Inputs,p)]).ToArray());
        LogicVector[] test=truth.Clock==null?[new(0,Word('0'),row.Outputs)]:
            [new(0,Word('0')),new(Slot,Word('1'),row.Outputs)];
        CommitLogic(program with {Initial=row.Before,Vectors=test});
        SetLogicCursors();
    }

    private void TextField(string kind,string value)
    {
        digitalField=kind;digitalText=value;digitalFresh=true;
    }

    private void ApplyLogicField()
    {
        string? field=digitalField;digitalField=null;
        string text=digitalText.Trim();
        switch(field)
        {
            case "formula":
                int eq=text.IndexOf('=');
                if(eq<1)throw new DomainError("FORMULA","Enter Name = A ^ B");
                var name=Circuit.Key(text[..eq].Trim());
                var define=new Edit(Change.DefineLogic,name,Text:text[(eq+1)..].Trim());
                CommitLogic(LogicDesign.Demo(Design.Apply(define),name),define);SetLogicCursors();break;
            case "delay":
                CommitLogic(program with {Timed=true,DelayNs=int.Parse(text,Invariant)});break;
            case "initial":CommitLogic(program with {Initial=text.ToUpperInvariant()});break;
            case "threshold":
                var parts=text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length!=3)throw new FormatException();
                double low=double.Parse(parts[0],NumberStyles.Float,Invariant),high=double.Parse(parts[1],NumberStyles.Float,Invariant);
                int delay=int.Parse(parts[2],Invariant);
                var converted=Threshold.Convert(Threshold.SamplesOf(Shot!,analogChannel),low,high,delay);
                lowV=low;highV=high;bridgeNs=delay;Boundary=converted;edgeOffset=0;break;
            case "vector":
                var entries=text.ToUpperInvariant().Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(entries.Length is <2 or >3)throw new FormatException();
                var row=new LogicVector(long.Parse(entries[0],Invariant),entries[1],entries.Length==3?entries[2]:null);
                var rows=Pattern.ToList();
                if(editVector==rows.Count)rows.Add(row);else rows[editVector]=row;
                CommitLogic(program with {Vectors=[..rows]});vectorOffset=Math.Min(editVector,Pattern.Length-1)/6*6;break;
        }
    }

    private void LogicAction(string cmd,bool alternate=false)
    {
        digitalNote="";
        int value=0;
        if(!PreviewAllows(cmd)){digitalNote="Preview only. Use XOR in project to edit.";return;}
        var key=cmd.Split(':',2);
        if(key.Length>1)int.TryParse(key[1],out value);
        switch(key[0])
        {
            case "return":ToggleLogic();break;
            case "useXor":AcceptXor();break;
            case "pcb":TogglePcb();break;
            case "undo":case "redo":case "save":Act(cmd);digitalNote=Desk.Status??"";LoadLogic();break;
            case "kit":SwitchModule(key[1]);break;
            case "custom":SwitchModule(NextOption(program.Module,Design.LogicLibrary.Keys.ToArray()));break;
            case "view":logicView=key[1];break;
            case "mode":CommitLogic(program with {Timed=!program.Timed});break;
            case "delay":TextField("delay",program.DelayNs.ToString());break;
            case "initial":TextField("initial",program.Initial??"");break;
            case "demo":CommitLogic(LogicDesign.Demo(Design,program.Module));SetLogicCursors();break;
            case "formula":TextField("formula","Parity = A ^ B ^ C");break;
            case "row":inspectedRow=value;break;
            case "applyRow":if(inspectedRow>=0)UseRow(inspectedRow);break;
            case "pinSelect":logicInputPin=(logicInputPin+1)%schema.Root.Inputs.Length;break;
            case "level":
                var bits=Pattern[^1].Bits.ToCharArray();bits[logicInputPin]=key[1][0];
                AppendLogic(new string(bits));break;
            case "page":inspectedRow=-1;tableOffset+=value;LoadTable();break;
            case "gates":gateOffset+=value;break;
            case "vectors":vectorOffset+=value;break;
            case "precision":fullTime=!fullTime;break;
            case "cross" when analogMode:
                MarkerY=Boundary!.Events[value].Ns*1e-6;
                digitalNote="T2 marks the start of this ADC state.";break;
            case "edges":edgeOffset+=value;break;
            case "signals":signalOffset+=value;break;
            case "probe":
                if(xorPreview!=null)PreviewXor(key[1]);
                else if(PinNet!=key[1])CommitLogic(program with {Probe=key[1]});
                signalOffset=0;break;
            case "bit":
                var word=Pattern[^1].Bits.ToCharArray();
                word[value]=alternate?NextOption(word[value],'0','1','X','Z'):word[value]=='1'?'0':'1';
                AppendLogic(new string(word));break;
            case "clock":AppendLogic(Pattern[^1].Bits,true);break;
            case "add":case "edit":
                editVector=cmd=="add"?Pattern.Length:value;
                var v=editVector==Pattern.Length?new LogicVector(Pattern[^1].Ns+Slot,Pattern[^1].Bits):Pattern[editVector];
                TextField("vector",$"{v.Ns} {v.Bits} {v.Expect}".Trim());break;
            case "drop":
                CommitLogic(program with {Vectors=Pattern.Where((_,i)=>i!=value).ToArray()});break;
            case "clear":CommitLogic(program with {Vectors=[new(0,Pattern[^1].Bits)]});SetLogicCursors();break;
            case "threshold":TextField("threshold",FormattableString.Invariant($"{lowV} {highV} {bridgeNs}"));break;
            case "analog":analogMode=true;ConvertShot();break;
            case "adcInput":analogChannel=NextOption(analogChannel);ConvertShot();break;
        }
    }

    private void PlaceMarker(float x)
    {
        double ms=Math.Round(Math.Clamp((x-TimingRect.Position.X)/TimingRect.Size.X,0,1)*(double)LastNs)*1e-6;
        if(markerY)MarkerY=ms;else MarkerX=ms;
    }

    internal void LogicInput(InputEvent e)
    {
        QueueRedraw();
        try
        {
            if(e is InputEventKey {Pressed:true} k)
            {
                if(digitalField!=null)
                {
                    if(k.Keycode==Key.Escape){digitalField=null;return;}
                    if(k.Keycode is Key.Enter or Key.KpEnter){ApplyLogicField();return;}
                    if(k.Keycode==Key.Backspace)
                    {digitalText=digitalFresh || digitalText.Length==0?"":digitalText[..^1];digitalFresh=false;}
                    else if(k.Unicode is >=32 and <65535 && !k.CtrlPressed)
                    {
                        if(digitalFresh)digitalText="";
                        if(digitalText.Length<240)digitalText+=(char)k.Unicode;
                        digitalFresh=false;
                    }
                    return;
                }
                if(k.Echo)return;
                string cmd=k.Keycode switch
                {
                    Key.F8 or Key.Escape=>"return",Key.Z when k.CtrlPressed=>k.ShiftPressed?"redo":"undo",Key.Y when k.CtrlPressed=>"redo",
                    Key.I when !analogMode && schema.Root.Inputs.Length>0=>"pinSelect",
                    Key.Key0 or Key.Key1 or Key.X or Key.Z when !analogMode && !k.CtrlPressed && k.AltPressed && schema.Root.Inputs.Length>0=>
                        "level:"+(k.Keycode==Key.Key0?"0":k.Keycode==Key.Key1?"1":k.Keycode.ToString()),
                    Key.Enter when !analogMode && inspectedRow>=0=>"applyRow",
                    Key.Space when !analogMode=>"clock",Key.S when k.CtrlPressed=>"save",_=>""
                };
                if(cmd!="")LogicAction(cmd);return;
            }
            var p=OwnerLab.Mouse;
            if(e is InputEventMouseMotion && digitalDrag){PlaceMarker(p.X);return;}
            if(e is not InputEventMouseButton b)return;
            if(!b.Pressed){digitalDrag=false;return;}
            if(b.ButtonIndex is not (MouseButton.Left or MouseButton.Right))return;
            if(digitalField!=null){digitalField=null;return;}
            foreach(var (rect,command) in Buttons)
                if(rect.HasPoint(p))
                {
                    if(b.ButtonIndex==MouseButton.Left || command.StartsWith("bit:"))
                        LogicAction(command,b.ButtonIndex==MouseButton.Right);
                    return;
                }
            if(TimingRect.HasPoint(p) || analogMode && new Rect2(159,222,789,292).HasPoint(p))
            {
                double t=(p.X-159)/789*LastNs*1e-6;
                markerY=b.ShiftPressed || b.ButtonIndex==MouseButton.Right || Math.Abs(t-MarkerY)<Math.Abs(t-MarkerX);
                digitalDrag=true;PlaceMarker(p.X);
            }
        }
        catch(Exception error) when(error is DomainError or FormatException or OverflowException)
        { digitalNote=error is DomainError d?d.Message:"Check the fields and use spaces between values."; }
    }
}
