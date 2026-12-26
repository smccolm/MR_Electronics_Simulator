using Workshop.Firmware;
using Workshop.Projects;
using Workshop.Core;
using Xunit;
using Debugger=Workshop.Firmware.Debugger;

namespace Workshop.Tests;

public sealed class FirmwareTests
{
    [Fact]
    public void CompileAllLessonsInARestrictedStore()
    {
        foreach(var name in Lessons.Names)
        {
            var source=Lessons.Example(name);
            var result=Assembler.Build(source);
            Assert.True(result.Image!=null,result.Error?.ToString());
            Assert.Equal("a78203fb4310e6dee418057e1cf3febdb4d634fad1e78f1faf3b7da48edb71ec",result.Tool.WorkerHash);
            Assert.Equal(result.Image.Hash,Assembler.Build(source).Image!.Hash);
            Assert.Equal(result.Image.Code.Length/4,result.Image.Map.Length);
        }
        var bad=Assembler.Build(new("call missing"));
        Assert.Equal("ASM07",bad.Error!.Code);
        Assert.Equal(new Location("io.s",2,4),Assembler.Build(new("nop","nop\n   badop    x1")).Error!.At);
        Assert.Equal(new Location("main.s",1,1),Assembler.Build(new("badop lui x5,0x10012")).Error!.At);
        Assert.Equal("io.s",Assembler.Build(new("nop",".include bad")).Error!.At.File);
        Assert.Throws<FirmwareError>(()=>Assembler.Build(new(new string('a',20000))));
    }
    private static ProgramPage Load(string name)=>Debugger.Apply(ProgramPage.New(),new("build",Lessons.Example(name)));

    [Fact]
    public void StepFromSourceToEdgeAndBackToInstruction()
    {
        var page=Load("Blink");
        page=Debugger.Apply(page,new("break",File:"main.s",Line:6));
        page=Debugger.Apply(page,new("run"));
        var before=Debugger.Inspect(page);
        Assert.Equal("BREAKPOINT",before.Stop);
        Assert.Equal(3,before.Current.Tick);
        Assert.Equal(1,before.Current.Pins.Led);
        page=Debugger.Apply(page,new("step"));
        var edge=Debugger.Inspect(page).Events.Single(e=>e.Signal=="GPIO19" && e.Value==1);
        Assert.Equal(4,edge.Tick);Assert.Equal(4000,edge.Ns);
        Assert.Equal(before.Current.Pc,edge.Pc);
        Assert.Equal(6,edge.Source!.Line);
        Assert.Equal("sw",before.Listing.Single(i=>i.Pc==edge.Pc).Mnemonic);
        page=Debugger.Apply(page,new("break",Address:Assembler.Flash+20));
        page=Debugger.Apply(page,new("run"));
        Assert.Equal("BREAKPOINT",page.Control.Stop);
        var then=Debugger.Inspect(Debugger.Apply(page,new("cursor",Tick:3)));
        Assert.Equal(3,then.Cursor.Tick);
        Assert.Equal(0,then.Cursor.Pins.Gpio19);
        Assert.Equal(1,then.Current.Pins.Gpio19);
        Assert.Equal(19,then.Current.Tick);
        Assert.Equal(Assembler.Flash+20,then.Current.Pc);
        Assert.Equal(0u,then.Current.X[0]);
        var trace=Debugger.Inspect(Debugger.Apply(Load("Blink"),new("run",Count:100)));
        Assert.Equal(new[]{3,4,20,37,53,70,86},trace.Events.Where(e=>e.Signal=="GPIO19").Select(e=>e.Tick));
    }

    [Fact]
    public void ExternalButtonAndLogicDriveRealInputs()
    {
        var c=Circuit.LabA().Apply(new(Change.DefineLogic,"Together",Text:"A & B"));
        void Send(Command q)=>c=c.Apply(new(Change.Firmware,"workspace",Program:q));
        Send(new("build",Lessons.Example("Button")));
        Send(new("bind",Name:"Together"));
        Send(new("button",Tick:14,Enabled:true));
        Send(new("run",Count:32));
        var trace=Debugger.Inspect(c.Firmware!);
        Assert.Equal("0001",c.Firmware!.Control.Truth);
        Assert.Contains(trace.Events,e=>e.Signal=="GPIO2" && e.Tick==14 && e.Pc==null);
        Assert.Contains(trace.Events,e=>e.Signal=="GPIO3" && e.Tick==14 && e.Value==1);
        Assert.Equal(1,trace.Current.Pins.Led);
        Assert.Equal(4u,trace.Current.Registers.Inputs);
        Assert.Equal(4u,trace.Current.X[8]);
        Assert.Throws<DomainError>(()=>Send(new("bind",Name:"Counter")));
    }

    [Fact]
    public void InterruptSavesPcAndReturnsAndSerialLoopsIntoDtim()
    {
        var result=Debugger.Inspect(Debugger.Apply(Load("Timer"),new("run",Count:128)));
        Assert.Equal(0x80000007u,result.Current.X[10]);
        Assert.Equal(result.Current.Pc,result.Current.Registers.Mepc);
        Assert.Equal(1,result.Current.Pins.Gpio19);
        Assert.Equal(0,result.Current.Pins.Irq);
        Assert.Contains(result.Events,e=>e.Signal=="IRQ7" && e.Value==1 && e.Tick==62);
        Assert.Contains(result.Events,e=>e.Signal=="GPIO19" && e.Source!.File=="io.s");
        var serial=Load("Serial");
        var shot=Debugger.Inspect(Debugger.Apply(serial,new("run")));
        Assert.Equal("A",shot.Current.Serial);
        Assert.Equal(65,shot.Current.Memory[0]);
        serial=Debugger.Apply(serial,new("loopback",Enabled:false));
        serial=Debugger.Apply(serial,new("rx",Tick:12,Text:"r"));
        var manual=Debugger.Inspect(Debugger.Apply(serial,new("run")));
        Assert.Equal(114,manual.Current.Memory[0]);
        Assert.Equal("A",manual.Current.Serial);
        Assert.Throws<FirmwareError>(()=>Debugger.Inspect(serial,0x80004000));
    }

    [Fact]
    public void FailureKeepsKnownGoodImageAndResetIsReproducible()
    {
        var source=Lessons.Example("Blink") with {Profile="fast"};
        var p=Debugger.Apply(ProgramPage.New(),new("build",source));
        var running=Debugger.Apply(p,new("run",Count:50));
        var failed=Debugger.Apply(running,new("build",new("invalid x5")));
        Assert.NotNull(failed.Failed);Assert.Equal(running.ActiveHash,failed.ActiveHash);
        Assert.Equal(6250,Debugger.Inspect(failed).Current.Ns);
        Assert.True(failed.Dirty);
        var reset=Debugger.Apply(failed,new("reset"));
        Assert.Equal(Wire.Encode(Debugger.Inspect(running)),Wire.Encode(Debugger.Inspect(Debugger.Apply(reset,new("run",Count:50)))));
        var step=Debugger.Apply(failed,new("step"));
        Assert.Equal(51,step.Control.Tick);
        Assert.Throws<FirmwareError>(()=>Debugger.Apply(failed,new("break",Address:Assembler.Flash+1)));
        Assert.Throws<FirmwareError>(()=>Debugger.Apply(failed,new("cursor",Tick:51)));
        Assert.Throws<FirmwareError>(()=>Debugger.Apply(failed,new("run",Count:8193)));
    }

    [Theory]
    [InlineData("lw x1, 0(x0)","UNMAPPED_READ")]
    [InlineData("sw x1, 3(x0)","MISALIGNED_DATA")]
    [InlineData("jalr x0, 0(x0)","FETCH_FAULT")]
    [InlineData("ebreak","EBREAK")]
    public void BadAccessHaltsOnlyTheGuest(string code,string expected)
    {
        var p=Debugger.Apply(ProgramPage.New(),new("build",new(code)));
        Assert.Equal(expected,Debugger.Apply(p,new("run")).Control.Stop);
    }

    [Fact]
    public void ShiftSignAndMemoryBoundariesAgreeWithRv32()
    {
        var source=new SourceFiles("""
            li x1, -8
            srai x2, x1, 2
            srli x3, x1, 2
            sra x4, x1, x3
            li x5, 0x80003fff
            sb x1, 0(x5)
            lb x6, 0(x5)
            lbu x7, 0(x5)
            addi zero, zero, 1
            ebreak
            """);
        var page=Debugger.Apply(ProgramPage.New(),new("build",source));
        page=Debugger.Apply(page,new("run"));
        var trace=Debugger.Inspect(page,0x80003fff,1);
        var x=trace.Current.X;
        Assert.Equal(0xfffffffeu,x[2]);
        Assert.Equal(0x3ffffffeu,x[3]);
        Assert.Equal(uint.MaxValue,x[4]);
        Assert.Equal(0xfffffff8u,x[6]);
        Assert.Equal(248u,x[7]);
        Assert.Equal(0u,x[0]);
        Assert.Equal(248,trace.Current.Memory[0]);
        Assert.Equal("srai",trace.Listing[2].Mnemonic);
        Assert.Equal("ASM06",Assembler.Build(new("srai x1,x2,32")).Error!.Code);
    }

    [Fact]
    public void BadOrOversizedAssemblyNeverReachesAHostTool()
    {
        foreach(string source in new[]{"foo: nop\nfoo: nop","li x1,4294967296","csrw bad, x1",
            ".include bad","addi x32,x1,0","lw x2,0(x1) trailing",new string('a',512),"nop\0"})
        {
            var report=Assembler.Build(new(source));
            Assert.NotNull(report.Error);Assert.Null(report.Image);
        }
        var full=Assembler.Build(new(string.Concat(Enumerable.Repeat("nop\n",1025))));
        Assert.Equal("ASM08",full.Error!.Code);
    }

    [Fact]
    public void ExpensiveSymbolLookupExhaustsOnlyThisBuildsFuel()
    {
        // Valid, bounded input. All targets share a long prefix and resolve last.
        string prefix=new('a',35);
        string source=string.Concat(Enumerable.Range(0,192).Select(n=>$"{prefix}{n:D3}:\n"))
            +string.Concat(Enumerable.Repeat($"j {prefix}191\n",180));
        var blink=Load("Blink");
        var failed=Debugger.Apply(blink,new("build",new(source)));
        Assert.Equal("WORKER_LIMIT",failed.Failed!.Error!.Code);
        Assert.Same(blink.Active,failed.Active);
        Assert.Equal(blink.ActiveHash,Load("Blink").ActiveHash);
    }

    [Fact]
    public void MigrateAndRejectAlteredPublishedImage()
    {
        var old=Session.New(new(Operation.Create)) with {Schema=7};
        Project stored=null!;
        var session=new Session(ProjectFile.Parse(Wire.Encode(old)),data=>stored=data);
        var edits=new Edit[]{new(Change.Firmware,"workspace",Program:new("build")),
            new(Change.Firmware,"workspace",Program:new("run",Count:20))};
        var q=new Request(Operation.Apply,0,"build1",edits,session.Id);
        var reply=session.Dispatch(q);
        Assert.True(reply.Ok);
        Assert.Equal(10,stored.Schema);
        Assert.Equal(reply.Circuit!.Firmware!.ActiveHash,stored.ActiveImage!.Hash);
        var reopened=new Session(ProjectFile.Parse(Wire.Encode(stored)));
        Assert.True(reopened.Dispatch(q).Ok);
        Assert.Equal(20,reopened.Dispatch(new(Operation.Inspect)).Circuit!.Firmware!.Control.Tick);
        Assert.Equal("REVISION_CONFLICT",reopened.Dispatch(q with {RequestId="late"}).Code);
        var altered=stored with {ActiveImage=stored.ActiveImage with {Hash="changed"}};
        Assert.Equal("FIRMWARE_IMAGE_MISMATCH",Assert.Throws<DomainError>(()=>new Session(altered)).Code);
        Assert.Null(reopened.Dispatch(new(Operation.Undo,1,"undo",ProjectId:session.Id)).Circuit!.Firmware);
    }
}
