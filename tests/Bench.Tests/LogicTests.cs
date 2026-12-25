using Workshop.Core;
using Workshop.Instruments;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class LogicTests
{
    private readonly Circuit circuit=Circuit.LabA();
    private DigitalTrace Example(string id)=>DigitalEngine.Run(circuit,LogicDesign.Demo(circuit,id));

    [Fact]
    public void ExhaustNandAndArithmeticWithFlatIndependentReferences()
    {
        foreach(string name in new[]{"Xor","Half","Full"})
        {
            var net=LogicDesign.Flatten(circuit,name);
            Assert.Equal(name=="Xor"?4:name=="Half"?5:11,net.Gates.Length);
            var table=LogicTables.Generate(circuit,name);
            Assert.Equal(1<<net.Root.Inputs.Length,table.Rows.Length);
            foreach(var row in table.Rows)
            {
                int count=row.Inputs.Count(v=>v=='1');
                string expected=name=="Xor"?(count%2).ToString():$"{count%2}{count/2}";
                Assert.Equal(expected,row.Outputs);
                var page=new LogicPage(name,[new(0,row.Inputs,expected)]);
                var run=DigitalEngine.Run(circuit,page);
                Assert.True(run.Complete);Assert.True(Assert.Single(run.Samples).Passed);
                Assert.Equal(expected,run.Samples[0].Outputs);
            }
        }
        var full=LogicDesign.Flatten(circuit,"Full");
        Assert.Contains("H1/X/P",full.Nets);Assert.Contains("H2/X/P",full.Nets);
        var xor=LogicDesign.Flatten(circuit,"Xor");
        Assert.Equal(new[]{"3","5","9"},xor.PinMap["P"]);
        foreach(var (bits,expected) in new[]{("00","1110"),("01","1101"),("10","1011"),("11","0110")})
        {
            var state=DigitalEngine.Run(circuit,new("Xor",[new(0,bits)])).Final;
            Assert.Equal(expected,new string("PQRY".Select(p=>state[p.ToString()]).ToArray()));
        }
    }

    [Fact]
    public void FlatAdderAndTheTwoNanosecondXorHazard()
    {
        // Alternative full-adder built directly from XOR2, AND and OR primitives.
        var flat=new LogicBlock("Flat",["A","B","Cin"],["S","Cout"],[
            new("X1","Xor2",["A","B","P"]),new("X2","Xor2",["P","Cin","S"]),
            new("G1","And",["A","B","G"]),new("G2","And",["P","Cin","H"]),
            new("O","Or",["G","H","Cout"])]);
        var c=circuit.Apply(new(Change.DefineLogic,"Flat",Block:flat));
        var nested=LogicTables.Generate(c,"Full").Rows;
        Assert.Equal(nested,LogicTables.Generate(c,"Flat").Rows);
        var pulse=Example("Xor");
        Assert.Equal("010",new string(new long[]{203,204,206}.Select(t=>pulse.At("Y",t)).ToArray()));
        var ideal=DigitalEngine.Run(c,LogicDesign.Demo(c,"Xor") with {Timed=false});
        Assert.Equal('0',ideal.At("Y",204));
        Assert.Equal("1000",DigitalEngine.Run(c,new("Counter")).Samples[^1].Outputs);
        Assert.Equal("XXXX",DigitalEngine.Run(c,new("Counter",[new(0,"10")])).Samples[0].Outputs);
    }

    [Fact]
    public void ClockMemoryAndAllNextStates()
    {
        Assert.Equal("001110",string.Concat(Example("Latch").Samples.Select(s=>s.Outputs)));
        Assert.Equal("0011100",string.Concat(Example("FlipFlop").Samples.Select(s=>s.Outputs)));
        var register=Example("Register");
        Assert.Equal("1010",register.Samples[2].Outputs);
        Assert.Equal("1010",register.Samples[5].Outputs);
        Assert.Equal("0011",register.Samples[^1].Outputs);
        var counter=Example("Counter");
        Assert.Equal("1000",counter.Samples[^1].Outputs);
        foreach(string id in new[]{"Counter","Register"})
        {
            int count=id=="Counter"?32:512;
            for(int start=0;start<count;start+=64)
            {
                var table=LogicTables.Generate(circuit,id,start:start);
                Assert.Equal(count,table.Total);Assert.Equal("CLK",table.Clock);
                foreach(var row in table.Rows)
                {
                    int before=Convert.ToInt32(row.Before,2);
                    var next=row.Inputs[^1]=='0'?row.Before:id=="Counter"?LogicDesign.Binary((before+1)%16,4):row.Inputs[..4];
                    Assert.Equal(next,row.After);Assert.Equal(next,row.Outputs);
                }
            }
        }
        var unknown=DigitalEngine.Run(circuit,new("FlipFlop",[new(0,"00"),new(20,"11"),new(40,"0X"),new(60,"01")]));
        Assert.Equal("X",unknown.Samples[0].Outputs);
        Assert.Equal("1",unknown.Samples[1].Outputs);
        Assert.Equal("X",unknown.Samples[^1].Outputs);
        Assert.Contains(unknown.Diagnostics,d=>d.Code=="UNCERTAIN_CLOCK");
    }

    [Fact]
    public void ResolvedBusHandoffFloatingInputAndBoundedFeedback()
    {
        var bus=Example("Drivers");
        Assert.Equal("Z0X1Z",string.Concat(bus.Samples.Select(v=>v.Outputs)));
        Assert.Contains(bus.Diagnostics,p=>p.Code=="CONTENTION" && p.Net=="Y");
        var handoff=DigitalEngine.Run(circuit,new("Drivers",[new(0,"0100"),new(40,"0011")]));
        Assert.Empty(handoff.Diagnostics);
        Assert.Equal("01",string.Concat(handoff.Samples.Select(v=>v.Outputs)));
        var floating=Example("Floating");
        Assert.Equal('Z',floating.Final["Loose"]);Assert.Equal('X',floating.Final["Y"]);
        Assert.Equal("0",floating.Samples[0].Outputs);
        Assert.Contains(floating.Diagnostics,d=>d.Code=="FLOATING");
        foreach(bool timed in new[]{false,true})
        {
            var loop=DigitalEngine.Run(circuit,LogicDesign.Demo(circuit,"Loop") with {Timed=timed});
            Assert.False(loop.Complete);
            Assert.Contains(loop.Diagnostics,p=>p.Code=="OSCILLATION");
            Assert.True(loop.Events.Length<DigitalEngine.MaxEvents);
        }
    }

    [Fact]
    public void NarrowPulseHasTransportDelayAndCadenceIndependentHistory()
    {
        var c=circuit.Apply(new(Change.DefineLogic,"Wire",Text:"A"));
        var page=new LogicPage("Wire",[new(0,"0"),new(10,"1"),new(11,"0","1")],DelayNs:5);
        var pulse=DigitalEngine.Run(c,page);
        Assert.Equal('0',pulse.At("Y",14));Assert.Equal('1',pulse.At("Y",15));Assert.Equal('0',pulse.At("Y",16));
        Assert.Contains(pulse.Diagnostics,p=>p.Code=="VECTOR_MISMATCH");
        string baseline=Wire.Encode(Example("Full").Events);
        foreach(int period in new[]{1,7,19,63,144})
        {
            var trace=Example("Full");
            var consumed=new List<LogicEdge>();
            for(long t=0;t<=trace.EndNs;t+=period)
                consumed.AddRange(trace.Events.Where(e=>e.Ns>=t && e.Ns<t+period));
            Assert.Equal(baseline,Wire.Encode(consumed));
        }
        var ideal=DigitalEngine.Run(circuit,new("Xor",[new(0,"01")],Timed:false));
        Assert.All(ideal.Events,e=>Assert.Equal(0,e.Ns));
        Assert.True(ideal.Events.Max(e=>e.Delta)>=2);
        Assert.Equal('1',ideal.Final["Y"]);
    }

    [Fact]
    public void FormulaCompilationNestedUserBlocksAndReplay()
    {
        var session=new Session(Session.New(new(Operation.Create)));
        var edits=new Edit[]{
            new(Change.DefineLogic,"Mine",Text:"(!A & B) | (A & !B)"),
            new(Change.DefineLogic,"Pair",Block:new("Pair",["A","B","C"],["Y"],[
                new("Left","Mine",["A","B","P"]),new("Right","Mine",["P","C","Y"])])),
            new(Change.Logic,"workspace",Logic:new("Pair",[new(0,"101","0")],Probe:"Left/Tmp_0"))};
        var saved=session.Dispatch(new(Operation.Apply,0,"define",edits,session.Id));
        Assert.True(saved.Ok,saved.Code);
        var c=saved.Circuit!;
        Assert.All(LogicTables.Generate(c,"Pair").Rows,row=>Assert.Equal((row.Inputs.Count(b=>b=='1')%2).ToString(),row.Outputs));
        Assert.True(DigitalEngine.Run(c,c.Digital!).Samples[0].Passed);
        Assert.Null(session.Dispatch(new(Operation.Undo,1,"undo",ProjectId:session.Id)).Circuit!.Digital);
        var copy=session.Dispatch(new(Operation.Replay,AtRevision:1)).Circuit!;
        Assert.Equal(Wire.Encode(c.Digital),Wire.Encode(copy.Digital));
        Assert.Throws<DomainError>(()=>LogicDesign.Expression("No","A & | B"));
        Assert.Throws<DomainError>(()=>DigitalEngine.Run(c,new("Pair",[new(0,"0")])));
        Assert.Throws<DomainError>(()=>c.Apply(new(Change.DefineLogic,"Cycle",Block:
            new("Cycle",["A"],["Y"],[new("Test","Cycle",["A","Y"])]))));
        var wide=c.Apply(new(Change.DefineLogic,"Wide",Text:"A|B|C|D|E|F|G|H|I|J|K"));
        Assert.Equal("TABLE_LIMIT",Assert.Throws<DomainError>(()=>LogicTables.Generate(wide,"Wide")).Code);
    }

    [Fact]
    public void InclusiveThresholdsAndBriefPulseAtOneNanosecondResolution()
    {
        var t=Threshold.Convert([new(0,0),new(1000,0),new(4000,3),new(5000,3),new(8000,0),
            new(10000,0),new(10006,3),new(10026,3),new(10032,0),new(11000,0)]);
        Assert.Equal("0X1X0X1X0",new string(t.Events.Select(e=>e.Value).ToArray()));
        Assert.Equal(new long[]{0,1802,3001,6002,7201,10003,10005,10030,10032},t.Events.Select(e=>e.Ns).ToArray());
        var edge=Threshold.Convert([new(0,.8),new(1,2),new(2,.8)],delayNs:0);
        Assert.Equal("010",new string(edge.Events.Select(e=>e.Value).ToArray()));
        Assert.Throws<DomainError>(()=>Threshold.Convert([new(0,0),new(1,1)],2,1));
    }
}
