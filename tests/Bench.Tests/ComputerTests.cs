using Workshop.Core;
using Workshop.Core.Bench8;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public sealed class ComputerTests
{
    private Circuit circuit=Circuit.LabA();
    private Page Apply(params Command[] commands)
    {
        foreach(var command in commands)circuit=circuit.Apply(new(Change.Computer,"workspace",Cpu:command));
        return circuit.Computer!;
    }
    private Capture Inspect(int bit=4)=>Computer.Inspect(circuit.Computer!,bit);
    private static void Check(Capture trace)
    {
        Assert.Null(trace.Comparison.Mismatch);
        Assert.Equal(trace.Current.Registers,trace.Comparison.Expected);
        Assert.Equal(trace.Current.Retired,trace.Comparison.Checked);
    }

    [Fact]
    public void LabCShowsTheCarryAndClocksTheLatchOnlyOnOut()
    {
        Apply(new("clock"),new("cycle"));
        Assert.Equal(2,Inspect().Current.Edge);
        Assert.Equal(0x010f,Inspect().Current.Ir);
        Apply(new Command("step"));
        Assert.Equal(15,Inspect().Current.Registers.A);
        Apply(new Command("step"));
        var added=Inspect(3);
        Check(added);
        Assert.Equal(16,added.Current.Registers.A);
        Assert.Equal(0,added.Current.Registers.Leds);
        Assert.Equal(30,added.Current.Bus!.Adder.Carries);
        Assert.Contains(added.Current.Slice!.Gates,g=>g.Path=="ALU/B3/H2/Carry" && g.Value==1);
        Assert.Equal(1,Inspect(4).Current.Slice!.Cin);
        Apply(new("cycle"),new("clock"));
        var high=Inspect();
        Assert.True(high.Current.Bus!.WriteLed);
        Assert.Equal(1,high.Current.Latch!.Selected);
        Assert.Equal(0,high.Current.Latch.Q);
        Apply(new Command("clock"));
        Assert.Equal(1,Inspect().Current.Latch!.Q);
        Apply(new Command("run"));
        var done=Inspect();
        Assert.Equal("HALT",done.Stop);
        Assert.Equal(16,done.Current.Registers.Leds);
        Assert.Equal(new Transition(12,2,3,0,16),Assert.Single(done.Outputs));
        Apply(new Command("cursor",Edge:8));
        var before=Inspect();
        Assert.Equal(0,before.Cursor.Registers.Leds);
        Assert.Equal(16,before.Current.Registers.Leds);
        Assert.Equal("ADD",before.Cursor.Bus!.Select);
        Check(before);
    }

    [Fact]
    public void OpenWireFindsFirstMismatchAndSavedMachineReplays()
    {
        var good=Apply(new("run"),new("store",Slot:1));
        var opened=Apply(new("wire",Bit:4,Enabled:false),new("run"));
        Assert.NotEqual(good.Live.Board.Hardware.Hash,opened.Live.Board.Hardware.Hash);
        var bad=Inspect();
        Assert.Equal("DIVERGED",bad.Stop);
        Assert.Equal("A",bad.Comparison.Mismatch);
        Assert.Equal(2,bad.Current.Retired);
        Assert.Equal(0,bad.Current.Registers.A);
        Assert.Equal(16,bad.Comparison.Expected.A);
        Assert.Equal(1,bad.Current.Bus!.Adder.Generated>>4&1);
        Assert.Equal(0,bad.Current.Slice!.Cin);
        Assert.False(bad.Current.Slice.Connected);
        Apply(new("wire",Bit:4,Enabled:true),new("step",Count:4));
        Check(Inspect());
        Apply(new("example",Name:"Monitor"),new("keys",Text:"WA"),new("run"),new("recall",Slot:1));
        Assert.Equal(good.Live,circuit.Computer!.Live);
        Assert.Equal(16,Inspect().Current.Registers.Leds);
    }

    [Fact]
    public void BothHardwareDesignsAddEveryBytePairWithEachCarry()
    {
        foreach(var name in new[]{"Full","Direct"})
        {
            var hardware=Wiring.Bind(circuit,name);
            for(int a=0;a<256;a++)
            for(int b=0;b<256;b++)
            for(int seed=0;seed<=1;seed++)
            {
                var result=hardware.Add(a,b,seed);
                Assert.Equal(a+b+seed,result.Sum+(result.Carries&256));
            }
        }
    }

    [Fact]
    public void LearnerSuppliedAdderReallyDrivesTheMachine()
    {
        var bad=new LogicBlock("Broken",["A","B","K"],["S","C"],
            [new("X","Xor2",["A","B","S"]),new("Y","And",["B","K","C"])]);
        circuit=circuit.Apply(new(Change.DefineLogic,"Broken",Block:bad));
        Apply(new("adder",Name:"Broken"),new("run"));
        Assert.Equal("DIVERGED",Inspect().Stop);
        Assert.Equal(2,Inspect().Current.Slice!.Gates.Length);
        Assert.Throws<DomainError>(()=>Apply(new Command("adder",Name:"Counter")));
        Apply(new("adder",Name:"Full"),new("run"));
        Check(Inspect());
    }

    [Fact]
    public void MonitorWaitsForKeysAndMaintainsAddressableRam()
    {
        Apply(new("example",Name:"Monitor"),new("run"));
        Assert.Equal("WAIT_KEY",Inspect().Stop);
        Apply(new("keys",Text:"WA>WB<P"),new("run",Count:300));
        var done=Inspect();Check(done);
        Assert.Equal("WAIT_KEY",done.Stop);
        Assert.Equal(65,done.Current.Ram[0]);
        Assert.Equal(66,done.Current.Ram[1]);
        Assert.Equal(65,done.Current.Registers.Leds);
        Assert.StartsWith(">ABA",done.Current.Display);
        Assert.Equal(7,done.Current.Registers.Consumed);
        Apply(new Command("reset"));
        Assert.All(Inspect().Current.Ram,v=>Assert.Equal(0,v));
    }

    [Theory]
    [InlineData("AAAA","4+",16)]
    [InlineData("D","4-",0)]
    [InlineData("DRAAA","4",8)]
    public void LandingIsGuestCode(string keys,string display,int leds)
    {
        Apply(new("example",Name:"Landing"),new("keys",Text:keys),new("run",Count:250));
        var trace=Inspect();Check(trace);
        Assert.Equal("WAIT_KEY",trace.Stop);
        Assert.Equal(display,trace.Current.Display.Trim());
        Assert.Equal(leds,trace.Current.Registers.Leds);
    }

    [Theory]
    [InlineData(".WORD 0xFF00","ILLEGAL_OPCODE")]
    [InlineData(".WORD 0x0401","RESERVED_OPERAND")]
    [InlineData(".WORD 0x0302","INVALID_PORT")]
    [InlineData("JMP 64","FETCH_FAULT")]
    [InlineData("loop: JMP loop","TRACE_LIMIT")]
    public void InvalidOrNonterminatingProgramsStayBounded(string source,string reason)
    {
        Apply(new("build",Source:source),new("run",Count:4096));
        var trace=Inspect();Check(trace);
        Assert.Equal(reason,trace.Stop);
        Assert.True(trace.History.Length<=64);
    }

    [Fact]
    public void FailedBuildPreservesActiveBoardAndReportsSourceLine()
    {
        var working=Apply(new Command("step"));
        var failed=Apply(new Command("build",Source:"NOP\nLOADI 256"));
        Assert.Equal(working.Live,failed.Live);
        Assert.Equal(2,failed.Error!.Line);
        Assert.Equal("RANGE",failed.Error.Code);
        Assert.Throws<DomainError>(()=>Apply(new Command("store",Slot:1)));
        Assert.Throws<DomainError>(()=>Apply(new Command("keys",Text:new string('X',65))));
        Assert.Throws<DomainError>(()=>Apply(new Command("cursor",Edge:7)));
        Assert.Throws<DomainError>(()=>Apply(new Command("wire",Bit:0)));
        Assert.Equal("ROM_FULL",Assembler.Build(string.Concat(Enumerable.Repeat("NOP\n",257))).Error!.Code);
        Assert.Equal("LABEL",Assembler.Build("a: NOP\nA: HALT").Error!.Code);
        Assert.Equal("OPERAND",Assembler.Build("JMP missing").Error!.Code);
    }

    [Fact]
    public void ProjectPairsHardwareAndProgramMigratesRejectsTamperingAndUndoes()
    {
        var old=Session.New(new(Operation.Create)) with {Schema=8};
        Project saved=null!;
        var session=new Session(ProjectFile.Parse(Wire.Encode(old)),state=>saved=state);
        var edits=new Command[]{new("adder",Name:"Direct"),new("run"),new("store",Slot:2)}
            .Select(c=>new Edit(Change.Computer,"workspace",Cpu:c)).ToArray();
        var request=new Request(Operation.Apply,0,"first",edits,session.Id);
        Assert.True(session.Dispatch(request).Ok);
        Assert.Equal(10,saved.Schema);
        var reopened=new Session(ProjectFile.Parse(Wire.Encode(saved)));
        Assert.True(reopened.Dispatch(request).Ok);
        var page=reopened.Dispatch(new(Operation.Inspect)).Circuit!.Computer!;
        Assert.Equal("Direct",page.Slots.Single().Run.Board.Hardware.Adder.Name);
        Assert.Equal(16,Computer.Inspect(page).Current.Registers.Leds);
        var altered=saved with {Machine=saved.Machine! with {Hardware=saved.Machine.Hardware with {Open=4}}};
        Assert.Equal("COMPUTER_IMAGE_MISMATCH",Assert.Throws<DomainError>(()=>new Session(altered)).Code);
        Assert.Null(reopened.Dispatch(new(Operation.Undo,1,"undo",ProjectId:session.Id)).Circuit!.Computer);
    }
}
