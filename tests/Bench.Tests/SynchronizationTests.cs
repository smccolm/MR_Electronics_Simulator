using Workshop.Core;
using Workshop.Projects;
using Workshop.Ngspice;
using Xunit;

namespace Workshop.Tests;

public class SynchronizationTests
{
    private static Circuit Build(params Edit[] edits)=>Apply(Circuit.LabA(),edits);
    private static Circuit Apply(Circuit c,Edit[] edits)=>edits.Aggregate(c,(state,e)=>state.Apply(e));
    private static Edit Mount(string id,string part,string hole)=>new(Change.MountPart,id,First:hole,Definition:part);
    private static Circuit Source(Circuit c,string pos,string neg,string channel)=>
        Apply(c,[new(Change.AddPart,"V1",5,"V",Member:"step",First:pos,Second:neg),
            new(Change.Clip,"A",First:pos),new(Change.Clip,"B",First:channel),new(Change.Clip,"Ref",First:neg)]);
    private static async Task Compare(Circuit built)
    {
        var report=Continuity.Inspect(built);
        Assert.True(report.Matches,Wire.Encode(report.Differences));
        var pins=report.Contacts.Where(p=>p.Intended!=null).ToArray();
        foreach(var a in pins)
        foreach(var b in pins)Assert.Equal(a.Intended==b.Intended,a.Actual==b.Actual);
        var id=Guid.NewGuid();
        var actual=(await Analysis.RunAsync(id,1,built,physical:true)).Raw;
        var expected=(await Analysis.RunAsync(id,1,built)).Raw;
        Assert.Equal(expected.DcA,actual.DcA,7);
        Assert.Equal(expected.DcB,actual.DcB,7);
        foreach(var t in new[]{.5,5,10,30,50})Assert.Equal(expected.At(t),actual.At(t),7);
    }

    [Fact]
    public async Task ManualFitLockAndBatchSurviveReplayAndRejectAConcurrentEdit()
    {
        var journal=Session.New(new(Operation.Create,Title:"Reverse"));
        var session=new Session(journal,p=>journal=p);
        Reply Commit(params Edit[] steps)=>session.Dispatch(new(Operation.Apply,session.Revision,
            Guid.NewGuid().ToString(),steps,session.Id));
        SyncReview Read()=>session.Dispatch(new(Operation.Synchronize,session.Revision,ProjectId:session.Id)).Sync!;
        Assert.True(Commit([..Exercise.LoadedRc(),new(Change.Rate,"R2",2000,"ohm")]).Ok);
        var snapshot=journal;
        var proposal=Read().ToBoard;
        Assert.Same(snapshot,journal);
        Assert.True(Commit(proposal.Steps.Single(s=>s.Target=="R1").Edits).Ok);
        var stale=new Request(Operation.Apply,session.Revision,"stale",Read().ToBoard.Edits,session.Id);
        var manual=Commit(new(Change.Fit,"R1",First:"A3",Second:"A8"),new(Change.Clamp,"R1"));
        Assert.Equal("REVISION_CONFLICT",session.Dispatch(stale).Code);
        Assert.Equal("REVISION_CONFLICT",session.Dispatch(new(Operation.Synchronize,2,ProjectId:session.Id)).Code);
        var remaining=Read().ToBoard;
        Assert.DoesNotContain(remaining.Edits,e=>e.Target=="R1");
        var final=Commit(remaining.Edits);
        var board=final.Circuit!;
        Assert.Equal("A3",board.Board.Seats["R1"].First);
        Assert.Equal(2000m,board.Board.Seats["R2"].Value);
        await Compare(board);
        Assert.Empty(Read().ToBoard.Edits);
        var replay=new Session(journal);
        var undo=replay.Dispatch(new(Operation.Undo,replay.Revision,"back",ProjectId:replay.Id));
        Assert.Equal(Wire.Encode(manual.Circuit),Wire.Encode(undo.Circuit));
        var redo=replay.Dispatch(new(Operation.Redo,replay.Revision,"again",ProjectId:replay.Id));
        Assert.Equal(Wire.Encode(board),Wire.Encode(redo.Circuit));
    }

    [Theory]
    [InlineData("diode")]
    [InlineData("capacitor")]
    [InlineData("switch")]
    [InlineData("nand")]
    [InlineData("supply")]
    public async Task RebuildPhysicalPackagesAndProbesFromOnlyTheSheet(string example)
    {
        const string r="CFR-25JB-52-1K";
        var c=example switch
        {
            "diode"=>Source(Build(Mount("R1",r,"A3"),Mount("D1","1N4148-TAP","B7")),"C3","C10","B7"),
            "capacitor"=>Source(Build(Mount("R1",r,"A3"),Mount("C1","ECEA1EKS100","B7")),"D3","D8","B7"),
            "switch"=>Source(Build(Mount("S1","B3F-1000","F7"),Mount("R1",r,"G9")),"D7","H13","D9"),
            "supply"=>Build(new(Change.AddSupply,"PS1",First:"A4",Second:"A9",Supply:new(Volts:5,Amps:.2m,Enabled:true)),
                new(Change.AddPart,"R1",10,"ohm",Member:"resistor",First:"D4",Second:"D9"),
                new(Change.Clip,"A",First:"A4"),new(Change.Clip,"B",First:"E4"),new(Change.Clip,"Ref",First:"E9")),
            _=>Source(Build(Mount("U1","SN74HC00N","F7")),"P1","N1","F9")
        };
        if(example=="nand")
        {
            int n=2;
            foreach(var socket in new[]{"A7","I13","I7","I10","A12","A9","I8","I11","A11","A8"})
            {
                c=c.Apply(new(Change.Jumper,"J"+n,First:socket,Second:"PNPPPPNNNN"[n-2].ToString()+n));
                n++;
            }
        }
        var sheet=c.Apply(BoardDrawing.Preview(c).Edit!) with {Board=Placement.Empty};
        var proposal=Planner.Propose(sheet);
        Assert.True(proposal.Complete,Wire.Encode(proposal.Constraints));
        Assert.InRange(proposal.Attempts,1,Planner.Budget);
        var actual=Apply(sheet,proposal.Edits);
        Assert.Equal(Wire.Encode(proposal.Preview),Wire.Encode(actual.Board));
        foreach(var (id,part) in c.Board.Seats.Where(p=>p.Value.Package!=null))
            Assert.Equal(part.Package!.Number,actual.Board.Seats[id].Package!.Number);
        Assert.True(Planner.Blueprint(sheet).Complete);
        await Compare(actual);
    }

    [Fact]
    public void OppositeDirectionsPreserveLayoutAndRespectSeparateLocks()
    {
        var c=Build(Exercise.LoadedRc());
        c=Apply(c,Synchronization.Review(c).ToBoard.Edits);
        var moved=c.Apply(new(Change.Layout,"R2",At:new(10,0),Turns:1))
            .Apply(new(Change.BoardRate,"R2",2200,"ohm"));
        var options=Synchronization.Review(moved);
        Assert.Single(options.ToBoard.Steps);
        Assert.Single(options.ToDrawing.Steps);
        var useBoard=Apply(moved,options.ToDrawing.Edits);
        Assert.Same(moved.Drawing.Links,useBoard.Drawing.Links);
        Assert.Equal(new Grid(10,0),useBoard.Drawing.Symbols["R2"].At);
        Assert.Equal(2200m,useBoard.Drawing.Symbols["R2"].Value);
        Assert.True(Continuity.Inspect(useBoard).Matches);
        var useSheet=Apply(moved,options.ToBoard.Edits);
        Assert.Equal(1000m,useSheet.Board.Seats["R2"].Value);
        Assert.True(Continuity.Inspect(useSheet).Matches);
        var frozen=moved.Apply(new(Change.Protect,"R2")).Apply(new(Change.Clamp,"R2"));
        var review=Synchronization.Review(frozen);
        Assert.Empty(review.ToDrawing.Edits);Assert.Empty(review.ToBoard.Edits);
        Assert.Contains(review.ToBoard.Conflicts,i=>i.Code=="LOCK_CONFLICT");
        Assert.Contains(review.ToDrawing.Conflicts,i=>i.Code=="LOCKED");
        Assert.Throws<DomainError>(()=>Apply(frozen,options.ToDrawing.Edits));
        Assert.Throws<DomainError>(()=>Apply(frozen,options.ToBoard.Edits));
    }

    [Fact]
    public void RetainSplitRailObstaclesColorsAndLockedPartWhenAddingJumper()
    {
        var c=Build(Exercise.LoadedRc());
        c=Apply(c,Planner.Propose(c).Edits);
        var broken=c.Apply(new(Change.Fit,"R1",First:"P16",Second:"A10"))
            .Apply(new(Change.Clamp,"R1")).Apply(new(Change.Recolor,"J1",Color:"123456"))
            .Apply(new(Change.Clamp,"J1"));
        var repair=Synchronization.Review(broken).ToBoard;
        Assert.Contains(repair.Edits,e=>e.Kind==Change.Jumper);
        Assert.DoesNotContain(repair.Edits,e=>e.Target is "R1" or "J1");
        var result=Apply(broken,repair.Edits);
        Assert.True(Continuity.Inspect(result).Matches);
        Assert.Equal(broken.Board.Seats["J1"],result.Board.Seats["J1"]);
        var impossible=broken.Apply(new(Change.Jumper,"Bridge",First:"P2",Second:"N3"))
            .Apply(new(Change.Clamp,"Bridge")).Apply(new(Change.Clamp,"V1"));
        var blocked=Synchronization.Review(impossible).ToBoard;
        Assert.Empty(blocked.Edits);
        Assert.Contains(blocked.Conflicts,i=>i.Code=="LOCK_CONFLICT");
    }

    [Fact]
    public void RecognizeEquivalentResistorSwapWithoutEditsAndRefuseAmbiguousIds()
    {
        var sheet=Build(Exercise.LoadedRc());
        var board=Apply(sheet,Planner.Propose(sheet).Edits);
        var swapped=Apply(board,[new(Change.Unseat,"R1"),new(Change.Unseat,"R2"),
            new(Change.Fit,"R2",First:"P5",Second:"A10"),new(Change.Fit,"R1",First:"D12",Second:"N15")]);
        var review=Synchronization.Review(swapped);
        Assert.True(review.Equivalent);
        Assert.Empty(review.ToBoard.Edits);
        Assert.Empty(review.ToDrawing.Edits);
        var extra=sheet.Apply(new(Change.AddPart,"R9",1000,"ohm",Member:"resistor",First:"A5",Second:"A10"));
        var ambiguous=Synchronization.Review(extra);
        Assert.Contains(ambiguous.ToBoard.Conflicts,i=>i.Code=="AMBIGUOUS_MATCH");
        Assert.Empty(ambiguous.ToBoard.Edits);
        Assert.True(ambiguous.ToDrawing.ReplacesDrawing);
    }
}
