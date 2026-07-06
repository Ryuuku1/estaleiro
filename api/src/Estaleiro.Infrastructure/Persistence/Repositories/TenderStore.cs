using System.Text.Json;
using Estaleiro.Application;
using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Tenders;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Persistence.Repositories;

/// <summary>EF Core implementation of the tender persistence port (FR-1.1), with audit entries (NFR-5).</summary>
public sealed class TenderStore(EstaleiroDbContext dbContext, IClock clock) : ITenderStore
{
    public async Task<IReadOnlyList<TenderDto>> ListAsync(CancellationToken cancellationToken)
    {
        var tenders = await dbContext.Tenders
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);
        return tenders.Select(TenderMapping.ToDto).ToList();
    }

    public async Task<TenderDto?> GetAsync(Guid tenderId, CancellationToken cancellationToken)
    {
        var tender = await dbContext.Tenders
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == tenderId, cancellationToken);
        return tender is null ? null : TenderMapping.ToDto(tender);
    }

    public async Task<TenderDto> CreateAsync(
        SaveTenderRequest request, Guid? userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var duplicate = await dbContext.Tenders
            .AnyAsync(t => t.Reference == request.Reference, cancellationToken);
        if (duplicate)
        {
            throw new ApplicationRuleException(
                "DUPLICATE_REFERENCE", $"A tender with reference '{request.Reference}' already exists.", 409);
        }

        var now = clock.UtcNow;
        var tender = new Tender
        {
            Id = Guid.CreateVersion7(),
            Reference = request.Reference,
            Title = request.Title,
            DonoDaObra = request.DonoDaObra ?? string.Empty,
            Municipality = request.Municipality,
            PrazoDays = request.PrazoDays,
            PrazoKind = TenderMapping.ParsePrazoKind(request.PrazoKind),
            ContractPrice = request.ContractPrice,
            ProposalDeadline = request.ProposalDeadline,
            Adjudicacao = request.Adjudicacao,
            Consignacao = request.Consignacao,
            PssApproval = request.PssApproval,
            Status = TenderMapping.ParseStatus(request.Status),
            CreatedAt = now,
        };

        dbContext.Tenders.Add(tender);
        Audit(tender.Id, "tender.created", userId, now, request);
        await dbContext.SaveChangesAsync(cancellationToken);
        return TenderMapping.ToDto(tender);
    }

    public async Task<TenderDto?> UpdateAsync(
        Guid tenderId, SaveTenderRequest request, Guid? userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tender = await dbContext.Tenders.FirstOrDefaultAsync(t => t.Id == tenderId, cancellationToken);
        if (tender is null)
        {
            return null;
        }

        if (!string.Equals(tender.Reference, request.Reference, StringComparison.Ordinal))
        {
            var duplicate = await dbContext.Tenders
                .AnyAsync(t => t.Reference == request.Reference && t.Id != tenderId, cancellationToken);
            if (duplicate)
            {
                throw new ApplicationRuleException(
                    "DUPLICATE_REFERENCE", $"A tender with reference '{request.Reference}' already exists.", 409);
            }
        }

        tender.Reference = request.Reference;
        tender.Title = request.Title;
        tender.DonoDaObra = request.DonoDaObra ?? string.Empty;
        tender.Municipality = request.Municipality;
        tender.PrazoDays = request.PrazoDays;
        tender.PrazoKind = TenderMapping.ParsePrazoKind(request.PrazoKind);
        tender.ContractPrice = request.ContractPrice;
        tender.ProposalDeadline = request.ProposalDeadline;
        tender.Adjudicacao = request.Adjudicacao;
        tender.Consignacao = request.Consignacao;
        tender.PssApproval = request.PssApproval;
        tender.Status = TenderMapping.ParseStatus(request.Status);

        Audit(tender.Id, "tender.updated", userId, clock.UtcNow, request);
        await dbContext.SaveChangesAsync(cancellationToken);
        return TenderMapping.ToDto(tender);
    }

    public async Task<bool> DeleteAsync(Guid tenderId, Guid? userId, CancellationToken cancellationToken)
    {
        var tender = await dbContext.Tenders.FirstOrDefaultAsync(t => t.Id == tenderId, cancellationToken);
        if (tender is null)
        {
            return false;
        }

        dbContext.Tenders.Remove(tender);
        Audit(tenderId, "tender.deleted", userId, clock.UtcNow, null);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private void Audit(Guid tenderId, string action, Guid? userId, DateTimeOffset at, object? diff)
        => dbContext.AuditEntries.Add(new AuditEntry
        {
            At = at,
            UserId = userId,
            Action = action,
            EntityType = nameof(Tender),
            EntityId = tenderId,
            Diff = diff is null ? null : JsonSerializer.Serialize(diff),
        });
}
