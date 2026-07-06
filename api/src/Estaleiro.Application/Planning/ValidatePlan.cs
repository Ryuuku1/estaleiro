using Estaleiro.Domain.Scheduling;
using Estaleiro.Domain.Validation;

namespace Estaleiro.Application.Planning;

/// <summary>
/// Use case: <c>POST /plan/revisions/{id}/validate</c> — FR-4.5 + FR-7.4 subset. Read-only:
/// schedules the current graph in memory and reports findings + 0–100 score without persisting.
/// </summary>
public sealed class ValidatePlan(IPlanRepository repository)
{
    public async Task<PlanValidationResultDto?> ExecuteAsync(Guid revisionId, CancellationToken cancellationToken)
    {
        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        if (snapshot is null)
        {
            return null;
        }

        var forest = PlanDomainFactory.BuildForest(snapshot.Tasks, snapshot.Links);
        var schedule = new CpmScheduler().Schedule(forest);
        var windows = snapshot.Tasks
            .Where(t => t.HasWindow)
            .ToDictionary(t => t.DocId, t => new ChapterWindow(t.WindowStartDay!.Value, t.WindowDurationDays!.Value));

        var report = new PlanValidator().Validate(new PlanValidationInput
        {
            Roots = forest,
            Schedule = schedule,
            Calendar = WorkCalendar.SevenDayHouse(),
            PrazoDays = snapshot.PrazoDays,
            ChapterWindows = windows,
        });

        var findings = report.Findings
            .Select(f => new ValidationFindingDto(
                f.Severity switch
                {
                    ValidationSeverity.Error => "error",
                    ValidationSeverity.Warning => "warning",
                    _ => "info",
                },
                f.Code,
                f.Message,
                f.TaskId))
            .ToList();

        return new PlanValidationResultDto(report.Score, findings);
    }
}
