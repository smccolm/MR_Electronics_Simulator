using Workshop.Core;
using Workshop.Instruments;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public sealed class LiveScopeTests
{
    private static Circuit Drawing()=>Exercise.LoadedRc().Aggregate(Circuit.LabA(),(c,e)=>c.Apply(e));
    private static void Advance(LiveScope scope,int ticks,int size=LiveScope.MaxBatch)
    {
        while(ticks>0){int n=Math.Min(ticks,size);scope.Advance(n);ticks-=n;}
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    [InlineData("C")]
    [InlineData("AB")]
    [InlineData("AC")]
    [InlineData("BC")]
    [InlineData("ABC")]
    public async Task AnySubsetCanMeasureIncludingARealZero(string connected)
    {
        var c=Drawing();
        foreach(string ch in Network.Channels)
            c=c.Apply(new(Change.Probe,ch,Member:!connected.Contains(ch)?null:ch=="A"?"V1.1":ch=="B"?"V1.2":"C1.1"));
        var id=Guid.NewGuid();
        var step=await Analysis.RunAsync(id,1,c);
        var live=new LiveScope(id,1,c,false,0);
        Advance(live,5200);
        var shot=live.Snapshot(10);
        var spice=File.Exists("/usr/bin/ngspice")?await Analysis.RunAsync(id,1,c,true):null;
        foreach(string ch in Network.Channels)
        {
            var expected=ch=="A"?5:ch=="B"?0:2.5;
            Assert.Equal(connected.Contains(ch),step.Plan.Transient.Contains("let chan_"+ch.ToLowerInvariant()));
            foreach(var trace in new[]{step.Raw,shot.Raw,spice?.Raw}.OfType<Workshop.Ngspice.Trace>())
            {
                if(!connected.Contains(ch))
                {
                    Assert.Empty(trace.Values(ch));Assert.Null(trace.Dc(ch));Assert.Null(trace.Sample(5,ch));
                }
                else
                {
                    Assert.Equal(trace.Ms.Length,trace.Values(ch).Length);
                    Assert.Equal(expected,trace.Dc(ch)!.Value,5);
                    Assert.Equal(ch=="C"?1.58:expected,trace.At(5,ch),2);
                }
            }
        }
    }

    [Fact]
    public void RebindingToCOnlyPreservesChargeAndRequiresSharedReference()
    {
        var c=Drawing();
        var live=new LiveScope(Guid.NewGuid(),1,c,false);
        Advance(live,1000);
        double held=live.Snapshot().Raw.B[^1];
        c=c.Apply(new(Change.Probe,"A")).Apply(new(Change.Probe,"B")).Apply(new(Change.Probe,"C",Member:"C1.1"));
        Assert.True(live.Rebind(2,c));
        live.Advance(20);
        Assert.Equal(held,live.Snapshot().Raw.C[0]);
        Advance(live,12000);
        Assert.NotNull(live.Snapshot(5,"C+",1.25).TriggerMs);
        Assert.NotNull(live.Snapshot(5,"C-",1.25).TriggerMs);
        Assert.Null(live.Snapshot(5,"B+").TriggerMs);
        foreach(string ch in new[]{"C","Ref"})
        {
            var invalid=c.Apply(new(Change.Probe,ch));
            Assert.False(live.Rebind(3,invalid));
            Assert.Contains(Network.Resolve(invalid).Issues,i=>i.Code=="PROBE_UNBOUND");
        }
    }

    [Fact]
    public async Task RepeatedChargeAndDischargeFollowAnalyticAndIndependentCurves()
    {
        var c=Drawing();
        var id=Guid.NewGuid();
        var live=new LiveScope(id,41,c,false);
        Advance(live,10000);
        var measured=live.Snapshot(10);
        Assert.Equal(10001,measured.Raw.Ms.Length);
        Assert.Equal(41,measured.Revision);
        Assert.Equal(5m,measured.StepVolts);
        Assert.False(measured.LinkedBoards);
        Assert.Equal(20,measured.Frame!.Hertz);
        Assert.Contains("24999u 50000u",measured.Plan.Transient);
        var reference=File.Exists("/usr/bin/ngspice")?
            await Analysis.RunAsync(id,41,c,true,repeatHz:20):null;
        double begin=0;
        for(int half=0;half<4;half++)
        {
            double target=half%2==0?2.5:0;
            foreach(int elapsed in new[]{1,5,10,15,20,25})
            {
                double ms=25*half+elapsed;
                double expected=target+(begin-target)*Math.Exp(-elapsed/5d);
                Assert.InRange(Math.Abs(measured.Raw.At(ms)-expected),0,.001);
                if(reference!=null)Assert.InRange(Math.Abs(measured.Raw.At(ms)-reference.Raw.At(ms)),0,.002);
            }
            begin=target+(begin-target)*Math.Exp(-5);
        }
        Assert.InRange(measured.Raw.At(50),.016,.018);
        Assert.InRange(measured.Raw.At(75),2.482,2.485);
    }

    [Fact]
    public void HoldResumeWrapAndBatchingPreserveTheElectricalClock()
    {
        var id=Guid.NewGuid();
        var a=new LiveScope(id,8,Drawing(),false);
        var b=new LiveScope(id,8,Drawing(),false);
        Advance(a,1123,19);
        var held=a.Snapshot();
        a.Held=true;a.Advance(512);
        Assert.Equal(1123,a.Tick);
        Assert.Equal(held.Raw.B,a.Snapshot().Raw.B);
        a.Held=false;
        Advance(a,31320,17);
        Advance(b,32443);
        var result=a.Snapshot(10);
        Assert.Equal(22443,result.Frame!.StartTick);
        Assert.Equal(result.Raw.B,b.Snapshot(10).Raw.B);
        Assert.Equal(result.Raw.A,b.Snapshot(10).Raw.A);
        Assert.Throws<DomainError>(()=>a.Advance(513));
        Assert.Throws<DomainError>(()=>a.Snapshot(11));
        Assert.Throws<DomainError>(()=>a.Snapshot(edge:"unknown"));
        Assert.Throws<DomainError>(()=>new LiveScope(id,8,Drawing(),false,7));
        Assert.Throws<OperationCanceledException>(()=>a.Advance(1,new CancellationToken(true)));
    }

    [Fact]
    public void ProbeChangesRebindWithoutMixingRecordsOrResettingTheCapacitor()
    {
        var c=Drawing();
        var live=new LiveScope(Guid.NewGuid(),1,c,false);
        Advance(live,2000);
        var original=live.Snapshot();
        var moved=c.Apply(new(Change.Probe,"A",Member:"C1.1"));
        Assert.True(live.Rebind(2,moved));
        Assert.Equal(0,live.Available);
        live.Advance(10);
        var next=live.Snapshot();
        Assert.Equal(2,next.Revision);
        Assert.Equal("C1.1",next.ChannelA);
        Assert.Equal(2000,next.Frame!.StartTick);
        Assert.Equal(original.Raw.B[^1],next.Raw.A[0]);
        Assert.Equal(next.Raw.A,next.Raw.B);
        Assert.False(live.Rebind(3,c.Apply(new(Change.Rate,"C1",22,"uF"))));
    }

    [Fact]
    public void TriggerFindsLatestWholeSweepOrFallsBackToRolling()
    {
        var live=new LiveScope(Guid.NewGuid(),5,Drawing(),false);
        Advance(live,12800);
        Assert.Equal(5000,live.Snapshot(5,"A+").Frame!.StartTick);
        var falling=live.Snapshot(5,"A-");
        Assert.Equal(7500,falling.Frame!.StartTick);
        Assert.Equal(.005,falling.TriggerMs!.Value,6);
        var output=live.Snapshot(5,"B+",1.5);
        Assert.Equal(1.5,output.Raw.At(output.TriggerMs!.Value),6);
        Assert.True(output.Raw.At(1)>1.5);
        Assert.Null(live.Snapshot(5,"B+",10).TriggerMs);
        Assert.Equal(7800,live.Snapshot(5,"B+",10).Frame!.StartTick);
    }

    [Fact]
    public void TriggeredSingleStopsAtAnExactSampleEvenInsideALargeBatch()
    {
        var live=new LiveScope(Guid.NewGuid(),5,Drawing(),false);
        live.Arm(5,"A-",2.5);
        Advance(live,17500);
        Assert.True(live.Held);
        Assert.Equal(7501,live.Tick);
        Assert.Equal(2500,live.Snapshot(5,"A-").Frame!.StartTick);
        live.Held=false;
        live.Arm(1,"B+",9);
        Advance(live,7000);
        Assert.True(live.Held);
        Assert.Equal(13501,live.Tick);
    }

    [Fact]
    public void DcWithoutStimulusStaysFlatInCurrentLimit()
    {
        var c=Circuit.LabA().Apply(new(Change.AddSupply,"PS1",First:"A4",Second:"A9",
                Supply:new(Volts:5,Amps:.2m,Enabled:true)))
            .Apply(new(Change.AddPart,"R1",10,"ohm",Member:"resistor",First:"D4",Second:"D9"))
            .Apply(new(Change.Clip,"A",First:"A4")).Apply(new(Change.Clip,"B",First:"E4"))
            .Apply(new(Change.Clip,"Ref",First:"E9"));
        var live=new LiveScope(Guid.NewGuid(),1,c,true);
        Advance(live,6000);
        Assert.Equal(0,live.Hertz);
        Assert.All(live.Snapshot().Raw.A,v=>Assert.Equal(2,v,8));
        Assert.Null(live.Snapshot(5,"A+",1).TriggerMs);
    }

    [Fact]
    public void BoardCaptureReplaysWithOnlyC()
    {
        var dir=Directory.CreateTempSubdirectory("single-scope-");
        try
        {
            var path=Path.Combine(dir.FullName,"partial.mrlab");
            var id=Bridge.Invoke(path,new Request(Operation.Create)).ProjectId!.Value;
            Edit[] edits=[new(Change.AddPart,"V1",5,"V",Member:"step",First:"P1",Second:"N1"),
                new(Change.Clip,"C",First:"P2"),new(Change.Clip,"Ref",First:"N2")];
            var build=Bridge.Invoke(path,new Request(Operation.Apply,0,"clips",edits,id));
            Assert.Empty(build.Assembly!.Actual.Issues);
            var run=ScopeTools.Execute(path,Wire.Encode(new ScopeRequest(Ticks:13456,Save:true,Edge:"C-",Length:5)));
            Assert.True(run.Ok,run.Json);
            var record=Readings.Latest(path,id,"assembly");
            Assert.Equal("P2",record.ChannelC);
            Assert.Empty(record.Raw.A);Assert.Empty(record.Raw.B);
            Assert.Equal(5,record.Raw.DcC!.Value);
            Assert.NotNull(record.TriggerMs);
            var replay=ScopeTools.Execute(path,Wire.Encode(new ScopeRequest("replay",Length:1)));
            Assert.True(replay.Ok,replay.Json);
            Assert.True(ScopeTools.Execute(path,Wire.Encode(new ScopeRequest("compare"))).Ok);
        }
        finally{dir.Delete(true);}
    }

    [Fact]
    public void SavedScopeReplaysSourceRevisionAfterEditAndSaveAs()
    {
        var dir=Directory.CreateTempSubdirectory("scope-");
        try
        {
            var path=Path.Combine(dir.FullName,"a.mrlab");
            var id=Bridge.Invoke(path,new Request(Operation.Create)).ProjectId!.Value;
            var sheet=Bridge.Invoke(path,new Request(Operation.Apply,0,"sheet",Exercise.LoadedRc(),id));
            var build=Bridge.Invoke(path,new Request(Operation.Apply,1,"build",Planner.Propose(sheet.Circuit!).Edits,id));
            Assert.True(build.Assembly!.Matches);
            var run=ScopeTools.Execute(path,Wire.Encode(new ScopeRequest(Ticks:13456,Save:true,Edge:"B-",Level:1.5)));
            Assert.True(run.Ok,run.Json);
            var original=Readings.Latest(path,id,"assembly");
            Assert.Equal(2,original.Revision);
            Assert.Equal(13456,original.Frame!.HeadTick);
            Assert.Equal(1.5,original.Raw.At(original.TriggerMs!.Value),6);
            Assert.True(Bridge.Invoke(path,new Request(Operation.Apply,2,"edit",[new(Change.Rate,"C1",22,"uF")],id)).Ok);
            var copy=Bridge.Invoke(path,new Request(Operation.SaveAs,3,ProjectId:id,Title:"Scope copy"));
            var target=Path.Combine(dir.FullName,"Scope copy.mrlab");
            var restored=Readings.Latest(target,copy.ProjectId!.Value,"assembly");
            Assert.Equal(original.Raw.B,restored.Raw.B);
            var replay=ScopeTools.Execute(target,Wire.Encode(new ScopeRequest("replay")));
            Assert.True(replay.Ok,replay.Json);
            Assert.Contains("\"revision\":2",replay.Json);
            Assert.True(ScopeTools.Execute(target,Wire.Encode(new ScopeRequest("compare"))).Ok);
            Assert.False(ScopeTools.Execute(target,Wire.Encode(new ScopeRequest(Ticks:500001))).Ok);
            Assert.False(ScopeTools.Execute(target,Wire.Encode(new ScopeRequest(Length:513))).Ok);
        }
        finally{dir.Delete(true);}
    }
}
