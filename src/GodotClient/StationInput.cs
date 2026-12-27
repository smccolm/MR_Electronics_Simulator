using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Workshop.Core;
using Workshop.Instruments;
using CaptureRun=Workshop.Instruments.Run;

namespace Workshop;

public partial class PanelView
{
    internal bool StationOpen {get;private set;}
    internal CaptureRun? Shot {get;private set;}
    private CaptureRun? baseline;
    private RecordFile? saved,referenceFile;
    private Task<CaptureRun>? shotTask;
    private Task<SweepPoint[]>? sweepTask;
    private CancellationTokenSource? stationStop;
    private Setup config=Setup.Preset(Fixture.Filter).Resolve();
    private Source Drive=>config.Drive!;
    private ScopeSetup Scope=>config.Scope!;
    private string section="Scope",chart="Trace",stationNote="",inputValue="";
    private string? editKey;
    private bool freshText,tracking=true,showOverlay,dragMarker;
    private int marker,hintLevel,history;
    private bool reveal;
    private double xTime=2,yTime=6;
    private SweepAxis axis=SweepAxis.Frequency;
    private SweepPoint[]? points;
    private string sweepValues="64, 128, 256, 512";
    private bool Busy=>shotTask!=null || sweepTask!=null;
    internal bool StationBusy=>Busy;
    internal string StationNotice=>stationNote;
    private static readonly Rect2 GraphArea=new(75,232,854,303);
    private static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
    private double SpanMs=>Scope.MsDiv*10;
    private double PlotStart=>Shot?.TriggerMs is double t?t-SpanMs*Scope.PrePercent/100:0;

    internal void ToggleStation()
    {
        StopMeasurement();CancelGesture();CancelBoardDrag();
        StationOpen=!StationOpen;editKey=null;dragMarker=false;
        if(!StationOpen)StopStation();
        else
        {
            var target=Physical?Fixture.Assembly:Fixture.Drawing;
            if(Shot==null || Shot.Setup.Target!=target || !ValidReading(Shot.Revision))
                SelectFixture(target);
        }
        QueueRedraw();
    }

    private void SelectFixture(Fixture target)
    {
        LoadExperiment(target is Fixture.Assembly or Fixture.Drawing
            ? Experiment.ResolveSetup(Desk.View,new Setup(target)) : Setup.Preset(target).Resolve());
    }

    private void LoadExperiment(Setup setup)
    {
        var target=setup.Target;
        config=setup;
        xTime=SpanMs*.1;yTime=SpanMs*.3;
        chart=target==Fixture.Curve?"I–V":"Trace";
        axis=target switch {Fixture.Drawing or Fixture.Assembly=>SweepAxis.Part,Fixture.Amplifier=>SweepAxis.Amplitude,
            Fixture.Led or Fixture.Curve or Fixture.Tester=>SweepAxis.Supply,_=>SweepAxis.Frequency};
        sweepValues=AxisDefaults();
        Shot=null;saved=null;points=null;tracking=true;showOverlay=false;history=0;
        StartShot();
    }

    private string AxisDefaults()=>axis switch
    {
        SweepAxis.Supply=>"1, 2, 3, 4, 5", SweepAxis.Resistance=>"220, 330, 470, 1000",
        SweepAxis.Capacitance=>".1, .47, 1, 2.2",SweepAxis.Part=>".5, 1, 1.5, 2",
        SweepAxis.Amplitude=>".05, .1, .25, .5",SweepAxis.Load=>"100, 220, 470, 1000",_=>"64, 128, 256, 512"
    };

    internal void StopStation()=>stationStop?.Cancel();

    private void StartShot(bool sweep=false)
    {
        if(Busy)return;
        var view=Desk.View;
        var setup=config.Resolve();
        stationNote="";reveal=false;hintLevel=0;
        if(setup.Target is Fixture.Assembly or Fixture.Drawing)
        {
            var net=setup.Target==Fixture.Assembly?Mounted:Net;
            if(BoardDc)
            {
                Shot=null;points=null;saved=null;showOverlay=false;
                stationNote=RackSignal(setup)+". Measure on the board. The rack needs a step source.";
                return;
            }
            if(net.Issues.FirstOrDefault() is { } problem)
            {
                Shot=null;points=null;saved=null;showOverlay=false;
                stationNote=problem.Target+"   /   "+problem.Advice;
                return;
            }
        }
        if(!sweep){points=null;if(chart=="Sweep")chart="Trace";}
        double[] values=sweep?sweepValues.Split(',').Select(v=>double.Parse(v,NumberStyles.Float,Invariant)).ToArray():[];
        stationStop=new();
        var token=stationStop.Token;
        if(sweep)
        {
            var path=Desk.File;
            var parameter=axis;
            sweepTask=Task.Run(()=>Studies.Sweep(view,setup,parameter,values,path,token),token);
        }
        else shotTask=Task.Run(()=>Experiment.Capture(view,setup,token),token);
    }

    private void StationError(Exception e)
    {
        stationNote=e switch
        {
            OperationCanceledException=>"Stopped. Previous capture retained.",
            DomainError d=>d.Code+"   /   "+d.Message,
            FormatException or OverflowException=>"Check the number or comma-separated sweep values.",
            _=>"Could not complete operation. "+e.Message
        };
        QueueRedraw();
    }

    internal void PollStation()
    {
        if(!Busy || shotTask is {IsCompleted:false} || sweepTask is {IsCompleted:false})return;
        try
        {
            stationStop!.Token.ThrowIfCancellationRequested();
            if(shotTask!=null)
            {
                bool resetCursors=Shot==null;
                Shot=shotTask.GetAwaiter().GetResult();
                if(resetCursors)
                {
                    xTime=PlotStart+SpanMs*.32;
                    yTime=PlotStart+SpanMs*.64;
                }
                saved=null;history=0;stationNote="";
            }
            else
            {
                points=sweepTask!.GetAwaiter().GetResult();
                stationNote=Desk.Persistent?"Sweep saved   /   Each point includes its raw capture.":"Sweep complete";
                chart="Sweep";
            }
        }
        catch(Exception e){StationError(e);}
        finally
        {
            stationStop?.Dispose();stationStop=null;
            sweepTask=null;shotTask=null;QueueRedraw();
        }
    }

    private void SaveStudy(bool csv)
    {
        if(Desk.File==null || Shot==null)return;
        saved??=Studies.Save(Desk.File,Shot,showOverlay?referenceFile?.Id:null);
        stationNote=csv?"CSV   /   "+Studies.Export(Desk.File,saved):"Study saved in "+Desk.Title+".studies   /   "+saved.Id+"   ·   r"+Shot.Revision;
        history=0;
    }

    private void RecallStudy()
    {
        if(Desk.File==null)return;
        var ids=Studies.List(Desk.File,Desk.View.ProjectId!.Value);
        if(ids.Length==0)throw new DomainError("NO_RECORDS","Save a capture first.");
        history%=ids.Length;
        var item=Studies.Read(Desk.File,Desk.View.ProjectId.Value,ids[history]);
        history++;
        Shot=item.Data;config=Shot.Setup.Resolve();
        axis=Studies.Axes(config)[0];sweepValues=AxisDefaults();
        saved=item;tracking=false;reveal=false;hintLevel=0;
        chart=config.Target==Fixture.Curve?"I–V":"Trace";points=null;
        stationNote=$"History   {history} / {ids.Length}     ·     {RackTarget(Shot.Setup)}     ·     {item.Id}";
        showOverlay=false;
        if(item.Baseline!=null)
        {
            referenceFile=null;baseline=null;
            try
            {
                referenceFile=Studies.Read(Desk.File,Shot.ProjectId,item.Baseline);
                baseline=referenceFile.Data;showOverlay=true;
            }
            catch(DomainError ex) when(ex.Code=="RECORD_MISSING")
            {stationNote="Capture loaded. The linked reference file is missing.";}
        }
    }

    private void ApplyConfig(Setup next)
    {
        config=next.Resolve();stationNote="";
        var available=Studies.Axes(config);
        if(!available.Contains(axis)){axis=available[0];sweepValues=AxisDefaults();}
        if(tracking)StartShot();
    }

    private void EditField(string field,string value)
    {editKey=field;inputValue=value;freshText=true;}

    private void CommitField()
    {
        string? key=editKey;
        string value=inputValue.Trim();
        editKey=null;
        if(key=="values"){sweepValues=value;return;}
        if(key=="idea"){ApplyConfig(config with {Hypothesis=value});return;}
        if(key=="part"){ApplyConfig(config with {Part=value.Length==0?null:value});return;}
        double x=double.Parse(value,NumberStyles.Float,Invariant);
        if(!double.IsFinite(x))throw new FormatException();
        int Integer()=>x==Math.Truncate(x)?checked((int)x):throw new FormatException();
        var d=Drive;var s=Scope;
        var updated=key switch
        {
            "ms"=>config with {Scope=s with {MsDiv=x}},
            "level"=>config with {Scope=s with {Level=x}},
            "pre"=>config with {Scope=s with {PrePercent=x}},
            "gateMs"=>config with {Scope=s with {GateMs=x}},
            "voltsA"=>config with {Scope=s with {A=s.A! with {Volts=x}}},
            "voltsB"=>config with {Scope=s with {B=s.B! with {Volts=x}}},
            "offsetA"=>config with {Scope=s with {A=s.A! with {Offset=x}}},
            "offsetB"=>config with {Scope=s with {B=s.B! with {Offset=x}}},
            "rate"=>config with {Rate=Integer()},
            "count"=>config with {Count=Integer()},
            "supply"=>config with {Drive=d with {Supply=x}},
            "limit"=>config with {Drive=d with {LimitMa=x}},
            "hz"=>config with {Drive=d with {Hz=x}},
            "peak"=>config with {Drive=d with {Peak=x}},
            "dc"=>config with {Drive=d with {Offset=x}},
            "duty"=>config with {Drive=d with {Duty=x}},
            "phase"=>config with {Drive=d with {Phase=x}},
            "z"=>config with {Drive=d with {Ohms=x}},
            "load"=>config with {LoadOhms=x},
            "stepLoad"=>config with {StepLoadOhms=x},
            "ohm"=>config with {Ohms=x},
            "cap"=>config with {Microfarads=x},
            "seed"=>config with {Seed=Integer()},
            "tol"=>config with {Tolerance=x},
            "scale"=>config with {Scale=x},
            _=>config
        };
        ApplyConfig(updated);
    }

    private static T NextOption<T>(T current,params T[] choices)
    {
        if(choices.Length==0)choices=(T[])Enum.GetValues(typeof(T));
        return choices[(Array.IndexOf(choices,current)+1)%choices.Length];
    }

    private void StationCommand(string cmd)
    {
        if(cmd is "closeRack" or "returnProject"){ToggleStation();return;}
        if(cmd=="logic" && CanOpenLogic){ToggleLogic();return;}
        if(cmd=="hold"){tracking=false;StopStation();return;}
        if(Busy)return;
        if(cmd=="measureBoard" && BoardDc)
        {
            ToggleStation();if(Drawing)ToggleSheet();
            Dock.Hidden=false;Dock.Tab="Oscilloscope";OwnerLab.ResizeWorkspace();BeginRun(false);return;
        }
        if(cmd=="tryFilter"){SelectFixture(Fixture.Filter);return;}
        if(cmd.StartsWith("lab/")){SelectFixture(Enum.Parse<Fixture>(cmd[4..]));return;}
        if(cmd.StartsWith("sect/")){section=cmd[5..];return;}
        if(cmd.StartsWith("chart/")){chart=cmd[6..];return;}
        if(cmd.StartsWith("edit/"))
        {
            var entry=cmd.Split('/',3);EditField(entry[1],entry[2]);return;
        }
        var s=Scope;var d=Drive;
        void SetScope(ScopeSetup change)=>ApplyConfig(config with {Scope=change});
        switch(cmd)
        {
            case "track":tracking=true;StartShot();break;
            case "single":tracking=false;StartShot();break;
            case "pin":
                if(Shot==null)return;
                if(Desk.Persistent)SaveStudy(false);
                baseline=Shot;referenceFile=saved;showOverlay=true;
                stationNote=(Desk.Persistent?"Reference saved":"Session reference")+" · r"+Shot.Revision+"   /   Change a setting to compare.";break;
            case "refStyle":dashedReference=!dashedReference;break;
            case "refDiff":
                if(Shot!=null && baseline!=null)ReadDetails("Reference → display",string.Join("\n",RackChanges(baseline,Shot)));
                break;
            case "overlay":showOverlay=!showOverlay;break;
            case "archive":SaveStudy(false);break;
            case "export":SaveStudy(true);break;
            case "history":RecallStudy();break;
            case "source":SetScope(s with {Trigger=NextOption(s.Trigger)});break;
            case "slope":SetScope(s with {Falling=!s.Falling});break;
            case "channel":SetScope(s with {Analyze=NextOption(s.Analyze)});break;
            case "window":SetScope(s with {Window=NextOption(s.Window)});break;
            case "visibleA":SetScope(s with {A=s.A! with {Visible=!s.A!.Visible}});break;
            case "visibleB":SetScope(s with {B=s.B! with {Visible=!s.B!.Visible}});break;
            case "probeA":SetScope(s with {A=s.A! with {Probe=NextOption(s.A!.Probe,1,10,100)}});break;
            case "probeB":SetScope(s with {B=s.B! with {Probe=NextOption(s.B!.Probe,1,10,100)}});break;
            case "power":ApplyConfig(config with {Drive=d with {Enabled=!d.Enabled},Meter=MeterMode.Voltage});break;
            case "shape":ApplyConfig(config with {Drive=d with {Shape=NextOption(d.Shape)}});break;
            case "meter":ApplyConfig(config with {Meter=!d.Enabled && config.Target is Fixture.Drawing or Fixture.Assembly or Fixture.Filter ?
                NextOption(config.Meter):NextOption(config.Meter,MeterMode.Voltage,MeterMode.Current)});break;
            case "device":ApplyConfig(config with {Device=config.Target==Fixture.Curve?
                NextOption(config.Device,Specimen.Resistor,Specimen.Led):NextOption(config.Device)});break;
            case "fault":
                var fault=config.Target switch
                {
                    Fixture.Drawing or Fixture.Assembly=>NextOption(config.Fault,Fault.None,Fault.OpenLoad,Fault.DoubleValue),
                    Fixture.Signal=>NextOption(config.Fault,Fault.None,Fault.DoubleFrequency),
                    Fixture.Filter=>NextOption(config.Fault,Fault.None,Fault.MissingCap,Fault.DoubleFrequency),
                    Fixture.Led=>NextOption(config.Fault,Fault.None,Fault.BypassedResistor),
                    Fixture.Amplifier=>NextOption(config.Fault,Fault.None,Fault.Overdrive),
                    _=>Fault.None
                };
                ApplyConfig(config with {Fault=fault});break;
            case "axis":axis=NextOption(axis,Studies.Axes(config));sweepValues=AxisDefaults();points=null;if(chart=="Sweep")chart="Trace";break;
            case "sweep":StartShot(true);break;
            case "hint":hintLevel=hintLevel%3+1;reveal=false;break;
            case "answer":reveal=!reveal;break;
        }
    }

    private void MoveMarker(Vector2 p)
    {
        double t=PlotStart+(Math.Clamp(p.X,GraphArea.Position.X,GraphArea.End.X)-GraphArea.Position.X)*SpanMs/GraphArea.Size.X;
        if(marker==0)xTime=t;else yTime=t;
    }

    internal void StationInput(InputEvent e)
    {
        QueueRedraw();
        try
        {
            if(e is InputEventKey {Pressed:true} k)
            {
                if(editKey!=null)
                {
                    if(k.Keycode==Key.Escape){editKey=null;return;}
                    if(k.Keycode is Key.Enter or Key.KpEnter){CommitField();return;}
                    if(k.Keycode==Key.Backspace){inputValue=freshText||inputValue.Length==0?"":inputValue[..^1];freshText=false;}
                    else if(k.Unicode is >=32 and <65535 && !k.CtrlPressed)
                    {
                        if(freshText)inputValue="";
                        if(inputValue.Length<280)inputValue+=(char)k.Unicode;
                        freshText=false;
                    }
                    return;
                }
                if(k.Echo)return;
                StationCommand(k.Keycode switch
                {
                    Key.Escape or Key.F7=>"closeRack",Key.F5=>"single",Key.Space=>"hold",
                    Key.S when k.CtrlPressed=>"archive",Key.P=>"pin",Key.H=>"hint",_=>""
                });
                return;
            }
            var p=OwnerLab.Mouse;
            if(e is InputEventMouseMotion && dragMarker){MoveMarker(p);return;}
            if(e is not InputEventMouseButton mouse)return;
            if(mouse.ButtonIndex==MouseButton.Right){editKey=null;dragMarker=false;return;}
            if(!mouse.Pressed){dragMarker=false;return;}
            if(editKey!=null){CommitField();return;}
            if(mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && GraphArea.HasPoint(p) && !Busy)
            {
                ApplyConfig(config with {Scope=Scope with {MsDiv=Math.Clamp(Scope.MsDiv*(mouse.ButtonIndex==MouseButton.WheelUp?.5:2),.001,1000)}});
                return;
            }
            if(mouse.ButtonIndex!=MouseButton.Left)return;
            foreach(var (zone,cmd) in Buttons)if(zone.HasPoint(p)){StationCommand(cmd);return;}
            if(GraphArea.HasPoint(p) && chart=="Trace")
            {
                double t=PlotStart+(p.X-GraphArea.Position.X)*SpanMs/GraphArea.Size.X;
                marker=mouse.ShiftPressed || Math.Abs(t-yTime)<Math.Abs(t-xTime)?1:0;
                dragMarker=true;MoveMarker(p);
            }
        }
        catch(Exception error){StationError(error);}
    }
}
