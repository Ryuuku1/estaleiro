namespace Estaleiro.Application.Templates;

/// <summary>Duration-template persistence port (FR-2.4). Templates are created by the extract job.</summary>
public interface ITemplateStore
{
    Task<IReadOnlyList<DurationTemplateDto>> ListAsync(CancellationToken cancellationToken);

    Task<DurationTemplateDto?> GetAsync(Guid templateId, CancellationToken cancellationToken);
}
