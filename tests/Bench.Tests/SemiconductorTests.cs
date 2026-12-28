using Workshop.Core;
using Workshop.Ngspice;
using Xunit;

namespace Workshop.Tests;

public class SemiconductorTests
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

    private static Edit Wire(int i,string a,string b)=>new(Change.Jumper,"J"+i,First:a,Second:b);
    [Fact]
    public async Task SwitchingAndLeadOrder()
    {
        // Pin one is the emitter on 3904, collector on 547, gate on the power MOSFET.
        foreach(var (id,control,collect,emit,highSide) in new[]{
            ("2N3904BU","11","12","10",false),("BC547BG","11","10","12",false),
            ("2N3906BU","11","12","10",true),("2N7000G","11","12","10",false),
            ("BS170","11","10","12",false),("FQP30N06L","10","11","12",false),
            ("FQP27P06","10","11","12",true)})
        {
            string plus=highSide?"D"+emit:"D17",zero=highSide?"D17":"D"+emit;
            var c=Measure("C"+collect,zero,Part("Q1",id,"B10"),Rail(plus,zero),
                Load(1,"E"+collect,"E17",1000),Load(2,"E5","E"+control,10000),
                Step("D5",highSide?"C17":"E"+emit));
            double result=await Compare(c);
            Assert.InRange(result,0,highSide?.001:.12);
            var trace=(await Analysis.RunAsync(Guid.NewGuid(),3,c,physical:true)).Raw;
            Assert.InRange(trace.At(0,"A"),4.85,5.001);
        }
    }

    [Fact]
    public async Task PositiveAndNegativeRegulators()
    {
        Circuit Positive(int vin)=>Measure("D12","D11",Part("U1","L7805CV","B10"),
            Step("D10","D11",vin),Load(1,"E12","E17",1000),Wire(1,"D17","E11"));
        Assert.InRange(await Compare(Positive(12)),4.999,5);
        Assert.InRange(await Compare(Positive(6)),3.999,4);
        var negative=Measure("D12","D10",Part("U1","L7905CV","B10"),
            Step("D10","D11",12),Load(1,"E12","E17",1000),Wire(1,"D17","E10"));
        Assert.InRange(await Compare(negative),-5,-4.999);
    }

    [Fact]
    public async Task DriverArraySinksTheSelectedLoad()
    {
        var c=Measure("C10","J17",Part("U1","ULN2003AN","F10"),Rail("A5","J17"),
            Load(1,"B5","B10",1000),Step("I10","I17"));
        Assert.InRange(await Compare(c),.7,.71);
    }

    [Fact]
    public async Task DecoderEnableAndAddress()
    {
        Circuit Decoder(bool high)=>Measure("D11","N1",Part("U1","SN74HC138N","F10"),Step("P1","N1"),
            Wire(1,"B10","P2"),Wire(2,"I17","N2"),Wire(3,"I10",high?"P3":"N3"),Wire(4,"I11","N4"),
            Wire(5,"I12","N5"),Wire(6,"I13","N6"),Wire(7,"I14","N7"),Wire(8,"I15","P8"));
        Assert.Equal(0,await Compare(Decoder(false)),5);
        Assert.Equal(5,await Compare(Decoder(true)),5);
    }

    // One independently wired vector per order code. Read a pin from the
    // actual package and again after turning that board into a drawing.
    private static double Output(Circuit c)
    {
        double Read(Network n)
        {
            if(n.Issues.Length!=0)throw new Exception(string.Join(", ",n.Issues.Select(i=>i.Code)));
            var flow=new PowerFlow(n.Devices);
            var dc=flow.Solve();
            return dc[flow.Node(n.A!)]-dc[flow.Node(n.Reference!)];
        }
        var result=Read(Continuity.Inspect(c).Actual);
        var drawing=c.Apply(BoardDrawing.Preview(c).Edit!);
        Assert.Equal(result,Read(Network.Resolve(drawing)),6);
        return result;
    }

    [Fact]
    public void AllLogicPackagesDriveAnExpectedOutput()
    {
        foreach(var p in PartCatalogue.Search().Where(p=>p.StaticGate==true))
        {
            string function=p.Function??p.Model;
            // Output pin, expected high, inputs at VCC and at GND respectively.
            (int pin,bool high,int[] ones,int[] zeros) vector=function switch
            {
                "nand" or "00" or "03" or "26" or "38" or "132" or "4011" or "4093"=>(3,false,[1,2],[]),
                "02" or "33"=>(1,false,[2,3],[]),
                "04" or "05" or "06" or "14" or "40106" or "4069"=>(2,false,[1],[]),
                "07"=>(2,false,[],[1]),
                "and" or "08" or "09" or "4081"=>(3,false,[],[1,2]),
                "10" or "27"=>(12,false,[1,2,13],[]),
                "4023" or "4025"=>(9,false,[1,2,8],[]),
                "11"=>(12,true,[1,2,13],[]),
                "4073" or "4075"=>(9,true,[1,2,8],[]),
                "20" or "21"=>(6,function=="21",[1,2,4,5],[]),
                "30"=>(8,false,[1,2,3,4,5,6,11,12],[]),
                "or" or "32" or "4071" or "xor" or "86" or "4070"=>(3,true,[2],[1]),
                "42"=>(2,false,[15],[12,13,14]),
                "85"=>(5,true,[15,3],[1,2,4,9,10,11,12,13,14]),
                "125"=>(3,true,[2],[1]),"126"=>(3,true,[1,2],[]),
                "136"=>(3,false,[1,2],[]),
                "138" or "238"=>(14,function=="238",[1,6],[2,3,4,5]),
                "139"=>(5,false,[2],[1,3]),
                "148"=>(6,false,[],[4,5]),
                "151"=>(5,true,[11,3],[7,9,10]),
                "153"=>(7,true,[6],[1,2,14]),
                "157" or "158"=>(4,function=="157",[3,1],[15,2]),
                "240" or "241" or "244"=>(18,function!="240",[2],[1,19]),
                "245"=>(18,true,[1,2],[19]),
                "266" or "4077"=>(3,false,[1],[2]),
                "283"=>(1,true,[5,6],[2,3,7,11,12,14,15]),
                "688"=>(19,true,[1],[]),
                "4001"=>(3,true,[],[1,2]),
                "4002" or "4012" or "4072" or "4082"=>(1,function is "4072" or "4082",[2,3,4,5],[]),
                "4028"=>(14,true,[10],[11,12,13]),
                "4049" or "4050"=>(2,function=="4050",[3],[]),
                "4068"=>(13,false,[2,3,4,5,9,10,11,12],[]),
                _=>throw new Exception(p.Number)
            };
            string Contact(int i)=>i<=p.Pins.Length/2?"I"+(6+i):"A"+(7+p.Pins.Length-i);
            int k=0;
            var list=new List<Edit>{Part("U1",p.Number,"F7"),Step("P1","N1")};
            foreach(bool bit in new[]{true,false})
            {
                int rail=1;
                var inputs=bit?vector.ones:vector.zeros;
                int power=Array.FindIndex(p.Pins.ToArray(),s=>s.Name==(bit?"VCC":"GND"))+1;
                foreach(int n in inputs.Append(power))
                    list.Add(Wire(++k,Contact(n),(bit?"P":"N")+(++rail)));
            }
            var c=Measure(Contact(vector.pin),"N1",list.ToArray());
            double v=Output(c);
            if(Math.Abs(v-(vector.high?5:0))>1e-6)throw new Exception(p.Number+" pin "+vector.pin+" read "+v);
        }
    }

    [Fact]
    public void AllThreeLeadPartsAndDrivers()
    {
        foreach(var p in PartCatalogue.Search().Where(p=>p.Pins.Length==3 || p.Model=="driver"))
        {
            if(p.Model=="scr")continue;
            if(p.Model=="driver")
            {
                int ret=9+p.Pins.Length/2;
                var sink=Measure("C10","J"+ret,Part("U1",p.Number,"F10"),Rail("A5","J"+ret),
                    Load(1,"B5","B10",1000),Step("I10","I"+ret));
                Assert.InRange(Output(sink),.7,.71);
                continue;
            }
            if(p.Model=="regulator")
            {
                int vin=Math.Min((int)p.Volts,(int)Math.Ceiling(Math.Abs(p.Value))+4);
                string Lead(string name)=>""+(10+Array.FindIndex(p.Pins.ToArray(),s=>s.Name==name));
                string gnd=Lead(p.Pins.Any(i=>i.Name=="ADJ")?"ADJ":"GND");
                string inputPin=Lead("IN"),outPin=Lead("OUT");
                var reg=Measure("D"+outPin,"D"+gnd,Part("U1",p.Number,"B10"),
                    Step("D"+(p.Value>0?inputPin:gnd),"D"+(p.Value>0?gnd:inputPin),vin),
                    Load(1,"E"+outPin,"E17",10000),Wire(1,"D17","E"+gnd));
                Assert.InRange(Output(reg),(double)p.Value-.002,(double)p.Value+.002);
                continue;
            }
            int Col(string labels)=>10+Array.FindIndex(p.Pins.ToArray(),s=>labels.Contains(s.Name,StringComparison.Ordinal));
            bool positive=p.Polarity is "PNP" or "P";
            int output=Col("CD"),input=Col("BG"),common=Col("ES");
            string zero=positive?"D17":"D"+common;
            var c=Measure("C"+output,zero,Part("Q1",p.Number,"B10"),Rail(positive?"D"+common:"D17",zero),
                Load(1,"E"+output,"E17",1000),Load(2,"E5","E"+input,10000),Step("D5",positive?"C17":"E"+common));
            var v=Output(c);
            if(v<0 || v>(positive?.001:.8))throw new Exception(p.Number+" read "+v);
        }
    }
}
