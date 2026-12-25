using Workshop.Core;
using Workshop.Ngspice;
using Xunit;

namespace Workshop.Tests;

public class LabTests
{
    [Theory]
    [InlineData(Socket.B10, 2.5, 5, 1.580301, 2.161662, 2.499887)]
    [InlineData(Socket.B11, 5, 10, 1.967347, 3.160603, 4.966310)]
    public void IndependentReferencePoints(Socket hole, double final, double tau,
        double v5, double v10, double v50)
    {
        var build = new Build(1, hole);
        var rc = build.Response;
        Assert.Equal(final, rc.FinalVolts);
        Assert.Equal(tau, rc.TauMs, 10);
        Assert.Equal(0, rc.At(-1));
        Assert.Equal(0, rc.At(0));
        Assert.Equal(v5, rc.At(5), 6);
        Assert.Equal(v10, rc.At(10), 6);
        Assert.Equal(v50, rc.At(50), 6);
        Assert.True(build.SameNet("A10", "C10"));
        Assert.Equal(hole == Socket.B11, build.SameNet("C11", "E12"));
        Assert.Throws<ArgumentException>(() => Build.Strip("F10"));
        Assert.Throws<ArgumentOutOfRangeException>(() => rc.At(double.NaN));
    }

    [Fact]
    public void StaleRepairCannotOverwriteHumanWork()
    {
        var bench = new Bench();
        var move = new LeadMove(0, Socket.B11);
        var predicted = bench.Preview(move);
        Assert.Equal(0, bench.Current.Revision);
        Assert.Equal(predicted, bench.Apply(move));
        Assert.False(predicted.Connected);
        var repair = new LeadMove(1, Socket.B10);
        Assert.True(bench.Preview(repair).Connected);
        Assert.True(bench.Undo().Connected);
        Assert.Throws<InvalidOperationException>(() => bench.Apply(repair));
        Assert.Equal(2, bench.Current.Revision);
        Assert.Equal("OPEN_LOAD", bench.Redo().Diagnosis);
        Assert.Equal(3, bench.Apply(new(3, Socket.B11)).Revision);
        Assert.Equal("MATCH", bench.Apply(new(3, Socket.B10)).Diagnosis);
        Assert.False(bench.CanRedo);
        Assert.Equal(4, bench.Current.Revision);
    }

    [Fact]
    public void SolverDataIsBoundToAnImmutableRevision()
    {
        var input = new Build(7, Socket.B11);
        string deck = Transient.Deck(input);
        Assert.Contains("R2 load 0", deck);
        Assert.DoesNotContain("R2 out 0", deck);
        var result = Transient.Parse(7, deck, "v5 = 1.967347\nv10 = 3.160603\nv50 = 4.96631");
        Assert.Equal(7, result.Revision);
        Assert.True(result.Matches(input));
        Assert.False(result.Matches(input with { Revision = 8 }));
        Assert.False((result with { Samples = [1.7,3.16,4.96] }).Matches(input));
        Assert.Equal(10, result.TauMs, 3);
        Assert.Throws<InvalidDataException>(() => Transient.Parse(7, deck, "v5 = NaN"));
    }

    [Fact]
    public async Task FaultsAndCancellationLeaveNoFalseCapture()
    {
        var build = new Build(1, Socket.B11);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Transient.RunAsync(build,TimeSpan.FromSeconds(2),cancel.Token));
        await Assert.ThrowsAsync<System.ComponentModel.Win32Exception>(() =>
            Transient.RunAsync(build,TimeSpan.FromSeconds(2),program:"mr-lab-missing-solver-test"));
    }

    [Fact]
    public async Task TimeoutStopsSolverAndLeavesDesignUsable()
    {
        if (!OperatingSystem.IsLinux()) return;
        var bench = new Bench();
        // The fake executable stalls indefinitely; the worker must reap it.
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var stub = Path.Combine(dir.FullName, "stall");
            await File.WriteAllTextAsync(stub, "#!/bin/sh\nexec sleep 60\n");
            File.SetUnixFileMode(stub, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            await Assert.ThrowsAsync<TimeoutException>(() =>
                Transient.RunAsync(bench.Current, TimeSpan.FromMilliseconds(250), program: stub));
            Assert.Equal(new Build(0, Socket.B10), bench.Current);
            Assert.Equal(1, bench.Apply(new(0, Socket.B11)).Revision);
        }
        finally { dir.Delete(true); }
    }
}
