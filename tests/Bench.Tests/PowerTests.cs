using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class PowerTests
{
    private static Edit Supply(string id="PS1",string a="A4",string b="A9",decimal v=5,decimal limit=1)=>
        new(Change.AddSupply,id,First:a,Second:b,Supply:new(Volts:v,Amps:limit,Enabled:true));
    private static Edit Set(string name,decimal? value=null,string id="PS1")=>new(Change.Power,id,value,Member:name);
    private static Edit Load(string id="R1",string a="D4",string b="D9",decimal r=10)=>
        new(Change.AddPart,id,r,"ohm",Member:"resistor",First:a,Second:b);
    private static Circuit Build(params Edit[] edits)=>edits.Aggregate(Circuit.LabA(),(c,e)=>c.Apply(e));
    private static Circuit Probe(Circuit c,string a="E4",string b="A4",string r="E9")=>
        c.Apply(new(Change.Clip,"A",First:a)).Apply(new(Change.Clip,"B",First:b)).Apply(new(Change.Clip,"Ref",First:r));
    private static Network Inspect(Circuit c)=>Continuity.Inspect(c).Actual;
    private static OutputReading Read(Circuit c)=>Inspect(c).Power!.Single();
    private static Task<Measurement> Run(Circuit c,bool spice=false)=>Analysis.RunAsync(Guid.NewGuid(),0,c,spice,physical:true);

    [Fact]
    public async Task RegulationUsesLoadedTerminalsWithoutScopeClips()
    {
        var c=Build(Supply(),Load());
        Assert.Equal(new OutputReading("PS1","CV",5,.5),Read(c));
        Assert.Equal(2.5,Read(c).Watts);
        var cc=c.Apply(Set("amps",.2m));
        Assert.Equal(new OutputReading("PS1","CC",2,.2),Read(cc));
        foreach(var board in new[]{c,cc})
        {
            var measured=await Run(Probe(board));
            Assert.Equal("DC",measured.Engine);
            Assert.Null(measured.TriggerMs);
            Assert.Null(measured.T63Ms);
            Assert.All(measured.Raw.B,point=>Assert.Equal(Read(board).Volts,point,8));
            Assert.DoesNotContain("PULSE",measured.Plan.Transient);
            if(File.Exists("/usr/bin/ngspice"))
            {
                var check=await Run(Probe(board),true);
                Assert.Equal(measured.Raw.DcB,check.Raw.DcB,6);
            }
        }
    }

    [Fact]
    public void RangeInterlockClampsSetpointsAndKeepsOneUvl()
    {
        var c=Build(Supply(limit:5),Set("uvl",9),Set("range",27));
        Assert.Equal(new BenchSupply(27,5,3,9),c.Board.Seats["PS1"].Supply);
        Assert.Equal("OFF",Read(c).Mode);
        c=c.Apply(Set("volts",27)).Apply(Set("range",36));
        Assert.Equal(new BenchSupply(36,27,2.2m,9),c.Board.Seats["PS1"].Supply);
        Assert.Throws<DomainError>(()=>c.Apply(Set("range",12)));
        Assert.Throws<DomainError>(()=>c.Apply(Set("volts",36.1m)));
        Assert.Throws<DomainError>(()=>c.Apply(Set("amps",2.201m)));
        Assert.Throws<DomainError>(()=>c.Apply(Set("uvl",-1)));
        Assert.Equal(16,c.Apply(Set("range",16)).Board.Seats["PS1"].Supply!.Volts);
    }

    [Fact]
    public void LoadRemovalTripsProtectionUntilResetEvenAfterProjectReplay()
    {
        Project saved=Session.New(new(Operation.Create));
        var session=new Session(saved,p=>saved=p);
        Reply Apply(params Edit[] edits)=>session.Dispatch(new(Operation.Apply,session.Revision,
            Guid.NewGuid().ToString(),edits,session.Id));
        var cc=Apply(Load(),Supply(limit:.2m),Set("uvl",3));
        Assert.Equal("CC",cc.Assembly!.Actual.Power![0].Mode);
        var trip=Apply(new Edit(Change.Unseat,"R1"));
        Assert.Equal("ALM",trip.Assembly!.Actual.Power![0].Mode);
        Assert.Equal("POWER_ALARM",Apply(Set("on")).Code);
        Assert.Equal("ALM",Apply(Set("volts",2)).Assembly!.Actual.Power![0].Mode);
        var reopened=new Session(Wire.Decode<Project>(Wire.Encode(saved)));
        Assert.Equal("ALM",reopened.Dispatch(new(Operation.Inspect)).Assembly!.Actual.Power![0].Mode);
        Assert.Equal("OFF",Apply(Set("reset")).Assembly!.Actual.Power![0].Mode);
        Assert.Equal(2,Apply(Set("on")).Assembly!.Actual.Power![0].Volts);
        Assert.Equal("OFF",session.Dispatch(new(Operation.Undo,session.Revision,"undo",ProjectId:session.Id))
            .Assembly!.Actual.Power![0].Mode);
    }

    [Fact]
    public async Task IndependentReturnsSeriesOperationAndConflicts()
    {
        var c=Probe(Build(Supply(),Supply("PS2","F4","F9",3),Load(),Load("R2","H4","H9",30)),b:"I4");
        Assert.Contains(Inspect(c).ProbeIssues,x=>x.Code=="ISOLATED_PROBE");
        var partial=(await Run(c)).Raw;
        Assert.Equal(5,partial.DcA);Assert.Empty(partial.B);
        var restored=Build(Workshop.Catalogue.Starters.Layout(c.Board));
        Assert.Equal(c.Board.Seats.ToArray(),restored.Board.Seats.ToArray());
        Assert.Equal(.1,Inspect(c).Power![1].Amps,8);
        var common=c.Apply(new(Change.Jumper,"J1",First:"C9",Second:"G9"));
        var trace=(await Run(common)).Raw;
        Assert.Equal(5,trace.DcA);Assert.Equal(3,trace.DcB);
        var fault=common.Apply(new(Change.Jumper,"J2",First:"C4",Second:"G4"));
        var conflict=Assert.Single(Inspect(fault).Issues);
        Assert.Equal("SOURCE_CONFLICT",conflict.Code);
        Assert.Contains("PS1 + PS2",conflict.Advice);
        Assert.Contains("Turn one off",conflict.Advice);
        Assert.Empty(Inspect(fault.Apply(Set("off",id:"PS2"))).Issues);
        var series=Probe(Build(Supply(),Supply("PS2","B9","B14"),Load(b:"D14",r:20)),b:"A9",r:"B14");
        Assert.Equal(10,(await Run(series)).Raw.DcA);
        Assert.All(Inspect(series).Power!,p=>Assert.Equal(.5,p.Amps,8));
    }

    [Fact]
    public void CheckShortBackfeedAndLocks()
    {
        var c=Build(Supply(b:"B4"));
        Assert.Equal(new OutputReading("PS1","CC",0,1),Read(c));
        var locked=c.Apply(new(Change.Clamp,"PS1"));
        Assert.Equal("LOCKED",Assert.Throws<DomainError>(()=>locked.Apply(Set("volts",4))).Code);
        var backfeed=Build(Supply(),Supply("PS2","B14","B9",3),Load(b:"D14"));
        Assert.Contains(Inspect(backfeed).Issues,i=>i.Code=="SOURCE_BACKFEED");
    }

    [Fact]
    public async Task AStepExcitesAnAlreadyBiasedRcLoad()
    {
        var c=Probe(Build(Supply(b:"A14"),Load(a:"B4",b:"B9",r:1000),Load("R2","D9","D19",1000),
            new(Change.AddPart,"C1",10,"uF",Member:"capacitor",First:"C9",Second:"C14"),
            new(Change.AddPart,"V1",5,"V",Member:"step",First:"A19",Second:"B14")),"E19","E9","E14");
        var run=await Run(c);
        Assert.Equal("DC+step",run.Engine);
        Assert.Equal(2.5,run.Raw.B[0],6);
        Assert.Equal(5,run.Raw.DcB,6);
        Assert.Equal(5-2.5/Math.E,run.Raw.At(5),2);
        Assert.Contains("PULSE",run.Plan.Transient);
    }
}
