using Workshop.Core;
using Workshop.Core.Bench8;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public sealed class SystemTests
{
    private Circuit lab=Circuit.LabA();
    private Page Apply(string action,string? name=null,string? text=null,string? source=null,int? slot=null,int? count=null)
    {
        lab=lab.Apply(new(Change.Computer,"workspace",Cpu:new(action,Source:source,Name:name,Text:text,Slot:slot,Count:count)));
        return lab.Computer!;
    }

    private static Capture Verify(Page page,bool prompt=true)
    {
        var run=page.Live;
        var cap=Computer.Inspect(page);
        var fast=Reference.Run(run.Board.Program,run.Keys,Computer.MaxInstructions,run.Arrivals);
        Assert.Equal(prompt,cap.System!.Prompt);
        Assert.Equal(fast.Registers,cap.Current.Registers);
        Assert.Equal(fast.Ram,cap.Current.Ram);
        Assert.Equal(fast.Display,cap.Current.Display);
        Assert.Equal(fast.Stop,run.Stop);
        Assert.Null(cap.Comparison.Mismatch);
        Assert.Equal(fast.Retired,cap.Comparison.Checked);
        return cap;
    }

    [Theory]
    [InlineData("Full")]
    [InlineData("Direct")]
    public void GuestPromptUsesSharedServicesAndResumesOnAnEmptyQueue(string adder)
    {
        Apply("adder",adder);
        var boot=Verify(Apply("boot"));
        Assert.StartsWith("B8/OS",boot.Current.Display);
        Assert.Equal(0,boot.Current.Ram[0xe1]);
        var monitor=Verify(Apply("launch","Monitor","WA>WB<PQ"));
        Assert.Equal(65,monitor.Current.Ram[0]);
        Assert.Equal(66,monitor.Current.Ram[1]);
        var waiting=Verify(Apply("launch","Echo"),false);
        Assert.Equal("Echo",waiting.System!.Program);
        Assert.Equal("OS_BUSY",Assert.Throws<DomainError>(()=>Apply("launch","Byte")).Code);
        Apply("keys",text:"Z");
        var echo=Verify(Apply("run"));
        Assert.Equal(90,echo.Current.Ram[0xe0]);
        Assert.Equal(90,echo.Current.Registers.Leds);
        Assert.Equal(0,echo.Current.Ram[0xe1]);
        Assert.Contains(echo.System!.Events,e=>e.Name=="Put" && e.Kind=="call" && e.Depth==2 && e.A==90);
        var replay=Verify(Apply("launch","Echo","X"));
        Assert.Equal(65,replay.Current.Ram[0]);
        Assert.Equal(66,replay.Current.Ram[1]);
        Assert.Equal(88,replay.Current.Ram[0xe0]);
        var dock=Verify(Apply("launch","Landing","AAAA"));
        Assert.StartsWith("4+",dock.Current.Display);
        Assert.Equal(16,dock.Current.Registers.Leds);
        var lost=Verify(Apply("launch","Landing","D"));
        Assert.StartsWith("4-",lost.Current.Display);
        Assert.Equal(0,lost.Current.Registers.Leds);
        var client=Verify(Apply("launch","Byte"));
        Assert.Contains("01234567",client.Current.Display);
        Assert.Equal(8,client.Current.Ram[0]);
        Assert.Equal(7,client.Current.Registers.Leds);
        Assert.Contains(client.System!.Events,e=>e.Kind=="exit" && e.Depth==0);
    }

    [Theory]
    [InlineData("Overflow","STACK_OVERFLOW",8)]
    [InlineData("Underflow","STACK_UNDERFLOW",0)]
    public void FaultsArePreciseAndSuspendedWorkIsRecoverable(string name,string stop,int sp)
    {
        Apply("compile",source:"out(15+1)");
        Apply("run");Apply("store",slot:1);
        var old=Apply("compile",source:"out(300)");
        Assert.Equal("BYTE_RANGE",Assert.Throws<DomainError>(()=>Apply("boot")).Code);
        Apply("boot",source:"out(1)");
        var fault=Verify(Apply("launch",name),false);
        Assert.Equal(stop,fault.Stop);
        Assert.Equal(sp,fault.Current.Registers.Sp);
        Assert.Equal(2,fault.Current.Edge%4);
        Assert.Equal(sp,fault.Current.ReturnStack!.Length);
        Verify(Apply("reboot"));
        var restored=Apply("recover");
        Assert.Equal(old,restored);
        Assert.Null(restored.Live.Board.Program.Revision);
    }

    [Fact]
    public void LinkerRelocatesClientAndMapsDeviceWordsWithoutMovingByteVariables()
    {
        const string source="v=key()\nwhile v!=10 { print(v)\nout(v)\nv=key() }";
        var page=Apply("boot",source:source);
        var image=page.Live.Board.Os!;
        Assert.Equal(2,page.Live.Board.Program.Revision);
        Assert.Equal(0,image.Client.Variables["v"]);
        Assert.Equal(0x1b01,page.Live.Board.Program.Words[image.ClientStart]);
        Assert.Equal(image.ClientStart,image.Client.Resolve(1,3));
        Assert.Equal(0x0d05,page.Live.Board.Program.Words[^1]);
        var ran=Verify(Apply("launch","Byte","XY\n"));
        Assert.Equal(89,ran.Current.Registers.Leds);
        Assert.Contains("XY",ran.Current.Display);
        Assert.Equal(10,ran.Current.Ram[0]);
        Assert.Equal("OS_ACTIVE",Assert.Throws<DomainError>(()=>Apply("build")).Code);
        var overflow=BenchOs.Link(string.Join('\n',Enumerable.Repeat("out(1)",100)));
        Assert.Equal("OS_ROM_FULL",overflow.Error!.Code);
        Assert.Null(overflow.Program);
        var polling=Verify(Apply("launch","Echo","ZEA"));
        Assert.Equal(65,polling.Current.Ram[0xe0]);
        Assert.Contains(polling.History,r=>r.Word==0x1102 && r.A==1);
    }

    [Fact]
    public void InfiniteClientStopsAtTheBudgetAndDoesNotTrapTheWorkspace()
    {
        Apply("boot",source:"while 1 { out(0) }");
        var limit=Verify(Apply("launch","Byte"),false);
        Assert.Equal("TRACE_LIMIT",limit.Stop);
        Assert.Equal(4096,limit.Current.Retired);
        Assert.Equal(128,limit.System!.Events.Length);
        Verify(Apply("reboot"));
        Assert.Null(Apply("recover").Live.Board.Os);
    }

    [Fact]
    public void MonitorCannotWalkPastUserMemory()
    {
        Apply("boot");
        Verify(Apply("launch","Monitor","<WA"),false);
        var steps=new string('>',60);
        for(int i=0;i<3;i++)
        {
            Apply("keys",text:steps);
            Assert.Equal("WAIT_KEY",Apply("run",count:4096).Live.Stop);
        }
        Apply("keys",text:new string('>',13)+"WBQ");
        var at=Verify(Apply("run",count:4096));
        Assert.Equal(66,at.Current.Ram[191]);
        Assert.Equal(191,at.Current.Registers.X);
        Assert.Equal(65,at.Current.Ram[0]);
        Assert.Equal(0,at.Current.Ram[192]);
    }

    [Fact]
    public void InputVisibilityIsSampledBeforeTheRisingExecuteEdge()
    {
        const string code="IN 2\nOUT 0\nIN 1\nHALT";
        Assert.Equal("INVALID_PORT",Assembler.Build(code).Error!.Code);
        var rom=Assembler.Build(code,true).Image!;
        var board=new Workshop.Core.Bench8.Blueprint(Wiring.Bind(lab,"Full"),rom);
        foreach(int edge in new[]{0,1,2,3,4,10})
        {
            Delivery[] arrivals=[new(edge,1)];
            var fast=Reference.Run(rom,"A",4,arrivals);
            Assert.Equal(edge<=2?1:0,fast.Registers.Leds);
            Assert.Equal(1,fast.Registers.Consumed);
            var page=new Page(code,new(board,16,16,"A","HALT",arrivals),[]);
            var actual=Computer.Inspect(page);
            Assert.Equal(fast.Registers,actual.Current.Registers);
            Assert.Null(actual.Comparison.Mismatch);
        }
    }

    [Fact]
    public void SchemaTenSlotsBootAndRecoverThroughAReopenedJournal()
    {
        Project saved=null!;
        var writer=new Session(Session.New(new(Operation.Create)),p=>saved=p);
        Command[] before=[new("compile",Source:"out(15 + 1)"),new("run"),new("seek",Line:1,Column:8),new("store",Slot:1)];
        var original=before.Select(c=>new Edit(Change.Computer,"workspace",Cpu:c)).ToArray();
        Assert.True(writer.Dispatch(new(Operation.Apply,0,"carry",original,writer.Id)).Ok);
        var old=Wire.Encode(saved with {Schema=10});
        var snapshot=Computer.Inspect(writer.Dispatch(new(Operation.Inspect)).Circuit!.Computer!);
        var session=new Session(ProjectFile.Parse(old),p=>saved=p);
        var restored=Computer.Inspect(session.Dispatch(new(Operation.Inspect)).Circuit!.Computer!);
        Assert.Equal(Wire.Encode(snapshot),Wire.Encode(restored));
        Assert.Equal(8,restored.Cursor.Edge);
        Assert.Null(restored.Current.Registers.Sp);
        Command[] commands=[new("boot"),new("launch",Name:"Echo"),new("store",Slot:3)];
        var edits=commands.Select(c=>new Edit(Change.Computer,"workspace",Cpu:c)).ToArray();
        Assert.True(session.Dispatch(new(Operation.Apply,1,"os",edits,session.Id)).Ok);
        Assert.Equal(11,saved.Schema);
        var reopened=new Session(ProjectFile.Parse(Wire.Encode(saved)));
        var page=reopened.Dispatch(new(Operation.Inspect)).Circuit!.Computer!;
        Assert.Equal("Echo",Verify(page,false).System!.Program);
        Assert.Equal(8,page.Suspended!.Live.Cursor);
        var recovered=Computer.Apply(lab with {Computer=page},new("recover"));
        Assert.Equal(Wire.Encode(snapshot),Wire.Encode(Computer.Inspect(recovered)));
        Assert.Equal(2,recovered.Slots.Length);
        var over=saved with {Machine=saved.Machine! with {Os=saved.Machine!.Os! with {Version="unknown"}}};
        Assert.Equal("COMPUTER_IMAGE_MISMATCH",Assert.Throws<DomainError>(()=>new Session(over)).Code);
    }
}
