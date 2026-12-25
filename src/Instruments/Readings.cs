using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;
using System.Text.Json;

namespace Workshop.Instruments;

// A capture is evidence about one snapshot. It never becomes an editable
// project operation and no saved deck is ever executed.
public static class Readings
{
    public static string Save(string file,Measurement result)
    {
        var root=Directory.CreateDirectory(file+".captures");
        string path=Path.Combine(root.FullName,$"{result.ProjectId:N}-{DateTime.UtcNow.Ticks}-{Guid.NewGuid():N}-{result.Target}.json");
        string tmp=path+".tmp";
        try
        {
            File.WriteAllText(tmp,Wire.Encode(result));
            File.Move(tmp,path);
            return Path.GetFileName(path);
        }
        finally { File.Delete(tmp); }
    }

    public static Measurement Latest(string file,Guid project,string? target=null)
    {
        string folder=file+".captures";
        var path=Directory.Exists(folder) ? Directory.EnumerateFiles(folder,$"{project:N}-*.json")
            .OrderDescending(StringComparer.Ordinal).FirstOrDefault(p=>target==null ||
                (target=="assembly") == p.EndsWith("-assembly.json",StringComparison.Ordinal)) : null;
        if (path==null) throw new DomainError("NO_CAPTURE");
        if (new FileInfo(path).Length>16000000) throw new DomainError("CAPTURE_LIMIT");
        var result=Wire.Decode<Measurement>(File.ReadAllText(path));
        var r=result.Raw;
        if (result.ProjectId!=project || r?.Ms is not {Length:>=2} || r.A?.Length!=r.Ms.Length ||
            r.B?.Length!=r.Ms.Length || r.Ms.Zip(r.Ms.Skip(1)).Any(p=>p.First>=p.Second))
            throw new DomainError("INVALID_CAPTURE");
        return result;
    }

    public static async Task<(bool Ok,string Json)> Measure(string file,long? revision=null,bool spice=false,
        bool save=false,double? threshold=null,CancellationToken token=default,bool physical=false)
    {
        var view=Bridge.Invoke(file,new Request(Operation.Replay,AtRevision:revision));
        if (!view.Ok) return (false,Wire.Encode(view));
        if (physical && view.Assembly!.Actual.Issues.Length>0)
            return (false,Wire.Encode(new{ok=false,code="CHECK_ASSEMBLY",view.Revision,view.Assembly.Actual.Issues}));
        if (!physical && view.Schematic!.Issues.Length>0)
            return (false,Wire.Encode(new{ok=false,code="CHECK_DRAWING",view.Revision,view.Schematic.Issues}));
        try
        {
            var m=await Analysis.RunAsync(view.ProjectId!.Value,view.Revision,view.Circuit!,spice,threshold,token,physical);
            return (true,Wire.Encode(new{ok=true,result=m.Summary(),capture=save ? Save(file,m) : null}));
        }
        catch (DomainError e) { return (false,Wire.Encode(new { ok=false, code=e.Code,detail=e.Message })); }
        catch (OperationCanceledException) { return (false,Wire.Encode(new { ok=false, code="CANCELLED" })); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { return (false,Wire.Encode(new { ok=false, code="CAPTURE_WRITE_FAILED" })); }
    }
}
