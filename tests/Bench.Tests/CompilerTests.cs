using Workshop.Core;
using Workshop.Core.Bench8;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public sealed class CompilerTests
{
    private Circuit lab=Circuit.LabA();
    private Page EditCpu(params Command[] commands)
    {
        foreach(var command in commands)lab=lab.Apply(new(Change.Computer,"workspace",Cpu:command));
        return lab.Computer!;
    }

    [Fact]
    public void CarryMapLocatesTheOperatorAndTheGate()
    {
        var page=EditCpu(new("compile",Source:"out(15 + 1)"),new("seek",Line:1,Column:8));
        var board=page.Live.Board;
        Assert.Equal(new ushort[]{0x010f,0x0201,0x0300,0x0400},board.Program.Words);
        Assert.Equal(1,board.Compiled!.Resolve(1,8));
        Assert.Equal(1,board.Compiled.Resolve(1,10));
        Assert.Equal(2,board.Compiled.Resolve(1,1));
        Assert.Equal("add",board.Compiled.Map[1].Role);
        var cpu=Computer.Inspect(page,3,4);
        Assert.Equal(8,cpu.Current.Edge);
        Assert.Equal(16,cpu.Current.Registers.A);
        Assert.Equal(1,cpu.Current.Slice!.Cout);
        Assert.Equal(1,Computer.Inspect(page).Current.Slice!.Cin);
        Assert.Contains(cpu.Current.Slice.Gates,g=>g.Path=="ALU/B3/H2/Carry" && g.Levels=="11");
        Assert.Equal(0,cpu.Current.Latch!.Q);
        page=EditCpu(new("run"),new("seek",Line:1,Column:8));
        Assert.Equal(16,page.Live.Edge);
        Assert.Equal(8,page.Live.Cursor);
        Assert.Equal(12,Computer.Inspect(page).Outputs.Single().Edge);
        Assert.Equal("HALT",page.Live.Stop);
    }

    [Fact]
    public void FoldingPreservesOriginsWithoutClaimingAnAddition()
    {
        var info=ByteCompiler.Compile("out(1 + (2 - 4))","compact");
        Assert.Equal(new ushort[]{0x01ff,0x0300,0x0400},info.Program!.Words);
        Assert.Equal("folded",info.Info!.Map[0].Role);
        foreach(int col in new[]{5,7,10,12,14})Assert.Equal(0,info.Info.Resolve(1,col));
        Assert.Equal(3,info.Info.Map.Length);
    }

    [Theory]
    [InlineData("learn")]
    [InlineData("compact")]
    public void CompareEveryOutputAndKeyboardReadIncludingOrderedSpills(string profile)
    {
        var hw=Wiring.Bind(lab,"Full");
        var result=ByteVerifier.Check("x = key() - (key() + 1)\nout(x)\nprint(x)\nout(x)\nout(0 - x)",profile,hw,"CB");
        Assert.True(result.Matched);
        Assert.Equal(2,result.Expected!.Consumed);
        Assert.Equal(0,result.Actual!.Variables["x"]);
        Assert.Equal(new PortWrite[]{new(0,0),new(1,0),new(0,0),new(0,0)},result.Actual.Transcript);
        Assert.Equal(2,result.Build.Info!.Spills);
        Assert.Equal(0,result.Build.Info.Variables["x"]);
        Assert.Contains("STORE 0xC0",result.Build.Program!.Source);
        var wait=ByteVerifier.Check("n = 3\nout(n + key())",profile,hw);
        Assert.True(wait.Matched);
        Assert.Equal("WAIT_KEY",wait.Actual!.Stop);
        Assert.Empty(wait.Actual.Transcript);
        var loop=ByteVerifier.Check("while 1 { out(0) }",profile,hw);
        Assert.Null(loop.Matched);
        Assert.Equal("LIMIT",loop.Difference);
    }

    [Theory]
    [InlineData("==",0)]
    [InlineData("!=",1)]
    [InlineData("<",1)]
    [InlineData(">",0)]
    [InlineData(">=",0)]
    [InlineData("<=",1)]
    public void UnsignedConditionsAndDefiniteAssignment(string comparison,int expected)
    {
        string program="a=255\nif 1 "+comparison+" a { b=1 } else { b=0 }\nout(b)";
        var result=ByteVerifier.Check(program,"learn",Wiring.Bind(lab,"Direct"));
        Assert.True(result.Matched);
        Assert.Equal(expected,Assert.Single(result.Actual!.Transcript).Value);
    }

    [Theory]
    [InlineData("out(256)","BYTE_RANGE",1,5)]
    [InlineData("out(0x100)","BYTE_RANGE",1,5)]
    [InlineData("x = 1\nprint(y)","UNKNOWN_VARIABLE",2,7)]
    [InlineData("if 0 { t=1 }\nout(t)","UNKNOWN_VARIABLE",2,5)]
    [InlineData("while 1 { b = 0 }\nout(b)","UNKNOWN_VARIABLE",2,5)]
    [InlineData("out(1 + )","EXPRESSION",1,9)]
    [InlineData("n = n + 1","UNKNOWN_VARIABLE",1,5)]
    [InlineData("a=1 b=2","SEPARATOR",1,5)]
    [InlineData("out(1 * 2)","TOKEN",1,7)]
    [InlineData("out(1)\n}","BRACE",2,1)]
    public void DiagnosticsHaveOriginalCoordinates(string text,string code,int line,int column)
    {
        var bad=ByteCompiler.Compile(text);
        Assert.Equal(code,bad.Error!.Code);
        Assert.Equal(line,bad.Error.Line);Assert.Equal(column,bad.Error.Column);
        Assert.Null(bad.Program);
    }

    [Fact]
    public void BudgetsAreCheckedBeforeTheRunningProgramIsTouched()
    {
        var before=EditCpu(new("example",Name:"Counter",Language:"byte"),new("run"),new("store",Slot:3));
        var bad=EditCpu(new Command("compile",Source:string.Join('\n',Enumerable.Repeat("out(1)",128))));
        Assert.Equal("ROM_FULL",bad.Error!.Code);
        Assert.Equal(128,bad.Error.Line);
        Assert.Same(before.Live,bad.Live);
        Assert.Throws<DomainError>(()=>EditCpu(new Command("store",Slot:3)));
        var ram=ByteCompiler.Compile(string.Join('\n',Enumerable.Range(0,193).Select(i=>$"v{i}=0")));
        Assert.Equal("RAM_FULL",ram.Error!.Code);Assert.Equal(193,ram.Error.Line);
        var nested=Enumerable.Range(0,32).Aggregate("key()",(s,_)=>"1 - ("+s+")");
        Assert.Equal("SPILL_FULL",ByteCompiler.Compile("out("+nested+")").Error!.Code);
        Assert.Equal("SOURCE_LIMIT",ByteCompiler.Compile(new string('a',8193)).Error!.Code);
        Assert.Equal("TOKEN_LIMIT",ByteCompiler.Compile(new string(';',2049)).Error!.Code);
        Assert.Equal("DEPTH",ByteCompiler.Compile("out("+new string('(',33)+"1"+new string(')',33)+")").Error!.Code);
        var restored=EditCpu(new("example",Name:"Monitor"),new("recall",Slot:3));
        Assert.Equal(before.Source,restored.Source);Assert.Equal("byte",restored.Language);
        Assert.False(restored.Dirty);
        Assert.Equal("01234567",Computer.Inspect(restored).Current.Display.Trim());
    }

    [Fact]
    public void RepeatedSeekFindsTheNextIterationAndFaultsRemainObservable()
    {
        var first=EditCpu(new("example",Name:"Counter",Language:"byte"),new("seek",Line:5,Column:11));
        var second=EditCpu(new Command("seek",Line:5,Column:11));
        Assert.True(second.Live.Edge>first.Live.Edge);
        Assert.Equal(2,Computer.Inspect(second).Current.Registers.A);
        var cut=Wiring.Bind(lab,"Full").Connect(4,false);
        var failed=ByteVerifier.Check("out(15+1)","learn",cut);
        Assert.False(failed.Matched);Assert.Equal("HARDWARE",failed.Difference);
        var folded=ByteVerifier.Check("out(15+1)","compact",cut);
        Assert.True(folded.Matched);
        Assert.Equal(16,Assert.Single(folded.Actual!.Transcript).Value);
    }

    [Fact]
    public void AFullRomIncludesTheFinalHaltAndEveryWordHasAnOrigin()
    {
        string source="out(1+1)\n"+string.Join('\n',Enumerable.Repeat("out(1)",126));
        var checkedProgram=ByteVerifier.Check(source,"learn",Wiring.Bind(lab,"Full"));
        Assert.True(checkedProgram.Matched);
        Assert.Equal(256,checkedProgram.Retired);
        var map=checkedProgram.Build.Info!.Map;
        Assert.Equal(Enumerable.Range(0,256),map.Select(item=>item.Address));
        Assert.Equal("halt",map[^1].Role);
        Assert.Equal(127,checkedProgram.Actual!.Transcript.Length);
    }

    [Theory]
    [InlineData("learn")]
    [InlineData("compact")]
    public void FollowTheGuideWithBothInputOrdersAndNestedComparisons(string profile)
    {
        var hw=Wiring.Bind(lab,"Full");
        const string source="a=key()\r\nb=key()\r\nif a < b { gap=b-a } else { gap=a-b }\r\nout(gap)";
        foreach(string keys in new[]{"AD","DA"})
        {
            var check=ByteVerifier.Check(source,profile,hw,keys);
            Assert.True(check.Matched);
            Assert.Equal(3,Assert.Single(check.Actual!.Transcript).Value);
        }
        const string program="if key() >= (key() + key()) { print(65) } else { print(66) }";
        foreach(var (keys,value) in new[]{("z00",65),("A00",66)})
        {
            var check=ByteVerifier.Check(program,profile,hw,keys);
            Assert.True(check.Matched);
            Assert.Equal(new PortWrite(1,value),Assert.Single(check.Actual!.Transcript));
        }
    }

    [Fact]
    public void MigrateAssemblyAndVerifyToolchainAndSourceOnReplay()
    {
        Project stored=null!;
        var assembly=new Session(Session.New(new(Operation.Create)),p=>stored=p);
        var save=new Edit(Change.Computer,"workspace",Cpu:new("store",Slot:1));
        Assert.True(assembly.Dispatch(new(Operation.Apply,0,"asm",[save],assembly.Id)).Ok);
        var old=Wire.Encode(stored with {Schema=9});
        var session=new Session(ProjectFile.Parse(old),p=>stored=p);
        var prior=session.Dispatch(new(Operation.Inspect)).Circuit!.Computer!;
        Assert.Equal("asm",prior.Language);
        Assert.Null(prior.Live.Board.Compiled);
        var edit=new Edit(Change.Computer,"workspace",Cpu:new("compile",Source:"x=1\nout(x+1)",Profile:"compact"));
        Assert.True(session.Dispatch(new(Operation.Apply,1,"test",[edit],session.Id)).Ok);
        Assert.Equal(11,stored.Schema);
        var reopened=new Session(ProjectFile.Parse(Wire.Encode(stored)));
        var migrated=reopened.Dispatch(new(Operation.Inspect)).Circuit!.Computer!;
        Assert.Null(Assert.Single(migrated.Slots).Run.Board.Compiled);
        var board=migrated.Live.Board;
        Assert.Equal(ByteCompiler.Version,board.Compiled!.Version);
        var altered=stored with {Machine=board with {Compiled=board.Compiled with {Source="out(2)"}}};
        Assert.Equal("COMPUTER_IMAGE_MISMATCH",Assert.Throws<DomainError>(()=>new Session(altered)).Code);
    }
}
