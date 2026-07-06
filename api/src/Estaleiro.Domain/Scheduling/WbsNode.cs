namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// A structural WBS node for duration distribution (§10.1): id + name + children, no dates.
/// The distributor writes its output into a <see cref="DistributionPlan"/> keyed by <see cref="Id"/>.
/// </summary>
public sealed class WbsNode
{
    public WbsNode(int id, string name = "", IReadOnlyList<WbsNode>? children = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        Children = children is null || children.Count == 0 ? [] : children.ToArray();
        foreach (var child in Children)
        {
            if (child is null)
            {
                throw new ArgumentException("Children must not contain null entries.", nameof(children));
            }
        }

        LeafCount = Children.Count == 0 ? 1 : Children.Sum(c => c.LeafCount);
    }

    public int Id { get; }

    public string Name { get; }

    public IReadOnlyList<WbsNode> Children { get; }

    public bool IsSummary => Children.Count > 0;

    /// <summary>Number of leaves under this node (1 for a leaf) — the default distribution weight.</summary>
    public int LeafCount { get; }
}
