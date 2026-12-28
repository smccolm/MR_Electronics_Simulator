using Workshop.Core;
using Workshop.Ngspice;
using Xunit;

namespace Workshop.Tests;

public sealed class TransientLedTests
{
    private static Circuit Lamp()=>Circuit.LabA()
        .Apply(new(Change.AddPart,"V1",5,"V",Member:"step",First:"D3",Second:"D8"))
        .Apply(new(Change.AddPart,"R1",1000,"ohm",Member:"resistor",First:"A3",Second:"A7"))
        .Apply(new(Change.MountPart,"LED1",Definition:"WP710A10GD",First:"B7",Second:"B8"))
        .Apply(new(Change.Clip,"C",First:"C7"))
        .Apply(new(Change.Clip,"Ref",First:"C8"));

    private static void Advance(LiveScope scope,int ticks)
    {
        while(ticks>0)
        {
            int count=Math.Min(ticks,LiveScope.MaxBatch);
            scope.Advance(count);
            ticks-=count;
        }
    }

    [Fact]
    public void CurrentAndCOnlyTraceShareEdgesAcrossHoldAndWrap()
    {
        var c=Lamp().Apply(new(Change.MountPart,"LED2",Definition:"WP710A10GD",First:"J18",Second:"J16"));
        var scope=new LiveScope(Guid.NewGuid(),1,c,true);
        Assert.Equal(0,scope.Head.Leds.Single().Amps,10);
        Advance(scope,22500);
        var shot=scope.Snapshot();
        var head=shot.Frame!.Head!;
        Assert.Null(head.A);
        Assert.Null(head.B);
        Assert.Equal(shot.Raw.C[^1],head.C!.Value,10);
        Assert.Equal("LED1",head.Leds.Single().Id);
        Assert.InRange(Math.Abs((5-head.C.Value)/1000-head.Leds.Single().Amps),0,3e-9);
        scope.Held=true;
        scope.Advance(500);
        Assert.Equal(22500L,scope.Tick);
        Assert.Equal(head.Leds.Single().Amps,scope.Head.Leds.Single().Amps,10);
        scope.Held=false;
        scope.Advance(1);
        Assert.Equal(0,scope.Head.Leds.Single().Amps,10);
        Assert.Equal(0,scope.Snapshot().Raw.C[^1],10);
        Assert.InRange(head.Leds.Single().Amps,.003,.0031);
    }

    [Fact]
    public void CapacitorDelaysTurnOnAndSuppliesCurrentAfterFallingEdge()
    {
        var c=Lamp().Apply(new(Change.AddPart,"C1",10,"uF",Member:"capacitor",First:"E7",Second:"E8"));
        var scope=new LiveScope(Guid.NewGuid(),1,c,true);
        scope.Advance(200);
        Assert.Equal(0,scope.Head.Leds.Single().Amps,10);
        Advance(scope,2300);
        double bright=scope.Head.Leds.Single().Amps;
        Assert.InRange(bright,.003,.0031);
        scope.Advance(1);
        double fading=scope.Head.Leds.Single().Amps;
        Assert.InRange(fading,.001,bright-.00001);
        Assert.True(scope.Rebind(2,c.Apply(new(Change.Clip,"A",First:"D3"))));
        Assert.Equal(fading,scope.Head.Leds.Single().Amps,10);
        scope.Advance(100);
        Assert.Equal(0,scope.Head.Leds.Single().Amps,10);
    }

    [Fact]
    public void TriggerWindowCanLagPresentLightAndSingleStopsAtExactSample()
    {
        var c=Lamp().Apply(new(Change.Clip,"A",First:"D3"));
        var scope=new LiveScope(Guid.NewGuid(),1,c,true);
        Advance(scope,8000);
        var shot=scope.Snapshot(1,"A+");
        Assert.Equal(5,shot.Raw.A[^1],8);
        Assert.Equal(0,shot.Frame!.Head!.A!.Value,8);
        Assert.Equal(0,shot.Frame.Head.Leds.Single().Amps,10);
        scope.Arm(3,"roll",null);
        Advance(scope,3500);
        Assert.True(scope.Held);
        Assert.Equal(11000L,scope.Tick);
        Assert.InRange(scope.Head.Leds.Single().Amps,.003,.0031);
    }

    [Fact]
    public void IndependentDcLampStaysLitWhenStepBranchGoesDark()
    {
        var c=Lamp()
            .Apply(new(Change.AddSupply,"PS1",First:"J3",Second:"J8",Supply:new(Volts:5,Amps:.2m,Enabled:true)))
            .Apply(new(Change.AddPart,"R2",1000,"ohm",Member:"resistor",First:"I3",Second:"I7"))
            .Apply(new(Change.MountPart,"LED2",Definition:"WP710A10ID",First:"H7",Second:"H8"));
        var scope=new LiveScope(Guid.NewGuid(),1,c,true);
        scope.Advance(1);
        var high=scope.Head.Leds;
        Assert.Equal(2,high.Length);
        Assert.True(high.All(l=>l.Amps>.003));
        Advance(scope,2500);
        var low=scope.Head.Leds;
        Assert.Equal(0,low.Single(l=>l.Id=="LED1").Amps,10);
        Assert.Equal(high.Single(l=>l.Id=="LED2").Amps,low.Single(l=>l.Id=="LED2").Amps,10);
    }
}
