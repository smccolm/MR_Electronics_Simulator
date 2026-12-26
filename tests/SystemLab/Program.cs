using Workshop.Core;
using Workshop.Core.Bench8;

static void Require(bool ok,string what)
{
    if(!ok)throw new Exception(what);
}

static Capture Trial(string name,string code,string keys,bool system,string stop="HALT")
{
    var build=Assembler.Build(code,system);
    var rom=build.Image??throw new Exception(build.Error!.Detail);
    Capture? result=null;
    foreach(string design in new[]{"Full","Direct"})
    {
        var lab=Circuit.LabA();
        var board=new Workshop.Core.Bench8.Blueprint(Wiring.Bind(lab,design),rom);
        var page=new Page(code,new(board,Keys:keys),[]);
        var ran=Computer.Apply(lab with {Computer=page},new("run",Count:Computer.MaxInstructions));
        var cap=Computer.Inspect(ran);
        var fast=Reference.Run(rom,keys,Computer.MaxInstructions);
        Require(cap.Stop==stop && fast.Stop==stop && cap.Comparison.Mismatch==null &&
            cap.Current.Registers==fast.Registers && cap.Current.Ram.SequenceEqual(fast.Ram) &&
            cap.Current.Display==fast.Display && cap.Comparison.Checked==fast.Retired,name+" "+design);
        result=cap;
    }
    Console.WriteLine($"OS_TRIAL {name} words={rom.Words.Length} retired={result!.Current.Retired} cycles={result.Current.Retired*2} edges={result.Current.Edge} stop={stop}");
    return result;
}

// S1 uses the same service entry words as the later linked kernel.
var leaf=string.Join('\n',BenchOs.LeafTable,BenchOs.LeafCode,"""
    boot: LOADI 90
    STORE 0
    CALL 3
    prompt: LOADI 62
    CALL 2
    CALL 1
    CMPI 69
    JNZ prompt
    CALL 1
    STORE 224
    CALL 4
    CALL 2
    JMP 5
    """);
var simple=Trial("Leaf",leaf,"EAEBEC",false,"WAIT_KEY");
Require(simple.Current.Display.Trim()==">A>B>C>" && simple.Current.Ram[0]==90 && simple.Current.Ram[224]==67 &&
    simple.Current.Registers.Leds==67,"Leaf prompt or RAM");

// S2. X is the next free return slot. The original ISA cannot read LINK or
// jump indirectly. A bounded dispatcher compares the two return labels.
const string software="""
    LDXI 224
    TXA
    CMPI 232
    JZ full
    LOADI finished
    STOREX
    INCX
    JMP outer
    finished: HALT
    outer: TXA
    CMPI 232
    JZ full
    LOADI resume
    STOREX
    INCX
    JMP inner
    resume: LOADI 66
    OUT 1
    JMP pop
    inner: LOADI 65
    OUT 1
    pop: TXA
    CMPI 224
    JZ empty
    DECX
    LOADX
    CMPI resume
    JZ resume
    CMPI finished
    JZ finished
    empty: LOADI 2
    JMP fault
    full: LOADI 1
    fault: STORE 239
    HALT
    """;
const string hardware="""
    CALL outer
    HALT
    outer: CALL inner
    LOADI 66
    OUT 1
    RET
    inner: LOADI 65
    OUT 1
    RET
    """;
var soft=Trial("Software",software,"",false);
var hard=Trial("Hardware",hardware,"",true);
Require(soft.Current.Display.Trim()=="AB" && soft.Current.Display==hard.Current.Display &&
    soft.Current.Registers.X==224 && hard.Current.Registers.Sp==0,"Return path");
Require(Trial("SoftwareFull",software.Replace("LDXI 224","LDXI 232"),"",false).Current.Ram[239]==1,"Full sentinel");
Require(Trial("SoftwareEmpty","LDXI 224\nJMP pop\n"+software,"",false).Current.Ram[239]==2,"Empty sentinel");
Trial("HardwareFull","CALL 0","",true,"STACK_OVERFLOW");
Trial("HardwareEmpty","RET","",true,"STACK_UNDERFLOW");
Trial("Blocking","IN 1\nHALT","",true,"WAIT_KEY");
const string poll="IN 2\nJZ end\nIN 1\nend: HALT";
Require(Trial("PollEmpty",poll,"",true).Current.Registers.A==0,"Empty status");
Require(Trial("PollReady",poll,"A",true).Current.Registers.A==65,"Ready status");

// S3. The same sequence of prompt requests exercises both CPU designs.
foreach(string adder in new[]{"Full","Direct"})
{
    var lab=Circuit.LabA();
    foreach(var command in new Command[]{new("adder",Name:adder),new("boot"),
        new("launch",Name:"Monitor",Text:"WZPQ"),new("launch",Name:"Echo",Text:"A"),
        new("launch",Name:"Byte"),new("launch",Name:"Landing",Text:"AAAA")})
    {
        var page=Computer.Apply(lab,command);
        lab=lab with {Computer=page};
        if(command.Action=="adder")continue;
        var cap=Computer.Inspect(page);
        Require(cap.System!.Prompt && cap.Comparison.Mismatch==null && cap.Current.Retired==cap.Comparison.Checked,
            command.Action);
        Console.WriteLine($"OS_RUN {adder} {command.Name??"boot"} edge={cap.Current.Edge} retired={cap.Current.Retired} events={cap.System.EventCount} leds={cap.Current.Registers.Leds}");
    }
    Require(Computer.Inspect(lab.Computer!).Current.Display.StartsWith("4+",StringComparison.Ordinal),"Dock");
}
var link=BenchOs.Link();
var os=link.Image!;
var image=link.Program!;
Console.WriteLine($"OS_IMAGE resident={os.ClientStart} client={os.Client.Map.Length} total={image.Words.Length} free={256-image.Words.Length} hash={image.Hash}");
var listing=image.Source.Split('\n');
for(int i=0;i<image.Words.Length;i++)
    listing[image.Lines[i]-1]=$"{listing[image.Lines[i]-1],-24} ; {i:X2}  {image.Words[i]:X4}";
var annotated=string.Join('\n',listing)+"\n";
Require(Assembler.Build(annotated,true).Image?.Hash==image.Hash,"Listing");
if(args.Length==2)
{
    Require(File.ReadAllText(args[0]).ReplaceLineEndings("\n")==annotated,"Published listing is stale");
    Require(File.ReadAllText(args[1]).ReplaceLineEndings("\n")==leaf+"\n","Leaf listing is stale");
}
else foreach(string line in listing)Console.WriteLine("OS_WORD "+line);
