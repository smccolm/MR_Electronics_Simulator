using Godot;
using System;
using System.Linq;
using Workshop.Instruments;
using CaptureRun=Workshop.Instruments.Run;

namespace Workshop;

public partial class PanelView
{
    private const string Ice="8bc1fa", Violet="c4abff", RackInk="08151c";
    private static string ShortFixture(Fixture id)=>id switch
    {
        Fixture.Led=>"LED",Fixture.Amplifier=>"Transistor",Fixture.Filter=>"RC filter",
        Fixture.Signal=>"Generator",Fixture.Drawing=>"Schematic",Fixture.Assembly=>"Breadboard",
        Fixture.Tester=>"Tester",_=>"Curve tracer"
    };
    private static string Number(double? value,string units="")=>value==null?"—":
        value.Value.ToString("0.###",Invariant)+units;

    private static string RackTarget(Setup setup)=>setup.Target switch
    {
        Fixture.Assembly or Fixture.Drawing=>ShortFixture(setup.Target),
        Fixture.Tester or Fixture.Curve=>"Isolated  ·  "+ShortFixture(setup.Target),
        _=>"Example  ·  "+ShortFixture(setup.Target)
    };

    private static string FaultName(Fault fault)=>fault switch
    {
        Fault.BypassedResistor=>"Resistor bypassed",Fault.OpenLoad=>"Open load",Fault.MissingCap=>"Missing capacitor",
        Fault.DoubleFrequency=>"Double frequency",Fault.DoubleValue=>"Double value",_=>fault.ToString()
    };
    private bool BoardDc=>config.Target==Fixture.Assembly && Mounted.Devices.Any(d=>d.Model=="supply");
    private string RackSignal(Setup setup)
    {
        var source=setup.Drive!;
        if(setup.Target is not (Fixture.Assembly or Fixture.Drawing))return RackTarget(setup);
        var name=setup.Target==Fixture.Assembly && Linked && (Shot==null || ValidReading(Shot.Revision))
            ?"Linked boards":ShortFixture(setup.Target);
        var network=setup.Target==Fixture.Assembly?Mounted:Net;
        if(Shot==null || ValidReading(Shot.Revision))
        {
            if(network.Devices.FirstOrDefault(d=>d.Model=="supply") is { } dc)
                return $"{dc.Id} · {dc.Value:0.###} V regulated DC";
            if(network.Power?.FirstOrDefault() is { } supply)return $"{supply.Id} · {supply.Mode}";
            if(!network.Devices.Any(d=>d.Model=="step"))return name+" · No source";
        }
        if(!source.Enabled)return name+"  ·  Output off";
        if(source.Shape is not (ShapeKind.Step or ShapeKind.Dc))
            return $"{name}  ·  {source.Shape}  {Number(source.Hz," Hz")}";
        bool changed=network.Devices.Any(d=>d.Model=="step" && (double)d.Value!=source.Supply);
        return name+"  ·  "+Number(source.Supply," V")+" "+source.Shape+
            (changed && (Shot==null || ValidReading(Shot.Revision))?" override":"");
    }

    private void DrawStation()
    {
        Box(0,0,1440,900,Dark);Box(0,0,1440,76,"102029");
        Box(24,17,43,43,"183f3e",9,"38766e");
        for(int j=0;j<6;j++)
            Line(33+j*5,49,33+j*5,49-new[]{8,18,25,13,20,7}[j],Teal,2.6f);
        Text(81,46,"Instruments",23);
        Button(239,21,136,"‹   Return    F7","closeRack");
        Button(389,21,135,"Logic    F8","logic",false,CanOpenLogic);
        Text(549,44,"REV "+State.Revision.ToString("D3"),14,Muted,true);
        Button(619,19,80,"Auto","track",tracking,!Busy,38);
        Button(706,19,112,"Single   F5","single",false,!Busy,38);
        Button(825,19,74,"Hold","hold",!tracking,true,38);
        Button(906,19,179,Desk.Persistent?"Save reference trace":"Use reference trace","pin",false,!Busy && Shot!=null,38);
        Button(1092,19,101,"Save study","archive",false,!Busy && Shot!=null && Desk.Persistent,38);
        Button(1201,19,103,"History","history",false,!Busy && Desk.Persistent,38);
        Button(1312,19,104,"CSV   ↗","export",false,!Busy && Shot!=null && Desk.Persistent,38);
        int x=24;
        foreach(var f in new[]{Fixture.Drawing,Fixture.Assembly,Fixture.Signal,Fixture.Filter,
            Fixture.Led,Fixture.Amplifier,Fixture.Tester,Fixture.Curve})
        {
            if(f is Fixture.Signal or Fixture.Tester)
            {Line(x+5,96,x+5,126,Rule,2);x+=19;}
            int width=f switch {Fixture.Assembly=>175,Fixture.Drawing=>161,Fixture.Led=>112,Fixture.Curve=>184,
                Fixture.Tester=>144,Fixture.Amplifier=>171,Fixture.Signal=>179,_=>172};
            string title=f==Fixture.Filter?"RC filter example":ShortFixture(f);
            Button(x,91,width,title,"lab/"+f,config.Target==f,!Busy,40);
            x+=width+8;
        }
        DrawStationPlot();DrawRackControls();DrawReadings();
        if(editKey!=null)
        {
            DrawRect(new Rect2(0,0,1440,900),new Color("040e16ae"));
            Box(309,332,822,202,Face,14,"467179");
            Text(336,376,editKey=="idea"?"Record a prediction":editKey=="values"?"Sweep values   /   comma separated":
                editKey=="part"?"Component ID":"Edit setting   /   "+editKey,21);
            Box(337,393,764,61,RackInk,6,Teal);
            LabelText(354,433,730,(inputValue.Length>57?"…"+inputValue[^57..]:inputValue)+"│",20,freshText?Ice:Ink);
            Text(339,495,"Type to replace    ·    Enter to apply    ·    Esc to cancel",16,Muted);
        }
    }

    private void DrawRackControls()
    {
        Box(980,149,436,727,Face,12,Rule);
        int x=999;
        foreach(var name in new[]{"Scope","Source","Meter","Study"})
        {
            Button(x,168,94,name,"sect/"+name,section==name,true,36);x+=101;
        }
        float y=221;
        void Row(string title,string caption,string cmd,bool active=false,bool enabled=true)
        {
            LabelText(1004,y+23,194,title,15,Muted);
            var key=cmd.Split('/').ElementAtOrDefault(1);
            string channel=key is "voltsA" or "offsetA"?"Channel A ":key is "voltsB" or "offsetB"?"Channel B ":"";
            Button(1204,y,191,caption,cmd,active,enabled && !Busy,34,channel+title+" "+caption);y+=42;
        }
        void Field(string title,double value,string key,string suffix="")=>
            Row(title,Number(value,suffix),"edit/"+key+"/"+value.ToString("G",Invariant));
        void Pair(string left,string cmd,string right,string other,bool flag=false,bool secondFlag=false)
        {
            Button(1001,y,192,left,cmd,flag,!Busy,34);Button(1203,y,192,right,other,secondFlag,!Busy,34);y+=42;
        }
        void Heading(string caption,string color)
        {
            Text(1004,y+19,caption,14,color,true);Line(1003,y+28,1394,y+28);y+=38;
        }
        var s=Scope;var d=Drive;
        bool isolated=config.Target is Fixture.Tester or Fixture.Curve;
        bool project=config.Target is Fixture.Drawing or Fixture.Assembly;
        if(section=="Scope")
        {
            Field("Time per division",s.MsDiv,"ms"," ms");
            Pair("Trigger   /   "+s.Trigger,"source",s.Falling?"Falling edge":"Rising edge","slope");
            Field("Threshold",s.Level,"level"," V");Field("Pre-trigger",s.PrePercent,"pre"," %");
            foreach(bool first in new[]{true,false})
            {
                var v=first?s.A!:s.B!;string ch=first?"A":"B";
                Heading("CHANNEL "+ch+"   /   "+(first?Shot?.ChannelA:Shot?.ChannelB),first?Amber:Teal);
                Pair(v.Visible?"Visible":"Hidden","visible"+ch,"Probe   "+v.Probe+"×","probe"+ch,v.Visible);
                Field("Input per division",v.Volts,"volts"+ch," V");Field("Center at tip",v.Offset,"offset"+ch," V");
            }
            Pair("FFT   /   "+s.Analyze,"channel",s.Window.ToString(),"window");
        }
        else if(section=="Source")
        {
            if(!isolated)Pair(d.Enabled?"Output on":"Output off","power",d.Shape.ToString(),"shape",d.Enabled);
            else Heading("ISOLATED TEST SOURCE",Ice);
            Field(project?"Rack preset only":"DC supply",d.Supply,"supply"," V");Field("Current limit",d.LimitMa,"limit"," mA");
            if(!isolated)
            {
                Field("Frequency",d.Hz,"hz"," Hz");Field("Peak amplitude",d.Peak,"peak"," V");
                Field("DC offset",d.Offset,"dc"," V");Field("Square duty",d.Duty,"duty"," %");
                Field("Phase",d.Phase,"phase","°");
            }
            Field("Source impedance",d.Ohms,"z"," Ω");
            if(!isolated)
            {
                if(config.LoadOhms==0)Row("Load at B","Off","edit/load/0");
                else Field("Load at B",config.LoadOhms,"load"," Ω");
                if(config.StepLoadOhms==0)Row("Load at halfway","No change","edit/stepLoad/0");
                else Field("Load at halfway",config.StepLoadOhms,"stepLoad"," Ω");
            }
            if(config.Target is Fixture.Filter or Fixture.Amplifier or Fixture.Led || isolated && config.Device==Specimen.Resistor)
                Field(config.Target==Fixture.Amplifier?"Collector resistance":"Resistance",config.Ohms,"ohm"," Ω");
            if(config.Target==Fixture.Filter || isolated && config.Device==Specimen.Capacitor)
                Field("Capacitance",config.Microfarads,"cap"," µF");
            if(isolated)Row("Device under test",config.Device.ToString(),"device");
        }
        else if(section=="Meter")
        {
            Heading("ACQUISITION",Ice);
            Field("Sample rate",config.Rate,"rate"," Sa/s");
            Field("Record length",config.Count,"count"," pts");
            Field("Counter gate",s.GateMs,"gateMs"," ms");
            Pair("Analyze   /   "+s.Analyze,"channel",s.Window.ToString(),"window");
            Heading("MULTIMETER",Teal);
            Row("Measurement",config.Meter.ToString(),"meter");
            if(!isolated)Row("Source",d.Enabled?"On":"Off","power",d.Enabled);
            if(Shot is { } meter)
            {
                Box(1001,y,394,134,RackInk,8,Rule);
                Text(1018,y+29,meter.Meter.Binding,16,Muted);
                Text(1018,y+77,meter.Meter.Value==null?"OL":Number(meter.Meter.Value," "+meter.Meter.Unit),33,Teal,true);
                Text(1018,y+111,meter.Meter.State,16,Muted);y+=148;
                if(meter.Test is { } test)
                    LabelText(1003,y+19,388,test.Method+"   ·   "+Number(test.Value," "+test.Unit),15,Amber);
                else LabelText(1003,y+19,388,"Source   "+Number(meter.FinalVolts," V")+"    ·    Peak   "+Number(meter.PeakMa," mA"),15,Muted);
            }
        }
        else
        {
            Heading("CONTROLLED EXPERIMENT",Ice);
            if(!isolated)Row("Inject fault",FaultName(config.Fault),"fault",config.Fault!=Fault.None);
            if(project)
            {
                Row("Component",config.Part??(config.Fault==Fault.OpenLoad?"R2":"R1"),"edit/part/"+config.Part);
                Field("Part multiplier",config.Scale,"scale","×");
            }
            Field("Tolerance",config.Tolerance,"tol"," %");Field("Seed",config.Seed,"seed");
            Row("Hypothesis",config.Hypothesis==""?"Add prediction":"Edit prediction","edit/idea/"+config.Hypothesis);
            LabelText(1004,y+18,388,config.Hypothesis==""?"What will change and why?":config.Hypothesis,15,Muted);
            y+=35;Heading("SWEEP",Teal);
            Row("Parameter",axis.ToString(),"axis");
            Row("Values",sweepValues.Length>21?sweepValues[..18]+"…":sweepValues,"edit/values/"+sweepValues);
            Button(1001,y,394,Desk.Persistent?"Run sweep and save points":"Run sweep","sweep",true,!Busy,37);
            y+=49;
            if(Shot!=null)LabelText(1003,y+20,382,string.Join("    ",Shot.Values.Select(p=>p.Key+"  "+Number(p.Value))),14,Ice);
        }
        Line(1003,777,1393,777);
        var note=section switch
        {
            "Scope"=>("Wheel zoom keeps cursor timestamps.","Probe ratio attenuates the display input."),
            "Meter"=>("Voltage reads B to Ref. Current is in series.","For Ω or continuity, turn the RC supply off."),
            "Study"=>("Faults affect this run only.","Sweep points share the same tolerance seed."),
            _ when section=="Source" && project=>("Rack test settings only. The board is unchanged.","Edit the DC supply on the Power tab."),
            _ when isolated=>("The device is isolated from the project.","The tester drives it through a known resistor."),
            _ when config.Target==Fixture.Amplifier=>("Bias and peak drive the base via 10 kΩ.","Collector supply limit applies to VCC."),
            _=>("DC and step use the supply voltage.","Enter 0 to disable the load or load step.")
        };
        Text(1004,812,note.Item1,15,Muted);Text(1004,841,note.Item2,15,Muted);
    }

    private void DrawReadings()
    {
        Box(24,636,938,240,Face,12,Rule);
        if(Shot is not { } run)
        {
            Text(48,690,"No captured samples",22);
            LabelText(48,730,885,stationNote==""?"Choose a connected target or one of the instrument exercises.":stationNote,16,Amber);
            return;
        }
        var stats=run.Setup.Scope!.Analyze==Channel.A?run.A:run.B;
        void Metric(int x,string name,string value,string color)
        {
            Text(x,669,name,13,Muted,true);LabelText(x,705,163,value,21,color);
        }
        Metric(48,"A   /   Vpp",Number(run.A.Vpp," V"),Amber);
        Metric(227,"B   /   Vpp",Number(run.B.Vpp," V"),Teal);
        Metric(406,"COUNTER  "+run.Setup.Scope.Analyze,Number(stats.Hz," Hz"),Ice);
        Metric(589,"PEAK CURRENT",Number(run.PeakMa," mA"),Ink);
        Metric(769,run.Test?.Kind.ToUpperInvariant()??run.Meter.Mode.ToUpperInvariant(),
            run.Test is {} test?Number(test.Value," "+test.Unit):run.Meter.Value==null?"OL":Number(run.Meter.Value," "+run.Meter.Unit),Teal);
        Line(48,724,938,724);
        string description=run.Setup.Target switch
        {
            Fixture.Led=>"Supply  →  R1  →  LED  →  return     /     Check current before reducing R1.",
            Fixture.Filter=>"VIN  →  R1  →  OUT     /     C1 connects OUT to ground. Compare amplitude and lag.",
            Fixture.Amplifier=>"NPN common emitter    /    β 100    ·    0.7 V turn-on    ·    0.2 V saturation",
            Fixture.Signal=>"A is the open-circuit request. B is the loaded output.",
            Fixture.Curve or Fixture.Tester=>run.Test?.Method??"Isolated component",
            _=>$"A   {run.ChannelA}      B   {run.ChannelB}      Ref   {run.Reference}     /     {ShortFixture(run.Setup.Target)}   r{run.Revision}"
        };
        string title=reveal?run.Diagnosis.Finding:hintLevel>0?"Hint   "+hintLevel+" / 3":RackTarget(run.Setup);
        LabelText(48,759,573,title,20,reveal?Teal:Ink);
        Button(630,736,122,hintLevel==0?"Hint   H":"Next hint","hint");
        Button(760,736,178,reveal?"Hide diagnosis":"Diagnose","answer",reveal);
        LabelText(48,794,885,reveal?run.Diagnosis.Evidence:hintLevel>0?run.Diagnosis.Hints[hintLevel-1]:description,16,Muted);
        string flags=string.Join("   ·   ",run.Warnings.Select(w=>w switch
        {
            "NO_TRIGGER"=>"No edge in record", "CURRENT_LIMIT"=>"Current limited",
            "PARTIAL_WINDOW"=>"Partial trigger window", "GATE_TRUNCATED"=>"Counter gate shortened",
            "LOW_SAMPLES_PER_CYCLE"=>"Few samples per cycle","ALIASED_FUNDAMENTAL"=>"Aliasing at this sample rate",
            "HARMONICS_MAY_ALIAS"=>"Harmonics may alias",_=>w
        }));
        var status=stationNote!=""?stationNote:flags!=""?flags:
            $"Gate   {Number(stats.GateMs)} ms     ·     {stats.Edges} edges     ·     Period   {Number(stats.PeriodMs)} ms     ·     RMS   {Number(stats.Rms)} V";
        Box(43,812,899,46,RackInk,6);
        LabelText(58,841,866,status,15,stationNote!="" || flags!=""?Amber:Ice);
    }
}
