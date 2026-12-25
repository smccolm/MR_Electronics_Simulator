namespace Workshop.Core;

// Lab A is a bounded fixture. Movable lead J1.1 has two legal destinations.
// All geometry-independent rules are shared by the CLI and the Godot client.
public enum Socket { B10, B11 }

public sealed record Build(long Revision, Socket Lead, int R1Ohm = 1000, int R2Ohm = 1000, decimal C1uF = 10)
{
    public const string FixedLead = "C12";
    public const string Output = "D10";
    public const string Load = "D12";

    // A-E in a numbered row share a strip. J1 bridges two strips.
    public static int Strip(string hole)
    {
        if (hole.Length < 2 || hole[0] is < 'A' or > 'E' ||
            !int.TryParse(hole.AsSpan(1), out int row) || row is < 1 or > 20)
            throw new ArgumentException("Unknown contact", nameof(hole));
        return row;
    }

    public bool SameNet(string first, string second)
    {
        int a = Strip(first), b = Strip(second);
        int movable = Strip(Lead.ToString()), fixedEnd = Strip(FixedLead);
        return a == b || (a == movable && b == fixedEnd) || (b == movable && a == fixedEnd);
    }

    public bool Connected => SameNet(Output, Load);
    public string Diagnosis => Connected ? "MATCH" : "OPEN_LOAD";
    public RcResponse Response => new(Connected, R1Ohm, R2Ohm, (double)C1uF);
}

// Closed-form reference for an ideal 5 V step and initially discharged capacitor.
// This is deliberately separate from ngspice's finite-rise-time transient solve.
public readonly record struct RcResponse(bool Loaded, double R1 = 1000, double R2 = 1000, double Microfarads = 10)
{
    public const double Supply = 5;
    public double Capacitance => Microfarads * 1e-6;
    public double FinalVolts => Loaded ? Supply * R2 / (R1 + R2) : Supply;
    public double TauMs => 1000 * Capacitance * (Loaded ? R1 * R2 / (R1 + R2) : R1);
    public double At(double ms)
    {
        if (!double.IsFinite(ms)) throw new ArgumentOutOfRangeException(nameof(ms));
        return ms <= 0 ? 0 : FinalVolts * (1 - Math.Exp(-ms / TauMs));
    }
}
