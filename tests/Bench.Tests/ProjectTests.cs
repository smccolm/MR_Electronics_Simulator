using Workshop.Core;
using Workshop.Instruments;
using Workshop.Ngspice;
using Workshop.Projects;
using Index = Workshop.Catalogue.Index;
using Xunit;

namespace Workshop.Tests;

public sealed class ProjectTests : IDisposable
{
    private readonly DirectoryInfo dir=Directory.CreateTempSubdirectory("workshop-");
    private string PathA => Path.Combine(dir.FullName,"A.mrlab");
    private static Request Create => new(Operation.Create,Title:"Integrator",Tags:["filter"],Source:"student");
    private readonly Session session=new(Session.New(Create));
    private static Edit ChangeR => new(Change.Set,"R1",1500,"ohm");
    private Request Group(params Edit[] edits) => new(Operation.Apply,session.Revision,Guid.NewGuid().ToString(),edits,session.Id);
    private Request History(Operation op) => new(op,session.Revision,Guid.NewGuid().ToString(),ProjectId:session.Id);
    private Reply Read() => session.Dispatch(new(Operation.Inspect));
    public void Dispose() => dir.Delete(true);

    [Fact]
    public void StartupRecoveryReplaysBackupAsIndependentCopy()
    {
        var original=Bridge.Invoke(PathA,Create);
        var changed=Bridge.Invoke(PathA,new Request(Operation.Apply,0,"resistor",[ChangeR],original.ProjectId));
        Assert.True(changed.Ok);
        var backup=File.ReadAllBytes(PathA+".bak");
        File.WriteAllText(PathA,"broken");
        using(var busy=new Owner(PathA))
            Assert.Equal("BUSY",Assert.Throws<DomainError>(()=>ProjectFile.ValidateBackup(PathA)).Code);
        Assert.Equal(0,ProjectFile.ValidateBackup(PathA));
        var restored=ProjectFile.OpenCopy(PathA,dir.FullName,"Recovered",true);
        var copy=ProjectFile.Read(restored);
        Assert.NotEqual(original.ProjectId,copy.ProjectId);
        Assert.Equal(0,new Session(copy).Revision);
        Assert.Equal("Recovered",copy.Title);
        Assert.Equal("broken",File.ReadAllText(PathA));
        Assert.Equal(backup,File.ReadAllBytes(PathA+".bak"));
        Assert.Throws<DomainError>(()=>ProjectFile.OpenCopy(PathA,dir.FullName,"Recovered",true));
        File.WriteAllText(PathA+".bak","bad");
        Assert.Throws<DomainError>(()=>ProjectFile.ValidateBackup(PathA));
    }

    [Fact]
    public async Task SaveAsCopiesTheProjectAndMeasurementsWithIndependentHistory()
    {
        var made=Bridge.Invoke(PathA,Create);
        var id=made.ProjectId!.Value;
        var drawing=Bridge.Invoke(PathA,new Request(Operation.Apply,0,"sheet",Exercise.LoadedRc(),id));
        var edits=Planner.Propose(drawing.Circuit!).Edits;
        var built=Bridge.Invoke(PathA,new Request(Operation.Apply,1,"build",
            [..edits,new(Change.Rate,"C1",22,"uF"),new(Change.Clamp,"C1"),new(Change.KeepBuild,"lesson")],id));
        Assert.True(built.Assembly!.Matches);
        var view=Bridge.Invoke(PathA,new Request(Operation.Orient,2,ProjectId:id,Camera:new(10,40,0,2)));
        var m=await Analysis.RunAsync(id,2,view.Circuit!,false,physical:true);
        Readings.Save(PathA,m);
        var rack=Experiment.Capture(view,Setup.Preset(Fixture.Drawing));
        var first=Studies.Save(PathA,rack);
        var second=Studies.Save(PathA,rack,first.Id);
        var before=File.ReadAllBytes(PathA);
        var req=new Request(Operation.SaveAs,2,ProjectId:id,Title:"RC trial 2");
        var copy=Bridge.Invoke(PathA,req);
        Assert.Equal("SAVED_AS",copy.Code);
        var path=Path.Combine(dir.FullName,"RC trial 2.mrlab");
        var other=copy.ProjectId!.Value;
        Assert.NotEqual(id,other);
        var reopened=Bridge.Invoke(path,new Request(Operation.Inspect));
        Assert.Equal(2,reopened.Revision);
        Assert.Equal("RC trial 2",reopened.Title);
        Assert.Equal(view.Tags,reopened.Tags);
        Assert.Equal(view.Camera,reopened.Camera);
        Assert.Equal(Wire.Encode(view.Circuit),Wire.Encode(reopened.Circuit));
        Assert.Equal(m.Raw.DcB,Readings.Latest(path,other,"assembly").Raw.DcB);
        Assert.Equal(first.Id,Studies.Read(path,other,second.Id).Baseline);
        Assert.Equal(other,Studies.Read(path,other,first.Id).Data.ProjectId);
        Assert.Equal(id,Studies.Read(PathA,id,first.Id).Data.ProjectId);
        var undo=Bridge.Invoke(path,new Request(Operation.Undo,2,"back",ProjectId:other));
        Assert.True(undo.CanRedo);
        Assert.Empty(undo.Circuit!.Board.Seats);
        Assert.Equal(10,undo.Circuit.Drawing.Symbols["C1"].Value);
        Assert.Equal("ALREADY_EXISTS",Bridge.Invoke(PathA,req).Code);
        Assert.Equal(3,Bridge.Invoke(path,new Request(Operation.Inspect)).Revision);
        Assert.Equal(before,File.ReadAllBytes(PathA));
    }

    [Fact]
    public void SaveAsRejectsInvalidNamesConflictsAndIncompleteArchives()
    {
        var made=Bridge.Invoke(PathA,Create);
        var req=new Request(Operation.SaveAs,0,ProjectId:made.ProjectId,Title:"Trial");
        var dest=Path.Combine(dir.FullName,"Trial.mrlab");
        foreach(string name in new[]{"","  ","..","../wrong","bad\\name","A:stream","?","CON.txt","Aux","bad."})
            Assert.Equal("INVALID_PROJECT_NAME",Bridge.Invoke(PathA,req with {Title=name}).Code);
        Assert.Equal("PROJECT_CONFLICT",Bridge.Invoke(PathA,req with {ProjectId=Guid.NewGuid()}).Code);
        Assert.Equal("REVISION_CONFLICT",Bridge.Invoke(PathA,req with {BaseRevision=1}).Code);
        using(var held=new Owner(dest))Assert.Equal("BUSY",Bridge.Invoke(PathA,req).Code);
        Assert.False(File.Exists(dest));
        File.WriteAllText(dest+".bak","protected");
        Assert.Equal("ALREADY_EXISTS",Bridge.Invoke(PathA,req).Code);
        Assert.Equal("protected",File.ReadAllText(dest+".bak"));
        File.Delete(dest+".bak");
        Directory.CreateDirectory(PathA+".captures");
        File.WriteAllText(Path.Combine(PathA+".captures",$"{made.ProjectId:N}-broken.json"),"{");
        Assert.Equal("INVALID_ARCHIVE",Bridge.Invoke(PathA,req).Code);
        Assert.False(File.Exists(dest));
        Assert.False(Directory.Exists(dest+".captures"));
    }

    [Fact]
    public void GeometryDoesNotDriveConnectivity()
    {
        var pose=new Pose(10,20,30,1,true);
        Assert.Equal((7L,18L,26L),pose.Map(2,3,4));
        Assert.Throws<DomainError>(()=>new Pose(0,0,0,5).Map(1,1,1));
        Assert.Empty(Read().Comparison!.Findings);
        var parts=Read().Circuit!.Parts;
        var a=session.Dispatch(Group(new Edit(Change.Rename,"R1",Text:"Input resistor"),
            new(Change.Rewire,"R1",Member:"R1.2",Text:"split")));
        Assert.Equal(parts["R1"].Id,a.Circuit!.Parts["R1"].Id);
        Assert.Equal(parts["R2"],a.Circuit.Parts["R2"]);
        Assert.Equal(new Remap("R1.2","out","split"),Assert.Single(a.Remaps!));
        Assert.Equal("SHORT",Assert.Single(a.Comparison!.Findings).Code);
        var b=session.Dispatch(Group(new Edit(Change.Rewire,"R1",Member:"R1.2",Text:"out")));
        Assert.Equal("split",Assert.Single(b.Remaps!).Before);
        Assert.Empty(b.Comparison!.Findings);
        var moved=session.Dispatch(Group(new Edit(Change.Move,"J1",Member:"J1.1",Text:"B11")));
        Assert.Equal("OPEN",Assert.Single(moved.Comparison!.Findings).Code);
        Assert.Equal(Wire.Encode(b.Comparison.Intended),Wire.Encode(moved.Comparison.Intended));
        var unresolved=session.Dispatch(Group(new Edit(Change.Unresolved,"Q1",Member:"out",Text:"Mystery part")));
        Assert.Contains(unresolved.Comparison!.Findings,f=>f.Code=="MODEL_MISSING");
        Assert.Contains(unresolved.Comparison!.Findings,f=>f.Code=="UNMAPPED");
    }

    [Fact]
    public void BatchIsAtomicPreviewedLockedAndUndoable()
    {
        var batch=Group(ChangeR,new(Change.Set,"C1",22,"uF"),new(Change.Lock,"R1"));
        var preview=session.Dispatch(batch with { Operation=Operation.Preview });
        Assert.Equal(1500,preview.Build!.R1Ohm);
        Assert.Equal(0,session.Revision);
        Assert.Equal("UNIT_MISMATCH",session.Dispatch(Group(ChangeR,new(Change.Set,"C1",10,"F"))).Code);
        Assert.Equal(1000,Read().Build!.R1Ohm);
        var first=session.Dispatch(batch);
        Assert.Equal(Wire.Encode(preview.Circuit),Wire.Encode(first.Circuit));
        Assert.Equal("LOCKED",session.Dispatch(Group(ChangeR)).Code);
        Assert.Equal("REQUEST_ID_REUSED",session.Dispatch(batch with { Edits=[ChangeR] }).Code);
        Assert.Equal("REVISION_CONFLICT",session.Dispatch(batch with { RequestId="later" }).Code);
        Assert.Equal("PROJECT_CONFLICT",session.Dispatch(Group(ChangeR) with { ProjectId=Guid.NewGuid() }).Code);
        Assert.Equal(new Build(2,Socket.B10),session.Dispatch(History(Operation.Undo)).Build);
        Assert.Equal(Wire.Encode(first),Wire.Encode(session.Dispatch(batch)));
        Assert.Equal(2,session.Revision);
        Assert.Equal(new Build(3,Socket.B10,1500,1000,22),session.Dispatch(History(Operation.Redo)).Build);
        Assert.True(session.Dispatch(Group(new Edit(Change.Unlock,"R1"),ChangeR)).Ok);
        Assert.Equal(1500,session.Dispatch(new(Operation.Replay,AtRevision:1)).Build!.R1Ohm);
        Assert.Equal(4,session.Revision);
    }

    private static Edit Extract => new(Change.Extract,"pair",Selection:["R2","C1"],
        Ports:new() { ["signal"]="out",["reference"]="gnd" },Source:"manual",Text:"Parallel load");

    [Fact]
    public void PortsInstancesPinnedVersionsForkAndCycle()
    {
        Edit Place(string id)=>new(Change.Place,id,Definition:"pair@1",Ports:Extract.Ports);
        Assert.Equal("PORT_BOUNDARY",session.Dispatch(Group(Extract with { Ports=null })).Code);
        Assert.True(session.Dispatch(Group(Extract,Place("X1"),Place("X2"))).Ok);
        var snapshot=session.Dispatch(Group(new Edit(Change.Override,"X1",2200,"ohm",Member:"R2"),
            new(Change.Fork,"copy",Definition:"pair@1"),new(Change.Set,"C1",22,"uF"),
            Extract with { Version=2, Dependencies=["copy@1"] },new(Change.Upgrade,"X1",Definition:"pair@2")));
        var design=snapshot.Circuit!;
        Assert.Equal("pair@1",design.Library["copy@1"].Source);
        Assert.Equal("pair@1",design.Instances["X2"].Definition);
        Assert.Equal(1000,design.Instances["X2"].Members["R2"].Value);
        Assert.Equal(10,design.Instances["X2"].Members["C1"].Value);
        Assert.Equal(22,design.Instances["X1"].Members["C1"].Value);
        Assert.Equal(2200,design.Instances["X1"].Members["R2"].Value);
        Assert.Contains("X1/R2.1",snapshot.Comparison!.Intended["out"]);
        Assert.Contains("X2/R2.1",snapshot.Comparison.Intended["out"]);
        Assert.Contains(snapshot.Comparison.Findings,f=>f.Code=="UNMAPPED" && f.Pins.Contains("X2/R2.1"));
        Assert.Null(design.Instances["X1"].Members["C1"].Pins[0].Contact);
        Assert.Equal("RECURSIVE_BLUEPRINT",session.Dispatch(Group(Extract with {Target="copy",Version=2,Dependencies=["pair@2"]})).Code);
        Assert.Equal("RECURSIVE_BLUEPRINT",session.Dispatch(Group(Extract with {Version=3,Dependencies=["pair@3"]})).Code);
        Assert.Equal("DEFINITION_MISSING",session.Dispatch(Group(Extract with {Version=3,Dependencies=["missing@5"]})).Code);
        Assert.Equal("BAD_VERSION",session.Dispatch(Group(Extract)).Code);
    }

    [Fact]
    public void ReopenRetryAndCatalogueRebuildPreserveTheDesign()
    {
        var made=Bridge.Invoke(PathA,Create);
        var q=Group(Extract,ChangeR) with {ProjectId=made.ProjectId};
        var first=Bridge.Invoke(PathA,q);
        Assert.True(first.Ok,first.Code);
        var saved=File.ReadAllBytes(PathA);
        Assert.Equal(2,Index.Rebuild(dir.FullName));
        foreach(var s in new[]{"Integrator","filter","student","manual","Parallel"})
            Assert.NotEmpty(Index.Search(dir.FullName,s));
        File.Delete(Path.Combine(dir.FullName,Index.Name));
        Assert.Equal(2,Index.Rebuild(dir.FullName));
        Assert.Equal(saved,File.ReadAllBytes(PathA));
        Assert.Equal(Wire.Encode(first),Wire.Encode(Bridge.Invoke(PathA,q)));
        var undo=Bridge.Invoke(PathA,new Request(Operation.Undo,1,"undo",ProjectId:made.ProjectId));
        Assert.Equal(1000,undo.Build!.R1Ohm);
        Assert.Equal(2,Bridge.Invoke(PathA,new Request(Operation.Inspect)).Revision);
        Assert.Equal(Wire.Encode(first.Circuit),Wire.Encode(Bridge.Invoke(PathA,new Request(Operation.Replay,AtRevision:1)).Circuit));
        Assert.Equal("ALREADY_EXISTS",Bridge.Invoke(PathA,Create).Code);
    }

    [Fact]
    public void InterruptedWriteDoesNotAdvanceStateAndRecoveryKeepsBackup()
    {
        var s=new Session(Session.New(Create),_=>throw new IOException("disk full"));
        Assert.Equal("WRITE_FAILED",s.Dispatch(Group(ChangeR) with { ProjectId=s.Id }).Code);
        Assert.Equal(0,s.Revision);
        var made=Bridge.Invoke(PathA,Create);
        var q=Group(ChangeR) with { ProjectId=made.ProjectId };
        Assert.True(Bridge.Invoke(PathA,q).Ok);
        File.WriteAllText(PathA+".orphan.tmp","{");
        Assert.Equal(1,Bridge.Invoke(PathA,new Request(Operation.Inspect)).Revision);
        Assert.True(Bridge.Invoke(PathA,new Request(Operation.Save,1,ProjectId:made.ProjectId)).Ok);
        File.WriteAllText(PathA,"{");
        Assert.Equal("INVALID_PROJECT",Bridge.Invoke(PathA,new Request(Operation.Inspect)).Code);
        var backup=File.ReadAllBytes(PathA+".bak");
        var restored=Bridge.Invoke(PathA,new Request(Operation.Recover));
        Assert.Equal(1500,restored.Build!.R1Ohm);
        Assert.Equal(backup,File.ReadAllBytes(PathA+".bak"));
        File.WriteAllText(PathA,"{\"schema\":99}");
        Assert.Equal("UNSUPPORTED_SCHEMA",Bridge.Invoke(PathA,new Request(Operation.Recover)).Code);
        Assert.Equal("{\"schema\":99}",File.ReadAllText(PathA));
    }

    [Fact]
    public void MigrateLegacyWithoutChangingItUntilSave()
    {
        var legacy=Wire.Encode(new {schema=1,projectId=session.Id,title="Legacy",lead="B11"});
        File.WriteAllText(PathA,legacy);
        Assert.Equal(Socket.B11,Bridge.Invoke(PathA,new Request(Operation.Inspect)).Build!.Lead);
        Assert.Equal(legacy,File.ReadAllText(PathA));
        Assert.True(Bridge.Invoke(PathA,new Request(Operation.Save,1,ProjectId:session.Id)).Ok);
        Assert.Equal(legacy,File.ReadAllText(PathA+".bak"));
        Assert.Equal(18,ProjectFile.Read(PathA).Schema);
        Assert.Equal(session.Id,ProjectFile.Read(PathA).ProjectId);
    }

    [Fact]
    public void OldBenchGainsEmptyDrawingWithoutLosingRevisionOrUndo()
    {
        var old=Wire.Encode(new {schema=2,projectId=session.Id,title="First bench",source="M1",tags=new[]{"RC"},
            events=new[]{new {operation="apply",baseRevision=0,requestId="original",projectId=session.Id,
                edits=new[]{new {kind="set",target="R1",value=2200,unit="ohm"}}}}});
        File.WriteAllText(PathA,old);
        var view=Bridge.Invoke(PathA,new Request(Operation.Inspect));
        Assert.Empty(view.Circuit!.Drawing.Symbols);
        Assert.Equal(1,view.Revision);
        Assert.Equal(2200,view.Build!.R1Ohm);
        Assert.Equal(old,File.ReadAllText(PathA));
        Assert.True(Bridge.Invoke(PathA,new Request(Operation.Apply,1,"draw",Exercise.LoadedRc(),session.Id)).Ok);
        Assert.Equal(18,System.Text.Json.JsonDocument.Parse(File.ReadAllText(PathA)).RootElement.GetProperty("schema").GetInt32());
        Assert.Equal(old,File.ReadAllText(PathA+".bak"));
        var undo=Bridge.Invoke(PathA,new Request(Operation.Undo,2,"return",ProjectId:session.Id));
        Assert.Empty(undo.Circuit!.Drawing.Symbols);
        Assert.Equal(2200,undo.Build!.R1Ohm);
        Assert.True(undo.CanUndo);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(11)]
    public void AddLogicToExistingProjectWithoutReplacingDrawingOrCamera(int schema)
    {
        var view=new BenchView(15,65,.25f);
        var data=Session.New(Create) with {Schema=schema,ProjectId=session.Id,Camera=view,
            Events=[Group(Exercise.LoadedRc())]};
        var original=Wire.Encode(data);
        File.WriteAllText(PathA,original);
        var prior=Bridge.Invoke(PathA,new Request(Operation.Inspect));
        Assert.True(prior.Ok,prior.Code);
        Assert.Null(prior.Circuit!.Digital);
        Assert.NotEmpty(prior.Circuit.Drawing.Symbols);
        Assert.Equal(original,File.ReadAllText(PathA));
        var write=Bridge.Invoke(PathA,new Request(Operation.Apply,1,"digital",
            [new(Change.Logic,"workspace",Logic:new("Counter"))],session.Id));
        Assert.True(write.Ok,write.Code);
        var reopened=Bridge.Invoke(PathA,new Request(Operation.Inspect));
        Assert.Equal("Counter",reopened.Circuit!.Digital!.Module);
        Assert.Equal(view,reopened.Camera);
        Assert.Equal(Wire.Encode(prior.Circuit.Drawing),Wire.Encode(reopened.Circuit.Drawing));
        Assert.Equal(original,File.ReadAllText(PathA+".bak"));
        var undo=Bridge.Invoke(PathA,new Request(Operation.Undo,2,"release",ProjectId:session.Id));
        Assert.Equal(Wire.Encode(prior.Circuit),Wire.Encode(undo.Circuit));
    }

    [Fact]
    public async Task OnlyOneWriterWinsAtTheSameBase()
    {
        using var owner=new Owner(PathA);
        var created=owner.Dispatch(Create);
        var commands=Enumerable.Range(1,12).Select(i=>new Request(Operation.Apply,0,"change-"+i,
            [new(Change.Rename,"R2",Text:"Load "+i)],created.ProjectId)).ToArray();
        var replies=await Task.WhenAll(commands.Select(q=>Task.Run(()=>owner.Dispatch(q))));
        Assert.Single(replies,r=>r.Ok);
        Assert.Equal(11,replies.Count(r=>r.Code=="REVISION_CONFLICT"));
        Assert.Equal(1,owner.Revision);
        Assert.Single(ProjectFile.Read(PathA).Events);
        var undone=owner.Dispatch(new(Operation.Undo,1,"undo",ProjectId:created.ProjectId));
        Assert.Equal("R2",undone.Circuit!.Parts["R2"].Label);
        Assert.True(undone.CanRedo);
        var branch=owner.Dispatch(new(Operation.Apply,2,"fork",[ChangeR],created.ProjectId));
        Assert.False(branch.CanRedo);
        Assert.Equal("HISTORY_EMPTY",owner.Dispatch(new(Operation.Redo,3,"redo",ProjectId:created.ProjectId)).Code);
        Assert.NotEqual("R2",owner.Dispatch(new(Operation.Replay,AtRevision:1)).Circuit!.Parts["R2"].Label);
    }

    [Fact]
    public void MalformedRequestsAndFailedIndexLeaveDataIntact()
    {
        Assert.True(Bridge.Invoke(PathA,Create).Ok);
        var data=File.ReadAllBytes(PathA);
        foreach(var json in new[]{"{}","null","{\"operation\":8}","{\"operation\":\"apply\",\"edits\":[{}]}",
            "{\"operation\":\"save\",\"path\":\"other\"}","{\"operation\":\"create\",\"operation\":\"apply\"}"})
            Assert.Equal("INVALID_REQUEST",Bridge.Invoke(PathA,json).Code);
        Assert.Equal(data,File.ReadAllBytes(PathA));
        Assert.Equal(1,Index.Rebuild(dir.FullName));
        File.WriteAllText(Path.Combine(dir.FullName,"broken.mrlab"),"{");
        Assert.Throws<DomainError>(()=>Index.Rebuild(dir.FullName));
        Assert.Single(Index.Search(dir.FullName,"Integrator"));
    }

    [Fact]
    public async Task ChangedValuesReachSolver()
    {
        var b=session.Dispatch(Group(ChangeR,new(Change.Set,"C1",4.7m,"uF"))).Build!;
        Assert.Equal(2,b.Response.FinalVolts);
        Assert.Contains("C1 out 0 4.7u",Transient.Deck(b));
        Assert.Contains("R1 vin out 1500",Transient.Deck(b));
        if (Environment.GetEnvironmentVariable("CI")=="true")
            Assert.True((await Transient.RunAsync(b,TimeSpan.FromSeconds(10))).Matches(b));
    }
}
