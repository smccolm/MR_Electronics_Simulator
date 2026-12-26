using System.Diagnostics;
using Workshop.Core;
using Workshop.Core.Bench8;

var c=Circuit.LabA();
var designs=new[]{Wiring.Bind(c,"Full"),Wiring.Bind(c,"Direct")};
int[] bytes=[0,1,15,16,127,128,254,255];
string[] profiles=["learn","compact"];
int cases=0;
foreach(int a in bytes)
foreach(int b in bytes)
foreach(string profile in profiles)
foreach(var hardware in designs)
{
    string src=$"out({a} + {b})\nout({a} - {b})";
    var check=ByteVerifier.Check(src,profile,hardware);
    if(check.Matched!=true || check.Actual?.Stop!="HALT" ||
       !check.Actual.Transcript.SequenceEqual([new PortWrite(0,(a+b)&255),new PortWrite(0,(a-b)&255)]))
        throw new Exception($"Byte pair {a} {b} / {hardware.Adder.Name} / {profile}");
    cases++;
}
Console.WriteLine($"BYTE_PAIRS pairs=64 cases={cases} operators=+,-");

var programs=new (string Name,string Source,string Keys)[]{
    ("Carry",ByteCompiler.Example("Carry"),""),
    ("Counter",ByteCompiler.Example("Counter"),""),
    ("Echo",ByteCompiler.Example("Echo"),"LAB\n"),
    ("Waiting",ByteCompiler.Example("Echo"),"AAAA"),
    ("Spill","left=key()\nright=key()\nout((left-1)-(right+1))\nprint(left+right)","ZY"),
    ("Nested","n=0\nwhile n<6 { if n>=3 { out(n) } else { out(0) }\nn=n+1 }",""),
    ("Fold","out(255 + (8 - 10))\nprint(40 + 25)",""),
    ("Empty","while 0 {}\nif 1 { a=1 } else { a=2 }\nout(a)",""),
    ("Order","print(key()-(key()-key()))\nprint(key()+key())","ABC01"),
    ("Scroll","n=0\nwhile n<96 { print(65+n) ; n=n+1 }","")
};
foreach(var item in programs)
{
    PortWrite[]? writes=null;
    foreach(var profile in profiles)
    foreach(var wiring in designs)
    {
        var trial=ByteVerifier.Check(item.Source,profile,wiring,item.Keys);
        if(trial.Matched!=true)throw new Exception($"Byte trial {item.Name} {profile} / {trial.Difference} / {trial.Build.Error}");
        var actual=trial.Actual!;
        writes??=actual.Transcript;
        if(!writes.SequenceEqual(actual.Transcript))throw new Exception("Profile output mismatch");
        if(wiring==designs[0])
            Console.WriteLine($"BYTE_PROGRAM {item.Name} {profile} words={trial.Build.Program!.Words.Length} spills={trial.Build.Info!.Spills} retired={trial.Retired} writes={writes.Length} stop={actual.Stop}");
    }
}

// All comparison forms include equality and the boundaries around 0x80.
int comparisons=0;
foreach(string op in new[]{"==","!=","<",">","<=",">="})
foreach(int a in bytes)
foreach(int b in bytes)
{
    var r=ByteVerifier.Check($"a={a}\nb={b}\nif a {op} b {{out(1)}} else {{out(0)}}","learn",designs[0]);
    if(r.Matched!=true)throw new Exception($"Branch {a} {op} {b}");
    comparisons++;
}
Console.WriteLine($"BYTE_BRANCHES {comparisons}");

void Measure(string profile,int trial)
{
    const int rounds=128;
    int words=0;
    var sw=Stopwatch.StartNew();
    long baseline=GC.GetAllocatedBytesForCurrentThread();
    for(int i=0;i<rounds;i++)
    foreach(var item in programs)
        words+=ByteCompiler.Compile(item.Source,profile).Program!.Words.Length;
    long allocated=GC.GetAllocatedBytesForCurrentThread()-baseline;
    sw.Stop();
    if(trial>0)Console.WriteLine($"BYTE_RATE {profile} trial={trial} builds={rounds*programs.Length} words={words/rounds} allocated={allocated} us={sw.Elapsed.TotalMicroseconds:F0}");
}
for(int i=0;i<=3;i++)
{
    Measure(profiles[i%2],i);
    Measure(profiles[1-i%2],i);
}
