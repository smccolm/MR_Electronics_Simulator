using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using Xunit;

namespace Workshop.Tests;

public sealed class DisplayTests
{
    private static Network Fixture(string code)=>Continuity.Inspect(Circuit.LabA()
        .Apply(new(Change.MountPart,"U1",Definition:code,First:"F5"))).Actual;

    [Theory]
    [InlineData(BreadboardType.Compact,"H26",0)]
    [InlineData(BreadboardType.Compact,"D30",2)]
    [InlineData(BreadboardType.Jameco3220,"H30-2",0)]
    [InlineData(BreadboardType.Jameco3220,"D26-2",2)]
    public void JumpersReachAllTenDisplayPinsInEitherPlacementOrder(BreadboardType type,string first,int turns)
    {
        var display=PartCatalogue.Resolve("SC56-11EWA",1).Place(first,turns);
        var pins=display.Sockets();
        var wires=Placement.Blank(type);
        var board=wires.Insert("DS1",display);
        for(int i=0;i<10;i++)
        {
            var column=pins[i][1..];
            var wire=pins[i][0] switch
            {
                'D'=>new Seat("C"+column,"B"+column,"jumper"),
                'H'=>new Seat("J"+column,"I"+column,"jumper"),
                _=>throw new InvalidOperationException(pins[i])
            };
            board=board.Insert("J"+(i+1),wire);
            wires=wires.Insert("J"+(i+1),wire);
        }
        var fittedLast=wires.Insert("DS1",display);
        foreach(var layout in new[]{board,fittedLast})
        {
            var nets=Continuity.Inspect(Circuit.LabA() with {Board=layout}).Actual.Nets;
            for(int i=1;i<=10;i++)
                Assert.Equal(nets["DS1."+i],nets["wire/J"+i+".1"]);
            Assert.Equal(nets["DS1.3"],nets["DS1.8"]);
            Assert.Equal(9,Enumerable.Range(1,10).Select(i=>nets["DS1."+i]).Distinct().Count());
        }
    }

    [Theory]
    [InlineData("D28","jumper","OCCUPIED")]
    [InlineData("H28","jumper","OCCUPIED")]
    [InlineData("E28","jumper","BODY_CLEARANCE")]
    [InlineData("G28","jumper","BODY_CLEARANCE")]
    [InlineData("C28","supply","BODY_CLEARANCE")]
    public void DisplayStillExcludesOccupiedSocketsCoveredSocketsAndLargePlugs(string socket,string model,string code)
    {
        var board=Placement.Empty.Insert("DS1",PartCatalogue.Resolve("SC56-11EWA",1).Place("H26",0));
        Assert.Equal(code,Assert.Throws<DomainError>(()=>board.Insert("X",new(socket,"A20",model))).Code);
    }

    [Fact]
    public void EachDigitAndPointIsIndependentlyWired()
    {
        foreach(var part in PartCatalogue.All.Where(p=>p.Model=="display"))
        {
            var n=Fixture(part.Number);
            string Pin(int i)=>n.Nets["U1."+i];
            bool small=part.Number.Contains("39-",StringComparison.Ordinal);
            int[][] segments=part.SingleDigit?
                [small?[10,9,7,5,4,2,1,6]:[7,6,4,2,1,9,10,5]]:
                [[16,15,3,2,1,18,17,4],[11,10,8,6,5,12,7,9]];
            Assert.Equal(8*segments.Length,n.Devices.Length);
            Assert.Equal(part.SingleDigit,Pin(3)==Pin(8));
            Assert.Equal(part.Pins.Length,part.Place("E20",2).Sockets().Distinct().Count());
            for(int digit=0;digit<segments.Length;digit++)
            for(int j=0;j<8;j++)
            {
                string common=Pin(part.SingleDigit?8:14-digit),contact=Pin(segments[digit][j]);
                bool ca=part.Number[1]=='A';
                var flow=new PowerFlow([..n.Devices,new("PS","supply","rail",ca?contact:common,5,.1m),
                    new("R","resistor","rail",ca?common:contact,1000)]);
                string prefix=part.SingleDigit?"U1.":"U1."+(digit+1);
                var on=flow.LedCurrents(flow.Solve()).Single(l=>l.Amps>.00001);
                Assert.Equal(prefix+(j==7?"dp":((char)('a'+j)).ToString()),on.Id);
                Assert.InRange(on.Amps,.0029,.0033);
            }
        }
    }

    // Read a driver through its actual terminal voltages. The '47 inputs
    // use pull-ups on the segment outputs and report low as lit.
    private static int Pattern(string code,int value,bool test=false,bool blank=false,bool invert=false,bool connectDigit=false)
    {
        var n=Fixture(code);
        string Pin(int i)=>n.Nets["U1."+i];
        bool phase=code=="CD4543BE",ttl=code.StartsWith("SN",StringComparison.Ordinal);
        bool low=ttl && code!="SN74LS48N";
        int[] bits=phase?[5,3,2,4]:[7,1,2,6];
        int[] output=phase?[9,10,11,12,13,15,14]:[13,12,11,10,9,15,14];
        var parts=n.Devices.ToList();
        parts.Add(new("PS","supply",Pin(16),Pin(8),5,.2m));
        void Tie(int pin,bool high,decimal ohms=2)=>parts.Add(new("R"+pin,"resistor",Pin(pin),Pin(high?16:8),ohms));
        for(int i=0;i<4;i++)Tie(bits[i],(value&(1<<i))!=0);
        if(phase){Tie(1,true);Tie(6,invert);Tie(7,blank);}
        else {Tie(3,!test);if(!ttl || blank)Tie(4,!blank);Tie(5,ttl);}
        if(connectDigit)
        {
            bool anode=low || phase && invert;
            var digit=Fixture(anode?"SA56-11EWA":"SC56-11EWA");
            string common=Pin(anode?16:8);
            foreach(var diode in digit.Devices.Where(d=>d.Model=="diode"))
            {
                string name=diode.Id.Split('.')[1];
                if(name=="dp")continue;
                parts.Add(new("R"+name,"resistor",Pin(output[name[0]-'a']),name,1000));
                parts.Add(diode with {Id="DS1."+name,A=anode?common:name,B=anode?name:common});
            }
        }
        else if(low)foreach(int p in output)Tie(p,true,1000);
        var flow=new PowerFlow(parts);
        var point=flow.Solve();
        for(int i=0;i<3;i++)point=flow.Solve(true,10,point);
        if(connectDigit)return flow.LedCurrents(point).Where(l=>l.Amps>.0005).Sum(l=>1<<(l.Id[^1]-'a'));
        int mask=0;
        for(int i=0;i<7;i++)if((point[flow.Node(Pin(output[i]))]>2.5)!=low)mask|=1<<i;
        return mask;
    }

    [Fact]
    public void DecodersMatchTheirOwnTablesIncludingNonDecimalCodes()
    {
        int[] shortFont=[63,6,91,79,102,109,124,7,127,103,88,76,98,105,120,0];
        foreach(var id in new[]{"SN74LS47N","SN7447AN","SN74LS48N","CD4511BE","CD74HC4511E","CD74HCT4511E","CD4543BE"})
        {
            bool phase=id=="CD4543BE";
            for(int d=0;d<16;d++)
            {
                int expected=d>=10 && id[0]=='C'?0:shortFont[d];
                if(phase && d==6)expected=125;
                if(phase && d==9)expected=111;
                Assert.Equal(expected,Pattern(id,d));
            }
            Assert.Equal(0,Pattern(id,8,blank:true));
            if(phase)Assert.Equal(121,Pattern(id,1,invert:true));
            else Assert.Equal(127,Pattern(id,1,test:true));
        }
    }

    [Fact]
    public void LoadedDecodersDriveOnlyTheExpectedSegmentsThroughResistors()
    {
        foreach(var id in new[]{"SN74LS47N","SN7447AN","SN74LS48N","CD4511BE","CD74HC4511E","CD74HCT4511E","CD4543BE"})
        {
            Assert.Equal(6,Pattern(id,1,connectDigit:true));
            Assert.Equal(127,Pattern(id,8,connectDigit:true));
            Assert.Equal(0,Pattern(id,8,blank:true,connectDigit:true));
        }
        Assert.Equal(6,Pattern("CD4543BE",1,invert:true,connectDigit:true));
    }

    [Fact]
    public void CounterControlPinsWorkEvenWithTheDisplayBlanked()
    {
        foreach(var id in new[]{"CD4026BE","CD4033BE"})
        {
            var net=Fixture(id);
            string Pin(int i)=>net.Nets["U1."+i];
            var parts=net.Devices.ToList();
            parts.Add(new("PS","supply",Pin(16),Pin(8),5,.2m));
            bool counter=id=="CD4026BE";
            int[] inputs=counter?[1,2,3,15]:[1,2,3,14,15];
            foreach(int i in inputs)parts.Add(new("R"+i,"resistor",Pin(i),Pin(8),10000));
            var flow=new PowerFlow(parts);
            // Supply the previous converged input levels at each sample.
            var point=flow.Solve();
            void Tick(params int[] ones)
            {
                foreach(int i in inputs)point[flow.Node(Pin(i))]=ones.Contains(i)?5:0;
                point=flow.Solve(true,10,point);
            }
            bool High(int pin)=>point[flow.Node(Pin(pin))]>2.5;
            Tick(15);
            Assert.True(!High(10) && !High(4) && High(5));
            if(counter)Assert.True(High(14));
            else {Tick(14);Assert.True(High(6) && High(7) && High(10));}
            Tick(3);
            Assert.True(High(10) && High(4) && !High(7));
            Tick(1,2,3);
            Assert.True(High(10));
            Tick(1,3);
            Assert.True(!High(10) && High(12) && High(13));
            Tick(3);
            Tick(1,3);
            Assert.True(High(10) && High(7) && !High(13));
            if(counter)Assert.True(!High(14));
            Tick(1,3,15);
            Assert.True(High(10) && !High(7));
        }
    }

    [Fact]
    public void DcExampleCountsByClockEdgesAndRollsOverOnBothViews()
    {
        var data=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"555-CD4026-counter.mrlab"));
        var project=Wire.Decode<Project>(data);
        var c=new Session(project).Dispatch(new(Operation.Inspect)).Circuit!;
        Assert.True(Continuity.Inspect(c).Matches);
        string[] digits=["abcdef","bc","abdeg","abcdg","bcfg","acdfg","acdefg","abc","abcdefg","abcdfg"];
        foreach(bool physical in new[]{true,false})
        {
            var live=new LiveScope(project.ProjectId,2,c,physical);
            Assert.Equal(0,live.Hertz);
            bool high=false;
            int edges=0;
            for(int tick=0;tick<60000;tick+=250)
            {
                live.Advance(250);
                if(live.Head.A>2.5 && !high)edges++;
                high=live.Head.A>2.5;
                int d=edges%10;
                Assert.Equal(d<5,live.Head.B>2.5);
                string lit=string.Concat(live.Head.Leds.Where(l=>l.Amps>.001).Select(l=>l.Id.Split('.')[1]).Order());
                Assert.Equal(digits[d],lit);
            }
            Assert.True(edges>=11);
        }
    }
}
