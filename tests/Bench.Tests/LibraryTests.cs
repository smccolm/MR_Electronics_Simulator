using Workshop.Catalogue;
using Workshop.Core;
using Workshop.Instruments;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public sealed class LibraryTests : IDisposable
{
    private readonly DirectoryInfo temp=Directory.CreateTempSubdirectory("shelf-");
    public void Dispose()=>temp.Delete(true);
    private Shelf Shelf=>new(temp.FullName);
    private static readonly Credit Allowed=new("original","Lab author","fixtures/library/divider.cir","v1",
        "2026-12-26","CC0-1.0","redistribute","Lab author",Retain:true,Reviewed:true);
    private const string Netlist="* exercise\n.subckt stage IN OUT GND\nR1 IN OUT 1k\nR2 OUT GND 1000\nC1 OUT GND 10u\n.ends stage\n";
    private static Manifest Imported(string id="Custom")=>Exchange.Review(new(id,"Custom divider",Credit:Allowed),"spice",Netlist);
    private static Circuit Apply(Circuit circuit,IEnumerable<Edit> edits)=>edits.Aggregate(circuit,(c,e)=>c.Apply(e));
    private void Save(Manifest m)=>Shelf.Save(m,Manifest.Hash(Wire.Encode(m)));

    [Fact]
    public void SearchByEvidenceAndNavigateBothWays()
    {
        var one=Assert.Single(Shelf.Search(new(Truth:"0110",Package:"TSSOP-14",Component:"Nand",Tag:"digital")));
        Assert.Equal("Xor@1",one.Key);
        Assert.Equal(one.Key,Assert.Single(Shelf.Search(new(Package:"SN74HC00N"))).Key);
        Assert.Equal(2,Shelf.Search(new(Function:"low pass",Component:"C1",MinV:1,MaxV:5)).Length);
        Assert.Empty(Shelf.Search(new(MinV:1,MaxV:6)));
        Assert.Equal("Half@1",Assert.Single(Shelf.Inspect(Shelf.Get(one.Key)).UsedBy).Key);
        Assert.Equal(new[]{"Xor@1","Half@1","Full@1"},Shelf.Inspect(Shelf.Get("Full@1")).Closure);
        Assert.NotEmpty(Shelf.Search(new(Text:"div res")));
        Assert.Equal(Shelf.Search(new(Text:"and")).Select(c=>c.Key),
            Shelf.Search(new(Text:"'\"@?AND*'")).Select(c=>c.Key));
        foreach(var m in Starters.All.Values)Assert.NotEmpty(Preview.Draw(m));
    }

    [Fact]
    public void ExactReviewDuplicateAndImmutableSource()
    {
        var m=Imported();
        Assert.Equal(10m,m.Model.Devices![2].Value);
        Assert.Equal(Netlist,m.Original);
        Assert.Equal(Manifest.Hash(Netlist),m.SourceHash);
        Assert.Equal("REVIEW_CHANGED",Assert.Throws<DomainError>(()=>Shelf.Save(m,"old")).Code);
        Save(m);
        Assert.Contains(Shelf.Inspect(m).Candidates,c=>c.Key=="Divider@1");
        Assert.Equal(m.SourceHash,Assert.Single(Shelf.Share(m.Key)).SourceHash);
        Assert.Equal("PIN_EXISTS",Assert.Throws<DomainError>(()=>Save(m)).Code);
        Assert.Equal("INVALID_PIN",Assert.Throws<DomainError>(()=>Shelf.Get("../file@1")).Code);
        Assert.Equal("INVALID_RANGE",Assert.Throws<DomainError>(()=>
            (m with {Info=m.Info with {MaxV=1,MinV=2}}).Validate()).Code);
    }

    [Fact]
    public void InertUnsupportedModelsAndUncertainRightsBlockTheWholeChain()
    {
        var data=Netlist.Replace(".ends",".control\n.include bad\nD1 OUT GND diode\n.ends");
        var local=Exchange.Review(new("Local","Local",Credit:new("third-party")),"spice",data);
        Assert.Null(local.Original);
        Assert.Equal(3,local.Gaps!.Length);
        Save(local);
        Assert.Equal("UNSUPPORTED_MODEL",Assert.Throws<DomainError>(()=>Plans.Propose(Shelf,Circuit.LabA(),local)).Code);
        var child=Imported("Child");
        child=child with {Info=child.Info with {Dependencies=["Local@1","Gone@3"]}};
        Save(child);
        var report=Shelf.Inspect(child);
        Assert.False(report.Shareable);
        Assert.Contains(report.Warnings,s=>s.Contains("LICENCE_UNKNOWN"));
        Assert.Contains(report.Warnings,s=>s.Contains("DEPENDENCY_MISSING"));
        Assert.Contains(report.Warnings,s=>s.Contains("D1"));
        Assert.Equal("SHARE_BLOCKED",Assert.Throws<DomainError>(()=>Shelf.Share(child.Key)).Code);
        var cycle=Imported("Gone");
        Save(cycle with {Info=cycle.Info with {Version=3,Dependencies=[child.Key]}});
        Assert.Contains(Shelf.Inspect(child).Warnings,s=>s.Contains("CYCLE"));
        var reference=Exchange.Review(new("Ref","Ref",Credit:Allowed with {Reuse="reference"}),"spice",Netlist);
        Assert.Null(reference.Original);Assert.Null(reference.Model.Devices);
    }

    [Fact]
    public void PinTwoVersionsAdaptCompareReopenAndRollbackWithoutCatalogue()
    {
        var path=Path.Combine(temp.FullName,"original.mrlab");
        var current=Bridge.Invoke(path,new Request(Operation.Create));
        void Write(params Edit[] edits)
        {
            current=Bridge.Invoke(path,new Request(Operation.Apply,current.Revision,Guid.NewGuid().ToString(),edits,current.ProjectId));
            Assert.True(current.Ok,current.Code);
        }
        var v1=Shelf.Get("Divider@1");var v2=Shelf.Get("Divider@2");
        Write(Plans.Propose(Shelf,current.Circuit!,v1).Edits);
        var snapshot=Wire.Encode(current.Circuit);
        Write(Plans.Propose(Shelf,current.Circuit!,v2).Edits);
        var draft=LibraryTools.Draft(Shelf,current.Circuit!,new(Key:v1.Key,Format:"fork",
            Info:new("MyDivider","My divider"),Target:"R1",Value:2200));
        Save(draft.Manifest);
        Assert.Equal(v1.Key,draft.Manifest.Info.Parent);
        Write(Plans.Propose(Shelf,current.Circuit!,draft.Manifest).Edits);
        Write(new Edit(Change.Route,"W1",Link:new("X1.OUT","X2.IN")));
        var before=Wire.Encode(current.Circuit);
        var proposal=Plans.Propose(Shelf,current.Circuit!,v2,"X1",upgrade:true);
        Assert.Equal(2.5,proposal.Comparison!.Left.FinalV!.Value,5);
        Assert.Equal(2,proposal.Comparison.Right.FinalV!.Value,5);
        Assert.Equal(new[]{"R1"},proposal.Comparison.Changed);
        Write(proposal.Edits);
        Assert.Equal(v2.Key,current.Circuit!.Drawing.Symbols["X1"].Name);
        Assert.Equal("X1.OUT",current.Circuit.Drawing.Links["W1"].A);
        Assert.Equal(2200m,current.Circuit.Library["MyDivider@1"].Members["R1"].Value);
        var bytes=File.ReadAllBytes(path);
        File.WriteAllText(Shelf.IndexPath,"broken");
        Assert.Single(Shelf.Search(new(Family:"MyDivider")));
        Assert.Empty(Shelf.Reindex().Damaged);
        Assert.Equal(bytes,File.ReadAllBytes(path));
        File.Delete(Directory.GetFiles(temp.FullName,"*.mrblueprint").Single());
        Shelf.Reindex();
        Assert.Equal(snapshot,Wire.Encode(Bridge.Invoke(path,new Request(Operation.Replay,AtRevision:1)).Circuit));
        var undo=Bridge.Invoke(path,new Request(Operation.Undo,current.Revision,"rollback",ProjectId:current.ProjectId));
        Assert.Equal(before,Wire.Encode(undo.Circuit));
    }

    [Fact]
    public void BoardMappingAndExperimentalInventoryExposeConversionGaps()
    {
        var board=Kicad.Export(new());
        var k=Exchange.Review(new("Copper","Copper",Credit:Allowed),"kicad",board);
        Assert.True(Kicad.Same(Kicad.Read(board),k.Model.Board!));
        Assert.Contains("Inspection only",k.Gaps!);
        Save(k);
        Assert.False(Shelf.Inspect(Shelf.Get(k.Key)).Shareable);
        var ts=Exchange.Review(new("Ts","Test"),"circuit-json","[{\"type\":\"source_component\"},{\"type\":\"source_trace\"}]");
        Assert.Contains("1 components",ts.Gaps![0]);
        Assert.Equal("reference",ts.Kind);
        File.AppendAllText(Directory.GetFiles(temp.FullName,"*.mrblueprint").Single(),"!");
        Assert.Single(Shelf.Reindex().Damaged);
        Assert.Throws<DomainError>(()=>Shelf.Get(k.Key));
    }

    [Fact]
    public void AResavedDefinitionKeepsItsSourceEvenWhenItIsOffline()
    {
        var m=Imported();
        Save(m);
        var c=Apply(Circuit.LabA(),Plans.Propose(Shelf,Circuit.LabA(),m).Edits);
        var draft=LibraryTools.Draft(Shelf,c,new(Format:"definition",Key:m.Key,
            Info:new("Next","Derivative",Credit:Allowed with {Changes="Adapted version"})));
        Assert.Equal(m.Key,draft.Manifest.Info.Parent);
        Save(draft.Manifest);
        Assert.Equal(new[]{m.Key,"Next@1"},Shelf.Share("Next@1").Select(x=>x.Key));
        File.Delete(Path.Combine(temp.FullName,Manifest.Hash(m.Key)+".mrblueprint"));
        Assert.Throws<DomainError>(()=>Shelf.Share("Next@1"));
        var uncertain=Imported("Unclear");
        Save(uncertain with {Info=uncertain.Info with {Credit=Allowed with {Licence="MIT?"}}});
        Assert.Throws<DomainError>(()=>Shelf.Share(uncertain.Key));
    }

    [Fact]
    public void SaveASheetAsAnIndependentPassiveBlock()
    {
        var drawing=Apply(Circuit.LabA(),Exercise.LoadedRc());
        var draft=LibraryTools.Draft(Shelf,drawing,new(Format:"drawing",Info:new("Hand","My drawing")));
        Save(draft.Manifest);
        var saved=Shelf.Get("Hand@1");
        Assert.Equal(3,saved.Model.Devices!.Length);
        Assert.Equal(Shelf.Get("Divider@1").ModelHash,saved.ModelHash);
        Assert.Equal(2.5,Plans.Measure(saved).FinalV!.Value,5);
        var blank=Circuit.LabA();
        var installed=Apply(blank,Plans.Propose(Shelf,blank,saved).Edits);
        Assert.Equal(3,Network.Resolve(installed).Devices.Length);
        Assert.Throws<DomainError>(()=>DrawingExport.Capture(installed));
        Assert.Throws<DomainError>(()=>DrawingExport.Capture(blank));
    }

    [Fact]
    public void TransferLayoutAndExperimentIndependently()
    {
        var drawing=Apply(Circuit.LabA(),Exercise.LoadedRc());
        var built=Apply(drawing,Plans.Propose(Shelf,drawing,Shelf.Get("RcBench@1")).Edits);
        Assert.Empty(Continuity.Inspect(built).Actual.Issues);
        var layout=LibraryTools.Draft(Shelf,built,new(Format:"layout",Info:new("Mine","My layout")));
        Save(layout.Manifest);
        var experiment=LibraryTools.Draft(Shelf,built,new(Format:"experiment",Info:new("Test","My setup"),
            Experiment:Setup.Preset(Fixture.Filter) with {Ohms=2200}));
        Save(experiment.Manifest);
        var fresh=Apply(drawing,Plans.Propose(Shelf,drawing,Shelf.Get("Mine@1")).Edits);
        var wrong=drawing with {Drawing=drawing.Drawing with {Symbols=drawing.Drawing.Symbols.SetItem("R1",
            new(Shape.Capacitor,new(-7,-6),Value:10,Unit:"uF"))}};
        Assert.Equal("LAYOUT_MODEL_MISMATCH",Assert.Throws<DomainError>(()=>Plans.Propose(Shelf,wrong,layout.Manifest)).Code);
        Assert.Equal(Wire.Encode(built.Board.Seats),Wire.Encode(fresh.Board.Seats));
        Assert.Equal("BOARD_NOT_EMPTY",Assert.Throws<DomainError>(()=>Plans.Propose(Shelf,fresh,layout.Manifest)).Code);
        var view=new Session(Session.New(new(Operation.Create))).Dispatch(new(Operation.Inspect));
        var run=Experiment.Capture(view,Shelf.Get("Test@1").Model.Experiment!);
        Assert.Equal(2200,run.Setup.Ohms);
    }
}
