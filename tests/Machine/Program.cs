using System.Diagnostics;
using Workshop.Core;
using Workshop.Core.Bench8;

var blank=Circuit.LabA();
var stock=Wiring.Bind(blank,"Full");
var direct=Wiring.Bind(blank,"Direct");

Circuit Install(Wiring hardware,Rom rom,string keys="")=>
    blank with {Computer=new(rom.Source,new(new(hardware,rom),Keys:keys),[])};

var step=new Command("step");
var seen=new HashSet<int>();
int retired=0,invalid=0;
for(int word=0;word<65536;word++)
{
    // An exhaustive first fetch, one input byte available, all other state reset.
    var rom=new Rom("",[(ushort)word],[1],"");
    var board=Computer.Apply(Install(stock,rom,"K"),step);
    var reference=Reference.Run(rom,"K",1);
    if(board.Live.Stop!=reference.Stop || board.Live.Edge/4!=reference.Retired)
        throw new Exception($"Control mismatch {word:X4}");
    if(reference.Retired==0)invalid++;
    else{retired++;seen.Add(word>>8);}
    var rebuilt=Assembler.Build(Assembler.Describe(word));
    if(rebuilt.Image?.Words[0]!=word)throw new Exception($"Disassembly mismatch {word:X4}");
}
if(seen.Count!=32)throw new Exception("Missing opcode");
Console.WriteLine($"BENCH8_DECODE words=65536 retired={retired} invalid={invalid} opcodes={seen.Count}");

var fixtures=new (string Name,string Source,string Keys)[]
{
    ("Carry",Programs.Get("Carry"),""),
    ("Monitor",Programs.Get("Monitor"),"WA>WB<P?C>PWZP"),
    ("Landing",Programs.Get("Landing"),"DRAAAA"),
    ("Scroll","again: IN 1\nOUT 1\nJMP again",string.Concat(Enumerable.Repeat("abcdef0123456789",8))),
    ("Subroutine","LOADI 255\nCALL plus\nOUT 0\nHALT\nplus: ADDI 1\nRET",""),
    ("Flags","LDXI 255\nINCX\nDECX\nTXA\nSHL\nSHR\nNOT\nORI 9\nANDI 250\nXORI 1\nTAX\nTXA\nSTORE 255\nADD 255\nSUB 255\nSUBI 254\nCMPI 0\nJNC stop\nJC stop\nNOP\nstop: HALT",""),
    ("Ram","loop: TXA\nSTOREX\nINCX\nTXA\nJNZ loop\nLOAD 255\nOUT 0\nHALT",""),
    ("Loop","loop: ADDI 17\nSTOREX\nLOADX\nOUT 0\nINCX\nJMP loop",""),
    ("BadPort",".WORD 0x0305",""),("BadJump","JMP 42",""),("EmptyInput","IN 1","")
};
var run=new Command("run",Count:Computer.MaxInstructions);
foreach(var entry in fixtures)
{
    var rom=Assembler.Build(entry.Source).Image??throw new Exception(entry.Name);
    var reference=Reference.Run(rom,entry.Keys,Computer.MaxInstructions);
    foreach(var wiring in new[]{stock,direct})
    {
        var page=Computer.Apply(Install(wiring,rom,entry.Keys),run);
        var trace=Computer.Inspect(page);
        var last=trace.Current;
        if(trace.Comparison.Mismatch!=null || trace.Stop!=reference.Stop || last.Registers!=reference.Registers ||
            last.Retired!=reference.Retired || last.Display!=reference.Display || !last.Ram.SequenceEqual(reference.Ram))
            throw new Exception($"Diverged {entry.Name} / {wiring.Adder.Name} at edge {last.Edge}");
    }
    Console.WriteLine($"BENCH8_PAIR {entry.Name} {reference.Retired} {reference.Stop} {rom.Hash}");
}

// Feasibility study for a byte expression whose only observable effect
// is OUT 0. Folding may change carry, so this is not a general optimizer.
int[] operands=[0,1,15,16,127,128,254,255];
foreach(int left in operands)
foreach(int right in operands)
{
    string[] variants=[
        $"LOADI {(left+right)&255}\nOUT 0\nHALT",
        $"LOADI {left}\nADDI {right}\nOUT 0\nHALT",
        $"LOADI {right}\nSTORE 255\nLOADI {left}\nADD 255\nOUT 0\nHALT"];
    int[] words=[3,4,6];
    for(int i=0;i<variants.Length;i++)
    {
        var rom=Assembler.Build(variants[i]).Image!;
        var trial=Computer.Apply(Install(stock,rom),run);
        var trace=Computer.Inspect(trial);
        if(trace.Comparison.Mismatch!=null || trace.Stop!="HALT" || trace.Current.Retired!=words[i] ||
           trace.Current.Registers.Leds!=((left+right)&255))throw new Exception($"Lowering {i}");
    }
}
Console.WriteLine("BENCH8_LOWERING pairs=64 programs=192 retired=3,4,6");

// Same image and retired count on both paths. The checked path includes
// the instruction oracle, full architectural comparisons and all four edges.
var loop=Assembler.Build(fixtures.Single(t=>t.Name=="Loop").Source).Image!;
var machine=Install(stock,loop);
const int repeats=64;
double Rate(bool verify)
{
    var timer=Stopwatch.StartNew();
    for(int i=0;i<repeats;i++)
    {
        if(verify)
        {
            if(Computer.Apply(machine,run).Live.Edge!=Computer.MaxEdges)throw new Exception("Early stop");
        }
        else if(Reference.Run(loop,"",Computer.MaxInstructions).Retired!=Computer.MaxInstructions)
            throw new Exception("Early reference stop");
    }
    return repeats*Computer.MaxInstructions/timer.Elapsed.TotalSeconds;
}
Rate(false);Rate(true);
for(int i=1;i<=3;i++)
{
    double fast=Rate(false),checkedRate=Rate(true);
    Console.WriteLine($"BENCH8_RATE trial={i} fast={fast:F0} checked={checkedRate:F0}");
}
