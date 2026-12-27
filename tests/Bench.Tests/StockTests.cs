using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public class StockTests
{
    private const string Chip="SN74HC00N",Button="B3F-1000",Cap="ECEA1EKS100",
        Diode="1N4148-TAP",Res="CFR-25JB-52-1K";
    private static Edit Mount(string id,string mpn,string socket,int turns=0)=>
        new(Change.MountPart,id,Definition:mpn,First:socket,Turns:turns);
    private static Circuit Build(params Edit[] edits)=>edits.Aggregate(Circuit.LabA(),(c,e)=>c.Apply(e));
    private static Circuit Supply(Circuit c,string pos,string neg,string b)=>
        c.Apply(new(Change.AddPart,"V1",5,"V",Member:"step",First:pos,Second:neg))
         .Apply(new(Change.Clip,"A",First:pos)).Apply(new(Change.Clip,"Ref",First:neg))
         .Apply(new(Change.Clip,"B",First:b));
    private static async Task<Trace> Run(Circuit c)=>
        (await Analysis.RunAsync(Guid.NewGuid(),1,c,physical:true)).Raw;

    [Fact]
    public void SearchAndPackageGeometry()
    {
        Assert.Equal(new[]{"Capacitors","Chips","Diodes","Resistors","Switches"},
            PartCatalogue.Search().Select(p=>p.Group));
        Assert.Equal(Chip,PartCatalogue.Search("NAND 14pin pdip").Single().Number);
        Assert.Equal(Cap,PartCatalogue.Search("10 uF").Single().Number);
        Assert.Equal(Res,PartCatalogue.Search("1 kohm").Single().Number);
        var c=Build(Mount("U1",Chip,"F7"));
        Assert.Equal(new[]{"F7","F8","F9","F10","F11","F12","F13","E13","E12","E11","E10","E9","E8","E7"},
            c.Board.Seats["U1"].Sockets());
        Assert.Equal("U1",c.Board.Occupant("E9"));
        string Reject(Edit e)=>Assert.Throws<DomainError>(()=>c.Apply(e)).Code;
        Assert.Equal("OCCUPIED",Reject(new(Change.Jumper,"J1",First:"E8",Second:"G17")));
        Assert.Equal("STRADDLE_GAP",Reject(Mount("U2",Chip,"A8")));
        Assert.Equal("PACKAGE_EDGE",Reject(Mount("U2",Chip,"F25")));
        Assert.Equal("PART_VERSION",Reject(Mount("S1",Button,"F2") with {Version=8}));
        Assert.Equal("FIXED_PACKAGE",Reject(new(Change.BoardRate,"U1",5,"V")));
        Assert.Equal("BODY_CLEARANCE",Reject(Mount("C1",Cap,"E14",3)));
        var flipped=c.Apply(Mount("U1",Chip,"E13",2));
        Assert.Equal("F13",flipped.Board.Seats["U1"].Sockets()[13]);
        Assert.Equal(14,Continuity.Inspect(flipped).Contacts.Length);
    }

    [Fact]
    public async Task ChargeThroughOneKAndCheckPolarity()
    {
        var board=Build(Mount("R1",Res,"A3"),Mount("C1",Cap,"B7"));
        Assert.Equal("BODY_CLEARANCE",Assert.Throws<DomainError>(()=>Supply(board,"C3","C8","B7")).Code);
        var c=Supply(board,"D3","D8","B7");
        Assert.Equal(5*(1-Math.Exp(-1)),(await Run(c)).At(10),2);
        Assert.Equal("B7",Continuity.Inspect(c).Contacts.Single(p=>p.Pin=="C1.1").Socket);
        var moved=c.Apply(Mount("C1",Cap,"B8",2));
        Assert.Equal("REVERSE_BIAS",(await Assert.ThrowsAsync<DomainError>(()=>Run(moved))).Code);
        Assert.Equal("B8",Continuity.Inspect(moved).Contacts.Single(p=>p.Pin=="C1.1").Socket);
    }

    [Fact]
    public async Task ForwardAndReverseDiode()
    {
        var c=Supply(Build(Mount("R1",Res,"A3"),Mount("D1",Diode,"B7")),"C3","C10","B7");
        var f=await Run(c);
        Assert.Equal(.65+10*(5-.65)/1010,f.DcB,5);
        Assert.Equal(f.DcB,f.At(5),6);
        Assert.Equal(5,(await Run(c.Apply(Mount("D1",Diode,"B10",2)))).DcB,4);
    }

    [Fact]
    public async Task NormallyOpenPairsAndActuation()
    {
        var c=Supply(Build(Mount("S1",Button,"F7"),Mount("R1",Res,"G9")),"D7","H13","D9");
        var n=Continuity.Inspect(c).Actual.Nets;
        Assert.Equal(n["S1.1"],n["S1.2"]);Assert.Equal(n["S1.3"],n["S1.4"]);
        Assert.NotEqual(n["S1.1"],n["S1.3"]);
        Assert.Equal(0,(await Run(c)).DcB,5);
        var closed=c.Apply(new(Change.Actuate,"S1",Text:"press"));
        Assert.Equal(5,(await Run(closed)).DcB,5);
        Assert.Equal(0,(await Run(closed.Apply(new(Change.Actuate,"S1",Text:"release")))).DcB,5);
    }

    [Theory]
    [InlineData(false,false,5)]
    [InlineData(false,true,5)]
    [InlineData(true,false,5)]
    [InlineData(true,true,0)]
    public async Task AllFourNandGates(bool a,bool b,int volts)
    {
        var c=Supply(Build(Mount("U1",Chip,"F7")),"P1","N1","F9");
        Assert.Contains(Continuity.Inspect(c).Actual.Issues,i=>i.Code=="CHIP_POWER");
        int k=1;
        void WireTo(string socket,bool high)
        {
            k++;
            c=c.Apply(new(Change.Jumper,"J"+k,First:socket,Second:(high?"P":"N")+k));
        }
        WireTo("A7",true);WireTo("I13",false);
        Assert.Contains(Continuity.Inspect(c).Actual.Issues,i=>i.Code=="LOGIC_INPUT");
        foreach(var pin in new[]{"I7","I10","A12","A9"})WireTo(pin,a);
        foreach(var pin in new[]{"I8","I11","A11","A8"})WireTo(pin,b);
        foreach(var y in new[]{"F9","F12","E13","E10"})
            Assert.Equal(volts,(await Run(c.Apply(new(Change.Clip,"B",First:y)))).DcB,5);
        WireTo("I9",false);
        Assert.Contains(Continuity.Inspect(c).Actual.Issues,i=>i.Code=="OUTPUT_CONFLICT");
    }
}
