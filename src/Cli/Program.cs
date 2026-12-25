using System.Text.Json;
using System.Text.Json.Serialization;
using Workshop.Core;
using Workshop.Ngspice;

var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    Converters = { new JsonStringEnumConverter() },
    WriteIndented = true
};
void Emit(object result) => Console.WriteLine(JsonSerializer.Serialize(result, options));

if (args.Any(a => a is not ("--fault" or "--repair" or "--spice" or "--help")))
{
    Emit(new { error = "INVALID_ARGUMENT", usage = "Use --help" });
    return 2;
}
if (args.Contains("--help"))
{
    Emit(new { fixture = "rc-bench", flags = new[] { "--fault", "--repair", "--spice" },
        note = "Move J1 to B11, optionally repair to B10, then measure. --spice needs ngspice on PATH." });
    return 0;
}

var bench = new Bench();
if (args.Contains("--fault")) bench.Apply(new(bench.Current.Revision, Socket.B11));
var before = bench.Current;
if (args.Contains("--repair")) bench.Apply(new(before.Revision, Socket.B10));
var build = bench.Current;
double[] timesMs = [5, 10, 50];
double[] expectedVolts = timesMs.Select(build.Response.At).ToArray();
try
{
    var capture = args.Contains("--spice")
        ? await Transient.RunAsync(build, TimeSpan.FromSeconds(10)) : null;
    bool? withinTolerance = capture == null ? null :
        capture.Samples.Zip(expectedVolts).All(p => Math.Abs(p.First - p.Second) <= .005)
        && Math.Abs(capture.TauMs / build.Response.TauMs - 1) <= .01;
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
