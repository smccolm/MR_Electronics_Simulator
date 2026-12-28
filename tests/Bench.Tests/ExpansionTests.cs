using Workshop.Core;
using Workshop.Ngspice;
using Xunit;

namespace Workshop.Tests;

public class ExpansionTests
{
    private static Edit Part(string id,string number,string socket)=>
        new(Change.MountPart,id,Definition:number,First:socket);
    private static Edit Step(string a,string b,int v=5)=>new(Change.AddPart,"V1",v,"V",Member:"step",First:a,Second:b);
    private static Edit Rail(string a,string b)=>new(Change.AddSupply,"PS1",First:a,Second:b,Supply:new(Volts:5,Amps:.2m,Enabled:true));
    private static Edit Load(int id,string a,string b,int ohms)=>new(Change.AddPart,"R"+id,ohms,"ohm",Member:"resistor",First:a,Second:b);
    private static Circuit Measure(string a,string zero,params Edit[] edits)=>
        edits.Aggregate(Circuit.LabA(),(c,e)=>c.Apply(e)).Apply(new(Change.Clip,"A",First:a)).Apply(new(Change.Clip,"Ref",First:zero));

    private static async Task<double> Compare(Circuit c)
    {
        var physical=(await Analysis.RunAsync(Guid.NewGuid(),1,c,physical:true)).Raw;
        Assert.True(physical.A.Length>0);
        var linked=c.Apply(BoardDrawing.Preview(c).Edit!);
        Assert.True(Continuity.Inspect(linked).Matches);
        var drawing=(await Analysis.RunAsync(Guid.NewGuid(),2,linked,physical:false)).Raw;
        Assert.True(drawing.A.Length>0);
        Assert.Equal(physical.DcA,drawing.DcA,6);
        return physical.DcA;
    }

    [Fact]
    public async Task JunctionsAndNonpolarCeramics()
    {
        var rect=Measure("C7","C11",Step("A3","A11"),Part("D1","1N4007-E3/54","B3") with {Second="B7"},Load(1,"D7","D11",1000));
        Assert.InRange(await Compare(rect),4.39,4.40);
        var clamp=Measure("C7","C11",Step("A3","A11",10),Part("D1","BZX55C5V1-TAP","B11") with {Second="B7"},Load(1,"D3","D7",1000));
        Assert.InRange(await Compare(clamp),5.09,5.11);
        var ceramic=Measure("C7","C8",Step("A3","A8"),Part("C1","C315C104K5R5TA","B8") with {Second="B7"},Load(1,"D3","D7",1000));
        Assert.Equal(5,await Compare(ceramic),5);
        var trace=(await Analysis.RunAsync(Guid.NewGuid(),1,ceramic,physical:true)).Raw;
        Assert.InRange(trace.At(.1,"A"),3.0,3.3);
    }

    [Fact]
    public async Task FollowerAndSupplyClipping()
    {
        Circuit Buffer(int volts)=>Measure("I10","I13",Part("U1","LM358P","F10"),
            Rail("A10","J13"),Step("J12","H13",volts),new(Change.Jumper,"J1",First:"H10",Second:"H11"));
        Assert.Equal(1,await Compare(Buffer(1)),4);
        var loaded=Buffer(1).Apply(Load(1,"G10","G13",1000));
        Assert.InRange(Continuity.Inspect(loaded).Actual.Power!.Single().Amps,.00099,.00101);
        Assert.Equal(3.5,await Compare(Buffer(5)),4);
    }

    [Fact]
    public async Task IsolatedLightAndBlockedBeam()
    {
        Circuit Optical(string part,bool slot)=>Measure(slot?"C11":"C10",slot?"C10":"C11",
            Part("U1",part,"F10"),Step("J5","J11"),Load(1,"I5","I10",1000),
            Rail("A5",slot?"A10":"A11"),Load(2,"B5",slot?"B11":"B10",4700));
        var coupler=Optical("VO617A-3",false);
        Assert.InRange(await Compare(coupler),0,.1);
        var sensor=Optical("TCST2103",true);
        Assert.InRange(await Compare(sensor),1.2,1.4);
        Assert.InRange(await Compare(sensor.Apply(new(Change.Actuate,"U1",Text:"press"))),4.99,5.01);
    }

    [Fact]
    public async Task ThyristorFiresAndHoldsOnlyAboveHoldingCurrent()
    {
        var circuit=Measure("D12","D10",Part("Q1","2N5064G","B10"),Rail("A16","A10"),
            new(Change.Jumper,"J1",First:"C11",Second:"C16"),Load(1,"E12","E16",330));
        Assert.InRange(await Compare(circuit),.85,.86);
        var gated=Measure("D12","D10",Part("Q1","2N5064G","B10"),Rail("A16","A10"),
            Step("C11","C10",1),Load(1,"E12","E16",330));
        var live=new LiveScope(Guid.NewGuid(),1,gated,true);
        for(int i=0;i<10;i++)live.Advance(500);
        var cycle=live.Snapshot().Raw;
        Assert.InRange(cycle.At(0,"A"),4.99,5.01);
        Assert.InRange(cycle.At(20,"A"),.85,.86);
        Assert.InRange(cycle.At(40,"A"),.85,.86);
        foreach(int r in new[]{330,2200})
        {
            var flow=new PowerFlow([new("PS1","supply","V","0",5,.2m),new("V1","step","G","0",1),
                new("Q1","scr","A","0",.85m){Control=new("G","0")},new("R1","resistor","V","A",r)]);
            int node=flow.Node("A");
            Assert.InRange(flow.Solve(false)[node],4.99,5.01);
            Assert.InRange(flow.Solve(true)[node],.85,.86);
            Assert.Equal(r==330?.86:5,flow.Solve(false)[node],2);
        }
    }
}
