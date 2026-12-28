using Workshop.Core;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class DrawingTests
{
    private readonly Session session=new(Session.New(new(Operation.Create)));
    private Reply Do(params Edit[] edits)
    {
        var r=session.Dispatch(new(Operation.Apply,session.Revision,Guid.NewGuid().ToString(),edits,session.Id));
        Assert.True(r.Ok,r.Code+" "+r.Detail);
        return r;
    }

    [Fact]
    public void CrossingsOnlyJoinExplicitlyAndLayoutIsIndependent()
    {
        var before=Do(new Edit(Change.Draw,"A",Symbol:new(Shape.Dot,new(0,-4))),
            new(Change.Draw,"B",Symbol:new(Shape.Dot,new(0,4))),
            new(Change.Draw,"C",Symbol:new(Shape.Dot,new(-4,0))),
            new(Change.Draw,"D",Symbol:new(Shape.Dot,new(4,0))),
            new(Change.Route,"W1",Link:new("A.1","B.1")),new(Change.Route,"W2",Link:new("C.1","D.1")));
        var nets=before.Schematic!.Nets;
        Assert.NotEqual(nets["A.1"],nets["C.1"]);
        var joined=Do(new Edit(Change.Draw,"J",Symbol:new(Shape.Dot,new(0,0))),
            new(Change.Erase,"W1"),new(Change.Erase,"W2"),
            new(Change.Route,"W3",Link:new("A.1","J.1")),new(Change.Route,"W4",Link:new("B.1","J.1")),
            new(Change.Route,"W5",Link:new("C.1","J.1")),new(Change.Route,"W6",Link:new("D.1","J.1")));
        Assert.Single(joined.Schematic!.Nets.Values.Distinct());
        var undone=session.Dispatch(new(Operation.Undo,2,"undo",ProjectId:session.Id));
        Assert.Equal(nets,undone.Schematic!.Nets);
        var moved=Do(new Edit(Change.Layout,"C",At:new(2,-4),Turns:2,Mirror:true));
        Assert.Equal(nets,moved.Schematic!.Nets);
        Assert.Contains(moved.Schematic.Issues,i=>i.Code=="GROUND_MISSING");
    }

    [Fact]
    public void NamesAndBusLanesAreIndependent()
    {
        var r=Do(new Edit(Change.Draw,"L",Symbol:new(Shape.Label,new(5,5),Name:"DATA1")),
            new(Change.Draw,"BusA",Symbol:new(Shape.Bus,new(0,0),Name:"DATA",Width:4)),
            new(Change.Draw,"BusB",Symbol:new(Shape.Bus,new(10,10),Name:"DATA",Width:4)));
        var nets=r.Schematic!.Nets;
        Assert.Equal(nets["L.1"],nets["BusA.1"]);
        Assert.Equal(nets["L.1"],nets["BusB.1"]);
        Assert.NotEqual(nets["BusA.0"],nets["BusB.1"]);
    }

    [Fact]
    public void BlockPortsResolveToPrivateMemberPins()
    {
        var r=Do(new Edit(Change.Extract,"load",Selection:["R2","C1"],Ports:new(){{"signal","out"},{"return","gnd"}}),
            new(Change.Draw,"X1",Symbol:new(Shape.Block,new(4,4),Name:"load@1")),
            new(Change.Draw,"X2",Symbol:new(Shape.Block,new(4,8),Name:"load@1")));
        var nets=r.Schematic!.Nets;
        Assert.Equal(nets["X1.signal"],nets["X1/C1.1"]);
        Assert.NotEqual(nets["X1.signal"],nets["X2.signal"]);
        Assert.Equal(4,r.Schematic.Devices.Length);
    }

    [Fact]
    public void RemovingAProbedSymbolKeepsAnUnboundProbe()
    {
        var r=Do(Exercise.LoadedRc());
        Assert.Empty(r.Schematic!.Issues);
        var moved=Do(new Edit(Change.Layout,"C1",At:new(7,0),Turns:1,Mirror:true));
        Assert.Equal(r.Schematic.Nets,moved.Schematic!.Nets);
        var missing=Do(new Edit(Change.Erase,"C1"),new(Change.Draw,"Q",Symbol:new(Shape.Missing,new(0,0))));
        Assert.Contains(missing.Schematic!.ProbeIssues,i=>i.Code=="PROBE_UNBOUND" && i.Target=="B" && i.Advice.Contains("C1.1"));
        Assert.Contains(missing.Schematic.Issues,i=>i.Code=="MODEL_MISSING" && i.Target=="Q");
        Assert.Contains(missing.Schematic.Issues,i=>i.Code=="DANGLING");
    }
}
