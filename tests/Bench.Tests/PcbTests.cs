using Workshop.Core;
using Workshop.Projects;
using Workshop.Instruments;
using Xunit;

namespace Workshop.Tests;

public sealed class PcbTests
{
    [Theory]
    [InlineData("N")]
    [InlineData("D")]
    [InlineData("PW")]
    public void EveryPackageAndLayerCountHasContinuousRoutes(string code)
    {
        foreach(var count in new[]{2,4})
        {
            var l=new PcbLayout(code,code,count);
            foreach(var p in CopperCheck.Plans(l))
            {
                var b=Pcb.Build(p.Layout);
                var check=CopperCheck.Inspect(p.Layout);
                Assert.True(p.Allowed,code+"/"+count+"/"+p.Layout.Route+" "+Wire.Encode(check.Issues));
                Assert.True(check.Placed && check.ReachesTp1);
                Assert.Equal(19,b.Pads.Length);
                Assert.Equal(count,b.Stack.Length);
                Assert.Equal("U1.11",check.Path.First());Assert.Equal("TP1",check.Path.Last());
                if(p.Layout.Route=="Front")Assert.DoesNotContain("VY",check.Path);
                else
                {
                    Assert.Contains("VY",check.Path);
                    var planes=check.Planes.Where(c=>c.Id=="VY").ToArray();
                    Assert.Equal(count-2,planes.Length);
                    Assert.All(planes,c=>Assert.True(!c.Connected && c.Clearance>=CopperCheck.Minimum));
                }
                Assert.Equal(new[]{"U1.3","U1.5","U1.9"},b.Pads.Where(x=>x.Net=="P").Select(x=>x.Id));
                var imported=Kicad.Read(Kicad.Export(p.Layout));
                Assert.Equal(19,imported.Pads.Length);Assert.Empty(imported.Unsupported);
                Assert.Equal(b.Stack.Select(f=>f.Name),imported.Layers);
                Assert.All(b.Pads,pad=>Assert.Contains(imported.Pads,
                    d=>d.Pin==(pad.Id.StartsWith("U1.")?pad.Id:pad.Id+".1") && d.X==pad.At.X && d.Y==pad.At.Y && d.Net==pad.Net));
            }
        }
    }

    [Fact]
    public void FaultsArePhysicalAndSurviveVisibilityChanges()
    {
        var l=new PcbLayout();
        foreach(string name in new[]{"Ground","Power"})
        {
            var r=CopperCheck.Inspect(Pcb.Apply(l,new("fault",name)));
            Assert.False(r.Ok);Assert.True(r.ReachesTp1);
            Assert.Contains(r.Issues,i=>i.Code=="PLANE_SHORT");
            Assert.Contains(r.Islands,i=>i.Contains("U1.11") && i.Contains(name=="Ground"?"U1.7":"U1.14"));
        }
        var open=CopperCheck.Inspect(Pcb.Apply(l,new("fault","Open")));
        Assert.False(open.ReachesTp1);Assert.Contains(open.Issues,i=>i.Code=="UNROUTED");
        var b=Pcb.Build(l);
        foreach(var span in new[]{(1,2),(2,3),(4,1)})
        {
            var via=b.Vias.Single() with {Start=span.Item1,End=span.Item2};
            var invalid=CopperCheck.Inspect(l,b with {Vias=[via]});
            Assert.Contains(invalid.Issues,x=>x.Code=="VIA_SPAN");
            Assert.False(invalid.ReachesTp1);
        }
        var pad=b.Pads[0];
        var tooNear=pad with {Id="Hit",Net="B",At=new(pad.At.X+1700000,pad.At.Y)};
        Assert.Contains(CopperCheck.Inspect(l,b with {Pads=[..b.Pads,tooNear]}).Issues,i=>i.Code=="CLEARANCE");
        var hole=b.Holes[0];
        Assert.Contains(CopperCheck.Inspect(l with {ViaX=hole.At.X,ViaY=hole.At.Y}).Issues,i=>i.Code=="HOLE_CONFLICT");
        Assert.Throws<DomainError>(()=>Pcb.Apply(l,new("via",X:hole.At.X,Y:hole.At.Y)));
        var crossing=new TraceLine("Cross","Q",1,new(25*Pcb.Mm,10*Pcb.Mm),new(25*Pcb.Mm,15*Pcb.Mm),200000);
        Assert.Contains(CopperCheck.Inspect(l,b with {Tracks=[..b.Tracks,crossing]}).Issues,i=>i.Code=="COPPER_SHORT");
    }

    [Fact]
    public void ViewStateStaysOutOfCopperHistoryAndPackageRequiresPlacement()
    {
        var session=new Session(Session.New(new(Operation.Create)));
        var original=Wire.Encode(Pcb.Build(new()));
        var v=new PcbView(Net:"P",Visible:13,Opacity:[70,50,90,100],Gap:100);
        for(int i=1;i<=4;i++)
        {
            v=v with {Turns=i%4,Back=!v.Back};
            var r=session.Dispatch(new(Operation.BoardView,0,ProjectId:session.Id,View:v,Bookmark:"A"));
            Assert.True(r.Ok);Assert.Equal(0,r.Revision);Assert.False(r.CanUndo);
            Assert.Equal("P",r.Views!.First!.Net);Assert.Equal(0,r.Views.Current.Alpha(2));
            Assert.Equal(original,Wire.Encode(Pcb.Build(r.Circuit!.Layout)));
        }
        Assert.False(v.Back);Assert.Equal(0,v.Turns);
        var old=new PcbLayout();
        var changed=Pcb.Apply(old,new("package","PW"));
        Assert.Equal(original,Wire.Encode(Pcb.Build(changed)));
        Assert.False(CopperCheck.Inspect(changed).Placed);
        Assert.Throws<DomainError>(()=>Kicad.Export(changed));
        var placed=Pcb.Apply(changed,new("place"));
        Assert.True(CopperCheck.Inspect(placed).Ok);
        var locked=Pcb.Apply(placed,new("lock",Layer:2));
        Assert.Throws<DomainError>(()=>Pcb.Apply(locked,new("move",X:500000)));
        Assert.All(CopperCheck.Plans(locked),p=>Assert.False(p.Allowed));
        Assert.Throws<DomainError>(()=>new PcbView(Opacity:[255]).Validate());
    }

    [Fact]
    public void MoveRecomputesFanoutAndRejectsAHiddenMechanicalConflict()
    {
        var original=new PcbLayout();
        var moved=Pcb.Apply(original,new("move",X:1000000));
        var adjusted=Pcb.Apply(moved,new("via",X:28000000,Y:14000000));
        Assert.True(CopperCheck.Inspect(adjusted).Ok);
        var board=Pcb.Build(adjusted);
        Assert.Equal(16000000,board.Center.X);
        Assert.Equal(14000000,board.Vias.Single().At.Y);
        Assert.All(board.Tracks.Where(t=>t.Net=="Y"),t=>
            Assert.True(t.Start==board.Vias.Single().At || t.End==board.Vias.Single().At));
        var collision=board with {Holes=[new(board.Center,1500000)]};
        Assert.Contains(CopperCheck.Inspect(adjusted,collision).Issues,i=>i.Code=="BODY_CONFLICT");
        Assert.Throws<DomainError>(()=>Pcb.Apply(original,new("move",Y:8000000)));
        Assert.Equal(original,Pcb.Apply(Pcb.Apply(original,new("stack",Layer:2)),new("stack",Layer:4)));
    }

    [Fact]
    public void ForeignElementsAreReportedAndNeverEvaluated()
    {
        string source=Kicad.Export(new());
        var regular=Kicad.Read(source);
        var foreign=Kicad.Read(source.Replace("(fp_text reference \"U1\"","(model \"missing.step\") (fp_text reference \"U1\""));
        Assert.Contains("footprint/model",foreign.Unsupported);
        Assert.False(Kicad.Same(regular,foreign));
        Assert.Throws<DomainError>(()=>Kicad.Read(new string('(',90)));
        Assert.Throws<DomainError>(()=>Kicad.Read(source.Replace("(net 1 \"A\")","(net 2 \"A\")")));
    }
}
