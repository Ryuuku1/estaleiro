using System.Text.Json;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Application.Storage;
using Estaleiro.Domain.Scheduling;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Entities;
using Estaleiro.Infrastructure.ProjectFiles;
using Estaleiro.Infrastructure.Templates;
using Estaleiro.Application.Abstractions;

namespace Estaleiro.Infrastructure.Jobs.Handlers;

/// <summary>
/// Executes <c>template.extract</c> (FR-2.4): reads a chapter-level "PT tipo" file, identifies the
/// chapter band (the outline level carrying the most duration-bearing rows), and persists a reusable
/// <see cref="DurationTemplate"/> with each chapter's window and inter-chapter links.
/// </summary>
public sealed class TemplateExtractHandler(
    IFileStorage storage,
    IProjectFileReader reader,
    EstaleiroDbContext dbContext,
    IClock clock) : IJobHandler
{
    public string JobType => "template.extract";

    public async Task<string?> ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var payload = JsonSerializer.Deserialize<ExtractTemplatePayload>(context.PayloadJson ?? "{}")
            ?? throw new InvalidOperationException("Missing template-extract payload.");

        await context.ReportProgressAsync(10, cancellationToken);

        var tempPath = Path.Combine(
            Path.GetTempPath(), $"estaleiro-tipo-{context.JobId:N}{Path.GetExtension(payload.FileName)}");
        try
        {
            await using (var source = await storage.OpenReadAsync(payload.Bucket, payload.Path, cancellationToken))
            await using (var file = File.Create(tempPath))
            {
                await source.CopyToAsync(file, cancellationToken);
            }

            await context.ReportProgressAsync(35, cancellationToken);
            var model = await Task.Run(() => reader.Read(tempPath), cancellationToken);
            await context.ReportProgressAsync(70, cancellationToken);

            var template = BuildTemplate(payload.Name, model);
            dbContext.DurationTemplates.Add(template);
            await dbContext.SaveChangesAsync(cancellationToken);
            await context.ReportProgressAsync(100, cancellationToken);

            return JsonSerializer.Serialize(new
            {
                templateId = template.Id,
                chapterCount = template.Chapters.Count,
                totalDays = template.TotalDays,
            });
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private DurationTemplate BuildTemplate(string name, ProjectFileModel model)
    {
        var calendar = WorkCalendar.SevenDayHouse();
        var mpd = calendar.MinutesPerDay;

        var day0 = model.Properties.StartDate is DateTime start
            ? DateOnly.FromDateTime(start)
            : DateOnly.FromDateTime(model.Tasks.Where(t => t.Start is not null).Min(t => t.Start!.Value));

        // Chapter band = the outline level carrying the most duration-bearing, non-milestone rows.
        var chapterLevel = model.Tasks
            .Where(t => !t.IsMilestone && t.DurationWorkingMinutes > 0 && t.OutlineLevel > 0)
            .GroupBy(t => t.OutlineLevel)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .Select(g => (int?)g.Key)
            .FirstOrDefault();

        var chapters = model.Tasks
            .Where(t => t.OutlineLevel == chapterLevel && !t.IsMilestone && t.DurationWorkingMinutes > 0)
            .ToList();
        var chapterUids = chapters.Select(c => c.Uid).ToHashSet();
        var nameByUid = chapters.ToDictionary(c => c.Uid, c => c.Name);

        // Inter-chapter links keyed by successor uid.
        var linksBySuccessor = model.Links
            .Where(l => chapterUids.Contains(l.PredecessorUid) && chapterUids.Contains(l.SuccessorUid))
            .GroupBy(l => l.SuccessorUid)
            .ToDictionary(
                g => g.Key,
                g => g.Select(l => new TemplateLinkJson(
                    MpxjProjectFileReader.SanitizeForJson(nameByUid[l.PredecessorUid]),
                    l.Type.ToAbbreviation(),
                    (double)l.LagWorkingMinutes / mpd)).ToList());

        var template = new DurationTemplate
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            CreatedAt = clock.UtcNow,
        };

        var order = 0;
        var totalDays = 0;
        foreach (var chapter in chapters)
        {
            var startWm = chapter.Start is DateTime s ? calendar.DateTimeToWm(s, day0) : 0;
            var startDay = startWm / mpd;
            var durationDays = Math.Max(1, chapter.DurationWorkingMinutes / mpd);
            totalDays = Math.Max(totalDays, startDay + durationDays);

            var links = linksBySuccessor.GetValueOrDefault(chapter.Uid, []);
            template.Chapters.Add(new DurationTemplateChapter
            {
                Id = Guid.CreateVersion7(),
                TemplateId = template.Id,
                OrderIndex = order++,
                Name = MpxjProjectFileReader.SanitizeForJson(chapter.Name),
                StartDay = startDay,
                DurationDays = durationDays,
                LinksJson = JsonSerializer.Serialize(links),
            });
        }

        template.TotalDays = totalDays;
        return template;
    }
}
