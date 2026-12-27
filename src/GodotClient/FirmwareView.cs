using Godot;
using System;
using System.Linq;
using Fw=Workshop.Firmware;

namespace Workshop;

public partial class PanelView
{
    private const string CodeBlue="9ebcff",CodeRed="ff9181",CodeBg="0b1821";
    private const string FirmwareLegend="F5 up to 128 instructions · F6 one instruction · Hex";
    private string RegisterSummary=>fwTrace==null?"":
        string.Join("\n",fwTrace.Cursor.X.Select((value,i)=>$"x{i}  0x{value:X8} = {value}"));

    private void DrawFirmware()
    {
        bool loaded=fwPage.Active!=null;
        bool good=fwPage.Failed==null;
        bool active=loaded && fwPage.Control.Tick<Fw.Debugger.MaxTicks;
        Box(0,0,1440,900,"09151e");
        Box(0,0,1440,77,"10222c");Line(0,76,1440,76);
        Box(24,16,44,44,"143e40",8,"366d6e");
        Center(24,46,44,"</>",20,Teal);Text(82,45,"Firmware",23);
        Line(217,21,217,55,"3e5661");
        Text(239,34,"HiFive1 Rev B",17,Ink);Text(239,55,"FE310-G002   /   RV32",13,Muted,true);
        Button(455,21,119,(viewImage ? fwPage.Active!.Source : draft).Profile=="debug"?"Debug  1 MHz":"Fast  8 MHz","profile",false,!viewImage);
        Button(586,21,118,"Save source","saveFw",false,!viewImage);
        Button(717,18,129,"Build    F4","buildFw",!loaded || DirtySource,!viewImage && !sourceConflict,40);
        Button(857,18,139,PreviousBinary?"Run previous":"Run 128    F5","runFw",loaded && good,active,40);
        Button(1008,18,118,PreviousBinary?"Step prior":"Step    F6","stepFw",false,active,40);
        Button(1138,21,93,"Reset","resetFw",false,loaded);
        Button(1244,21,172,"Return    F11","closeFw");

        Text(25,122,"EXAMPLES",14,Muted,true);
        for(int i=0;i<Fw.Lessons.Names.Length;i++)
        {
            string name=Fw.Lessons.Names[i];
            var lesson=Fw.Lessons.Example(name);
            Button(118+i*102,99,94,name,"demo/"+name,draft.Main==lesson.Main && draft.Io==lesson.Io);
        }
        Text(556,120,PreviousBinary?"PRIOR":"ACTIVE",13,PreviousBinary?Amber:Muted,true);
        if(loaded)Text(825,73,$"{fwPage.Active!.Hash[..8]} · viewing tick {fwPage.Control.Cursor} · runs from {fwPage.Control.Tick}",13,PreviousBinary?Amber:Muted,true);
        Text(624,121,loaded?fwPage.Active!.Hash[..12]:"No binary",16,loaded?Teal:Amber,true);
        Text(771,121,loaded?fwPage.Active!.Code.Length+" bytes":"",14,Muted);
        if(loaded)Text(880,121,fwPage.Active!.Source.Hz/1000000+" MHz",14,Muted);
        LabelText(967,121,182,loaded?fwPage.Control.Stop.Replace("_"," "):"READY TO BUILD",15,good?CodeBlue:Amber);
        Text(1151,120,"r"+State.Revision,14,Muted,true);
        Button(1244,99,81,"Undo","undoFw",false,Desk.CanUndo && !DirtySource);
        Button(1335,99,81,"Redo","redoFw",false,Desk.CanRedo && !DirtySource);

        Box(24,153,465,475,"13242f",9,"324a57");
        Button(36,163,103,"main.s","file/main.s",sourceFile=="main.s",true,30);
        Button(147,163,84,"io.s","file/io.s",sourceFile=="io.s",true,30);
        Button(255,163,91,"Reload","reloadFw",false,DirtySource || sourceConflict,30);
        Button(354,163,122,viewImage?"Edit draft":"Active source","activeSource",viewImage,loaded,30);
        Box(34,203,444,309,CodeBg,5);
        bool failed=fwPage.Failed!=null && !DirtySource && !viewImage;
        Box(35,523,443,94,failed?"392727":"10202a",6);
        if(failed && fwPage.Failed!.Error is {} error)
        {
            var where=error.At;
            Text(48,547,$"{where.File}:{where.Line}:{where.Column}   {error.Code}",15,CodeRed,true);
            LabelText(48,574,412,error.Message,16,Ink);
            Text(48,600,loaded?"Build failed. Previous binary is still active.":"Build failed. No binary loaded.",14,Amber);
        }
        else
        {
            Text(48,549,viewImage?"ACTIVE SOURCE   /   READ ONLY":DirtySource?"UNSAVED SOURCE":!loaded?
                "READY TO ASSEMBLE":!ImageSource?"DRAFT   /   ACTIVE BINARY DIFFERS":"BUILD MATCHES SOURCE",14,ImageSource?Teal:Amber,true);
            LabelText(48,575,417,FirmwareNote!=""?FirmwareNote:loaded?"Click the gutter to break before an instruction.":
                "Build the open files or choose a ready-to-run lesson.",15,Ink);
            LabelText(48,600,415,FirmwareLegend,14,Muted);
        }
        DrawDisassembly();DrawRegisters();DrawTarget();DrawFirmwareWaves();
    }

    private void DrawDisassembly()
    {
        Box(505,153,441,287,"12232e",9,"324a57");
        Text(522,181,"DISASSEMBLY",14,CodeBlue,true);
        if(fwTrace==null)
        {
            Center(505,303,441,"Build to inspect instructions",17,Muted);return;
        }
        Text(727,181,"PC  "+fwTrace.Current.Pc.ToString("X8"),15,Amber,true);
        Line(520,193,931,193);
        for(int j=0;j<9 && j+listOffset<fwTrace.Listing.Length;j++)
        {
            var ins=fwTrace.Listing[j+listOffset];int y=214+26*j;
            bool stopped=fwPage.Control.Breakpoints.Contains(ins.Pc);
            bool pc=fwTrace.Current.Pc==ins.Pc,prior=fwTrace.Cursor.Previous==ins.Pc;
            if(pc||prior)Box(513,y-18,425,24,pc?"453929":"1b3e3c",4);
            if(stopped)Dot(523,y-5,5,CodeRed);
            else if(pc)Text(517,y,"▶",12,Amber);
            Text(536,y,ins.Pc.ToString("X8"),14,pc?Amber:prior?Teal:Muted,true);
            Text(622,y,ins.Mnemonic,15,pc?Amber:CodeBlue,true);
            Text(683,y,ins.Operands,14,Ink,true);
            Zone(514,y-18,423,24,"addr/"+ins.Pc);
        }
    }

    private void DrawRegisters()
    {
        Box(505,451,441,177,"13242f",9,"324a57");
        string[] modes=["CPU","RAM","CSRs"];
        for(int i=0;i<3;i++)Button(517+i*78,461,70,modes[i],"cpu/"+modes[i],inspectMode==modes[i],true,28);
        int page=inspectMode=="RAM"?(int)((ramAddress-0x80000000)/64):registerPage;
        int last=inspectMode=="RAM"?255:inspectMode=="CPU"?3:1;
        Button(784,461,38,"‹","pageUpFw",false,page>0,28);
        Center(824,481,65,$"{page+1}/{last+1}",14,Muted);
        Button(892,461,40,"›","pageDownFw",false,page<last,28);
        if(fwTrace==null){Center(505,556,441,"Inspect state at the cursor",16,Muted);return;}
        var state=fwTrace.Cursor;
        var r=state.Registers;
        if(inspectMode=="RAM")
        {
            for(int i=0;i<4;i++)
            {
                int y=518+i*29;
                Text(520,y,(state.Address+16*i).ToString("X8"),13,CodeBlue,true);
                Text(600,y,Convert.ToHexString(state.Memory,i*16,16),15,Ink,true);
            }
            return;
        }
        string[] names=["mstatus","mie","mtvec","mepc","mcause","mtime","cmp.lo","cmp.hi",
            "in_en","out_en","in_val","out_val","txctrl","rxctrl","rx_wait","time.hi"];
        uint[] values=[r.Mstatus,r.Mie,r.Mtvec,r.Mepc,r.Mcause,(uint)r.Time,(uint)r.Compare,(uint)(r.Compare>>32),
            r.InputEnable,r.OutputEnable,r.Inputs,r.Output,r.TxControl,r.RxControl,(uint)r.RxWaiting,(uint)(r.Time>>32)];
        for(int i=0;i<8;i++)
        {
            int x=524+(i/4)*213,y=517+(i%4)*30,n=page*8+i;
            uint value=inspectMode=="CPU"?state.X[n]:values[n];
            Text(x,y,inspectMode=="CPU"?"x"+n:names[n],14,Muted,true);
            var cell=new Rect2(x-3,y-20,197,28);
            var label=inspectMode=="CPU"?"x"+n:names[n];
            var cmd="decimal/"+label+"/"+value;
            RegisterAction(cell,cmd,$"{label}, hex {value:X8}, decimal {value}");
            bool show=cell.HasPoint(OwnerLab.Mouse) || accessButtons.TryGetValue(cmd,out var control) && control.HasFocus();
            Text(x+85,y,show?value.ToString():"0x"+value.ToString("X8"),15,value!=0?Teal:Ink,true);
        }
    }

    private void DrawTarget()
    {
        var pins=fwTrace?.Cursor.Pins;
        var live=fwTrace?.Current.Pins;
        Box(962,153,454,475,"12232e",9,"324a57");
        Text(980,181,"VIRTUAL BOARD",14,CodeBlue,true);
        Text(1209,181,"AT CURSOR",13,Muted,true);
        Dot(1377,176,5,pins!=null?Teal:Muted);
        Box(977,198,423,207,"0e2929",9,"29534e");
        for(int i=0;i<16;i++)
        {
            int x=994+i*26;
            foreach(int y in new[]{213,390}){Dot(x,y,4,"ab9766");Dot(x,y,2,Dark);}
        }
        Box(1002,248,117,100,"15212a",5,"537475");
        for(int i=0;i<6;i++)
        {
            Line(1015+i*18,243,1015+i*18,248,"8dadaf",4);
            Line(1015+i*18,348,1015+i*18,353,"8dadaf",4);
        }
        Center(1002,292,117,"FE310",21,Ink);Center(1002,317,117,"RV32",14,Muted);
        Dot(1014,260,3,Muted);
        void TracePin(int y,int? level,string name)
        {
            string color=level==1?Teal:"4a7775";
            Line(1119,y,1187,y,color,2);
            Dot(1187,y,4,color);
            Text(1199,y+5,name,14,Ink,true);
            Text(1289,y+5,level?.ToString()??"–",14,level==1?Teal:Muted,true);
        }
        TracePin(262,pins?.Gpio19,"GPIO19");
        TracePin(298,pins?.Button,"GPIO2");
        TracePin(334,pins?.Feedback,"GPIO3");
        Dot(1351,260,17,pins?.Led==1?"267755":"1a403c");
        Dot(1351,260,10,pins?.Led==1?"83ffaf":"427263");
        Center(1314,297,74,pins?.Led==1?"ON":"OFF",13,pins?.Led==1?Teal:Muted);
        Box(1333,318,36,32,"3d585a",4,"769a93");Dot(1351,334,10,pins?.Button==1?Amber:"16252b");
        LabelText(1002,378,374,"19, 2   →   "+fwPage.Control.Module+"   →   3      ·      LED active low",14,Muted);
        Button(977,418,214,live?.Button==1?"Release GPIO2":"Press GPIO2","buttonFw",live?.Button==1,live!=null);
        Button(1200,418,200,"Logic link    ↻","bindFw",false,Design.LogicLibrary.Count>0);
        Text(980,486,"UART0   /   TX",14,CodeBlue,true);
        Button(1182,464,132,"Loopback","loopFw",fwPage.Control.Loopback,true,28);
        Button(1321,464,78,"RX  B","rxFw",false,live!=null,28);
        Box(977,503,423,64,CodeBg,5);
        string serial=fwTrace?.Cursor.Serial??"";
        if(serial.Length==0)Text(993,541,"No transmitted bytes",15,Muted);
        else Text(993,541,new string(serial.TakeLast(33).Select(c=>c is >= ' ' and <= '~'?c:'·').ToArray()),18,Teal,true);
        var regs=fwTrace?.Cursor.Registers;
        Text(980,603,"MTIME  "+(regs?.Time.ToString()??"—"),14,Muted,true);
        Text(1120,603,"IRQ  "+(pins?.Irq==1?"PENDING":"—"),14,pins?.Irq==1?Amber:Muted,true);
        Text(1280,603,"RX FIFO  "+(regs?.RxWaiting.ToString()??"—"),14,Muted,true);
    }
}
