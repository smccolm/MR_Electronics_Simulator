using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public sealed class BreadboardTests
{
    private static Request Create(bool links=false)=>new Request(Operation.Create,Title:"Station")
        {Breadboard=BreadboardType.Jameco3220,LinkRails=links};
    private static Circuit Start(bool links=false)=>
        new Session(Session.New(Create(links))).Dispatch(new(Operation.Inspect)).Circuit!;

    [Fact]
    public void FourSeparateBanksAndFourteenContinuousBusLines()
    {
        var deck=BoardMap.Jameco;
        Assert.Equal(3220,deck.Holes.Length);
        Assert.Equal(3220,deck.Holes.Select(p=>(p.X,p.Z2)).Distinct().Count());
        Assert.Equal(4*63*2+14,deck.Holes.Select(p=>p.Strip).Distinct().Count());
        foreach(var hole in deck.Holes)
            Assert.Equal(hole,deck.At(hole.X,hole.Z2));
        for(int i=1;i<=7;i++)
        foreach(char rail in "PN")
        {
            var first=deck.Get($"{rail}1-{i}");
            for(int j=2;j<=50;j++)Assert.Equal(first.Strip,deck.Get($"{rail}{j}-{i}").Strip);
            Assert.Equal(2d,deck.Get($"{rail}5-{i}").Distance(deck.Get($"{rail}6-{i}")));
        }
        for(int i=1;i<=4;i++)
        {
            Assert.Equal(deck.Get($"A63-{i}").Strip,deck.Get($"E63-{i}").Strip);
            Assert.NotEqual(deck.Get($"E63-{i}").Strip,deck.Get($"F63-{i}").Strip);
            Assert.Equal(3d,deck.Get($"E63-{i}").Distance(deck.Get($"F63-{i}")));
            var chip=Start().Apply(new(Change.MountPart,"U1",Definition:"NE555P",First:$"F63-{i}"));
            var pins=chip.Board.Seats["U1"].Sockets();
            Assert.Equal($"F60-{i}",pins[3]);
            Assert.Equal($"E63-{i}",pins[7]);
        }
    }

    [Fact]
    public void LayoutIsLocalToEachProjectAndSurvivesCopyAndUndo()
    {
        var dir=Directory.CreateTempSubdirectory("mr-boards-");
        try
        {
            string path=Path.Combine(dir.FullName,"Station.mrlab");
            var initial=Bridge.Invoke(path,Create(true));
            Assert.True(initial.Ok,initial.Detail);
            Assert.Equal(10,initial.Circuit!.Board.Seats.Count);
            var copy=ProjectFile.OpenCopy(path,dir.FullName,"Copy");
            var session=new Session(ProjectFile.Read(copy));
            var undone=session.Dispatch(new(Operation.Undo,1,"undo",ProjectId:session.Id));
            Assert.True(undone.Ok,undone.Detail);
            Assert.Same(BoardMap.Jameco,undone.Circuit!.Board.Layout);
            Assert.Empty(undone.Circuit.Board.Seats);
            var restored=session.Dispatch(new(Operation.Redo,2,"redo",ProjectId:session.Id));
            Assert.Equal(10,restored.Circuit!.Board.Seats.Count);
            var old=Session.New(new(Operation.Create));
            Assert.DoesNotContain("breadboard",Wire.Encode(old));
            var small=new Session(ProjectFile.Parse(Wire.Encode(old))).Dispatch(new(Operation.Inspect)).Circuit!;
            Assert.Same(BoardMap.Compact,small.Board.Layout);
            Assert.Equal("INVALID_SOCKET",Assert.Throws<DomainError>(()=>small.Apply(new(Change.Clip,"A",First:"A1-1"))).Code);
            Assert.Equal("INVALID_SOCKET",Assert.Throws<DomainError>(()=>undone.Circuit.Apply(new(Change.Jumper,"J1",First:"P1",Second:"E1-1"))).Code);
            Assert.Equal("INVALID_BREADBOARD",Assert.Throws<DomainError>(()=>Session.New(new Request(Operation.Create){LinkRails=true})).Code);
        }
        finally{dir.Delete(true);}
    }

    [Fact]
    public async Task RemovableLinksAndBindingPostsPowerFarEndOfFourthSection()
    {
        var c=Start(true)
            .Apply(new(Change.AddPart,"V1",5,"V",Member:"step",First:"VA",Second:"GND"))
            .Apply(new(Change.Jumper,"J11",First:"VA-L",Second:"P2-6"))
            .Apply(new(Change.Jumper,"J12",First:"GND-L",Second:"N2-6"))
            .Apply(new(Change.AddPart,"R1",1000,"ohm",Member:"resistor",First:"P50-4",Second:"A63-4"))
            .Apply(new(Change.AddPart,"R2",1000,"ohm",Member:"resistor",First:"D63-4",Second:"D57-4"))
            .Apply(new(Change.Jumper,"J13",First:"B57-4",Second:"N50-5"))
            .Apply(new(Change.Clip,"A",First:"P50-1"))
            .Apply(new(Change.Clip,"B",First:"C63-4"))
            .Apply(new(Change.Clip,"Ref",First:"N50-1"));
        var wired=c.Apply(BoardDrawing.Preview(c).Edit!);
        Assert.True(Continuity.Inspect(wired).Matches);
        var run=await Analysis.RunAsync(Guid.NewGuid(),1,wired,physical:true);
        Assert.Equal(5,run.Raw.DcA,6);
        Assert.Equal(2.5,run.Raw.DcB,6);
        var open=wired.Apply(new(Change.Unseat,"J7"));
        Assert.False(Continuity.Inspect(open).Matches);
        var shorted=wired.Apply(new(Change.Jumper,"J14",First:"P50-5",Second:"N49-4"));
        Assert.Contains(Continuity.Inspect(shorted).Actual.Issues,x=>x.Code=="SOURCE_SHORT");
    }

    [Fact]
    public void PlannerUsesTheSelectedDeck()
    {
        var c=Exercise.LoadedRc().Aggregate(Start(),(state,e)=>state.Apply(e));
        var plan=Planner.Blueprint(c);
        Assert.True(plan.Complete,Wire.Encode(plan.Constraints));
        Assert.Same(BoardMap.Jameco,plan.Preview!.Layout);
        Assert.True(Continuity.Inspect(plan.Edits.Aggregate(c,(state,e)=>state.Apply(e))).Matches);
    }
}
