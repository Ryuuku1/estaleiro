using System.Text.Json;
using Estaleiro.Application.Templates;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Templates;

/// <summary>EF Core read side of the duration-template store (FR-2.4).</summary>
public sealed class TemplateStore(EstaleiroDbContext dbContext) : ITemplateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<DurationTemplateDto>> ListAsync(CancellationToken cancellationToken)
    {
        var templates = await Query()
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);
        return templates.Select(ToDto).ToList();
    }

    public async Task<DurationTemplateDto?> GetAsync(Guid templateId, CancellationToken cancellationToken)
    {
        var template = await Query().FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        return template is null ? null : ToDto(template);
    }

    private IQueryable<DurationTemplate> Query()
        => dbContext.DurationTemplates.AsNoTracking().Include(t => t.Chapters);

    private static DurationTemplateDto ToDto(DurationTemplate template) => new(
        template.Id,
        template.Name,
        template.TotalDays,
        template.Chapters
            .OrderBy(c => c.OrderIndex)
            .Select(c => new DurationTemplateChapterDto(
                c.Name,
                c.StartDay,
                c.DurationDays,
                (JsonSerializer.Deserialize<List<TemplateLinkJson>>(c.LinksJson, JsonOptions) ?? [])
                    .Select(l => new TemplateLinkDto(l.PredecessorName, l.Type, l.LagDays))
                    .ToList()))
            .ToList());
}
