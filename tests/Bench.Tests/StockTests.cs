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
        Assert.Equal(new[]{"Capacitors","Chips","Diodes","Displays","Drivers","LEDs","MOSFETs","Op-amps","Optoelectronics","Rectifiers","Regulators","Resistors","Switches","Thyristors","Timers","Transistors"},
            PartCatalogue.Search().Where(p=>p.Simulated).Select(p=>p.Group).Distinct());
        Assert.Contains(PartCatalogue.Search("NAND 14pin pdip"),p=>p.Number==Chip);
        Assert.Contains(PartCatalogue.Search("10 uF"),p=>p.Number==Cap);
        Assert.Contains(PartCatalogue.Search("1 kohm"),p=>p.Number==Res);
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
    public void OneMicrofaradSearchShowsBothPackageStyles()
    {
        string[] cans=["50MH51MEFC4X5","860010672005","860010772005","860020672005"];
        var page=PartCatalogue.Search("1 μF").Take(6).ToArray();
        Assert.Equal(cans,page.Where(p=>!p.Ceramic).Select(p=>p.Number));
        Assert.Contains(page,p=>p.Ceramic);
        foreach(string query in new[]{"1 µF can","1uF blue","1 uf electrolytic","1000 nF radial"})
            Assert.Equal(cans,PartCatalogue.Search(query).Select(p=>p.Number));
        var yellow=PartCatalogue.Search("1 μF yellow");
        Assert.NotEmpty(yellow);
        Assert.All(yellow,p=>Assert.True(p.Ceramic && p.Value==1));
    }

    [Theory]
    [InlineData("50MH51MEFC4X5",4,5,1.5,50)]
    [InlineData("860010672005",5,11,2,50)]
    [InlineData("860010772005",5,11,2,63)]
    [InlineData("860020672005",5,11,2,50)]
    public async Task OneMicrofaradCansFitBothBoardsAndRespectPolarity(string number,double diameter,double height,double pitch,double volts)
    {
        var p=PartCatalogue.Resolve(number,1);
        Assert.Equal((diameter,diameter,height,pitch,volts),(p.Length,p.Width,p.Height,p.PitchMm,p.Volts));
        var small=Build(Mount("C1",number,"A8") with {Second="N8"});
        var station=Circuit.LabA() with {Board=Placement.Blank(BreadboardType.Jameco3220)};
        var large=station.Apply(Mount("C1",number,"B45-1") with {Second="C43-1"});
        Assert.Equal(new[]{"A8","N8"},small.Board.Seats["C1"].Sockets());
        Assert.Equal(new[]{"B45-1","C43-1"},large.Board.Seats["C1"].Sockets());

        var c=Supply(Build(Mount("R1",Res,"A3"),Mount("C1",number,"B7")),"D3","D8","B7");
        // The 1 kΩ / 1 µF network reaches 63.2% after 1 ms, within one integration step.
        Assert.InRange(Math.Abs(5*(1-Math.Exp(-1))-(await Run(c)).At(1)),0,.012);
        var reversed=c.Apply(Mount("C1",number,"B8",2));
        Assert.Equal("REVERSE_BIAS",(await Assert.ThrowsAsync<DomainError>(()=>Run(reversed))).Code);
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
        Assert.Contains(Continuity.Inspect(c).Differences,i=>i.Code=="UNPOWERED");
        Assert.Contains(Continuity.Inspect(c).Actual.ProbeIssues,i=>i.Code=="PROBE_FLOATING");
        int k=1;
        void WireTo(string socket,bool high)
        {
            k++;
            c=c.Apply(new(Change.Jumper,"J"+k,First:socket,Second:(high?"P":"N")+k));
        }
        WireTo("A7",true);WireTo("I13",false);
        Assert.Contains(Continuity.Inspect(c).Differences,i=>i.Code=="LOGIC_INPUT");
        foreach(var pin in new[]{"I7","I10","A12","A9"})WireTo(pin,a);
        foreach(var pin in new[]{"I8","I11","A11","A8"})WireTo(pin,b);
        foreach(var y in new[]{"F9","F12","E13","E10"})
            Assert.Equal(volts,(await Run(c.Apply(new(Change.Clip,"B",First:y)))).DcB,5);
        WireTo("I9",false);
        Assert.Contains(Continuity.Inspect(c).Actual.Issues,i=>i.Code=="OUTPUT_CONFLICT");
    }

    [Fact]
    public void EveryOrderCodeCanBePlacedAndInspected()
    {
        var all=PartCatalogue.Search();
        Assert.True(all.Length>19000);
        Assert.Equal(.00001m,PartCatalogue.Resolve("C315C100J5G5TA",1).Value);
        Assert.Contains(PartCatalogue.Search("0.1 uF X7R"),p=>p.Number=="C315C104K5R5TA");
        Assert.All(PartCatalogue.Search("100 nF"),p=>Assert.Equal(.1m,p.Value));
        Assert.Equal(all.Length,all.Select(p=>p.Number).Distinct().Count());
        Assert.Equal(21,PartCatalogue.Search("LEDs").Length);
        Assert.Equal(1000,PartCatalogue.Resolve("MBB02070C1001FCT00",1).Value);
        Assert.Equal(330,PartCatalogue.Resolve("MBA02040C3300FCT00",1).Value);
        foreach(var p in all.Where(p=>p.Placeable))
        {
            var seat=p.Place(p.AcrossGap?"F5":"B5",0);
            Assert.Equal(p.Pins.Length,seat.Sockets().Length);
            Assert.Equal(p,Placement.Empty.Insert("T1",seat).Seats["T1"].Stock());
        }
    }

    [Fact]
    public void FormedLeadsRetainEndpointsAndLimits()
    {
        var board=Build(Mount("R1",Res,"P5") with {Second="A10"},
            Mount("C1",Cap,"C10") with {Second="N8"});
        Assert.Equal(new[]{"P5","A10"},board.Board.Seats["R1"].Sockets());
        Assert.Equal(new[]{"C10","N8"},board.Board.Seats["C1"].Sockets());
        Assert.Equal(6.3,board.Board.Seats["R1"].Stock()!.Length);
        Assert.Equal(5,board.Board.Seats["C1"].Stock()!.Width);
        Assert.Equal("LEAD_SPAN",Assert.Throws<DomainError>(()=>Build(Mount("C1",Cap,"B1") with {Second="E27"})).Code);
        Assert.Equal("LEAD_SPAN",Assert.Throws<DomainError>(()=>Build(Mount("R1",Res,"B1") with {Second="C2"})).Code);
        Assert.Equal("FIXED_PACKAGE",Assert.Throws<DomainError>(()=>Build(Mount("U1",Chip,"F1") with {Second="H3"})).Code);
        Assert.Equal("BODY_CLEARANCE",Assert.Throws<DomainError>(()=>Build(Mount("R1",Res,"A2") with {Second="E6"},
            Mount("R2",Res,"A6") with {Second="E2"})).Code);
    }

    [Fact]
    public async Task FloatingChipAndSparePartsDoNotKillTheScope()
    {
        var c=Supply(Build(Mount("R1",Res,"A3"),Mount("C1",Cap,"B7"),
            Mount("U1",Chip,"F18"),Mount("C2",Cap,"I4"),Mount("D1",Diode,"J15",3)),"D3","D8","B7");
        var report=Continuity.Inspect(c);
        Assert.Empty(report.Actual.Issues);
        Assert.DoesNotContain(report.Actual.Devices,d=>d.Id.StartsWith("U1"));
        Assert.Equal(5*(1-Math.Exp(-1)),(await Run(c)).At(10),2);
        var live=new LiveScope(Guid.NewGuid(),1,c,true);
        var floating=c.Apply(new(Change.Clip,"B",First:"F20"));
        Assert.True(live.Rebind(2,floating));
        live.Advance(200);
        Assert.Empty(live.Snapshot().Raw.B);
        var partial=await Run(floating);
        Assert.NotEmpty(partial.A);Assert.Empty(partial.B);Assert.Null(partial.Dc("B"));
        Assert.Equal("PROBE_FLOATING",(await Assert.ThrowsAsync<DomainError>(()=>Run(floating.Apply(new(Change.Clip,"A"))))).Code);
    }

    [Theory]
    [InlineData("WP710A10ID",1.9)]
    [InlineData("WP7113GD",2)]
    [InlineData("WP7113QBC/D",3.3)]
    public async Task IndicatorSlopeAndCurrentLimit(string number,double vf)
    {
        var c=Supply(Build(Mount("R1","MBB02070C3300FCT00","A3"),Mount("LED1",number,"B7")),"D3","D8","B7");
        double knee=vf-(vf>3?.2:.1);
        Assert.Equal(knee+10*(5-knee)/340,(await Run(c)).DcB,5);
        var direct=Supply(Build(Mount("LED1",number,"A7")),"D7","D8","A7");
        Assert.Equal("PART_LIMIT",(await Assert.ThrowsAsync<DomainError>(()=>Run(direct))).Code);
    }

    [Theory]
    [InlineData("SN74HC08N",0,0,0,5)]
    [InlineData("SN74HC32N",0,5,5,5)]
    [InlineData("SN74HC86N",0,5,5,0)]
    public async Task ChipUsesItsOwnTruthTable(string number,int a,int b,int c,int d)
    {
        int[] expected=[a,b,c,d];
        for(int n=0;n<4;n++)
        {
            var board=Supply(Build(Mount("U1",number,"F7")),"P1","N1","F9");
            string[] sockets=["A7","I13","I7","I8"];
            bool[] rails=[true,false,(n&2)!=0,(n&1)!=0];
            for(int i=0;i<4;i++)board=board.Apply(new(Change.Jumper,"J"+i,First:sockets[i],Second:(rails[i]?"P":"N")+(i+2)));
            Assert.Equal(expected[n],(await Run(board)).DcB,5);
        }
    }
}
