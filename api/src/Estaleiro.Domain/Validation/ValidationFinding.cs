namespace Estaleiro.Domain.Validation;

/// <summary>Severity of a validation finding (FR-4.5 / FR-7.4).</summary>
public enum ValidationSeverity
{
    /// <summary>Blocking problem — the plan is not submittable as-is.</summary>
    Error = 0,

    /// <summary>Should be reviewed; the plan is still usable.</summary>
    Warning = 1,

    /// <summary>Informational / DCMA-style health note.</summary>
    Info = 2,
}

/// <summary>One validation finding, optionally pointing at a task (document-order id).</summary>
public sealed record ValidationFinding(
    ValidationSeverity Severity,
    string Code,
    string Message,
    int? TaskId = null);

/// <summary>Result of a <see cref="PlanValidator"/> run: findings plus a 0–100 health score.</summary>
public sealed record PlanValidationReport(int Score, IReadOnlyList<ValidationFinding> Findings)
{
    public bool HasErrors => Findings.Any(f => f.Severity == ValidationSeverity.Error);
}
