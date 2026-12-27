using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class LinkedBoardTests
{
    private static Edit Step(string action,string? id=null,string? first=null,string? second=null,string? module=null)=>
        new(Change.Assembly,"boards",Assembly:new(action,id,first,second,module));
    private static Circuit Demo()=>Circuit.LabA().Apply(Step("demo"));

    [Fact]
    public async Task ConnectorIsolationSurvivesUndoAndOfflineReplay()
    {
        var journal=Session.New(new(Operation.Create,Title:"Stages"));
        var session=new Session(journal,p=>journal=p);
        Reply Apply(Edit e)=>session.Dispatch(new(Operation.Apply,session.Revision,"q"+session.Revision,[e],session.Id));
        var built=Apply(Step("demo"));
        Assert.True(built.Ok);
        var closed=(await Analysis.RunAsync(session.Id,1,built.Circuit!,physical:true)).Raw;
        Assert.Equal(2,closed.DcA,8);
        Assert.Equal(2,closed.DcB,8);
        var faulty=Apply(Step("open","K3"));
        Assert.Equal("K3",Assert.Single(faulty.Linked!.Warnings).Target);
        var open=await Analysis.RunAsync(session.Id,2,faulty.Circuit!,physical:true);
        Assert.Equal("A/OUT",open.ChannelA);
        Assert.Equal("B/IN",open.ChannelB);
        Assert.Equal(2.5,open.Raw.DcA,8);
        Assert.Equal(0,open.Raw.DcB,8);
        var restored=new Session(Wire.Decode<Project>(Wire.Encode(journal)));
        Assert.Equal(Wire.Encode(faulty.Linked),Wire.Encode(restored.Dispatch(new(Operation.Inspect)).Linked));
        var undo=restored.Dispatch(new(Operation.Undo,2,"undo",ProjectId:session.Id));
        Assert.Equal(Wire.Encode(built.Circuit),Wire.Encode(undo.Circuit));
        var redo=restored.Dispatch(new(Operation.Redo,3,"redo",ProjectId:session.Id));
        Assert.Equal(Wire.Encode(faulty.Linked),Wire.Encode(redo.Linked));
        Assert.True(Apply(Step("close","K3")).Ok);
        var end=Apply(Step("tap","B","B/OUT"));
        Assert.Equal(1,(await Analysis.RunAsync(session.Id,4,end.Circuit!,physical:true)).Raw.DcB,8);
    }

    [Fact]
    public void GroupPinsNestedWorkspacesAndNeverAliasesOtherInstances()
    {
        var c=Demo().Apply(Step("select","A"))
            .Apply(new(Change.BoardRate,"R1",2200,"ohm"))
            .Apply(new(Change.Pcb,"U1",BoardEdit:new("stack",Layer:2)))
            .Apply(new(Change.Firmware,"workspace",Program:new("build")))
            .Apply(new(Change.Computer,"workspace",Cpu:new("store",Slot:1)))
            .Apply(Step("save","Stage")).Apply(Step("saveGroup","Pair"))
            .Apply(Step("place","X",module:"Pair@1")).Apply(Step("select","X.A"));
        var w=c.Boards!;
        Assert.Equal(2200,c.Board.Seats["R1"].Value);
        Assert.Equal(1000,c.Drawing.Symbols["R1"].Value);
        Assert.Equal(2,c.Layout.Layers);
        Assert.NotNull(c.Firmware);
        Assert.NotNull(c.Computer);
        Assert.Equal(4,w.Others["X.B"].Content.Layout.Layers);
        Assert.Null(w.Others["X.B"].Content.Firmware);
        Assert.Null(w.Others["X.B"].Content.Computer);
        Assert.Contains("Stage@1",w.BoardInfo.Origin);
        Assert.Contains("Pair@1",w.BoardInfo.Origin);
        Assert.Equal("MR Lab / Divider@1",w.Modules["Stage@1"].Source);
        Assert.Equal(1000,w.Modules["Stage@1"].Units["Seed"].Content.Board.Seats["R1"].Value);
        Assert.Equal(2200,w.Modules["Stage@2"].Units["A"].Content.Board.Seats["R1"].Value);
        Assert.Equal("X.A/OUT",w.Cables["X.K3"].First);
        Assert.Equal("X.B/IN",w.Cables["X.K3"].Second);
        var changed=c.Apply(new(Change.BoardRate,"R1",3300,"ohm"));
        Assert.Equal(2200,changed.Boards!.Others["A"].Content.Board.Seats["R1"].Value);
        var net=LinkedCircuit.Resolve(changed).Network;
        Assert.NotEqual(net.Nets["A/R1.1"],net.Nets["X.A/R1.1"]);
        Assert.Equal(net.Nets["X.A/R1.2"],net.Nets["X.B/R1.1"]);
        Assert.Contains(net.Issues,x=>x.Code=="MULTIPLE_SOURCES");
    }

    [Fact]
    public void OnlyRealConductivePathsConnectPorts()
    {
        var c=Demo().Apply(Step("open","K3")).Apply(Step("select","A"));
        Assert.Throws<DomainError>(()=>c.Apply(Step("removePort","OUT")));
        Assert.Throws<DomainError>(()=>c.Apply(Step("connect","Bad","A/OUT","X/IN")));
        Assert.Throws<DomainError>(()=>c.Apply(Step("connect","Loop","A/IN","A/OUT")));
        Assert.Throws<DomainError>(()=>c.Apply(Step("remove","B")));
        Assert.Throws<DomainError>(()=>c.Apply(Step("demo")));
        var parallel=c.Apply(Step("port","Other","D8")).Apply(Step("connect","Spare","A/Other","B/IN"));
        var report=LinkedCircuit.Resolve(parallel);
        Assert.Equal(report.Network.A,report.Network.B);
        Assert.Contains(report.Connections,k=>k.Id=="K3" && k.Continuous);
        Assert.Empty(LinkedCircuit.Visible(parallel.Apply(Step("local"))).Clips);
        Assert.Equal("B8",LinkedCircuit.Visible(parallel).Clips["A"]);
    }

    [Fact]
    public async Task LowPassKitHasTheExpectedTimeConstant()
    {
        var c=Circuit.LabA().Apply(Step("place","Drive",module:"Step5V@1"))
            .Apply(Step("place","Filter",module:"LowPass@1"))
            .Apply(Step("connect","Positive","Drive/VIN","Filter/IN"))
            .Apply(Step("connect","Return","Drive/GND","Filter/GND"))
            .Apply(Step("tap","A","Drive/VIN")).Apply(Step("tap","B","Filter/OUT")).Apply(Step("tap","Ref","Drive/GND"));
        var result=await Analysis.RunAsync(Guid.NewGuid(),1,c,physical:true);
        Assert.InRange(result.T63Ms!.Value,9.95,10.05);
        Assert.Equal(5,result.Raw.DcB,7);
    }
}
