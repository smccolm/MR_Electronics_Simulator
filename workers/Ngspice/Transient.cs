using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Workshop.Core;

namespace Workshop.Ngspice;

public sealed record Capture(long Revision, string Netlist, string Log, double[] Samples, double TauMs)
{
    // Run the same oracle for the app, automation, and CI. A historical capture cannot
    // verify a newer revision even if it happens to have the same electrical response.
    public bool Matches(Build build)
    {
        if (Revision != build.Revision || Samples.Length != 3) return false;
        var model = build.Response;
        return Math.Abs(TauMs / model.TauMs - 1) <= .01 &&
               Math.Abs(Samples[0] - model.At(5)) <= .005 &&
               Math.Abs(Samples[1] - model.At(10)) <= .005 &&
               Math.Abs(Samples[2] - model.At(50)) <= .005;
    }
}

public static class Transient
{
    public static string Deck(Build build) => string.Join('\n',
        "Lab A / revision " + build.Revision,
        "Vstep vin 0 PULSE(0 5 0 1u 1u 100m 200m)",
        FormattableString.Invariant($"R1 vin out {build.R1Ohm}"),
        FormattableString.Invariant($"R2 {(build.Connected ? "out" : "load")} 0 {build.R2Ohm}"),
        FormattableString.Invariant($"C1 out 0 {build.C1uF}u"),
        ".tran 10u 50m 0 10u",
        ".meas tran v5 FIND v(out) AT=5m",
        ".meas tran v10 FIND v(out) AT=10m",
        ".meas tran v50 FIND v(out) AT=50m",
        ".end", "");

    // Only a fixed, internally generated deck is accepted. No user SPICE directives.
    public static async Task<Capture> RunAsync(Build snapshot, TimeSpan limit,
        CancellationToken cancel = default, string program = "ngspice")
    {
        string deck = Deck(snapshot);
        var result = await Execute(deck,limit,cancel,program);
        return Parse(snapshot.Revision,deck,result.Log);
    }

    internal static async Task<(string Log,string? Data)> Execute(string deck,TimeSpan limit,
        CancellationToken cancel,string program)
    {
        var dir = Directory.CreateTempSubdirectory("mr-rc-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir.FullName, "lab.cir"), deck, cancel);
            var start = new ProcessStartInfo(program)
            {
                WorkingDirectory = dir.FullName,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                ArgumentList = { "-n", "-b", "lab.cir" }
            };
            start.Environment["LC_ALL"] = "C";
            using var timeout = new CancellationTokenSource(limit);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancel);
            linked.Token.ThrowIfCancellationRequested();
            using var process = Process.Start(start) ?? throw new IOException("Cannot start ngspice");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            try
            {
                await process.WaitForExitAsync(linked.Token);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                await Task.WhenAll(stdout, stderr);
                cancel.ThrowIfCancellationRequested();
                throw new TimeoutException("ngspice exceeded the run limit");
            }
            string log = await stdout + "\n" + await stderr;
            if (process.ExitCode != 0) throw new InvalidDataException(log);
            var output=Path.Combine(dir.FullName,"samples.txt");
            return (log,File.Exists(output) ? await File.ReadAllTextAsync(output,cancel) : null);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    public static Capture Parse(long revision, string deck, string log)
    {
        double Read(string name)
        {
            var m = Regex.Match(log, @"(?im)^\s*" + name + @"\s*=\s*(\S+)");
            if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.Float,
                CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
                throw new InvalidDataException($"Missing or invalid {name}.\n{log}");
            return value;
        }

        double[] v = [Read("v5"), Read("v10"), Read("v50")];
        // Equal 5 ms increments give v10 / v5 = 1 + exp(-5 / tau).
        double ratio = v[1] / v[0] - 1;
        if (!(ratio > 0 && ratio < 1)) throw new InvalidDataException("Invalid step response");
        return new Capture(revision, deck, log, v, -5 / Math.Log(ratio));
    }
}
