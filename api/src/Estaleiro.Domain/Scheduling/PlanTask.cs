namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// An immutable scheduling task node: a leaf activity, a summary (has children) or a milestone
/// (zero duration, no children). Trees are built bottom-up — children are supplied to the parent's
/// constructor and each node can be attached to at most one parent.
/// </summary>
public sealed class PlanTask
{
    public PlanTask(
        int id,
        string name,
        int durationWm,
        IReadOnlyList<TaskLink>? predecessors = null,
        bool isMilestone = false,
        MilestoneKind milestoneKind = MilestoneKind.Start,
        TaskConstraint constraint = default,
        IReadOnlyList<PlanTask>? children = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentOutOfRangeException.ThrowIfNegative(durationWm);

        var kids = children is null || children.Count == 0 ? [] : children.ToArray();
        if (isMilestone && durationWm != 0)
        {
            throw new ArgumentException("A milestone must have zero duration.", nameof(durationWm));
        }

        if (isMilestone && kids.Length > 0)
        {
            throw new ArgumentException("A milestone cannot have children.", nameof(children));
        }

        Id = id;
        Name = name;
        DurationWm = durationWm;
        Predecessors = predecessors is null || predecessors.Count == 0 ? [] : predecessors.ToArray();
        IsMilestone = isMilestone;
        MilestoneKind = milestoneKind;
        Constraint = constraint;
        Children = kids;

        foreach (var child in kids)
        {
            if (child is null)
            {
                throw new ArgumentException("Children must not contain null entries.", nameof(children));
            }

            if (child.Parent is not null)
            {
                throw new ArgumentException(
                    $"Task {child.Id} is already attached to parent {child.Parent.Id}.", nameof(children));
            }

            child.Parent = this;
        }
    }

    public int Id { get; }

    public string Name { get; }

    /// <summary>Duration in working minutes. Ignored by the engine for summaries (rolled up from children).</summary>
    public int DurationWm { get; }

    public bool IsMilestone { get; }

    /// <summary>Rendering kind; only meaningful when <see cref="IsMilestone"/> is true.</summary>
    public MilestoneKind MilestoneKind { get; }

    public TaskConstraint Constraint { get; }

    /// <summary>Predecessor links; lags in working minutes.</summary>
    public IReadOnlyList<TaskLink> Predecessors { get; }

    /// <summary>Child tasks in document order; non-empty means this is a summary.</summary>
    public IReadOnlyList<PlanTask> Children { get; }

    /// <summary>Set when this task is passed as a child to another task's constructor.</summary>
    public PlanTask? Parent { get; private set; }

    public bool IsSummary => Children.Count > 0;
}
