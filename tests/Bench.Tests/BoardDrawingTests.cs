using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class BoardDrawingTests
{
    private static Edit[] ManualRc()=>
    [
        new(Change.AddPart,"V1",5,"V",Member:"step",First:"P1",Second:"N1"),
        new(Change.AddPart,"R1",1000,"ohm",Member:"resistor",First:"A3",Second:"A8"),
        new(Change.AddPart,"R2",1000,"ohm",Member:"resistor",First:"D9",Second:"D14"),
        new(Change.AddPart,"C1",10,"uF",Member:"capacitor",First:"C8",Second:"N8"),
        new(Change.Jumper,"J1",First:"P3",Second:"B3"),
        new(Change.Jumper,"J2",First:"B8",Second:"B9"),
        new(Change.Jumper,"J3",First:"B14",Second:"N14"),
        new(Change.Clip,"A",First:"P2"),new(Change.Clip,"B",First:"C8"),new(Change.Clip,"Ref",First:"N2")
    ];
    private static Circuit Build(params Edit[] edits)=>edits.Aggregate(Circuit.LabA(),(c,e)=>c.Apply(e));

    [Fact]
    public async Task BoardAndGeneratedLadderHaveIdenticalMeasurements()
    {
        var c=Build(ManualRc());
        var preview=BoardDrawing.Preview(c);
        Assert.Empty(preview.Warnings);
        Assert.Empty(preview.Changes);
        Assert.Empty(c.Drawing.Symbols);
        var after=c.Apply(preview.Edit!);
        Assert.Same(c.Board,after.Board);
        Assert.Equal(Wire.Encode(preview.Sheet),Wire.Encode(after.Drawing));
        Assert.Contains(after.Drawing.Symbols.Values,s=>s.Shape==Shape.Dot);
        Assert.True(Continuity.Inspect(after).Matches);
        Assert.Equal(3,preview.Paths.Length);
        foreach(var (channel,name,jumper) in new[]{("A","VIN","J1"),("B","OUT","J2"),("Ref","GND","J3")})
        {
            var path=preview.Paths.Single(p=>p.Name==name);
            Assert.Contains(channel,path.Probes);
            Assert.Contains(path.Jumpers,j=>j.Id==jumper);
        }
        var id=Guid.NewGuid();
        var bench=(await Analysis.RunAsync(id,1,c,physical:true)).Raw;
        var sheet=(await Analysis.RunAsync(id,2,after)).Raw;
        Assert.Equal(2.5,sheet.DcB,8);
        Assert.Equal(bench.DcA,sheet.DcA,8);
        Assert.Equal(bench.DcB,sheet.DcB,8);
        Assert.Equal(bench.Ms,sheet.Ms);
        for(int i=0;i<bench.Ms.Length;i++)
        {
            Assert.InRange(Math.Abs(bench.A[i]-sheet.A[i]),0,1e-8);
            Assert.InRange(Math.Abs(bench.B[i]-sheet.B[i]),0,1e-8);
        }
    }

    [Fact]
    public void ChangingRailsKeepsIntentAndReplacementRequiresExplicitConsent()
    {
        var c=Build(ManualRc());
        var first=BoardDrawing.Preview(c).Edit!;
        var original=c.Apply(first);
        var across=original.Apply(new(Change.Jumper,"J1",First:"P16",Second:"B3"));
        Assert.True(Continuity.Inspect(across).Matches);
        var broken=across.Apply(new(Change.Jumper,"J1",First:"Q16",Second:"B3"));
        var draft=BoardDrawing.Preview(broken);
        Assert.Same(original.Drawing,broken.Drawing);
        Assert.Contains(draft.Changes,d=>d.Code=="OPEN");
        Assert.Equal("DRAWING_CONFLICT",Assert.Throws<DomainError>(()=>broken.Apply(first)).Code);
        Assert.Equal("replace",draft.Edit!.Member);
        Assert.Equal(Wire.Encode(draft.Sheet),Wire.Encode(broken.Apply(draft.Edit).Drawing));
        var locked=broken.Apply(new(Change.Protect,"C1"));
        Assert.Null(BoardDrawing.Preview(locked).Edit);
        Assert.Equal("LOCKED",Assert.Throws<DomainError>(()=>locked.Apply(draft.Edit)).Code);
        Assert.Equal("GENERATOR_VERSION",Assert.Throws<DomainError>(()=>broken.Apply(draft.Edit with {Version=3})).Code);
    }

    [Fact]
    public void MultiPinAndIsolatedStripsRemainDistinct()
    {
        var c=Build(new(Change.MountPart,"U1",First:"F2",Definition:"SN74HC00N"),
            new(Change.Jumper,"J1",First:"P1",Second:"A17"),new(Change.Clip,"B",First:"B17"));
        var d=BoardDrawing.Preview(c);
        Assert.Equal(15,d.Paths.Length);
        Assert.Equal(14,d.Paths.Count(p=>p.Contacts.Any(t=>t.Pin.StartsWith("U1."))));
        Assert.Contains(d.Warnings,i=>i.Code=="OPEN_PIN");
        Assert.Contains(d.Warnings,i=>i.Code=="ISOLATED_NET");
        Assert.Equal(Shape.Nand,d.Sheet.Symbols["U1"].Shape);
        var isolated=d.Paths.Single(p=>p.Probes.Contains("B"));
        Assert.Equal(d.Network.B,d.Network.Nets[isolated.Anchor]);
        Assert.Equal("J1",Assert.Single(isolated.Jumpers).Id);
        Assert.DoesNotContain(Continuity.Inspect(c.Apply(d.Edit!)).Differences,i=>i.Code=="PROBE_MISMATCH");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GeneratedScopeIgnoresAnIsolatedSpareButKeepsItsPins(bool led)
    {
        var c=Build(ManualRc())
            .Apply(led?new Edit(Change.MountPart,"LED3",Definition:"WP710A10ID",First:"J18"):
                new Edit(Change.AddPart,"R3",1000,"ohm",Member:"resistor",First:"J18",Second:"J22"))
            .Apply(new(Change.Clip,"C",First:"J18")).Apply(new(Change.Clip,"B"));
        var generated=c.Apply(BoardDrawing.Preview(c).Edit!);
        var sheet=Network.Resolve(generated);
        Assert.Empty(sheet.Issues);
        Assert.Equal(sheet.Nets[led?"LED3.1":"R3.1"],sheet.C);
        Assert.Contains(sheet.ProbeIssues,w=>w.Target=="C" && w.Code=="PROBE_FLOATING");
        var id=Guid.NewGuid();
        var board=await Analysis.RunAsync(id,1,generated,physical:true);
        var drawing=await Analysis.RunAsync(id,1,generated);
        Assert.Equal(board.Raw.DcA,drawing.Raw.DcA,6);
        Assert.Empty(drawing.Raw.B);Assert.Empty(drawing.Raw.C);
    }

    [Fact]
    public async Task GeneratedSupplyRetainsCurrentLimit()
    {
        var c=Build(new(Change.AddSupply,"PS1",First:"A4",Second:"A9",Supply:new(Volts:5,Amps:.2m,Enabled:true)),
            new(Change.AddPart,"R1",10,"ohm",Member:"resistor",First:"D4",Second:"D9"),
            new(Change.Clip,"A",First:"A4"),new(Change.Clip,"B",First:"E4"),new(Change.Clip,"Ref",First:"E9"));
        var after=c.Apply(BoardDrawing.Preview(c).Edit!);
        Assert.True(Continuity.Inspect(after).Matches);
        Assert.Equal(2,(await Analysis.RunAsync(Guid.NewGuid(),2,after)).Raw.DcB,8);
    }

    [Fact]
    public void CounterConnectsEveryTerminalByWireEvenWithoutLabelMatching()
    {
        var file=Path.Combine(AppContext.BaseDirectory,"555-CD4026-counter.mrlab");
        var session=new Session(Wire.Decode<Project>(File.ReadAllText(file)));
        var c=session.Dispatch(new(Operation.Inspect)).Circuit!;
        var d=BoardDrawing.Preview(c);
        Assert.True(Continuity.Inspect(c.Apply(d.Edit!)).Matches);
        Assert.True(d.Sheet.Symbols["U2"].SegmentBlock);
        Assert.True(d.Sheet.Symbols["DS1"].SegmentBlock);
        var pins=d.Sheet.Pins(c.Library);
        foreach(char segment in "ABCDEFG")
        {
            var driver=d.Paths.Single(p=>p.Name=="DRV_"+segment);
            var display=d.Paths.Single(p=>p.Name=="SEG_"+segment);
            var row=driver.Contacts.Concat(display.Contacts).Where(p=>!p.Pin.Contains('/'))
                .Select(p=>pins[p.Pin].Y).Distinct();
            Assert.Single(row);
        }
        var links=d.Sheet.Links.Values;
        foreach(var net in d.Paths)
        {
            var reached=new HashSet<string>{net.Anchor};
            int before;
            do
            {
                before=reached.Count;
                foreach(var edge in links)
                {
                    if(reached.Contains(edge.A))reached.Add(edge.B);
                    if(reached.Contains(edge.B))reached.Add(edge.A);
                }
            }while(before!=reached.Count);
            Assert.All(net.Contacts.Where(p=>!p.Pin.Contains('/')),p=>Assert.Contains(p.Pin,reached));
        }
    }

    [Fact]
    public void DraftIsReadOnlyAndGeneratedSheetReplaysAsOneEdit()
    {
        var journal=Session.New(new(Operation.Create,Title:"Manual board"));
        var session=new Session(journal,p=>journal=p);
        var board=session.Dispatch(new(Operation.Apply,0,"build",ManualRc(),session.Id));
        var snapshot=journal;
        var preview=session.Dispatch(new(Operation.Generate,1,ProjectId:session.Id));
        Assert.Same(snapshot,journal);
        Assert.Equal("REVISION_CONFLICT",session.Dispatch(new(Operation.Generate,0,ProjectId:session.Id)).Code);
        var result=session.Dispatch(new(Operation.Apply,1,"draw",[preview.Draft!.Edit!],session.Id));
        Assert.True(result.Ok);
        var reopened=new Session(journal);
        Assert.Equal(Wire.Encode(result.Circuit),Wire.Encode(reopened.Dispatch(new(Operation.Inspect)).Circuit));
        var undo=reopened.Dispatch(new(Operation.Undo,2,"undo",ProjectId:session.Id));
        Assert.Equal(Wire.Encode(board.Circuit),Wire.Encode(undo.Circuit));
        var redo=reopened.Dispatch(new(Operation.Redo,3,"redo",ProjectId:session.Id));
        Assert.Equal(Wire.Encode(result.Circuit),Wire.Encode(redo.Circuit));
    }
}
