using System;
using System.Linq;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class PanelView
{
    private void DrawByteSource()
    {
        var snapshot=cpuTrace.Cursor;
        var rom=CpuBoard.Program;
        int pc=snapshot.Bus?.Pc??snapshot.Registers.Pc;
        bool source=cpuTab=="Source",active=cpuTab=="Active";
        bool changed=CpuDirty || cpuPage.Dirty;
        bool error=!CpuDirty && cpuPage.Error!=null && !active;
        if(source || active)
        {
            Line(44,351,359,351);
            Text(49,375,"ACTIVE ASSEMBLY",14,CpuSky,true);
            Text(290,375,$"{rom.Words.Length,3}/256",14,Muted,true);
            int first=Math.Clamp(pc-2,0,Math.Max(0,rom.Words.Length-5));
            for(int i=first;i<Math.Min(first+5,rom.Words.Length);i++)
            {
                int y=398+(i-first)*22;
                if(pc==i)Box(42,y-16,318,21,"1d4542",4);
                Text(49,y,i.ToString("X2"),14,pc==i?Teal:Muted,true);
                Text(88,y,rom.Words[i].ToString("X4"),14,pc==i?Amber:Muted,true);
                string line=assemblyLines[rom.Lines[i]-1].Trim();
                Text(152,y,line.Length<=23?line:line[..22]+"…",14,pc==i?Teal:Ink,true);
                Zone(42,y-16,318,21,"tab/ASM");
            }
        }
        Button(36,507,95,draftProfile=="learn"?"Learn  ↻":"Compact ↻","profile",false,source && !cpuConflict,32);
        Button(137,507,110,"Trace   F1","byteSeek",false,(source || active) && !changed,32);
        Button(253,507,115,"Build   F4","assemble",changed,source && !cpuConflict,32);
        Box(36,548,332,66,error?"392727":CpuDark,6);
        if(error)
        {
            var problem=cpuPage.Error!;
            Text(47,565,$"{problem.Line}:{problem.Column}  {problem.Code}",14,CpuRed,true);
            Text(47,586,"Build failed · previous ROM active",14,Amber);
            Button(270,551,92,"Fix source","fixByte",height:29);
            LabelText(47,607,309,problem.Detail,14,Amber);
        }
        else if(changed && !active)
        {
            Text(47,572,cpuConflict?"REMOTE EDIT":CpuDirty?"UNSAVED DRAFT":"BUILD REQUIRED",14,Amber,true);
            Text(47,598,"Previous ROM active",14,Muted);
            Button(217,566,61,"Save","saveCpu",false,source && CpuDirty,30);
            Button(283,566,78,"Reload","reloadCpu",false,CpuDirty || cpuConflict,30);
        }
        else
        {
            Text(48,573,active || cpuTab=="ASM"?"ACTIVE ROM   /   READ ONLY":"BYTE   →   BENCH-8     ·     "+rom.Words.Length+" words",14,Teal,true);
            Text(48,599,"HW "+CpuBoard.Hardware.Hash[..9]+"   ROM "+rom.Hash[..9],13,Muted,true);
        }
    }

    private void DrawByteWatch(Cpu.Snapshot sample)
    {
        var info=CpuBoard.Compiled;
        int pc=sample.Bus?.Pc??sample.Registers.Pc;
        Text(42,674,"VALUES",15,CpuSky,true);
        Button(127,652,69,"RAM","valuePage",false,true,30);
        Button(204,652,92,"Check","byteCheck",false,!cpuConflict,30);
        int count=info?.Variables.Count??0;
        Button(310,652,38,"‹","values-",false,valuePage>0,30);
        Center(351,673,59,$"{valuePage+1}/{Math.Max(1,(count+3)/4)}",14,Muted);
        Button(413,652,39,"›","values+",false,count>(valuePage+1)*4,30);
        if(info!=null && pc<info.Map.Length)
        {
            var word=info.Map[pc];
            var site=word.At;
            string location=$"L{site.Line}:{site.Column}   →   PC {pc:X2}   ·   {word.Role}   ·   {info.Profile}";
            if(location.Length>42)location=location.Replace("   "," ");
            Text(43,708,location,15,Teal,true);
        }
        else Text(43,708,"Active ROM has no Byte mapping here",15,Amber);
        if(info!=null && count>0)
        {
            int y=734;
            foreach(var pair in info.Variables.OrderBy(p=>p.Value).Skip(valuePage*4).Take(4))
            {
                int data=sample.Ram[pair.Value];
                Text(43,y,pair.Key,15,Ink,true);
                Text(224,y,$"@{pair.Value:X2}",14,Muted,true);
                Text(292,y,$"0x{data:X2}",15,Amber,true);
                Text(379,y,$"{data,3}",15,Teal,true);y+=22;
            }
        }
        else
        {
            Text(43,743,"No named variables in the active ROM.",15,Ink);
            Text(43,771,"Learn keeps each addition and subtraction.",15,Muted);
            Text(43,795,"Compact folds constant expressions.",15,Muted);
        }
        Line(43,813,450,813);
        if(byteCheck is {} check)
        {
            bool pass=check.Matched==true;
            Text(43,839,pass?"MATCH   /   FROM RESET":"CHECK   /   "+check.Difference,14,pass?Teal:Amber,true);
            if(check.Build.Error is {} error)
                LabelText(43,861,406,$"Line {error.Line}   {error.Detail}",14,Amber);
            else
                Text(43,861,$"Writes   source {check.Expected?.Transcript.Length}   CPU {check.Actual?.Transcript.Length}    ·    {check.Retired} ops",14,Muted,true);
        }
        else
        {
            Text(43,839,$"{count} variables   ·   {info?.Spills??0} scratch bytes   ·   edge {sample.Edge}",14,Muted,true);
            Text(43,861,"Check compares the source and CPU from reset.",14,Ink);
        }
    }
}
