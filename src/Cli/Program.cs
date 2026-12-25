using System.Text.Json;
using System.Text.Json.Serialization;
using Workshop.Core;
using Workshop.Projects;
using Library = Workshop.Catalogue.Index;
using Workshop.Ngspice;

var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    Converters = { new JsonStringEnumConverter() },
    WriteIndented = true
};
void Emit(object result) => Console.WriteLine(JsonSerializer.Serialize(result, options));

if (args.Length is 2 or 3 && args[0]=="project")
{
    var reply=Bridge.Invoke(args[1],args.Length==3 ? args[2] : Console.In.ReadToEnd());
    Console.WriteLine(Wire.Encode(reply));
    return reply.Ok ? 0 : 2;
}
try
{
    if (args is ["index",var root]) { Emit(new { entries=Library.Rebuild(root) }); return 0; }
    if (args is ["search",var folder,var query]) { Emit(Library.Search(folder,query)); return 0; }
}
catch (Exception e) when (e is IOException or DomainError or Microsoft.Data.Sqlite.SqliteException or UnauthorizedAccessException)
{
    Emit(new { error="INDEX_FAILED", detail=e.Message });
    return 2;
}
if (args.Any(a => a is not ("--fault" or "--repair" or "--spice" or "--help")))
{
    Emit(new { error = "INVALID_ARGUMENT", usage = "Use --help" });
    return 2;
}
if (args.Contains("--help"))
{
    Emit(new { usage = "project FILE.mrlab [JSON or stdin] | index DIR | search DIR TERM", fixture = "rc-bench", flags = new[] { "--fault", "--repair", "--spice" },
        note = "Move J1 to B11, optionally repair to B10, then measure. --spice needs ngspice on PATH." });
    return 0;
}

var bench = new Session(Session.New(new(Operation.Create)));
Build Measure() => bench.Dispatch(new(Operation.Inspect)).Build!;
void Move(Socket to)
{
    if (Measure().Lead==to) return;
    var result=bench.Dispatch(new(Operation.Apply,bench.Revision,Guid.NewGuid().ToString(),
        [new(Change.Move,"J1",Text:to.ToString(),Member:"J1.1")],bench.Id));
    if (!result.Ok) throw new DomainError(result.Code);
}
if (args.Contains("--fault")) Move(Socket.B11);
var before = Measure();
if (args.Contains("--repair")) Move(Socket.B10);
var build = Measure();
double[] timesMs = [5, 10, 50];
double[] expectedVolts = timesMs.Select(build.Response.At).ToArray();
try
{
    var capture = args.Contains("--spice")
        ? await Transient.RunAsync(build, TimeSpan.FromSeconds(10)) : null;
    bool? withinTolerance = capture?.Matches(build);
    Emit(new
    {
        fixture = "rc-bench", before, build, timesMs, expectedVolts,
        solver = capture == null ? "analytic" : "ngspice", capture, withinTolerance
    });
    return withinTolerance == false ? 1 : 0;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or TimeoutException
    or System.ComponentModel.Win32Exception)
{
    Emit(new { error = "SOLVER_FAILED", build.Revision, detail = ex.Message });
    return 3;
}
