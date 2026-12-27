using Godot;
using System;
using System.Linq;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class PanelView
{
    private const string CpuLilac="c9b3ff",CpuSky="9ebfff",CpuRed="ff9284",CpuDark="0b1821";
    private void DrawComputer()
    {
        var current=cpuTrace.Current;
        var at=cpuTrace.Cursor;
        var board=CpuBoard;
        bool halted=RunCpu.Stop is "HALT" or "DIVERGED" or "TRACE_LIMIT" or "FETCH_FAULT"
            or "ILLEGAL_OPCODE" or "RESERVED_OPERAND" or "INVALID_PORT" or "STACK_OVERFLOW" or "STACK_UNDERFLOW";
        Box(0,0,1440,900,"09151e");Box(0,0,1440,77,"10222c");Line(0,76,1440,76);
        Box(25,16,44,44,"143e40",8,"366d6e");
        for(int i=0;i<3;i++)
        {
            Line(34,30+i*8,60,30+i*8,Teal,2);
            Line(39+i*8,25,39+i*8,51,Teal,2);
        }
        Box(37,28,20,20,"1b4647",3,Teal);Dot(43,34,2,Teal);
        Text(74,45,"B8",21);
        Button(123,21,103,"Load ASM","language/asm",!ByteMode && !OsMode,!CpuDirty && !OsMode);
        Button(232,21,101,"Load Byte","language/byte",ByteMode,!CpuDirty && !OsMode);
        Button(339,21,43,"OS",OsMode?"tab/Desk":"boot",OsMode,!CpuDirty || OsMode);
        Button(388,21,88,"Clock F2","clock",false,!halted && !PreviousRom);
        Button(482,21,92,"Cycle F3","cycle",false,!halted && !PreviousRom);
        Button(583,18,113,PreviousRom?"Step prior":"Step   F6",PreviousRom?"previous/step":"step",!halted,!halted,40);
        Button(703,18,149,PreviousRom?"Run previous ROM":"Run 128   F5",PreviousRom?"previous/run":"run",false,!halted,40);
        LabelText(20,72,359,$"ROM {board.Program.Hash[..8]} · view {RunCpu.Cursor} · live edge {RunCpu.Edge}",14,PreviousRom?Amber:Muted);
        Center(388,72,88,"1 edge",13,Muted);
        Center(482,72,92,"next cycle",13,Muted);
        Center(583,72,113,"1 instruction",13,Muted);
        Center(703,72,149,"up to 128 instructions",13,Muted);
        Center(858,72,93,"edge 0",13,Muted);
        Button(858,21,93,"Reset CPU","reset");
        Button(971,21,77,"Undo","undoCpu",false,Desk.CanUndo && !CpuDirty);
        Button(1057,21,77,"Redo","redoCpu",false,Desk.CanRedo && !CpuDirty);
        Text(1154,43,"r"+State.Revision,14,Muted,true);
        Button(1246,21,170,"Return    F12","closeCpu");

        if(OsMode)
        {
            Button(24,94,115,"Restart OS","reboot");
            Button(146,94,236,"Resume previous workspace","recover",false,cpuPage.Suspended!=null);
            Center(24,143,115,"Boot to prompt",13,Muted);
            Center(146,143,236,"Return to suspended program",13,Muted);
        }
        else for(int i=0;i<3;i++)
        {
            string name=ByteMode?Cpu.ByteCompiler.Examples[i]:Cpu.Programs.Names[i];
            Button(24+i*121,94,113,name,"program/"+name,cpuDraft==(ByteMode?Cpu.ByteCompiler.Example(name):Cpu.Programs.Get(name)),!CpuDirty);
        }
        string adder=board.Hardware.Adder.Name;
        Button(396,94,163,"Adder   "+(adder.Length>9?adder[..8]+"…":adder)+"   ↻","cell");
        bool open=(board.Hardware.Open&(1<<cpuBit))!=0;
        Button(568,94,145,cpuBit==0?"Carry seed":(open?"Connect C":"Open C")+cpuBit,"wire",open,cpuBit>0);
        var slot=cpuPage.Slots.FirstOrDefault(s=>s.Number==cpuSlot);
        Button(731,94,113,"Slot "+cpuSlot+(slot!=null?"   ●":"   ○"),"slotCpu");
        if(slot!=null)LabelText(735,143,460,$"Slot {cpuSlot} · "+SlotDescription(slot.Run),13,Muted);
        Button(853,94,83,slot==null?"Store":"Replace…","storeCpu",false,!CpuDirty && !cpuPage.Dirty);
        Button(945,94,91,"Recall","recallCpu",false,slot!=null && !CpuDirty && (!OsMode || slot.Run.Board.Os!=null));
        string status=cpuTrace.System?.Prompt==true?"PROMPT":RunCpu.Stop.Replace("_"," ");
        string tone=RunCpu.Stop is "DIVERGED" or "STACK_OVERFLOW" or "STACK_UNDERFLOW"?CpuRed:halted && RunCpu.Stop!="HALT"?Amber:Teal;
        Dot(1073,111,4,tone);LabelText(1087,117,167,status,16,tone);
        Text(1242,116,"PC 0x"+current.Registers.Pc.ToString("X2")+" · "+current.Retired+" ops",13,Muted,true);
        if(!OsMode)Text(24,143,"Load ASM or Byte opens the Carry example",13,Muted);
        string target=CpuEditor.HasFocus()?cpuTab=="Source"?"source editor":"read-only listing":
            GetViewport().GuiGetFocusOwner()!=null?"reading pane":PreviousRom?"blocked · rebuild or run previous ROM":
            halted?"stopped · reset CPU":OsMode?cpuTrace.System?.Prompt==true?"Bench OS prompt":"OS client "+cpuTrace.System?.Program:
            "live CPU input queue";
        LabelText(982,72,423,"Typing → "+target,14,Teal);

        DrawCpuSource();DrawDatapath(at);DrawCpuDevices(at);
        DrawCpuRam(at);DrawCpuTiming();
    }

    private void DrawCpuSource()
    {
        Box(24,146,356,480,"12242e",9,"324a57");
        string[] tabs=OsMode?["Desk","ASM","ROM","Trace","Client"]:ByteMode?["Source","ASM","ROM","Trace","Active"]:["Source","ROM","Trace","Active"];
        for(int i=0;i<tabs.Length;i++)Button(36+(ByteMode || OsMode?67:84)*i,157,ByteMode || OsMode?64:80,tabs[i]=="ASM"?"Listing":tabs[i],"tab/"+tabs[i],cpuTab==tabs[i],true,30);
        Box(35,197,334,300,CpuDark,5);
        if(cpuTab is "ROM" or "Trace")
        {
            bool history=cpuTab=="Trace";
            Text(49,219,history?"EDGE   PC   INSTRUCTION         A":"PC   WORD    INSTRUCTION",14,Muted,true);
            int address=cpuTrace.Cursor.Bus?.Pc??cpuTrace.Cursor.Registers.Pc;
            for(int j=0;j<11;j++)
            {
                int i=j+cpuOffset,y=248+j*23;
                if(history && i>=cpuTrace.History.Length || !history && i>=cpuTrace.Listing.Length)break;
                var row=history?cpuTrace.History[i]:null;
                var ins=cpuTrace.Listing[row?.Pc??i];
                bool focus=history?row!.Edge==RunCpu.Cursor/4*4:address==i;
                if(focus)Box(41,y-17,322,22,"204840",4);
                if(history)
                {
                    Text(49,y,row!.Edge.ToString().PadLeft(5),14,focus?Teal:Muted,true);
                    Text(111,y,ins.Address.ToString("X2"),15,Amber,true);
                    Text(152,y,ins.Text,15,Ink,true);
                    Text(320,y,row.A.ToString("X2"),15,Teal,true);
                    Zone(42,y-17,321,22,"edge/"+row.Edge);
                }
                else
                {
                    Text(49,y,ins.Address.ToString("X2"),15,Amber,true);
                    Text(93,y,ins.Word.ToString("X4"),15,CpuSky,true);
                    Text(159,y,ins.Text,15,Ink,true);
                }
            }
            if(history && cpuTrace.History.Length==0)Center(42,345,322,"Step to record an instruction",15,Muted);
        }
        if(OsMode){DrawOsDesk();return;}
        if(ByteMode){DrawByteSource();return;}
        Button(36,507,86,"Save code","saveCpu",false,cpuTab!="Active",32);
        Button(129,507,89,"Reload","reloadCpu",false,CpuDirty || cpuConflict,32);
        Button(225,507,143,"Build   F4","assemble",CpuDirty || cpuPage.Dirty,!cpuConflict && cpuTab!="Active",32);
        var image=CpuBoard.Program;
        bool error=cpuPage.Error!=null && !CpuDirty && cpuTab!="Active";
        Box(36,548,332,66,error?"392727":CpuDark,6);
        if(error)
        {
            var problem=cpuPage.Error!;
            Text(47,571,$"Line {problem.Line}   {problem.Code}",14,CpuRed,true);
            LabelText(47,599,305,problem.Detail+"   Previous ROM kept.",14,Amber);
        }
        else
        {
            string state=cpuTab=="Active"?"ACTIVE ROM   /   READ ONLY":CpuDirty?"UNSAVED SOURCE":cpuPage.Dirty?
                "DRAFT   /   ROM DIFFERS":$"ROM   {image.Words.Length} / 256 words";
            Text(48,573,state,15,CpuDirty || cpuPage.Dirty?Amber:Teal,true);
            Text(48,599,"HW "+CpuBoard.Hardware.Hash[..9]+"   ROM "+image.Hash[..9],13,Muted,true);
        }
    }

    private void DrawCpuDevices(Cpu.Snapshot sample)
    {
        var state=sample.Registers;
        Box(1052,146,364,480,"12242e",9,"324a57");
        Text(1069,174,"PORT 0    /    OUTPUT LATCH",14,CpuSky,true);
        Text(1351,175,$"0x{state.Leds:X2}",16,Teal,true);
        Box(1067,187,334,76,"0a2426",8,"25474b");
        for(int bit=0;bit<8;bit++)
        {
            int x=1094+(7-bit)*40;
            bool on=(state.Leds&(1<<bit))!=0;
            if(bit==cpuOutput)Box(x-18,192,36,65,"183d3d",5,"397069");
            Dot(x,214,14,on?"27795c":"153635");Dot(x,214,9,on?"83ffb6":"3b5a58");
            if(on)Dot(x-3,211,3,"dcffdc");
            if(bit==cpuOutput)Line(x-11,253,x+11,253,Teal,2);
            Center(x-15,247,30,bit.ToString(),14,bit==cpuOutput?Teal:Muted);
            Zone(x-18,192,36,65,"output/"+bit);
        }
        Text(1069,291,"PORT 1    /    DISPLAY",14,CpuSky,true);
        Text(1337,291,"16 × 4",14,Muted,true);
        Box(1067,303,334,121,"071918",7,"355752");
        for(int i=0;i<64;i++)
        {
            int x=1083+i%16*19,y=331+i/16*26;
            if(sample.Display[i]!=' ')Text(x,y,sample.Display[i].ToString(),21,"9cf5ba",true);
            else Dot(x+6,y-6,1,"204139");
            if(state.Pen==i)Line(x,y+4,x+13,y+4,Teal,2);
        }
        if(ByteMode || OsMode)Button(1341,433,57,"LF","key/\n",RunCpu.Stop=="WAIT_KEY",true,26);
        Text(1069,452,"KEYBOARD",14,CpuSky,true);
        Text(ByteMode || OsMode?1170:1211,452,$"{state.Consumed} / {RunCpu.Keys.Length} keys read",14,Muted,true);
        string[] keys=["1234567890","QWERTYUIOP","ASDFGHJKL?","ZXCVBNM<> "];
        for(int row=0;row<keys.Length;row++)
        for(int col=0;col<10;col++)
        {
            char k=keys[row][col];
            bool hint=OsMode?OsHints.Contains(k):CpuBoard.Program.Source==Cpu.Programs.Get("Monitor")?"WP<>?C".Contains(k):
                CpuBoard.Program.Source==Cpu.Programs.Get("Landing") && "ADR".Contains(k);
            Button(1069+col*33,465+row*37,30,k==' '?"_":k.ToString(),"key/"+k,hint,true,32);
        }
    }

    private void DrawCpuRam(Cpu.Snapshot sample)
    {
        Box(24,641,445,236,"12242e",9,"324a57");
        if(OsMode && watchValues){DrawServices(sample);return;}
        if(OsMode)Button(190,652,108,"Services","valuePage",false,true,30);
        if(ByteMode && watchValues){DrawByteWatch(sample);return;}
        if(ByteMode)Button(199,652,92,"Values","valuePage",false,true,30);
        Text(42,674,"RAM   /   256 B",15,CpuSky,true);
        Button(310,652,38,"‹","ram-",false,cpuRam>0,30);
        Center(351,673,59,$"{cpuRam+1}/4",14,Muted);
        Button(413,652,39,"›","ram+",false,cpuRam<3,30);
        for(int i=0;i<64;i++)
        {
            int index=cpuRam*64+i,x=100+i%8*44,y=711+i/8*21;
            if(i%8==0)Text(44,y,index.ToString("X2"),14,CpuSky,true);
            bool pointer=index==sample.Registers.X;
            if(pointer)Box(x-7,y-15,33,20,"20463e",3,"41766d");
            Text(x,y,sample.Ram[index].ToString("X2"),15,pointer?Teal:sample.Ram[index]!=0?Amber:Muted,true);
        }
    }
}
