using Godot;
using System;
using System.Linq;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class PanelView
{
    private string? inspectedRegister;
    private void DrawDatapath(Cpu.Snapshot at)
    {
        var hw=CpuBoard.Hardware;var b=at.Bus;var r=at.Registers;
        Box(396,146,640,480,"12242e",9,"324a57");
        Text(414,175,"DATAPATH",15,CpuSky,true);
        Text(543,175,$"EDGE {at.Edge}   /   {at.Phase}",15,Amber,true);
        var compare=cpuTrace.Comparison;
        string agreement=compare.Mismatch==null?$"{compare.Checked} checked":compare.Mismatch+" mismatch";
        string accent=compare.Mismatch==null?Teal:CpuRed;
        Dot(879,169,4,accent);LabelText(892,175,132,agreement,15,accent);

        void Register(int x,int width,string name,string value,string color)
        {
            bool number=uint.TryParse(value,System.Globalization.NumberStyles.HexNumber,Invariant,out uint dec);
            bool focus=number && (inspectedRegister==name || new Rect2(x,191,width,63).HasPoint(OwnerLab.Mouse));
            if(number)Zone(x,191,width,63,"register/"+name);
            Box(x,191,width,63,CpuDark,5,focus?Teal:"");
            Text(x+7,212,name,13,Muted,true);
            if(focus)DrawString(mono,new(x+24,212),dec.ToString(),HorizontalAlignment.Right,width-30,13,new Color(Teal));
            Text(x+7,241,number?"0x"+value:value,number?18:20,color,true);
        }
        Register(412,73,"PC",r.Pc.ToString("X2"),CpuSky);
        Register(493,107,"IR",at.Ir?.ToString("X4")??"----",Ink);
        Register(608,83,"A",r.A.ToString("X2"),Teal);
        Register(699,78,"X",r.X.ToString("X2"),Ink);
        Register(785,90,"LINK",r.Link.ToString("X2"),Ink);
        Register(883,136,"Z      C",(r.Zero?"1":"0")+"   "+(r.Carry?"1":"0"),CpuLilac);

        int addr=b?.Pc??r.Pc;
        var listed=addr<cpuTrace.Listing.Length?cpuTrace.Listing[addr]:null;
        string op=listed==null?"Outside ROM":$"0x{addr:X2}  {listed.Text}";
        Text(414,284,op,18,Ink,true);
        bool keyWait=at.Edge==RunCpu.Edge && RunCpu.Stop=="WAIT_KEY";
        string data=keyWait?"KEY  →  A":b!=null?$"{b.Select}  →  DATA 0x{b.Data:X2}":at.Edge==0?"READY":"ROM  →  IR";
        Text(654,284,data,15,Teal,true);
        string enable=keyWait?"KEY_WAIT":b==null?"FETCH":b.WriteLed?"OUT_WE":b.WriteA?"A_WE":b.WriteX?"X_WE":b.WriteRam?"RAM_WE":
            b.WriteDisplay?"DISPLAY":b.Word>>8==4?"HALT":"CONTROL";
        Box(906,263,112,29,"203c47",5);Center(906,283,112,enable,14,CpuSky);

        bool arithmetic=b!=null && b.Select is "ADD" or "SUB";
        Text(414,320,"RIPPLE ADDER",14,CpuSky,true);
        string total=arithmetic?$"{b!.Left:X2} + {b.Right:X2} + {b.Adder.Carries&1} = {b.Adder.Sum:X2}":"ALU output bypassed";
        Text(589,320,total,15,arithmetic?Teal:Muted,true);
        Text(850,320,"Carry flows left",14,Muted);
        int carries=b?.Adder.Carries??0;
        for(int bit=7;bit>=0;bit--)
        {
            int x=421+76*(7-bit);
            bool select=bit==cpuBit;
            bool active=b!=null && (b.Adder.Sum>>bit&1)==1;
            bool closed=(hw.Open&(1<<bit))==0;
            string color=!closed?CpuRed:(carries>>bit&1)==1?Teal:"456170";
            if(bit>0)
            {
                if(closed){Line(x+59,377,x+76,377,color,2);Line(x+60,377,x+66,373,color,2);Line(x+60,377,x+66,381,color,2);}
                else{Line(x+59,377,x+64,377,color,2);Line(x+74,377,x+68,368,color,2);Dot(x+65,377,2,color);}
            }
            Box(x,335,59,82,select?"204642":CpuDark,6,select?Teal:"385363");
            Center(x,354,59,"B"+bit,13,select?Teal:Muted);
            Center(x,378,59,b==null?"·":((b.Left>>bit&1)+"  "+(b.Right>>bit&1)),14,Muted);
            Center(x,405,59,b==null?"–":active?"1":"0",21,active?Teal:Ink);
            Zone(x,334,59,84,"bit/"+bit);
            Center(x,439,66,!closed?"open":$"C{bit} {(carries>>bit)&1}",13,!closed?CpuRed:(carries>>bit&1)==1?Teal:Muted);
        }
        Box(412,451,608,103,CpuDark,6);
        var slice=at.Slice;
        if(slice!=null)
        {
            int selected=cpuGate>=0 && cpuGate<slice.Gates.Length?cpuGate:slice.Gates.Length-1;
            var g=slice.Gates[selected];
            LabelText(426,474,355,g.Path,15,CpuLilac);
            Button(864,459,37,"‹","gatePrev",false,true,26);
            Center(903,478,64,$"{selected+1}/{slice.Gates.Length}",13,Muted);
            Button(972,459,36,"›","gateNext",false,true,26);
            int count=g.Inputs.Length;
            for(int i=0;i<count;i++)
            {
                int y=517+17*i-8*(count-1);
                string ink=g.Levels[i]=='1'?Teal:Muted;
                LabelText(426,y+4,116,g.Inputs[i],13,ink);Text(547,y+5,g.Levels[i].ToString(),14,ink,true);
                Line(570,y,617,y,ink,1.7f);Dot(571,y,3,ink);
            }
            Box(617,494,95,46,"1c3445",6,CpuLilac);
            Center(617,523,95,g.Type.ToUpperInvariant(),16,CpuLilac);
            string output=g.Value==1?Teal:Muted;
            Line(712,517,757,517,output,1.7f);Dot(757,517,3,output);
            Text(770,523,g.Value.ToString(),16,output,true);LabelText(792,523,110,g.Output,14,output);
            Text(914,510,"S   "+slice.Sum,14,Ink,true);
            Text(914,534,"Co  "+slice.Cout,14,Ink,true);
        }
        else if(OsMode && at.Edge==RunCpu.Edge && (keyWait || RunCpu.Stop is "STACK_OVERFLOW" or "STACK_UNDERFLOW"))
            DrawOsPause(at);
        else if(keyWait)
        {
            Text(428,479,"Waiting for keyboard input",17,Teal);
            Text(428,508,$"RAM[{r.X:X2}] = {at.Ram[r.X]:X2}     OUT = {r.Leds:X2}     Screen position {r.Pen}",15,Ink,true);
            string prompt=ByteMode?"Click a key to resume. LF sends a newline and finishes Echo.":
                CpuBoard.Program.Source==Cpu.Programs.Get("Monitor")?
                (r.Pc==18?"Write pending. The next key becomes a byte in RAM.":"Type W followed by a character to write. P reads it back."):
                CpuBoard.Program.Source==Cpu.Programs.Get("Landing")?"Move the lamp to bit 4. A moves left and D moves right.":
                "A key completes IN 1 and resumes the program.";
            Text(428,535,prompt,14,Muted);
        }
        else if(ByteMode && at.Edge==0)
        {
            Text(428,480,"From source to silicon",17,Ink);
            Text(428,509,"Place the caret on a name or operator. Press F1 to trace it.",16,Teal);
            Text(428,534,"Check compares writes and variables with a fresh run from reset.",14,Muted);
        }
        else if(at.Edge>0 || CpuBoard.Program.Source!=Cpu.Programs.Get("Carry"))
        {
            Text(428,480,"Instruction fetch",17,CpuSky);
            Text(428,509,"PC selects a ROM word. The falling edge loads IR.",16,Ink);
            Text(428,534,"Clock the execute phase to inspect data and controls.",14,Muted);
        }
        else
        {
            Text(428,480,"Try the Carry program",16,Ink);
            Text(428,509,"Step twice to see the carry from bit 3 into bit 4.",16,Teal);
            Text(428,534,"Select a bit to inspect its gates. Open a carry wire to test a fault.",14,Muted);
        }
        if(compare.Mismatch!=null)
        {
            var e=compare.Expected;
            Text(415,580,$"First difference at instruction {compare.Checked}   /   {compare.Mismatch}",15,CpuRed);
            Text(415,604,$"Reference   A {e.A:X2}   X {e.X:X2}   PC {e.Pc:X2}     ·     Repair and run again",14,Amber,true);
        }
        else if(at.Latch is {} latch)
        {
            Text(415,581,$"OUT[{cpuOutput}]    Q {latch.OldQ}    BUS {latch.D}    WE {latch.Enable}",15,CpuSky,true);
            Text(752,581,$"MUX {latch.Selected}   →   DFF {latch.Q}",15,latch.Enable==1?Teal:Muted,true);
            Text(415,605,latch.Mux+"    →    "+latch.FlipFlop+"    ·    falling edge",14,Muted,true);
        }
        else Text(415,590,keyWait?"Click a key or type after leaving the source editor.":"Output latch holds until OUT 0 completes.",15,Muted);
    }

    private (int Start,int End) CpuSpan()
    {
        int end=Math.Max(16,((RunCpu.Edge+3)/4)*4);
        int start=Math.Clamp((RunCpu.Cursor/4-4)*4,0,Math.Max(0,end-32));
        return (start,Math.Min(end,start+32));
    }

    private void DrawCpuTiming()
    {
        Box(484,641,932,236,"12242e",9,"324a57");
        var (start,end)=CpuSpan();
        Text(502,675,"ROM "+CpuBoard.Program.Hash[..8],14,CpuSky,true);
        Text(658,675,$"Edge {RunCpu.Cursor} / {RunCpu.Edge}",15,Amber,true);
        Button(942,653,108,"‹  Prev","prevCpu",false,RunCpu.Cursor>0,29);
        Button(1059,653,108,"Next  ›","nextCpu",false,RunCpu.Cursor<RunCpu.Edge,29);
        Button(1176,653,219,RunCpu.Cursor==RunCpu.Edge?"Live · "+RunCpu.Edge+" edges":"Return to live · "+RunCpu.Edge,"liveCpu",RunCpu.Cursor==RunCpu.Edge,true,29);
        float X(int i)=>WaveLeft+WaveLength*(i-start)/(float)(end-start);
        Box(WaveLeft-9,694,WaveLength+18,151,CpuDark,5);
        for(int i=start;i<=end;i+=4)
        {
            Line(X(i),697,X(i),842,"243e4b");Center(X(i)-26,710,52,i.ToString(),12,Muted);
        }
        string[] names=["CLK","IR_WE","A_WE","OUT_WE","LED "+cpuOutput];
        string[] colors=[CpuSky,CpuLilac,Teal,Amber,"86f7b0"];
        for(int lane=0;lane<5;lane++)
        {
            int y=733+lane*25;
            string color=colors[lane];
            Text(503,y-1,names[lane],14,color,true);
            int last=-1;
            for(int t=start;t<=Math.Min(end,RunCpu.Edge);t++)
            {
                var write=cpuTrace.History.FirstOrDefault(row=>row.Edge==t+1);
                var bus=t==RunCpu.Edge?cpuTrace.Current.Bus:null;
                var prev=cpuTrace.History.LastOrDefault(row=>row.Edge<=t);
                bool high=lane switch
                {
                    0=>(t&1)!=0,1=>t%4==1,2=>t%4==3 && (write?.WriteA??bus?.WriteA??false),
                    3=>t%4==3 && (write?.WriteLed??bus?.WriteLed??false),
                    _=>((prev?.Leds??0)>>cpuOutput&1)!=0
                };
                int level=y-(high?12:0);
                if(last>=0 && last!=level)Line(X(t),last,X(t),level,color,2);
                if(t<RunCpu.Edge && t<end)Line(X(t),level,X(t+1),level,color,2);
                last=level;
            }
        }
        float cursor=X(RunCpu.Cursor);
        Line(cursor,693,cursor,844,Amber,2);Dot(cursor,693,4,Amber);
        string hint=OsMode?"Reset CPU stops at edge 0. Restart OS runs to the prompt. Resume returns to the suspended program.":
            ByteMode?"F1   Follow source     ·     F4   Build     ·     Ctrl S   Save draft     ·     Click a trace edge to inspect its values.":
            CpuBoard.Program.Source==Cpu.Programs.Get("Monitor")?"W + key writes RAM[X]    ·    P reads    ·    < > move X    ·    C clears the display":
            CpuBoard.Program.Source==Cpu.Programs.Get("Landing")?"Land on LED 4    ·    A left, D right, R restart    ·    + docked, − missed":
            "Click an edge to inspect it. Select a bit for the adder probe and a lamp for the output trace.";
        LabelText(502,866,892,CpuNote!=""?CpuNote:hint,14,CpuNote!=""?Amber:Muted);
    }
}
