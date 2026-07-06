namespace Estaleiro.Application.Tenders;

/// <summary>
/// Tender persistence port (FR-1.1). Mutations append audit entries (NFR-5). A duplicate
/// reference raises <see cref="ApplicationRuleException"/> with status 409.
/// </summary>
public interface ITenderStore
{
    Task<IReadOnlyList<TenderDto>> ListAsync(CancellationToken cancellationToken);

    Task<TenderDto?> GetAsync(Guid tenderId, CancellationToken cancellationToken);

    Task<TenderDto> CreateAsync(SaveTenderRequest request, Guid? userId, CancellationToken cancellationToken);

    Task<TenderDto?> UpdateAsync(
        Guid tenderId, SaveTenderRequest request, Guid? userId, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid tenderId, Guid? userId, CancellationToken cancellationToken);
}
