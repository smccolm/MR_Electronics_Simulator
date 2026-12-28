using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class AssemblyTests
{
    private readonly Session session=new(Session.New(new(Operation.Create)));
    private Reply Send(params Edit[] edits) => session.Dispatch(new(Operation.Apply,session.Revision,Guid.NewGuid().ToString(),edits,session.Id));
    private Reply Do(params Edit[] edits)
    {
        var r=Send(edits);
        Assert.True(r.Ok,r.Code+" / "+r.Detail);
        return r;
    }
    private Proposal Plan()=>session.Dispatch(new(Operation.Plan)).Proposal!;
    private Proposal Blueprint()=>session.Dispatch(new(Operation.Blueprint,session.Revision,ProjectId:session.Id)).Proposal!;
    private Reply Build()
    {
        Do(Exercise.LoadedRc());
        var plan=Plan();
        Assert.True(plan.Complete);
        Assert.Equal(1,session.Revision);
        var r=Do(plan.Edits);
        Assert.True(r.Assembly!.Matches,Wire.Encode(r.Assembly));
        return r;
    }
    private static Edit WireAt(string a,string b,string id="J1")=>new(Change.Jumper,id,First:a,Second:b);
    private static Edit Fit(string id,string a,string b)=>new(Change.Fit,id,First:a,Second:b);

    [Fact]
    public void BlueprintFillsGapsWithoutMovingTheLearnersPartsOrClips()
    {
        Do(Exercise.LoadedRc());
        var start=Blueprint();
        Assert.True(start.Complete);
        var partial=Do(Fit("R2","E12","N15"),new(Change.Clamp,"R2"),new(Change.Clip,"A",First:"P2"));
        var plan=Blueprint();
        Assert.True(plan.Complete);
        Assert.Equal(Wire.Encode(start.Preview),Wire.Encode(plan.Preview));
        Assert.DoesNotContain(plan.Edits,e=>e.Target is "R2" or "A" || e.Kind==Change.Unseat);
        Assert.Equal(partial.Revision,session.Revision);
        var built=Do(plan.Edits);
        Assert.True(built.Assembly!.Matches);
        Assert.Equal("E12",built.Circuit!.Board.Seats["R2"].First);
        Assert.Equal("P2",built.Circuit.Board.Clips["A"]);
        Assert.Empty(Blueprint().Edits);
        Assert.Equal(Wire.Encode(start.Preview),Wire.Encode(Blueprint().Preview));
        Assert.Equal("REVISION_CONFLICT",session.Dispatch(new(Operation.Blueprint,partial.Revision)).Code);
    }

    [Fact]
    public void BlueprintStaysVisibleWhenBlockedAndNeverBecomesARepair()
    {
        Do(Exercise.LoadedRc());
        var start=Blueprint();
        Do(WireAt("P1","F2","Extra"));
        var blocked=Blueprint();
        Assert.False(blocked.Complete);
        Assert.Empty(blocked.Edits);
        Assert.Equal(Wire.Encode(start.Preview),Wire.Encode(blocked.Preview));
        Do(new Edit(Change.Unseat,"Extra"));
        Do(start.Edits);
        var faulty=Do(WireAt("B11","C12"));
        var plan=Blueprint();
        Assert.Equal("PLAN_CONFLICT",Assert.Single(plan.Constraints).Code);
        Assert.Equal("B10",plan.Preview!.Seats["J1"].First);
        Assert.Empty(plan.Edits);
        Assert.Equal(WireAt("B10","C12"),Assert.Single(Plan().Edits));
        Assert.Equal(faulty.Revision,session.Revision);
    }

    [Fact]
    public void TwoBanksFourContinuousRailsAndPhysicalFit()
    {
        Assert.Equal(420,BoardMap.Holes.Select(h=>h.Id).Distinct().Count());
        Assert.Equal(64,BoardMap.Holes.Select(h=>h.Strip).Distinct().Count());
        Assert.Equal(2540000,BoardMap.Get("A2").Xnm-BoardMap.Get("A1").Xnm);
        Assert.Equal(BoardMap.Get("A1").Strip,BoardMap.Get("E1").Strip);
        Assert.NotEqual(BoardMap.Get("E1").Strip,BoardMap.Get("F1").Strip);
        Assert.Equal("D10",BoardMap.Rotate("A10","A13"));
        foreach(char rail in "PNQS")
            for(int row=1;row<=BoardMap.Rows;row++)
                Assert.Equal(rail.ToString(),BoardMap.Get($"{rail}{row}").Strip);
        Do(Exercise.LoadedRc());
        Assert.Equal("LEAD_SPAN",Send(Fit("R1","A3","A4")).Code);
        Assert.Equal("INVALID_SOCKET",Send(Fit("R1","A0","A4")).Code);
        Assert.Equal("SAME_SOCKET",Send(WireAt("F2","F2")).Code);
        Assert.Equal("OCCUPIED",Send(WireAt("P15","P16"),WireAt("F10","P15","J2")).Code);
        Assert.Equal(1,session.Revision);
        Do(Fit("R1","A2","A6"));
        Assert.Equal("BODY_CLEARANCE",Send(Fit("R2","B2","B6")).Code);
    }

    [Fact]
    public async Task ARealOpenHasIndependentElectricalResultsAndLockedRepair()
    {
        var baseline=Build();
        var original=Wire.Encode(baseline.Schematic);
        var faulty=Do(WireAt("B11","C12"));
        Assert.Contains(faulty.Assembly!.Differences,d=>d.Code=="OPEN" && d.Advice.Contains("R2.1"));
        Assert.Equal(original,Wire.Encode(faulty.Schematic));
        Assert.Empty(faulty.Assembly.Actual.Issues);
        var before=Plan();
        Assert.Equal(WireAt("B10","C12"),Assert.Single(before.Edits));
        var stale=new Request(Operation.Apply,session.Revision,"proposed",before.Edits,session.Id);
        var moved=Do(Fit("R2","E12","N15"),new(Change.Clamp,"R2"),new(Change.Clamp,"R1"),new(Change.Clamp,"C1"));
        Assert.Equal("REVISION_CONFLICT",session.Dispatch(stale).Code);
        Assert.Equal("LOCKED",Send(Fit("R2","D12","N15")).Code);
        var fresh=Plan();
        Assert.Equal(WireAt("B10","C12"),Assert.Single(fresh.Edits));
        var repaired=Do(fresh.Edits);
        Assert.Equal(moved.Circuit!.Board.Seats["R2"],repaired.Circuit!.Board.Seats["R2"]);
        Assert.True(repaired.Assembly!.Matches);
        foreach(var (r,loaded) in new[]{(baseline,true),(faulty,false),(repaired,true)})
        foreach(bool spice in new[]{false,true})
        {
            if(spice && Environment.GetEnvironmentVariable("CI")!="true")continue;
            var trace=await Analysis.RunAsync(session.Id,r.Revision,r.Circuit!,spice,physical:true);
            Assert.Equal("assembly",trace.Target);
            Assert.Equal("D10",trace.ChannelB);
            var ideal=new RcResponse(loaded);
            Assert.InRange(Math.Abs(trace.Raw.DcB-ideal.FinalVolts),0,.00001);
            Assert.InRange(Math.Abs(trace.T63Ms!.Value/ideal.TauMs-1),0,.01);
            foreach(int t in new[]{5,10,50})Assert.InRange(Math.Abs(trace.Raw.At(t)-ideal.At(t)),0,.005);
        }
    }

    [Fact]
    public void EqualResistorsCanTradePlacesWithoutARepair()
    {
        var original=Build();
        Assert.Null(original.Assembly!.EquivalentNets);
        var swapped=Do(new Edit(Change.Unseat,"R1"),Fit("R2","P5","A10"),Fit("R1","D12","N15"));
        Assert.True(swapped.Assembly!.Matches);
        Assert.Empty(Plan().Edits);
        Assert.Empty(Blueprint().Edits);
        var unequal=Do(new Edit(Change.Rate,"R2",2200,"ohm"));
        Assert.False(unequal.Assembly!.Matches);
        Assert.Null(unequal.Assembly.EquivalentNets);
    }

    [Fact]
    public void AlternateJumperRoutesAndReversedSwappedResistorsKeepTheirPhysicalIdentities()
    {
        Do(Exercise.LoadedRc());
        var built=Do(Fit("R1","D12","D15"),WireAt("A15","N15"),Fit("V1","P1","N1"),
            WireAt("E10","E12","J3"),Fit("R2","D10","D7"),WireAt("A7","P7","J2"),
            Fit("C1","B10","B8"),WireAt("A8","N8","J4"),new(Change.Clip,"B",First:"C10"),
            new(Change.Clip,"A",First:"P3"),new(Change.Clip,"Ref",First:"N3"));
        var inspection=built.Assembly!;
        Assert.Empty(inspection.Differences);
        Assert.Empty(inspection.Actual.Issues);
        Assert.Equal(built.Schematic!.Nets["V1.1"],inspection.EquivalentNets!["AE7"]);
        Assert.Equal("AE7",inspection.Actual.Nets["R2.2"]);
        Assert.Equal("D12",built.Circuit!.Board.Seats["R1"].First);
        var repair=Plan();
        Assert.True(repair.Complete);
        Assert.Empty(repair.Edits);
        Assert.Empty(Blueprint().Edits);
        Assert.Equal(built.Revision,session.Revision);

        var misplaced=Do(new Edit(Change.Clip,"B",First:"P4"));
        var issue=Assert.Single(misplaced.Assembly!.Differences);
        Assert.Equal("PROBE_MISMATCH",issue.Code);
        Assert.Equal("B",issue.Target);
        var detached=Do(new Edit(Change.Clip,"B"));
        Assert.Empty(detached.Assembly!.Actual.Issues);
        Assert.Empty(detached.Assembly.Differences);
    }

    [Fact]
    public void DistinguishShortSwapMissingSupplyAndProbeFault()
    {
        Build();
        var reversed=Do(Fit("R1","A10","P5"));
        Assert.True(reversed.Assembly!.Matches);
        var polarized=Do(Fit("R1","P5","A10"),Fit("C1","N8","C10"));
        Assert.Contains(polarized.Assembly!.Differences,i=>i.Code=="SWAPPED_PINS" && i.Target=="C1");
        var shorted=Do(Fit("C1","C10","N8"),WireAt("P30","N30","Bridge"));
        Assert.Contains(shorted.Assembly!.Differences,i=>i.Code=="SHORT");
        Assert.Contains(shorted.Assembly.Actual.Issues,i=>i.Code=="SOURCE_SHORT");
        var across=Do(new Edit(Change.Unseat,"Bridge"),Fit("R1","P16","A10"));
        Assert.True(across.Assembly!.Matches);
        var rail=Do(Fit("R1","Q16","E10"));
        Assert.Contains(rail.Assembly!.Differences,i=>i.Code=="MISSING_POWER");
        var connected=Do(WireAt("P14","Q17","Rail"));
        Assert.True(connected.Assembly!.Matches);
        var loose=Do(new Edit(Change.Clip,"B",First:"F10"));
        Assert.Contains(loose.Assembly!.Actual.ProbeIssues,i=>i.Code=="PROBE_FLOATING");
        var partial=Do(new Edit(Change.Unseat,"V1"));
        Assert.Contains(partial.Assembly!.Actual.Issues,i=>i.Code=="MISSING_POWER");
    }

    [Fact]
    public void PlanFromDifferentTopologyAndReportUnsatisfiableLocks()
    {
        Do(Exercise.LoadedRc());
        Do(new Edit(Change.Erase,"R2"));
        var p=Plan();
        Assert.True(p.Complete);
        Assert.True(Do(p.Edits).Assembly!.Matches);
        var id=session.Dispatch(new(Operation.Inspect)).Circuit!.Board.Seats["R1"];
        Do(Fit("R1","F20","J20"),new(Change.Clamp,"R1"));
        var failed=Plan();
        Assert.False(failed.Complete);
        Assert.Empty(failed.Edits);
        Assert.NotEmpty(failed.Constraints);
        Assert.InRange(failed.Attempts,0,Planner.Budget);
        Assert.NotEqual(id,session.Dispatch(new(Operation.Inspect)).Circuit!.Board.Seats["R1"]);
    }

    [Fact]
    public void EdgeOnAndShallowViewsReopenWithoutEdits()
    {
        using var temp=new TemporaryProject();
        var path=temp.File;
        Reply Run(Request request)=>Bridge.Invoke(path,request);
        var project=Run(new(Operation.Create)).ProjectId;
        foreach(float tilt in new[]{-90f,-7.5f,0f,.5f,19f,90f})
        {
            var view=new BenchView(-59,tilt,0);
            Assert.True(Run(new(Operation.Orient,0,ProjectId:project,Camera:view)).Ok);
            var reopened=Run(new(Operation.Inspect));
            Assert.Equal(view,reopened.Camera);
            Assert.Equal(0,reopened.Revision);
        }
        foreach(float tilt in new[]{-90.1f,90.1f})
            Assert.Equal("INVALID_CAMERA",Run(new(Operation.Orient,0,ProjectId:project,Camera:new(0,tilt,0))).Code);
    }

    [Fact]
    public void CloseUpCameraPersistsWithoutChangingTheCircuit()
    {
        using var temp=new TemporaryProject();
        var path=temp.File;
        var project=Bridge.Invoke(path,new Request(Operation.Create)).ProjectId;
        var close=new BenchView(72,20,0,12,-4100,3350);
        Reply Orient(BenchView view)=>Bridge.Invoke(path,new Request(Operation.Orient,0,ProjectId:project,Camera:view));
        Assert.True(Orient(close).Ok);
        Assert.Equal("INVALID_CAMERA",Orient(close with {Zoom=12.01f}).Code);
        Assert.Equal("INVALID_CAMERA",Orient(close with {PanX=6000}).Code);
        var reopened=Bridge.Invoke(path,new Request(Operation.Inspect));
        Assert.Equal(close,reopened.Camera);
        Assert.Equal(0,reopened.Revision);
    }

    [Fact]
    public void ReopenFaultRestoreCameraAndEditWithoutChangingDrawing()
    {
        using var temp=new TemporaryProject();
        var path=temp.File;
        Reply Run(Request q)=>Bridge.Invoke(path,q);
        var project=Run(new(Operation.Create)).ProjectId;
        Reply Apply(long rev,params Edit[] edits)=>Run(new(Operation.Apply,rev,"group"+rev,edits,project));
        Assert.True(Apply(0,Exercise.LoadedRc()).Ok);
        var plan=Run(new(Operation.Plan)).Proposal!;
        Assert.True(Apply(1,plan.Edits).Assembly!.Matches);
        var view=new BenchView(-27,62,.5f);
        var oriented=Run(new(Operation.Orient,2,ProjectId:project,Camera:view));
        Assert.Equal(2,oriented.Revision);
        var fault=Apply(2,WireAt("B11","C12"),new(Change.KeepBuild,"lesson"));
        Assert.Equal(view,fault.Camera);
        Assert.True(Apply(3,WireAt("B10","C12")).Assembly!.Matches);
        var restored=Apply(4,new Edit(Change.RecallBuild,"lesson"));
        Assert.Equal(Wire.Encode(fault.Assembly),Wire.Encode(restored.Assembly));
        Assert.Equal(Wire.Encode(fault.Schematic),Wire.Encode(restored.Schematic));
        Assert.True(Run(new(Operation.Undo,5,"undo",ProjectId:project)).Assembly!.Matches);
    }

    [Fact]
    public void MigrateVersionThreeOnlyOnWriteAndKeepTheExistingSheet()
    {
        using var temp=new TemporaryProject();
        var original=Wire.Encode(new {schema=3,projectId=session.Id,title="Drawing",source="M2",tags=new[]{"RC"},
            events=new[]{new Request(Operation.Apply,0,"sheet",Exercise.LoadedRc(),session.Id)}});
        File.WriteAllText(temp.File,original);
        Reply Run(Request q)=>Bridge.Invoke(temp.File,q);
        var old=Run(new(Operation.Plan,1,ProjectId:session.Id));
        Assert.True(old.Ok && old.Proposal!.Complete);
        Assert.Empty(old.Circuit!.Board.Seats);
        Assert.Equal(original,File.ReadAllText(temp.File));
        var updated=Run(new(Operation.Apply,1,"build",old.Proposal!.Edits,session.Id));
        Assert.True(updated.Assembly!.Matches);
        Assert.Equal(Wire.Encode(old.Circuit.Drawing),Wire.Encode(updated.Circuit!.Drawing));
        Assert.Equal(original,File.ReadAllText(temp.File+".bak"));
        Assert.Equal(18,ProjectFile.Read(temp.File).Schema);
    }

    [Fact]
    public void ClipsAreIndependentAndUnseatingTheSourcePreservesTheDrawing()
    {
        var good=Build();
        var moved=Do(new Edit(Change.Clip,"B",First:"C10"));
        Assert.True(moved.Assembly!.Matches);
        Assert.Equal("C1",moved.Circuit!.Board.Occupant("C10"));
        var detached=Do(new Edit(Change.Clip,"B"));
        Assert.Empty(detached.Assembly!.Actual.Issues);
        Assert.Null(detached.Assembly.Actual.B);
        var missing=Do(new Edit(Change.Unseat,"V1"));
        Assert.Contains(missing.Assembly!.Differences,i=>i.Code=="MISSING_POWER");
        Assert.Equal(Wire.Encode(good.Schematic),Wire.Encode(missing.Schematic));
    }

    private sealed class TemporaryProject : IDisposable
    {
        private readonly DirectoryInfo temp=Directory.CreateTempSubdirectory("m3-test-");
        public string File=>Path.Combine(temp.FullName,"Build.mrlab");
        public void Dispose()=>temp.Delete(true);
    }
}
