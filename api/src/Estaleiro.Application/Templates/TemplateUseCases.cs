using Estaleiro.Application.Planning;
using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Templates;

/// <summary>
/// Use case: <c>POST /plan/revisions/{id}/template-match</c> (FR-2.4) — fuzzy-matches each template
/// chapter to a plan chapter row (summary), returning per-chapter confidence so the UI can fix wrong
/// or missing matches before applying.
/// </summary>
public sealed class MatchTemplate(IPlanRepository planRepository, ITemplateStore templateStore)
{
    public async Task<TemplateMatchResultDto?> ExecuteAsync(
        Guid revisionId, Guid templateId, CancellationToken cancellationToken)
    {
        var snapshot = await planRepository.GetAsync(revisionId, cancellationToken);
        var template = await templateStore.GetAsync(templateId, cancellationToken);
        if (snapshot is null || template is null)
        {
            return null;
        }

        var candidates = snapshot.Tasks.Where(t => t.IsSummary).ToList();
        var candidateNames = candidates.Select(c => c.Name).ToList();

        var matches = new List<TemplateChapterMatchDto>(template.Chapters.Count);
        foreach (var chapter in template.Chapters)
        {
            var (index, confidence) = ChapterNameMatcher.BestMatch(chapter.Name, candidateNames);
            matches.Add(index >= 0
                ? new TemplateChapterMatchDto(chapter.Name, candidates[index].DocId, candidates[index].Name, confidence)
                : new TemplateChapterMatchDto(chapter.Name, null, null, confidence));
        }

        return new TemplateMatchResultDto(matches);
    }
}

/// <summary>
/// Use case: <c>POST /plan/revisions/{id}/apply-template</c> (FR-2.4 / §10.1.9) — sets chapter
/// windows from the template on the confirmed matches and creates the inter-chapter links between
/// matched chapter rows. Durations are distributed afterwards by <see cref="DistributePlan"/>.
/// </summary>
public sealed class ApplyTemplate(IPlanRepository planRepository, ITemplateStore templateStore)
{
    public async Task<PlanDto?> ExecuteAsync(
        Guid revisionId, ApplyTemplateRequest request, Guid? userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var snapshot = await planRepository.GetAsync(revisionId, cancellationToken);
        var template = await templateStore.GetAsync(request.TemplateId, cancellationToken);
        if (snapshot is null || template is null)
        {
            return null;
        }

        var mpd = WorkCalendar.SevenDayHouse().MinutesPerDay;
        var docIds = snapshot.Tasks.Select(t => t.DocId).ToHashSet();
        var taskByTemplateChapter = request.Matches
            .Where(m => docIds.Contains(m.TaskId))
            .GroupBy(m => m.TemplateChapter, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().TaskId, StringComparer.Ordinal);
        var chapterByName = template.Chapters.ToDictionary(c => c.Name, StringComparer.Ordinal);

        var windowWrites = new List<PlanTaskWrite>();
        foreach (var (templateChapter, taskId) in taskByTemplateChapter)
        {
            if (chapterByName.TryGetValue(templateChapter, out var chapter))
            {
                windowWrites.Add(new PlanTaskWrite
                {
                    DocId = taskId,
                    SetWindow = true,
                    WindowStartDay = chapter.StartDay,
                    WindowDurationDays = chapter.DurationDays,
                });
            }
        }

        var existingPairs = snapshot.Links
            .Select(l => (l.PredecessorDocId, l.SuccessorDocId))
            .ToHashSet();
        var additions = new List<PlanLinkSnapshot>();
        foreach (var (templateChapter, succTaskId) in taskByTemplateChapter)
        {
            if (!chapterByName.TryGetValue(templateChapter, out var chapter))
            {
                continue;
            }

            foreach (var link in chapter.Links)
            {
                if (taskByTemplateChapter.TryGetValue(link.PredecessorName, out var predTaskId)
                    && predTaskId != succTaskId
                    && existingPairs.Add((predTaskId, succTaskId)))
                {
                    additions.Add(new PlanLinkSnapshot(
                        predTaskId, succTaskId, LinkTypeExtensions.ParseAbbreviation(link.Type),
                        (int)Math.Round(link.LagDays * mpd)));
                }
            }
        }

        await planRepository.ApplyAsync(revisionId, new PlanUpdateBatch
        {
            Tasks = windowWrites,
            AddLinks = additions,
            AuditAction = "plan.template_applied",
            UserId = userId,
        }, cancellationToken);

        var updated = await planRepository.GetAsync(revisionId, cancellationToken);
        return PlanDtoMapper.ToDto(updated!);
    }
}
