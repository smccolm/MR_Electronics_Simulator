using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Workshop.Core;
using Workshop.Instruments;

namespace Workshop;

public partial class PanelView
{
    private const string Unknown="ff987d",Low="85a2b1";
    private static string BitColor(char bit)=>bit switch{'1'=>Teal,'0'=>Low,'X'=>Unknown,_=>Violet};
    private char ValueOf(string pin)=>HistoryTrace.Final.GetValueOrDefault(pin,'Z');
    private void Zone(float x,float y,float w,float h,string cmd)=>RegisterAction(new Rect2(x,y,w,h),cmd,
        cmd.Replace(':',' '),enabled:PreviewAllows(cmd));

    private void DrawLogic()
    {
        LoadLogic();
        Box(0,0,1440,900,Dark);Box(0,0,1440,76,"102029");
        Box(24,17,43,43,"183f3e",9,"38766e");
        Line(32,47,38,47,Teal,2);Line(38,47,38,29,Teal,2);Line(38,29,50,29,Teal,2);
        Line(50,29,50,47,Teal,2);Line(50,47,59,47,Teal,2);
        Text(81,46,"Digital logic",23);
        Button(242,21,132,"‹   Return   F8","return");
        if(!analogMode && program.Module=="Xor")Button(382,19,115,"PCB   F9","pcb",false,true,38);
        else Text(398,44,"REV "+State.Revision.ToString("D3"),14,Muted,true);
        if(xorPreview!=null)
        {
            Text(516,45,"XOR preview   ·   Project unchanged   ·   F8 to leave",17,Ice);
            Button(1160,19,256,"Use XOR in project…","useXor",true,true,38);
        }
        else
        {
            if(!analogMode)
            {
                Button(508,19,138,program.Timed?"Timed logic":"Ideal logic","mode",program.Timed,true,38);
                Button(654,19,119,program.Timed?program.DelayNs+" ns / gate":"0 ns / gate","delay",false,true,38);
                Button(781,19,125,"Load demo","demo",false,true,38);
            }
            else Text(515,45,"Analog capture    /    "+ShortFixture(Shot!.Setup.Target)+"    r"+Shot.Revision,18,Ice);
            Button(922,19,79,"Undo","undo",false,Desk.CanUndo,38);
            Button(1009,19,79,"Redo","redo",false,Desk.CanRedo,38);
            Button(1096,19,89,"Save","save",false,Desk.Persistent,38);
            Button(1193,19,223,analogMode?"Threshold settings":"+  Boolean expression",analogMode?"threshold":"formula",true,true,38);
        }
        int x=24;
        foreach(var name in LogicDesign.Kits)
        {
            int w=name switch{"Xor"=>73,"Half" or "Full"=>116,"Latch"=>84,"FlipFlop"=>118,
                "Counter"=>105,"Register"=>107,"Drivers"=>126,"Floating"=>99,_=>110};
            Button(x,91,w,KitName(name),"kit:"+name,!analogMode && program.Module==name,true,39);x+=w+7;
        }
        Button(x,91,120,"My blocks","custom",!analogMode && Design.LogicLibrary.ContainsKey(program.Module),Design.LogicLibrary.Count>0,39);
        Button(x+127,91,139,"Thresholds","analog",analogMode,Shot!=null,39);
        Box(24,147,analogMode?948:885,406,Face,12,Rule);
        Box(analogMode?988:925,147,analogMode?428:491,406,Face,12,Rule);
        Box(24,569,948,307,Face,12,Rule);
        Box(988,569,428,307,Face,12,Rule);
        if(analogMode)DrawAnalogLogic();
        else
        {
            LabelText(47,185,233,FitTip(program.Module=="Xor"?"XOR · 4 NAND gates":KitName(program.Module),230,21),21,Ink);
            if(schema.Root.Inputs.Length>0)
            {
                Button(288,163,98,FitTip(schema.Root.Inputs[logicInputPin]+"  I",89,14),"pinSelect");
                for(int i=0;i<4;i++)
                {
                    char value="01XZ"[i];
                    Button(390+35*i,163,32,value.ToString(),"level:"+value);
                }
            }
            int tx=535;
            foreach(string name in new[]{"Circuit","Gates","Vectors"})
            {Button(tx,163,111,name,"view:"+name,logicView==name);tx+=119;}
            Box(42,211,848,322,RackInk,8,Rule);
            if(logicView=="Vectors")DrawVectors();
            else if(logicView=="Gates")DrawCells();
            else if(program.Module=="Xor")DrawNandNetwork();
            else DrawModule();
            DrawTruth();DrawAnalyser();DrawInspector();
        }
        if(digitalField!=null)DrawLogicEntry();
    }

    private void DrawLogicEntry()
    {
        DrawRect(new Rect2(0,0,1440,900),new Color("040e16ba"));
        Box(298,310,844,250,Face,13,"4e6b70");
        var (title,detail)=digitalField switch
        {
            "formula"=>("Create a reusable logic block","Name = expression     /     Operators   !   &   ^   |   ( )     ·     Output Y"),
            "delay"=>("Propagation delay","Whole nanoseconds per primitive gate from 1 to 1000"),
            "initial"=>("Initial memory","One bit per storage cell, in order    /    0   1   X"),
            "threshold"=>("Analog thresholds","Low V    High V    Delay ns     /     Use spaces and decimal points"),
            _=>("Test vector","Time ns    Input bits    Optional expected outputs     /     Use spaces")
        };
        Text(329,354,title,22);Text(329,392,detail,16,Muted);
        Box(329,415,783,57,RackInk,6,Teal);
        LabelText(347,452,745,(digitalText.Length>55?"…"+digitalText[^55..]:digitalText)+"│",21,digitalFresh?Ice:Ink);
        Text(329,515,"Type to replace    ·    Enter to apply    ·    Esc to cancel",16,Muted);
    }

    private void DrawTruth()
    {
        bool state=schema.Memory.Length>0;
        Text(947,184,state?"State transitions":"Truth table",21);
        if(truth==null)
        {
            LabelText(948,238,443,tableNote,15,Amber);
            Text(948,276,"Inspect the event history or enter test vectors.",15,Muted);return;
        }
        Text(1205,183,$"{truth.Start+1}–{truth.Start+truth.Rows.Length} / {truth.Total}",13,Muted,true);
        Button(1316,161,37,"‹","page:-8",false,tableOffset>0,31);
        Button(1361,161,37,"›","page:8",false,tableOffset+8<truth.Total,31);
        bool xor=program.Module=="Xor";
        bool split=!xor && !state && truth.Inputs.Length+truth.Outputs.Length<=6;
        string[] headers=xor?["A","B","P","Q","R","Y"]:
            state?["Before","Drive","After","Out"]:split?[..truth.Inputs,..truth.Outputs]:["Inputs","Outputs","Probe"];
        float width=448f/headers.Length;
        for(int j=0;j<headers.Length;j++)
        {
            string header=headers[j];
            Center(947+j*width,227,width,header.Length>8?header[..7]+"…":header,14,PinNet==header?Teal:Muted);
            if(xor || split)Zone(947+j*width,202,width,31,"probe:"+header);
        }
        int n=0;
        foreach(var row in truth.Rows)
        {
            float y=239+n*(truth.Total<=4?48:31);
            float h=truth.Total<=4?43:29;
            var area=new Rect2(947,y,448,h);
            bool active=inspectedRow<0?activeRow==tableOffset+n:inspectedRow==n;
            Box(947,y,448,h,active?"163f3d":area.HasPoint(OwnerLab.Mouse)?"29404a":n%2==0?"0e2028":"12222a",5,active?"43887c":"");
            RegisterAction(area,"row:"+n,$"Inspect row {tableOffset+n+1}, inputs {row.Inputs}, outputs {row.Outputs}",active);
            string[] cells=xor?(row.Inputs+row.Intermediate+row.Outputs).Select(c=>c.ToString()).ToArray():
                state?[row.Before,row.Inputs,row.After,row.Outputs]:split?(row.Inputs+row.Outputs).Select(c=>c.ToString()).ToArray():
                [row.Inputs,row.Outputs,row.Probe??"—"];
            for(int j=0;j<cells.Length;j++)
            {
                string color=cells[j].Length==1?BitColor(cells[j][0]):j==cells.Length-1?Teal:Ink;
                Center(947+j*width,y+h*.5f+6,width,cells[j],cells[j].Length>7?12:17,color);
            }
            if(active)Line(948,y+6,948,y+h-6,Teal,3);
            n++;
        }
        if(xor)
        {
            Text(949,463,"Y = A ^ B",18,Ink,true);
            Text(949,489,"Rows show settled output. The trace follows time.",15,Muted);
        }
        if(inspectedRow>=0 && inspectedRow<truth.Rows.Length)
        {
            var choice=truth.Rows[inspectedRow];
            LabelText(948,523,214,state?$"{choice.Before} → {choice.After} · replaces {Pattern.Length}":$"{choice.Inputs} → {choice.Outputs} settled",15,Amber);
            Button(1160,500,235,state?"Start new test from state":"Append inputs","applyRow",true,height:36);
        }
        else LabelText(948,523,444,"Select a row to inspect. Undo restores a replaced test.",15,Muted);
    }

    private void DrawVectors()
    {
        string[] heads=["Time   /   ns","Inputs","Expected","Observed"];
        for(int j=0;j<4;j++)Text(65+j*170,240,heads[j],14,Muted);
        int k=0;
        foreach(var row in Pattern.Skip(vectorOffset).Take(6))
        {
            int i=vectorOffset+k;float y=252+37*k;
            var sample=HistoryTrace.Samples.ElementAtOrDefault(i);
            Box(57,y,814,33,k%2==0?"132831":"102129",4);
            string[] cells=[row.Ns.ToString(),row.Bits,row.Expect??"—",sample?.Outputs??"pending"];
            for(int j=0;j<cells.Length;j++)Text(66+j*170,y+22,cells[j],15,j==3?sample?.Passed==false?Unknown:Teal:Ink,true);
            Button(751,y+2,58,"Edit","edit:"+i,false,true,28);
            Button(818,y+2,47,"−","drop:"+i,false,i>0,28);k++;
        }
        Button(58,482,127,"+  Vector","add");
        Button(193,482,124,"Keep last","clear");
        Button(676,482,85,"Prev","vectors:-6",false,vectorOffset>0);
        Button(769,482,96,"Next","vectors:6",false,vectorOffset+6<Pattern.Length);
        LabelText(336,505,329,$"{Pattern.Length} vectors    /    {string.Join(" ",schema.Root.Inputs)}",15,Muted);
    }

    private void DrawCells()
    {
        var formulas=LogicTables.Equations(schema);
        Text(63,241,"Instance",14,Muted);Text(305,241,"Equation   /   select an output to probe it",14,Muted);
        for(int k=0;k<6 && gateOffset+k<schema.Gates.Length;k++)
        {
            int i=gateOffset+k;var g=schema.Gates[i];float y=253+k*36;
            Box(56,y,818,32,PinNet==g.Output?"1a403e":"13262f",4);
            Zone(56,y,818,32,"probe:"+g.Output);
            LabelText(67,y+22,222,g.Path+"   /   "+g.Type,15,Muted);
            LabelText(305,y+22,514,formulas[i],16,Ink);
            Text(843,y+22,ValueOf(g.Output).ToString(),16,BitColor(ValueOf(g.Output)),true);
        }
        Text(66,505,$"{schema.Gates.Length} primitive gates    ·    {schema.Memory.Length} storage cells",15,Muted);
        Button(676,482,85,"Prev","gates:-6",false,gateOffset>0);
        Button(769,482,96,"Next","gates:6",false,gateOffset+6<schema.Gates.Length);
    }

    private void DrawInspector()
    {
        var inputs=schema.Root.Inputs;
        Text(1008,605,"Drive inputs",19);
        if(schema.Memory.Length>0)Button(1238,582,156,"Initial   "+program.Initial,"initial",false,true,32);
        int columns=Math.Min(6,inputs.Length);
        float width=383f/columns;
        for(int i=0;i<inputs.Length;i++)
        {
            float x=1009+width*(i%columns),y=620+39*(i/columns);
            var bit=Pattern[^1].Bits[i];
            string label=inputs[i].Length>3?inputs[i][..3]:inputs[i];
            Button(x,y,width-5,label+"  "+bit,"bit:"+i,bit=='1',true,34);
        }
        if(inputs.Length<=6)Text(1009,682,"Click to toggle    ·    Right-click cycles 0, 1, X, Z",15,Muted);
        bool clock=schema.Root.Inputs.Contains("CLK");
        Button(1009,701,180,clock?"Clock   Space":"+  Test vector",clock?"clock":"add",true,true,37);
        Button(1197,701,194,"Vectors   "+Pattern.Length,"view:Vectors",false,true,37);
        Line(1009,753,1392,753);
        var alert=HistoryTrace.Diagnostics.FirstOrDefault();
        char ReadAt(double ms)=>HistoryTrace.At(PinNet,Math.Clamp((long)Math.Round(ms*1e6),0,HistoryTrace.EndNs));
        LabelText(1009,782,231,"Probe    "+PinNet+"    /    "+ValueOf(PinNet),18,BitColor(ValueOf(PinNet)));
        Text(1254,782,"X  "+ReadAt(logicX),15,Amber,true);Text(1330,782,"Y  "+ReadAt(logicY),15,Violet,true);
        string pins=schema.PinMap.TryGetValue(PinNet,out var map)?"U1    ·    Pins "+string.Join(", ",map):"";
        string equation=LogicTables.Equations(schema).Where((_,n)=>schema.Gates[n].Output==PinNet).FirstOrDefault()??"External drive";
        LabelText(1009,811,382,alert!=null?$"{alert.Code}    /    {alert.Net}    ·    {alert.Ns} ns":equation,15,alert!=null?Unknown:Ink);
        string last=digitalNote!=""?digitalNote:alert?.Detail??(pins!=""?pins:HistoryTrace.Events.Length+" transitions   ·   "+LastNs+" ns");
        LabelText(1009,848,381,last,14,digitalNote!=""?Amber:Muted);
    }
}
