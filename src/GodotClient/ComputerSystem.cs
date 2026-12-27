using System;
using System.Linq;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class PanelView
{
    private Cpu.SystemTrace OsTrace=>cpuTrace.System!;
    private string OsHints=>OsTrace.Prompt?"EMBL":OsTrace.Program switch
    {
        "Monitor"=>"WP<>CQ","Landing"=>"ADRQ",_=>""
    };
    private string OsHelp=>OsTrace.Prompt?"E  Echo     M  Monitor     B  Byte     L  Landing":
        OsTrace.Program switch
        {
            "Monitor"=>"W + key writes. P reads. < > move. C clears. Q returns.",
            "Landing"=>"A left, D right. Reach LED 4. R restarts and Q returns.",
            "Echo"=>"Press a key to store it at E0, print it and light the lamps.",
            _=>"The linked Byte program is waiting for a character. LF sends 10."
        };

    private void DrawOsDesk()
    {
        var os=CpuBoard.Os!;
        var trace=OsTrace;
        int words=CpuBoard.Program.Words.Length;
        if(cpuTab=="Desk")
        {
            Text(49,226,"PROGRAMS",14,CpuSky,true);
            Text(224,226,"ROM  "+words+" / 256",14,Muted,true);
            Box(49,237,306,5,"273f4b",2);
            int boundary=os.ClientStart*306/256;
            Box(49,237,boundary,5,"6c91c7",2);
            Box(49+boundary,237,Math.Max(3,words*306/256-boundary),5,Teal,2);
            string[] names=["Echo","Monitor","Byte","Landing"];
            string[] notes=["Store one key in RAM","Read and write memory","Run the linked client","Dock on LED 4"];
            for(int i=0;i<names.Length;i++)
            {
                string name=names[i];
                var app=os.Programs.Single(p=>p.Name==name);
                int y=256+i*59;
                bool selected=trace.Program==name;
                Box(44,y,316,52,selected?"1d4542":"142933",6,selected?"427f79":"243c48");
                Box(54,y+10,33,32,selected?"265d55":"203c49",5);
                Center(54,y+32,33,app.Key,17,trace.Prompt || selected?Teal:Muted);
                Text(100,y+21,name,17,selected?Teal:Ink);
                Text(100,y+41,notes[i],14,Muted);
                Text(300,y+32,selected?"RUN":$"@{app.Address:X2}",14,selected?Teal:CpuSky,true);
                if(trace.Prompt)Zone(44,y,316,52,"launch/"+name);
            }
        }
        if(cpuTab=="Client")
        {
            Button(36,506,149,"Follow   F1","byteSeek",false,true,32);
            Text(198,527,$"@{os.ClientStart:X2}    {os.Client.Profile}",15,Teal,true);
        }
        else
        {
            Text(39,528,"TEST",14,Muted,true);
            Button(91,506,130,"Overflow","launch/Overflow",false,trace.Prompt,32);
            Button(228,506,139,"Underflow","launch/Underflow",false,trace.Prompt,32);
        }
        Box(36,548,332,66,CpuDark,6);
        int depth=trace.Frames.Length;
        Text(48,569,$"RETURN STACK   {depth}/8",14,CpuSky,true);
        Text(257,569,$"KEYS  {trace.Ready}",14,Muted,true);
        for(int i=0;i<8;i++)
        {
            int x=47+39*i;
            bool used=i<depth,top=i==depth-1;
            Box(x,578,34,27,top?"23514b":used?"223846":"142733",4,top?Teal:"293e49");
            Center(x,597,34,used?trace.Frames[i].ToString("X2"):"–",14,top?Teal:used?Ink:Muted);
        }
    }

    private void DrawServices(Cpu.Snapshot at)
    {
        var trace=OsTrace;
        var events=trace.Events;
        int index=Array.FindLastIndex(events,e=>e.Edge<=at.Edge);
        int first=Math.Clamp(index-4,0,Math.Max(0,events.Length-6));
        Text(41,673,"SERVICES",15,CpuSky,true);
        Button(144,652,73,"RAM","valuePage",false,true,30);
        int prev=Array.FindLastIndex(events,e=>e.Edge<at.Edge);
        Button(229,652,39,"‹",prev<0?"noPrev":"edge/"+events[prev].Edge,false,prev>=0,30);
        Center(269,673,137,$"{trace.EventCount} events",14,Muted);
        int next=index+1;
        Button(410,652,41,"›",next>=events.Length?"noNext":"edge/"+events[next].Edge,false,next<events.Length,30);
        Text(43,706,"EDGE    SP   ACTION   SERVICE     PC     A",14,Muted,true);
        for(int i=first;i<Math.Min(first+6,events.Length);i++)
        {
            int y=733+23*(i-first);
            var entry=events[i];
            bool focus=i==index;
            if(focus)Box(36,y-17,421,22,"1e4744",4);
            Text(43,y,$"{entry.Edge,5}",14,focus?Teal:Muted,true);
            Text(111,y,entry.Depth.ToString(),14,CpuLilac,true);
            string tone=entry.Kind switch{"call"=>Teal,"ret"=>CpuSky,_=>Amber};
            Text(152,y,entry.Kind,14,tone,true);
            Text(226,y,entry.Name,14,Ink,true);
            Text(321,y,$"{entry.Pc:X2}→{entry.Target:X2}",14,Muted,true);
            Text(407,y,entry.A.ToString("X2"),14,Amber,true);
            Zone(36,y-17,421,22,"edge/"+entry.Edge);
        }
    }

    private void DrawOsPause(Cpu.Snapshot at)
    {
        bool overflow=RunCpu.Stop=="STACK_OVERFLOW";
        if(overflow || RunCpu.Stop=="STACK_UNDERFLOW")
        {
            Text(428,479,overflow?"Return stack full":"Return stack empty",18,CpuRed);
            Text(428,508,overflow?"The ninth call cannot save its return address.":"RET has no saved address to pop.",16,Ink);
            Text(428,535,"The instruction did not retire. Restart OS or resume the previous program.",14,Muted);
            return;
        }
        string heading=OsTrace.Prompt?"System prompt":OsTrace.Program+"   /   waiting for a key";
        Text(428,479,heading,18,Teal);
        Text(428,508,OsHelp,16,Ink);
        Text(428,535,$"RAM[{at.Registers.X:X2}]  {at.Ram[at.Registers.X]:X2}     E0  {at.Ram[224]:X2}     LINK  {at.Registers.Link:X2}     SP  {at.Registers.Sp} / 8",14,Muted,true);
    }
}
