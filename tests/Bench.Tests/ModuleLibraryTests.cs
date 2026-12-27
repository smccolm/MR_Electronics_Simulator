using Workshop.Core;
using Workshop.Projects;
using Workshop.Ngspice;
using Xunit;

namespace Workshop.Tests;

public sealed class ModuleLibraryTests : IDisposable
{
    private readonly DirectoryInfo dir=Directory.CreateTempSubdirectory("module-shelf-");
    public void Dispose()=>dir.Delete(true);
    private string FileFor(string name)=>Path.Combine(dir.FullName,name+".mrlab");
    private Owner Open(string name,out Guid id)
    {
        var owner=new Owner(FileFor(name));
        id=owner.Dispatch(new(Operation.Create,Title:name)).ProjectId!.Value;
        return owner;
    }
    private static Edit Board(string action,string? id=null,string? first=null,string? module=null)=>
        new(Change.Assembly,"boards",Assembly:new(action,id,first,Module:module));
    private static Reply Apply(Owner owner,Guid id,params Edit[] edits)=>
        owner.Dispatch(new(Operation.Apply,owner.Revision,Guid.NewGuid().ToString(),edits,id));
    private static ModuleResult Search(Owner owner,string query,string scope="all")=>
        owner.Dispatch(new(Operation.Modules,Modules:new(Query:query,Scope:scope))).Modules!;

    [Fact]
    public void DesktopFolderIsExplicitAndDoesNotWidenBridgeSearch()
    {
        using var target=Open("Build",out _);
        var sub=dir.CreateSubdirectory("Other");
        using(var owner=new Owner(Path.Combine(sub.FullName,"Stage.mrlab")))
        {
            var source=owner.Dispatch(new(Operation.Create,Title:"ScopeFilter"));
            Assert.True(Apply(owner,source.ProjectId!.Value,Board("demo")).Ok);
            Assert.Contains("demo",owner.History.Undo);
        }
        target.SelectModuleFolder(sub.FullName);
        ModuleResult Find(string filter)=>target.DesktopModules(new(Operation.Modules,Modules:new(Query:"ScopeFilter "+filter))).Modules!;
        Assert.NotEmpty(Find("1 kΩ").Items);
        Assert.Equal(Find("1 kΩ").Total,Find("1kΩ").Total);
        Assert.Equal(Find("1000 Ω").Total,Find("1000Ω").Total);
        Assert.Empty(Search(target,"ScopeFilter").Items);
    }

    [Fact]
    public async Task WholeGroupIsIndependentAndPortableAfterSourceDisappears()
    {
        using var target=Open("Build",out var id);
        using(var source=Open("Original",out var pid))
        {
            Assert.True(Apply(source,pid,Board("demo"),Board("saveGroup","Cascade")).Ok);
        }
        var card=Assert.Single(Search(target,"cascade 1kohm gnd","groups").Items);
        Assert.Equal(3,card.Boards);
        Assert.Equal(5,card.Parts);
        var q=new ModuleQuery("preview",Token:card.Token,Alias:"Chain",Instance:"Unit");
        var before=File.ReadAllBytes(FileFor("Build"));
        var preview=target.Dispatch(new(Operation.Modules,0,ProjectId:id,Modules:q)).Modules!.Preview!;
        Assert.Equal(4,preview.Cables.Count);
        Assert.Equal(8,preview.Ports.Length);
        Assert.Equal(new[]{"Unit.A","Unit.B","Unit.Main"},preview.Destinations);
        Assert.Equal(before,File.ReadAllBytes(FileFor("Build")));
        var req=new Request(Operation.Modules,0,"commit",ProjectId:id,Modules:q with {Action="place"});
        var placed=target.Dispatch(req);
        Assert.True(placed.Ok,placed.Code);
        Assert.Equal(card.Pin,placed.Circuit!.Boards!.Modules["Chain@1"].Pin);
        File.Move(FileFor("Original"),Path.Combine(dir.FullName,"removed"));
        Assert.True(target.Dispatch(req).Ok);
        Assert.Equal(1,target.Revision);
        Assert.Null(target.Dispatch(new(Operation.Undo,1,"undo",ProjectId:id)).Circuit!.Boards);
        Assert.True(target.Dispatch(new(Operation.Redo,2,"redo",ProjectId:id)).Ok);
        Assert.True(Apply(target,id,Board("tap","A","Unit.A/OUT"),Board("tap","B","Unit.B/OUT"),
            Board("tap","Ref","Unit.Main/GND")).Ok);
        var copy=target.Dispatch(new(Operation.SaveAs,4,ProjectId:id,Title:"Detached"));
        Assert.True(copy.Ok);
        var reopened=new Session(ProjectFile.Read(FileFor("Detached"))).Dispatch(new(Operation.Inspect));
        var measure=await Analysis.RunAsync(copy.ProjectId!.Value,4,reopened.Circuit!,physical:true);
        Assert.Equal(2,measure.Raw.DcA,8);
        Assert.Equal(1,measure.Raw.DcB,8);
        Assert.Equal("Unit.B/OUT",measure.ChannelB);
    }

    [Fact]
    public void OldReviewCannotOverwriteOrFollowChangedSource()
    {
        using var source=Open("Inputs",out var pid);
        using var target=Open("Receiver",out var id);
        Assert.True(Apply(source,pid,Board("demo")).Ok);
        var pin=Assert.Single(Search(target,"Stage@1","saved").Items);
        var q=new ModuleQuery("import",Token:pin.Token);
        Assert.True(Apply(source,pid,Board("select","A"),new Edit(Change.BoardRate,"R1",2200,"ohm"),Board("save","Stage")).Ok);
        var req=new Request(Operation.Modules,0,"get",ProjectId:id,Modules:q);
        Assert.Equal("MODULE_CHANGED",target.Dispatch(req).Code);
        Assert.Equal(0,target.Revision);
        Assert.Equal(2,Search(target,"Stage","saved").Total);
        var next=Assert.Single(Search(target,"Stage@2","saved").Items);
        var imported=target.Dispatch(req with {Modules=q with {Token=next.Token}});
        Assert.True(imported.Ok);
        Assert.Empty(imported.Circuit!.Boards!.Others);
        Assert.Equal("REVISION_CONFLICT",target.Dispatch(req with {RequestId="stale"}).Code);
        Assert.True(Apply(target,id,Board("place","Left",module:"Stage@2"),Board("place","Right",module:"Stage@2"),
            Board("select","Left"),new Edit(Change.BoardRate,"R1",4700,"ohm")).Ok);
        var pinned=target.Dispatch(new(Operation.Inspect)).Circuit!;
        Assert.Equal(4700,pinned.Board.Seats["R1"].Value);
        Assert.Equal(2200,pinned.Boards!.Others["Right"].Content.Board.Seats["R1"].Value);
        Assert.Equal(2200,source.Dispatch(new(Operation.Inspect)).Circuit!.Board.Seats["R1"].Value);
        Assert.DoesNotContain("V1",ProjectFile.Read(FileFor("Receiver")).Events[0].Transfer!.Boards.SelectMany(u=>u.Edits.Select(e=>e.Target)));
    }

    [Fact]
    public void TamperingOrRecursiveImportFailsBeforeInstallation()
    {
        using var source=Open("Reference",out var pid);
        using var target=Open("Target",out var id);
        Assert.True(Apply(source,pid,Board("demo")).Ok);
        var token=Assert.Single(Search(target,"Stage","saved").Items).Token;
        var request=new Request(Operation.Modules,0,"import",ProjectId:id,Modules:new("place",Token:token,Instance:"Main"));
        Assert.Equal("ID_TAKEN",target.Dispatch(request).Code);
        Assert.Equal(0,target.Revision);
        Assert.True(target.Dispatch(request with {Modules=new("import",Token:token)}).Ok);
        var project=ProjectFile.Read(FileFor("Target"));
        var edits=project.Events[0].Transfer!.Boards[0].Edits;
        edits[0]=edits[0] with {Value=3000};
        Assert.Equal("MODULE_REPLAY_MISMATCH",Assert.Throws<DomainError>(()=>new Session(project)).Code);
        edits[0]=Board("demo");
        Assert.Equal("NESTED_TRANSFER",Assert.Throws<DomainError>(()=>new Session(project)).Code);
    }

    [Fact]
    public void BrowseSkipsDamagedNeighborsAndSupportsSchematicOnlyAndKits()
    {
        using var source=Open("Starter",out var pid);
        using var target=Open("Receiver",out var id);
        Assert.True(Apply(source,pid,new Edit(Change.Draw,"R1",Symbol:new(Shape.Resistor,new(10,10),Value:1000,Unit:"ohm"))).Ok);
        File.WriteAllText(FileFor("Broken"),"{");
        var result=Search(target,"starter resistor","boards");
        Assert.Equal(1,result.Skipped);
        var token=Assert.Single(result.Items).Token;
        var preview=target.Dispatch(new(Operation.Modules,Modules:new("preview",Token:token))).Modules!.Preview!;
        Assert.True(Assert.Single(preview.Boards).SchematicOnly);
        Assert.Null(preview.PlaceBlock);
        var kit=Assert.Single(Search(target,"lowpass 10uf","kits").Items);
        var placed=target.Dispatch(new(Operation.Modules,0,"use",ProjectId:id,Modules:new("place",Token:kit.Token)));
        Assert.True(placed.Ok);
        Assert.Empty(placed.Circuit!.Boards!.Modules);
        Assert.Equal(2,placed.Circuit.Boards.Others["LowPass"].Content.Board.Seats.Count);
    }
}
