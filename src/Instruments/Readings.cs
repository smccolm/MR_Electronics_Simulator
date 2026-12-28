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
        if (result.ProjectId!=project || target!=null && result.Target!=target || r?.Ms is not {Length:>=2} || r.A==null || r.B==null || r.C==null ||
            !Network.Channels.Any(ch=>r.Values(ch).Length>0) ||
            Network.Channels.Any(ch=>r.Values(ch).Length!=0 && r.Values(ch).Length!=r.Ms.Length) ||
            (r.C.Length>0)!=(r.DcC!=null) || r.Ms.Zip(r.Ms.Skip(1)).Any(p=>p.First>=p.Second) ||
            result.Frame is { } f && (f.StartTick<0 || f.HeadTick<=f.StartTick || f.HeadTick-f.StartTick>20001 ||
                f.Head is {} h && (h.Leds is not {Length:<=256} || h.Leds.Any(l=>l==null ||
                string.IsNullOrWhiteSpace(l.Id) || !double.IsFinite(l.Amps) || l.Amps<0)) ||
                f.MsDiv is <.1 or >10 || f.VoltsDiv is <.2 or >20 || f.X is <0 or >100 || f.Y is <0 or >100 ||
                f.Edge is not ("roll" or "A+" or "A-" or "B+" or "B-" or "C+" or "C-") || f.Hertz is not (0 or 5 or 10 or 20 or 50 or 100)))
            throw new DomainError("INVALID_CAPTURE");
        return result;
    }

    public static async Task<(bool Ok,string Json)> Measure(string file,long? revision=null,bool spice=false,
        bool save=false,double? threshold=null,CancellationToken token=default,bool physical=false)
    {
        var view=Bridge.Invoke(file,new Request(Operation.Replay,AtRevision:revision));
        if (!view.Ok) return (false,Wire.Encode(view));
        var mounted=view.Circuit!.Boards?.Linked==true?view.Linked!.Network:view.Assembly!.Actual;
        if (physical && mounted.Issues.Length>0)
            return (false,Wire.Encode(new{ok=false,code="CHECK_ASSEMBLY",view.Revision,mounted.Issues}));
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
