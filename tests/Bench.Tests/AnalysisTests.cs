using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class AnalysisTests
{
    private static Circuit Fixture() => Exercise.LoadedRc().Aggregate(Circuit.LabA(),(c,e)=>c.Apply(e));

    [Fact]
    public async Task TwoSolversMatchBothStepResponses()
    {
        var closed=Fixture();
        var open=closed.Apply(new(Change.Erase,"R2"));
        foreach(var (state,loaded) in new[]{(closed,true),(open,false)})
        foreach(bool spice in new[]{false,true})
        {
            if (spice && Environment.GetEnvironmentVariable("CI")!="true") continue;
            var result=await Analysis.RunAsync(Guid.NewGuid(),17,state,spice);
            var ideal=new RcResponse(loaded);
            var raw=result.Raw;
            Assert.InRange(raw.DcA,4.99999,5.00001);
            Assert.InRange(Math.Abs(raw.DcB-ideal.FinalVolts),0,.00001);
            Assert.InRange(result.TriggerMs!.Value,.00049,.00051);
            Assert.InRange(Math.Abs(result.T63Ms!.Value/ideal.TauMs-1),0,.01);
            Assert.True(raw.Ms.Length>=5000 && raw.Ms[^1]>=50);
            foreach(var t in new[]{5,10,50})
            {
                Assert.InRange(Math.Abs(raw.At(t,true)-5),0,.005);
                Assert.InRange(Math.Abs(raw.At(t)-ideal.At(t)),0,.005);
            }
        }
    }

    [Fact]
    public async Task ASecondPoleUsesTheDrawnTopologyAndIndependentReference()
    {
        var c=Fixture();
        Edit[] tail=[
            new(Change.Draw,"R3",Symbol:new(Shape.Resistor,new(15,-6),Value:2000,Unit:"ohm")),
            new(Change.Draw,"C2",Symbol:new(Shape.Capacitor,new(19,0),1,Value:10,Unit:"uF")),
            new(Change.Route,"W8",Link:new("J1.1","R3.1")),
            new(Change.Route,"W9",Link:new("R3.2","C2.1")),
            new(Change.Route,"W10",Link:new("G1.1","C2.2")),
            new(Change.Probe,"B",Member:"C2.1")];
        foreach(var e in tail)c=c.Apply(e);
        var run=await Analysis.RunAsync(Guid.NewGuid(),19,c);
        Assert.Equal(2.5,run.Raw.DcB,8);
        Assert.InRange(run.Raw.At(5),.01,.6);
        Assert.True(run.Raw.At(50)>run.Raw.At(10));
        if(Environment.GetEnvironmentVariable("CI")=="true")
        {
            var spice=await Analysis.RunAsync(run.ProjectId,19,c,true);
            foreach(var t in new[]{1,5,10,25,50})
                Assert.InRange(Math.Abs(run.Raw.At(t)-spice.Raw.At(t)),0,.005);
        }
    }

    [Fact]
    public async Task StableNetlistDifferentialProbeAndCancellation()
    {
        var c=Fixture();
        var change=c.Apply(new(Change.Layout,"R1",At:new(222,12),Turns:3,Mirror:true));
        var plan=Analysis.Compile(Network.Resolve(c));
        Assert.Equal(Wire.Encode(plan),Wire.Encode(Analysis.Compile(Network.Resolve(change))));
        Assert.Contains("R1",plan.Symbols.Values);
        var id=Guid.NewGuid();
        var delta=await Analysis.RunAsync(id,3,c.Apply(new(Change.Probe,"Ref",Member:"C1.1")));
        Assert.Equal(0,delta.Raw.DcB);
        Assert.Equal(2.5,delta.Raw.DcA,8);
        using var source=new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>Analysis.RunAsync(id,4,c,cancel:source.Token));
        var bad=c.Apply(new(Change.Erase,"G1"));
        Assert.Equal("GROUND_MISSING",Assert.Throws<DomainError>(()=>Analysis.Compile(Network.Resolve(bad))).Code);
    }
}
