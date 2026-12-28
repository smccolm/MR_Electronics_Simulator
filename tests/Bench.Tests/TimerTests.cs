using Workshop.Core;
using Workshop.Ngspice;
using Xunit;

namespace Workshop.Tests;

public sealed class TimerTests
{
    private static Circuit Blink(decimal uF=1,bool reset=false,string number="NE555P")
    {
        Edit Wire(int i,string first,string second)=>new(Change.Jumper,"J"+i,First:first,Second:second);
        Edit R(int i,string first,string second,int value)=>new(Change.AddPart,"R"+i,value,"ohm",Member:"resistor",First:first,Second:second);
        Edit[] parts=[
            new(Change.AddSupply,"PS1",First:"P1",Second:"N1",Supply:new(Volts:5,Amps:.2m,Enabled:true)),
            new(Change.MountPart,"U1",Definition:number,First:"F12"),
            Wire(1,"P4","A12"),Wire(2,"N4","J12"),Wire(3,reset?"N15":"P15","J15"),
            R(1,"P10","A13",10000),R(2,"C13","C9",33000),Wire(4,"D9","D14"),Wire(5,"A9","I13"),
            new(Change.AddPart,"C1",uF,"uF",Member:"capacitor",First:"A14",Second:"N13"),
            R(3,"H14","H9",1000),new(Change.MountPart,"LED1",Definition:"WP7113GC",First:"J9",Second:"J8"),
            Wire(6,"G8","N8"),new(Change.Clip,"A",First:"G14"),new(Change.Clip,"B",First:"H13"),
            new(Change.Clip,"C",First:"B13"),new(Change.Clip,"Ref",First:"N2")];
        return parts.Aggregate(Circuit.LabA(),(c,e)=>c.Apply(e));
    }

    private static void Advance(LiveScope scope,int ticks)
    {
        while(ticks>0)
        {
            int batch=Math.Min(ticks,LiveScope.MaxBatch);
            scope.Advance(batch);
            ticks-=batch;
        }
    }

    [Fact]
    public void FarEndRailJumperPowersResetAndPreservesTheBlinkerWaveform()
    {
        var c=Blink();
        var direct=c.Apply(BoardDrawing.Preview(c).Edit!);
        var routed=direct.Apply(new(Change.Jumper,"J3",First:"P30",Second:"Q30"))
            .Apply(new(Change.Jumper,"J7",First:"Q15",Second:"G15"));
        Assert.True(Continuity.Inspect(routed).Matches);
        var baseline=new LiveScope(Guid.NewGuid(),1,direct,true);
        var scope=new LiveScope(Guid.NewGuid(),2,routed,true);
        bool lit=false,dark=false;
        for(int i=0;i<40;i++)
        {
            Advance(baseline,400);
            Advance(scope,400);
            Assert.Equal(baseline.Head.A!.Value,scope.Head.A!.Value,7);
            Assert.Equal(baseline.Head.B!.Value,scope.Head.B!.Value,7);
            Assert.Equal(baseline.Head.C!.Value,scope.Head.C!.Value,7);
            double current=scope.Head.Leds.Single().Amps;
            Assert.Equal(baseline.Head.Leds.Single().Amps,current,9);
            lit|=current>.001;
            dark|=current<1e-9;
        }
        Assert.True(lit && dark);
    }

    [Fact]
    public void AstableUsesTheExternalRcOnSteadyDc()
    {
        foreach(int factor in new[]{1,2})
        {
            var c=Blink(factor);
            var scope=new LiveScope(Guid.NewGuid(),1,c,true);
            Assert.Equal(0,scope.Hertz);
            Advance(scope,2000*factor);
            Assert.InRange(scope.Head.Leds.Single().Amps,.0016,.0019);
            Advance(scope,3000*factor);
            Assert.Equal(0,scope.Head.Leds.Single().Amps,10);
            // Start with the first low plateau. Measure a complete cycle
            // between falling edges, excluding power-up from zero charge.
            var falling=new List<int>();
            var rising=new List<int>();
            bool previous=false;
            for(int i=0;i<1200*factor;i++)
            {
                scope.Advance(10);
                bool on=scope.Head.A>2;
                if(on!=previous)(on?rising:falling).Add(i);
                Assert.Equal(on,scope.Head.Leds.Single().Amps>.001);
                previous=on;
            }
            double high=(falling[0]-rising[0])*.1;
            double low=(rising[1]-falling[0])*.1;
            Assert.InRange(high/factor,29.6,30.1);
            Assert.InRange(low/factor,22.7,23.2);
            Assert.InRange((falling[1]-falling[0])*.1/factor,52.4,53.1);
        }
    }

    [Fact]
    public void BlinkerIsOneWiredDrawingWithNoCrossingsOrDuplicateLabels()
    {
        var c=Blink();
        var draft=BoardDrawing.Preview(c);
        Assert.Equal(2,draft.Edit!.Version);
        Assert.True(draft.Sheet.Symbols["U1"].TimerBlock);
        Assert.Equal("OUT",draft.Paths.Single(p=>p.Probes.Contains("A")).Name);
        Assert.Equal("TIMING",draft.Paths.Single(p=>p.Probes.Contains("B")).Name);
        Assert.Equal("DISCH",draft.Paths.Single(p=>p.Probes.Contains("C")).Name);
        Assert.Equal("CTRL",draft.Paths.Single(p=>p.Contacts.Any(t=>t.Pin=="U1.5")).Name);
        Assert.Equal(draft.Network.Nets["C1.1"],draft.Network.Nets["U1.6"]);
        Assert.Equal(draft.Network.Nets["U1.2"],draft.Network.Nets["U1.6"]);
        Assert.NotEqual(draft.Network.Nets["U1.2"],draft.Network.Nets["U1.3"]);
        Assert.All(draft.Paths,p=>Assert.Single(draft.Sheet.Symbols.Values.Where(s=>
            s.Shape==Shape.Label && s.Name==p.Name || s.Shape==Shape.Ground && p.Name=="GND")));

        var pins=draft.Sheet.Pins(c.Library);
        var occupied=new Dictionary<Grid,string>();
        foreach(var wire in draft.Sheet.Links.Values)
        {
            var a=pins[wire.A];var b=pins[wire.B];
            string net=draft.Network.Nets[wire.A];
            for(int x=Math.Min(a.X,b.X);x<=Math.Max(a.X,b.X);x++)
            for(int y=Math.Min(a.Y,b.Y);y<=Math.Max(a.Y,b.Y);y++)
            {
                var at=new Grid(x,y);
                if(!wire.Contains(at,a,b))continue;
                Assert.True(Math.Abs(x)>6 || Math.Abs(y)>7);
                if(!occupied.TryAdd(at,net))Assert.Equal(net,occupied[at]);
            }
        }
        var moved=c.Apply(new(Change.Clip,"B",First:"P2"));
        Assert.Equal(draft.Paths.Select(p=>p.Name),BoardDrawing.Preview(moved).Paths.Select(p=>p.Name));
        var legacy=c.Apply(draft.Edit with {Version=1});
        Assert.Null(legacy.Drawing.Symbols["U1"].TimerBlock);
        Assert.Equal(1,legacy.Drawing.GeneratedVersion);
        var updated=legacy.Apply(BoardDrawing.Preview(legacy).Edit!);
        Assert.True(Continuity.Inspect(updated).Matches);
        Assert.Same(c.Board,updated.Board);
    }

    [Fact]
    public void GeneratorDoesNotWireAnOpenResetPinToPower()
    {
        var c=Blink().Apply(new(Change.Unseat,"J3"));
        var d=BoardDrawing.Preview(c);
        Assert.NotEqual(d.Network.Nets["U1.4"],d.Network.Nets["U1.8"]);
        Assert.Contains(d.Warnings,w=>w.Target=="U1.4" && w.Code=="OPEN_PIN");
        Assert.Null(d.Sheet.Symbols["U1"].TimerBlock);
    }

    [Fact]
    public async Task GeneratedSheetAndBoardAgreeAndResetDominates()
    {
        var c=Blink();
        var together=c.Apply(BoardDrawing.Preview(c).Edit!);
        Assert.True(Continuity.Inspect(together).Matches);
        var id=Guid.NewGuid();
        var board=new LiveScope(id,2,together,true);
        var sheet=new LiveScope(id,2,together,false);
        var reset=new LiveScope(id,1,Blink(reset:true),true);
        for(int i=0;i<40;i++)
        {
            board.Advance(400);sheet.Advance(400);reset.Advance(400);
            Assert.Equal(board.Head.B!.Value,sheet.Head.B!.Value,7);
            Assert.Equal(board.Head.A!.Value,sheet.Head.A!.Value,7);
            Assert.Equal(0,reset.Head.Leds.Single().Amps,10);
        }
        var shot=await Analysis.RunAsync(id,2,together,physical:true);
        Assert.True(shot.Raw.At(20,"A")>3);
        Assert.True(shot.Raw.At(49,"A")<.1);
    }

    [Fact]
    public void EverySingleTimerHasTheSameEightTerminalContract()
    {
        foreach(var part in PartCatalogue.Search().Where(p=>p.Model=="timer" && p.Pins.Length==8))
        {
            var scope=new LiveScope(Guid.NewGuid(),1,Blink(number:part.Number),true);
            Advance(scope,2500);
            Assert.True(scope.Head.Leds.Single().Amps>.001);
            Advance(scope,3000);
            Assert.Equal(0,scope.Head.Leds.Single().Amps,9);
        }
    }

    [Fact]
    public void DecadeCounterFollows555ClockWithNoExternalStimulus()
    {
        var c=Blink().Apply(new(Change.MountPart,"U2",Definition:"CD4017BE",First:"F20"));
        int i=10;
        foreach(var (a,b) in new[]{("P5","A20"),("N5","J27"),("N6","A21"),("N7","A23"),("J14","A22")})
            c=c.Apply(new(Change.Jumper,"J"+i++,First:a,Second:b));
        c=c.Apply(new(Change.Clip,"C",First:"J21"));
        var live=new LiveScope(Guid.NewGuid(),1,c,true);
        Advance(live,2000);
        Assert.True(live.Head.C>4.8);
        Advance(live,6500);
        Assert.True(live.Head.C<.1);
    }

    [Fact]
    public void PoweredCountersRegistersAndDualTimersRunFromDc()
    {
        foreach(var part in PartCatalogue.All.Where(p=>p.Model=="sequence" || p.Model=="timer" && p.Pins.Length==14))
        {
            string ground="J"+(4+part.Pins.Length/2);
            var c=Circuit.LabA()
                .Apply(new(Change.MountPart,"U1",Definition:part.Number,First:"F5"))
                .Apply(new(Change.AddSupply,"PS1",First:"A5",Second:ground,Supply:new(Volts:5,Amps:.2m,Enabled:true)))
                .Apply(new(Change.Clip,"A",First:"B5"))
                .Apply(new(Change.Clip,"Ref",First:"I"+(4+part.Pins.Length/2)));
            var live=new LiveScope(Guid.NewGuid(),1,c,true);
            live.Advance(12);
            Assert.Equal(5,live.Head.A!.Value,6);
        }
    }

    [Fact]
    public void PinMapsAndReferencesCannotImpersonateElectricalModels()
    {
        Assert.True(PartCatalogue.Search("NE555P").Single().Simulated);
        var reference=PartCatalogue.Search("DRV8825").Single();
        Assert.True(!reference.Placeable && !reference.Simulated);
        var layout=PartCatalogue.Search("ATMEGA328P-PU").Single();
        Assert.True(layout.Placeable && !layout.Simulated);
        foreach(var p in PartCatalogue.All.Where(p=>p.Model=="layout"))
        {
            var seat=p.Place("F5",0);
            Assert.Equal(p.Pins.Length,seat.Sockets().Distinct().Count());
            Assert.Equal(p,Placement.Empty.Insert("U1",seat).Seats["U1"].Stock());
            Assert.Equal(p.Pins.Length,p.Place("E25",2).Sockets().Distinct().Count());
        }
        var c=Circuit.LabA().Apply(new(Change.MountPart,"U1",Definition:layout.Number,First:"F5"));
        Assert.True(Continuity.Inspect(c).Actual.Issues.Any(i=>i.Code=="LAYOUT_ONLY"));
    }
}
