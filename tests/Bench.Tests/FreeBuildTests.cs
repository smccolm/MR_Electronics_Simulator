using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class FreeBuildTests
{
    private readonly Session session=new(Session.New(new(Operation.Create)));
    private Reply EditBoard(params Edit[] edits) =>session.Dispatch(new(Operation.Apply,session.Revision,
        Guid.NewGuid().ToString(),edits,session.Id));
    private Reply History(Operation operation)=>session.Dispatch(new(operation,session.Revision,
        Guid.NewGuid().ToString(),ProjectId:session.Id));
    private static Edit Part(string id,string model,decimal value,string unit,string a,string b)=>
        new(Change.AddPart,id,value,unit,Member:model,First:a,Second:b);
    private static Edit WireAt(string id,string a,string b,string? color=null)=>
        new(Change.Jumper,id,First:a,Second:b,Color:color);

    [Fact]
    public async Task BuildAndMeasureWithNoDrawing()
    {
        var parts=EditBoard(Part("V1","step",5,"V","P1","N1"),Part("R1","resistor",1000,"ohm","A3","A8"),
            Part("R2","resistor",1000,"ohm","D9","D14"),Part("C1","capacitor",10,"uF","C8","N8"));
        Assert.True(parts.Ok,parts.Code);
        Assert.Contains(parts.Assembly!.Actual.Issues,i=>i.Code=="FLOATING");
        var build=EditBoard(WireAt("J1","P3","B3","#E84836"),WireAt("J2","B8","B9","297ada"),
            WireAt("J3","B14","N14","191f28"),new(Change.Clip,"A",First:"P2"),
            new(Change.Clip,"B",First:"C8"),new(Change.Clip,"Ref",First:"N2"));
        Assert.True(build.Ok,build.Code);
        Assert.Empty(build.Circuit!.Drawing.Symbols);
        Assert.False(build.Assembly!.HasDrawing);
        Assert.Empty(build.Assembly.Differences);
        Assert.Empty(build.Assembly.Actual.Issues);
        var m=await Analysis.RunAsync(session.Id,build.Revision,build.Circuit,physical:true);
        Assert.Equal(2.5,m.Raw.DcB,6);
        Assert.InRange(m.Raw.At(5),1.57,1.59);
        var paint=EditBoard(new Edit(Change.Recolor,"board",Selection:["J1","J3"],Color:"#fEaBCd"));
        Assert.Equal("feabcd",paint.Circuit!.Board.Seats["J1"].Color);
        Assert.Equal("feabcd",paint.Circuit.Board.Seats["J3"].Color);
        Assert.Equal(build.ElectricalRevision,paint.ElectricalRevision);
        Assert.Equal(Wire.Encode(build.Assembly),Wire.Encode(paint.Assembly));
        Assert.Equal(build.ElectricalRevision,History(Operation.Undo).ElectricalRevision);
        Assert.Equal(build.ElectricalRevision,History(Operation.Redo).ElectricalRevision);
        var rate=EditBoard(new Edit(Change.BoardRate,"R1",1500,"ohm"));
        Assert.Equal(rate.Revision,rate.ElectricalRevision);
        var changed=await Analysis.RunAsync(session.Id,rate.Revision,rate.Circuit!,physical:true);
        Assert.Equal(2,changed.Raw.DcB,6);
        var moved=EditBoard(new Edit(Change.Fit,"R1",First:"A4",Second:"A8"));
        Assert.Equal(1500m,moved.Circuit!.Board.Seats["R1"].Value);
        Assert.Equal("feabcd",EditBoard(WireAt("J1","P4","B4")).Circuit!.Board.Seats["J1"].Color);
    }

    [Fact]
    public void BadInputsAreAtomicAndLocksProtectTheWholeSelection()
    {
        var placed=EditBoard(Part("R1","resistor",470,"ohm","A1","A5"),
            WireAt("J1","C2","C3"),WireAt("J2","D3","D5"),new(Change.Clamp,"J2"));
        Assert.True(placed.Ok,placed.Code);
        Assert.Null(placed.Circuit!.Board.Seats["J1"].Color);
        Assert.Equal("LOCKED",EditBoard(new Edit(Change.Recolor,"board",Selection:["J1","J2"],Color:"#0088ff")).Code);
        Assert.Equal("INVALID_WIRE_COLOR",EditBoard(WireAt("J3","A6","A7","red")).Code);
        Assert.Equal("COLOR_REQUIRES_JUMPER",EditBoard(new Edit(Change.Recolor,"R1",Color:"888888")).Code);
        Assert.Equal("INVALID_RATING",EditBoard(Part("C1","capacitor",0,"uF","H1","H5")).Code);
        Assert.Equal("UNIT_MISMATCH",EditBoard(Part("C1","capacitor",22,"V","H1","H5")).Code);
        Assert.Equal("ID_TAKEN",EditBoard(new Edit(Change.Draw,"R1",Symbol:new(Shape.Resistor,default,Value:10,Unit:"ohm"))).Code);
        Assert.Equal("OCCUPIED",EditBoard(Part("R2","resistor",100,"ohm","A1","A7")).Code);
        Assert.Equal(placed.Revision,session.Revision);
        Assert.Null(session.Dispatch(new(Operation.Inspect)).Circuit!.Board.Seats["J1"].Color);
    }

    [Fact]
    public void FreePartsNeverRewriteAnExerciseAndRepairsRetainWireColors()
    {
        var drawing=EditBoard(Exercise.LoadedRc());
        var built=EditBoard(Planner.Propose(drawing.Circuit!).Edits);
        Assert.True(built.Assembly!.Matches);
        var open=EditBoard(WireAt("J1","B11","C12","aa44dd"));
        var repair=Planner.Propose(open.Circuit!);
        Assert.True(repair.Complete);
        Assert.Equal("aa44dd",EditBoard(repair.Edits).Circuit!.Board.Seats["J1"].Color);
        EditBoard(new Edit(Change.KeepBuild,"lesson"));
        var extra=EditBoard(Part("R3","resistor",200,"ohm","F20","F24"),new(Change.Recolor,"J1",Color:"001122"));
        Assert.Equal(Wire.Encode(drawing.Circuit!.Drawing),Wire.Encode(extra.Circuit!.Drawing));
        Assert.Contains(extra.Assembly!.Differences,i=>i.Code=="BOARD_ONLY");
        Assert.Empty(Planner.Propose(extra.Circuit).Edits);
        var restored=EditBoard(new Edit(Change.RecallBuild,"lesson"));
        Assert.Equal("aa44dd",restored.Circuit!.Board.Seats["J1"].Color);
        Assert.True(restored.Assembly!.Matches);
    }
}
