namespace Estaleiro.Application.Planning;

/// <summary>Use case: <c>GET /tenders/{tenderId}/plan</c> — the head revision graph.</summary>
public sealed class GetTenderPlan(IPlanRepository repository)
{
    public async Task<PlanDto?> ExecuteAsync(Guid tenderId, CancellationToken cancellationToken)
    {
        var snapshot = await repository.GetHeadAsync(tenderId, cancellationToken);
        return snapshot is null ? null : PlanDtoMapper.ToDto(snapshot);
    }
}
