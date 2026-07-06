namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// Supplies the relative weight of a child node for §10.1 window distribution. The distributor
/// clamps weights to a minimum of 1. Default: <see cref="LeafCountWeightStrategy"/>; BOQ-value and
/// qty×rendimento strategies plug in here later (FR-3.3) without touching the distributor.
/// </summary>
public interface IDurationWeightStrategy
{
    double GetWeight(WbsNode node);
}

/// <summary>Weights children by their leaf count — the field-validated default (§10.1).</summary>
public sealed class LeafCountWeightStrategy : IDurationWeightStrategy
{
    public static LeafCountWeightStrategy Instance { get; } = new();

    public double GetWeight(WbsNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.LeafCount;
    }
}
