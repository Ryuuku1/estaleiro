namespace Estaleiro.Domain.Scheduling;

/// <summary>Tuning knobs for the §10.1 distributor. Defaults are the field-validated values.</summary>
public sealed record DistributionOptions
{
    public static DistributionOptions Default { get; } = new();

    /// <summary>Stretch factor when any child of the window is a summary (default 1.6).</summary>
    public double SummaryStretch { get; init; } = 1.6;

    /// <summary>Stretch factor for pure leaf lists (default 1.3).</summary>
    public double LeafStretch { get; init; } = 1.3;

    /// <summary>Minimum duration in working days assigned to any child (default 1).</summary>
    public int MinDurationDays { get; init; } = 1;
}
