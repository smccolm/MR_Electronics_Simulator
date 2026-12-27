using System.Text.Json;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop.Instruments;

public record SweepPoint(double Setting,double Vpp,double Output,double PeakMa,double? Frequency,int Limited,
    string? Record);
public record Study(string Operation="run",Setup? Setup=null,long? Revision=null,bool Save=false,
    string? Id=null,string? Baseline=null,SweepAxis Axis=SweepAxis.Frequency,double[]? Values=null,
    int Start=0,int Length=128,Guid? ProjectId=null,double TimeMs=0);
public record RecordFile(string Id,string? Baseline,Run Data);

public static class Studies
{
    private static string Root(string path)=>path+".studies";
    private static string Key(Guid project,string? id)
    {
        if(id==null || !Guid.TryParseExact(id,"N",out var parsed))throw new DomainError("INVALID_RECORD_ID");
        return $"{project:N}-{parsed:N}";
    }
    public static string[] List(string path,Guid project)
    {
        if(!Directory.Exists(Root(path)))return [];
        return Directory.EnumerateFiles(Root(path),$"{project:N}-*.json")
            .OrderByDescending(File.GetLastWriteTimeUtc).Select(p=>Path.GetFileNameWithoutExtension(p)[33..])
            .Where(id=>Guid.TryParseExact(id,"N",out _)).Take(100).ToArray();
    }

    public static RecordFile Read(string path,Guid project,string? id)
    {
        string name=Path.Combine(Root(path),Key(project,id)+".json");
        if(!File.Exists(name))throw new DomainError("RECORD_MISSING");
        if(new FileInfo(name).Length>4000000)throw new DomainError("RECORD_LIMIT");
        var f=Wire.Decode<RecordFile>(File.ReadAllText(name));
        if(f?.Id!=id || f?.Data?.ProjectId!=project || f.Data.Setup==null || f.Data.Raw==null ||
            f.Data.Spectrum?.Volts?.Length!=f.Data.Setup.Count/2+1 || f.Data.A==null || f.Data.B==null ||
            f.Data.Spectrum.Dominant==null || f.Data.Values==null || f.Data.Revision<0 ||
            f.Data.Meter==null || f.Data.Warnings==null || f.Data.Diagnosis?.Hints?.Length!=3)
            throw new DomainError("INVALID_RECORD");
        var c=f.Data.Setup.Resolve();
        var raw=f.Data.Raw;
        if(c!=f.Data.Setup || new[]{raw.A,raw.B,raw.Ma,raw.Terminal}.Any(t=>t==null || t.Length!=c.Count))
            throw new DomainError("INVALID_RECORD");
        return f;
    }

    public static RecordFile Save(string path,Run run,string? baseline=null)
    {
        if(baseline!=null)Read(path,run.ProjectId,baseline);
        var item=new RecordFile(Guid.NewGuid().ToString("N"),baseline,run);
        var folder=Directory.CreateDirectory(Root(path));
        var dest=Path.Combine(folder.FullName,Key(run.ProjectId,item.Id)+".json");
        string tmp=dest+".tmp";
        try
        {
            File.WriteAllText(tmp,Wire.Encode(item));
            File.Move(tmp,dest);
            return item;
        }
        finally { File.Delete(tmp); }
    }

    public static string Export(string path,RecordFile f)
    {
        var run=f.Data;
        var name=Key(run.ProjectId,f.Id)+"-"+Guid.NewGuid().ToString("N")+".csv";
        string dest=Path.Combine(Root(path),name);
        try
        {
            using(var writer=new StreamWriter(dest+".tmp"))
            {
                writer.WriteLine("project_id,revision,record_id,target,time_ms,channel_a_V,channel_b_V,source_mA,terminal_V");
                for(int i=0;i<run.Setup.Count;i++)
                    writer.WriteLine(FormattableString.Invariant(
                        $"{run.ProjectId},{run.Revision},{f.Id},{run.Setup.Target},{i*1000.0/run.Setup.Rate:R},{run.Raw.A[i]:R},{run.Raw.B[i]:R},{run.Raw.Ma[i]:R},{run.Raw.Terminal[i]:R}"));
            }
            File.Move(dest+".tmp",dest);
            return name;
        }
        finally { File.Delete(dest+".tmp"); }
    }

    public static object Compare(Run before,Run after)=>new
    {
        before=before.Revision,after=after.Revision,
        deltaB=after.Raw.B[^1]-before.Raw.B[^1],deltaVpp=after.B.Vpp-before.B.Vpp,
        deltaPeakMa=after.PeakMa-before.PeakMa,
        triggerAligned=before.TriggerMs!=null && after.TriggerMs!=null
    };

    public static SweepAxis[] Axes(Setup setup)
    {
        var axes=new List<SweepAxis>();
        var kind=setup.Target;
        bool isolated=kind is Fixture.Tester or Fixture.Curve;
        bool dc=setup.Drive!.Shape is ShapeKind.Dc or ShapeKind.Step;
        if(!isolated && !dc)axes.AddRange([SweepAxis.Frequency,SweepAxis.Amplitude]);
        if(isolated || dc || kind==Fixture.Amplifier)axes.Add(SweepAxis.Supply);
        if(kind is Fixture.Led or Fixture.Filter or Fixture.Amplifier || isolated && setup.Device==Specimen.Resistor)
            axes.Add(SweepAxis.Resistance);
        if(kind==Fixture.Filter || kind==Fixture.Tester && setup.Device==Specimen.Capacitor)
            axes.Add(SweepAxis.Capacitance);
        if(!isolated)axes.Add(SweepAxis.Load);
        if(kind is Fixture.Drawing or Fixture.Assembly)axes.Add(SweepAxis.Part);
        return [..axes];
    }

    public static Setup Set(Setup c,SweepAxis axis,double value)
    {
        var d=c.Drive!;
        return axis switch
        {
            SweepAxis.Frequency=>c with {Drive=d with {Hz=value}},
            SweepAxis.Supply=>c with {Drive=d with {Supply=value}},
            SweepAxis.Amplitude=>c with {Drive=d with {Peak=value}},
            SweepAxis.Resistance=>c with {Ohms=value},
            SweepAxis.Capacitance=>c with {Microfarads=value},
            SweepAxis.Load=>c with {LoadOhms=value},
            _=>c with {Scale=value}
        };
    }

    public static SweepPoint[] Sweep(Reply view,Setup setup,SweepAxis axis,double[]? values,
        string? savePath,CancellationToken token=default)
    {
        if(values is not {Length:>=2 and <=32})throw new DomainError("SWEEP_LIMIT","Choose 2–32 values.");
        var c=Experiment.ResolveSetup(view,setup);
        if(!Axes(c).Contains(axis))throw new DomainError("UNSUPPORTED_AXIS",axis.ToString());
        var configs=values.Select(v=>Set(c,axis,v).Resolve()).ToArray();
        var points=new List<SweepPoint>();
        for(int i=0;i<values.Length;i++)
        {
            token.ThrowIfCancellationRequested();
            var run=Experiment.Capture(view,configs[i],token);
            points.Add(new(values[i],run.B.Vpp,run.Raw.B[^1],run.PeakMa,run.A.Hz,run.LimitedSamples,
                savePath==null?null:Save(savePath,run).Id));
        }
        return [..points];
    }

    public static (bool Ok,string Json) Execute(string path,string json,CancellationToken token=default)
    {
        try
        {
            if(json.Length>65536)throw new DomainError("REQUEST_LIMIT");
            var q=Wire.Decode<Study>(json)??throw new DomainError("INVALID_REQUEST");
            if(q.Operation=="presets")return(true,Wire.Encode(new{ok=true,
                setups=Enum.GetValues<Fixture>().Select(t=>Setup.Preset(t).Resolve()).ToArray()}));
            var view=Bridge.Invoke(path,new Request(Operation.Replay,ProjectId:q.ProjectId,AtRevision:q.Revision));
            if(!view.Ok)return(false,Wire.Encode(view));
            var project=view.ProjectId!.Value;
            if(q.Operation=="list")return(true,Wire.Encode(new{ok=true,project,records=List(path,project)}));
            // An omitted target used to run an unrelated filter example.
            if(q.Operation is "run" or "sweep" && q.Setup==null)
                throw new DomainError("TARGET_REQUIRED","Choose setup.target, for example assembly, drawing or filter.");
            var setup=q.Setup;
            if(q.Operation=="sweep")
            {
                var resolved=Experiment.ResolveSetup(view,setup!);
                var points=Sweep(view,resolved,q.Axis,q.Values,q.Save?path:null,token);
                return(true,Wire.Encode(new{ok=true,view.ProjectId,view.Revision,setup=resolved,q.Axis,points}));
            }
            if(q.Operation is not ("run" or "read" or "export" or "samples" or "spectrum" or "cursor" or "compare" or "replay"))
                throw new DomainError("UNKNOWN_OPERATION");
            var file=q.Operation=="run"?null:Read(path,project,q.Id);
            if(file!=null && q.Revision.HasValue && q.Revision!=file.Data.Revision)throw new DomainError("REVISION_CONFLICT");
            if(q.Operation=="replay")
            {
                view=Bridge.Invoke(path,new Request(Operation.Replay,ProjectId:project,AtRevision:file!.Data.Revision));
                setup=file.Data.Setup;
            }
            var run=q.Operation is "run" or "replay"?Experiment.Capture(view,setup!,token):file!.Data;
            if(q.Operation=="cursor")
            {
                double t=(run.TriggerMs??0)+q.TimeMs;
                double? Sample(double[] y)=>Acquisition.At(y,run.Setup.Rate,t);
                if(Sample(run.Raw.A)==null)throw new DomainError("OUTSIDE_RECORD");
                return(true,Wire.Encode(new{ok=true,q.Id,run.ProjectId,run.Revision,absoluteMs=t,q.TimeMs,
                    a=Sample(run.Raw.A),b=Sample(run.Raw.B),ma=Sample(run.Raw.Ma),terminal=Sample(run.Raw.Terminal)}));
            }
            if(q.Operation is "samples" or "spectrum")
            {
                bool fft=q.Operation=="spectrum";
                if(q.Length is <1 or >512 || q.Start<0 || q.Start>=(fft?run.Spectrum.Volts.Length:run.Setup.Count))
                    throw new DomainError("INVALID_SLICE");
                object rows=fft?(object)run.Spectrum.Volts.Skip(q.Start).Take(q.Length)
                    .Select((v,i)=>new{hz=(q.Start+i)*run.Spectrum.BinHz,volts=v}).ToArray():
                    run.Raw.A.Skip(q.Start).Take(q.Length).Select((v,i)=>new {ms=(q.Start+i)*1000.0/run.Setup.Rate,
                        a=v,b=run.Raw.B[q.Start+i],ma=run.Raw.Ma[q.Start+i],terminal=run.Raw.Terminal[q.Start+i]}).ToArray();
                return(true,Wire.Encode(new{ok=true,q.Id,run.ProjectId,run.Revision,q.Start,rows}));
            }
            var old=q.Baseline??file?.Baseline;
            if(old==null && q.Operation=="compare")throw new DomainError("BASELINE_REQUIRED");
            object? comparison=null;
            string? warning=null;
            if(old!=null)
            {
                try{comparison=Compare(Read(path,project,old).Data,run);}
                catch(DomainError ex) when(ex.Code=="RECORD_MISSING" && q.Baseline==null &&
                    q.Operation is "read" or "export" or "replay")
                {warning="BASELINE_MISSING";}
            }
            string? csv=q.Operation=="export"?Export(path,file!):null;
            string? record=file?.Id;
            if(q.Operation is "run" or "replay" && q.Save)record=Save(path,run,old).Id;
            return(true,Wire.Encode(new{ok=true,result=run.Summary(),record,baseline=old,comparison,warning,csv}));
        }
        catch(DomainError e){return(false,Wire.Encode(new{ok=false,code=e.Code,detail=e.Message}));}
        catch(OperationCanceledException){return(false,Wire.Encode(new{ok=false,code="CANCELLED"}));}
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException)
        {return(false,Wire.Encode(new{ok=false,code=e is JsonException?"INVALID_JSON":"STUDY_IO"}));}
    }
}
