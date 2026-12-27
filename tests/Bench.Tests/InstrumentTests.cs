using Workshop.Core;
using Workshop.Projects;
using Workshop.Instruments;
using Xunit;

namespace Workshop.Tests;

public class InstrumentTests
{
    private readonly Session lab=new(Session.New(new(Operation.Create)));
    private Reply View=>lab.Dispatch(new(Operation.Inspect));
    private Run Take(Setup s)=>Experiment.Capture(View,s);

    [Fact]
    public void RackUsesLinkedSourceRegardlessOfActiveBoard()
    {
        static Edit Board(string action,string? id=null,string? at=null)=>
            new(Change.Assembly,"boards",Assembly:new(action,id,at));
        Edit(Board("demo"),Board("tap","B","B/OUT"),new(Change.BoardRate,"V1",3,"V"));
        foreach(string board in new[]{"Main","A","B"})
        {
            if(board!="Main")Edit(Board("select",board));
            var capture=Take(new Setup(Fixture.Assembly));
            Near(3,capture.Setup.Drive!.Supply);Near(1.5,capture.Setup.Scope!.Level);
            Near(1.2,capture.Raw.A[^1]);Near(.6,capture.Raw.B[^1]);
            var manual=Take(Setup.Preset(Fixture.Assembly));
            Near(5,manual.Setup.Drive!.Supply);Near(1,manual.Raw.B[^1]);
            Near(.6,Take(capture.Setup).Raw.B[^1]);
        }
    }

    private void Edit(params Edit[] edits)=>Assert.True(lab.Dispatch(new(Operation.Apply,lab.Revision,
        Guid.NewGuid().ToString("N"),edits,lab.Id)).Ok);
    private static void Near(double expected,double? actual,double tolerance=1e-6)
    {
        Assert.NotNull(actual);
        Assert.InRange(Math.Abs(actual.Value-expected),0,tolerance);
    }

    [Fact]
    public void TriggerFrequencyCoherentGainAndWindowUnits()
    {
        foreach(var window in Enum.GetValues<WindowKind>())
        foreach(bool falling in new[]{true,false})
        {
            var signal=Take(new(Fixture.Signal,new(Peak:2),new(Trigger:Channel.B,Falling:falling,Window:window)));
            Near(128,signal.B.Hz);Near(4,signal.B.Vpp);Near(Math.Sqrt(2),signal.B.Rms);
            Near(128,signal.Spectrum.Dominant.Hz);Near(2,signal.Spectrum.Dominant.Volts);
            Near(16,signal.Spectrum.BinHz);Near(16384,signal.Spectrum.NyquistHz);
            Near(falling?11.71875:7.8125,signal.TriggerMs);
            Near(0,Acquisition.At(signal.Raw.B,32768,signal.TriggerMs!.Value));
        }
        var square=Take(new(Fixture.Signal,new(ShapeKind.Square,256,2,1,25)));
        Near(256,square.A.Hz);Near(4,square.A.Vpp);Near(0,square.A.Mean);
        Assert.Contains("HARMONICS_MAY_ALIAS",square.Warnings);
        var aliased=Take(new(Fixture.Signal,new(Hz:20000)));
        Assert.Contains("ALIASED_FUNDAMENTAL",aliased.Warnings);
        Near(12768,aliased.Spectrum.Dominant.Hz);
        var none=Take(new(Fixture.Signal,Scope:new(Level:10)));
        Assert.Null(none.TriggerMs);Assert.Null(none.A.Hz);Assert.Contains("NO_TRIGGER",none.Warnings);
    }

    [Fact]
    public void PreTriggerAndCounterKeepTheRawTimeAcrossZoomAndProbeSettings()
    {
        var normal=Take(new(Fixture.Signal,new(Hz:256,Phase:30),new(Level:.25,PrePercent:25,MsDiv:1)));
        var adjusted=Take(normal.Setup with {Scope=normal.Setup.Scope! with
            {A=new(.1,.5,10),B=new(.2,-1,1,false),MsDiv=.5}});
        Near(normal.TriggerMs!.Value,adjusted.TriggerMs);
        Near(.25,Acquisition.At(normal.Raw.A,normal.Setup.Rate,normal.TriggerMs.Value));
        Assert.Equal(normal.Raw.A,adjusted.Raw.A);
        Assert.True(normal.TriggerMs.Value>=2.5);
        Near(256,adjusted.A.Hz);
        var shortGate=Take(normal.Setup with {Scope=normal.Setup.Scope! with {GateMs=.5}});
        Assert.Null(shortGate.A.Hz);
        Assert.Throws<DomainError>(()=>Studies.Sweep(View,normal.Setup,SweepAxis.Part,[.9,1.1],null));
    }

    [Fact]
    public void MillionSampleSinglePointPulseSurvivesEveryView()
    {
        var raw=new double[1_000_000];raw[527911]=4;raw[527912]=-3;
        foreach(double duration in new[]{1000d,100,10,.5,.01})
        foreach(int pixels in new[]{345,870,1500})
        {
            var cols=Acquisition.Envelope(raw,1000000,Math.Max(0,527.911-duration*.55),duration,pixels).ToArray();
            Near(4,cols.Max(q=>q.High));Near(-3,cols.Min(q=>q.Low));
        }
        Near(.5,Acquisition.At(raw,1000000,527.9115));
        Assert.Null(Acquisition.At(raw,1000000,-1));
    }

    [Fact]
    public void SourceComplianceLoadStepAndResistanceGuard()
    {
        var current=Take(new(Fixture.Signal,new(ShapeKind.Dc,Supply:5,LimitMa:10),
            Meter:MeterMode.Current,LoadOhms:1000,StepLoadOhms:100));
        Near(5,current.Raw.B[0]);Near(1,current.Raw.B[^1]);Near(10,current.Meter.Value);
        Assert.Equal(1024,current.LimitedSamples);
        var z=Take(new(Fixture.Signal,new(ShapeKind.Dc,Ohms:50,LimitMa:100),LoadOhms:50));
        Near(2.5,z.Meter.Value);Near(50,z.PeakMa);
        Assert.Equal("POWERED_METER",Assert.Throws<DomainError>(()=>Take(new(Meter:MeterMode.Resistance))).Code);
        Edit(Exercise.LoadedRc());
        var unpowered=new Setup(Fixture.Drawing,new(Enabled:false),Meter:MeterMode.Resistance);
        Near(1000,Take(unpowered).Meter.Value);
        Assert.Equal("Closed",Take(unpowered with {Meter=MeterMode.Continuity,LoadOhms=20}).Meter.State);
        var limited=Take(new(Fixture.Drawing,new(ShapeKind.Dc,LimitMa:1)));
        Near(1,limited.Raw.Ma[^1]);Near(1,limited.Raw.B[^1],.003);
        Near(2,limited.FinalVolts,.003);
    }

    [Fact]
    public void RealContactsAndVirtualFaultDoNotEditTheDrawing()
    {
        Edit(Exercise.LoadedRc());
        Edit(lab.Dispatch(new(Operation.Plan)).Proposal!.Edits);
        var drawing=Setup.Preset(Fixture.Drawing);
        var ok=Take(drawing);
        Near(2.5,ok.Raw.B[^1],.001);
        var open=Take(drawing with {Fault=Fault.OpenLoad});
        Assert.Equal(2,lab.Revision);
        Edit(new Edit(Change.Jumper,"J1",First:"B11",Second:"C12"));
        var actual=Take(Setup.Preset(Fixture.Assembly));
        Near(open.Raw.B[^1],actual.Raw.B[^1]);
        Assert.Equal("Open connection",actual.Diagnosis.Finding);
        Assert.Equal(ok.Raw.B,Take(drawing).Raw.B);
        Assert.Equal("D10",actual.ChannelB);
    }

    [Fact]
    public void FilterTransferHypothesesAndSeededSweeps()
    {
        var setup=Setup.Preset(Fixture.Filter);
        var filter=Take(setup);
        double gain=1/Math.Sqrt(1+Math.Pow(Math.Tau*128*.001,2));
        var settled=filter.Raw.B.Skip(1024).ToArray();
        Near(gain,(settled.Max()-settled.Min())/2,.006);
        var fault=Take(setup with {Fault=Fault.MissingCap});
        Near(2,fault.B.Vpp);Assert.Equal("No filtering detected",fault.Diagnosis.Finding);
        var repeat=setup with {Tolerance=10,Seed=213,Hypothesis="B declines with frequency."};
        var first=Take(repeat);var second=Take(repeat);
        Assert.Equal(first.Raw.B,second.Raw.B);
        Assert.NotEqual(first.Values["R1"],Take(repeat with {Seed=214}).Values["R1"]);
        Assert.InRange(first.Values["R1"],900,1100);
        var points=Studies.Sweep(View,repeat,SweepAxis.Frequency,[64,128,256],null);
        Assert.True(points[0].Vpp>points[1].Vpp && points[1].Vpp>points[2].Vpp);
    }

    [Fact]
    public void LedCurrentAndAmplifierClippingComeFromMeasuredSamples()
    {
        var led=Setup.Preset(Fixture.Led);
        Near(1000*(5-1.8)/340,Take(led).Meter.Value);
        var shorted=Take(led with {Fault=Fault.BypassedResistor});
        Near(20,shorted.PeakMa);Near(2,shorted.FinalVolts);
        Assert.Equal("Source in current limit",shorted.Diagnosis.Finding);
        var amp=Setup.Preset(Fixture.Amplifier);
        var normal=Take(amp);
        Near(2,normal.B.Vpp);Near(2.5,normal.B.Mean);
        var clipped=Take(amp with {Fault=Fault.Overdrive});
        Near(.2,clipped.B.Min);Near(5,clipped.B.Max);
        Assert.Equal("Collector clipping",clipped.Diagnosis.Finding);
    }

    [Fact]
    public void IsolatedComponentMeasurementsAndCurrentLimitedCurve()
    {
        var kit=Setup.Preset(Fixture.Tester);
        Near(2200,Take(kit with {Ohms=2200}).Test!.Value);
        Near(4.7,Take(kit with {Microfarads=4.7,Device=Specimen.Capacitor}).Test!.Value);
        var curve=Take(kit with {Target=Fixture.Curve,Device=Specimen.Led});
        Near(0,curve.Raw.Ma[10]);Near(2,curve.Raw.B[^1]);Near(20,curve.Raw.Ma[^1]);
        Assert.True(curve.Raw.Ma.Zip(curve.Raw.Ma.Skip(1)).All(p=>p.Second>=p.First));
        Assert.Throws<DomainError>(()=>Take(kit with {Target=Fixture.Curve,Device=Specimen.Capacitor}));
    }
}
