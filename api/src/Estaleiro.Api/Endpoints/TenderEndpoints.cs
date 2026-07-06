using System.Security.Claims;
using Estaleiro.Api.Auth;
using Estaleiro.Application.Planning;
using Estaleiro.Application.Tenders;

namespace Estaleiro.Api.Endpoints;

/// <summary>Tender CRUD + head-plan endpoints (FR-1.1).</summary>
public static class TenderEndpoints
{
    public static void MapTenderEndpoints(this RouteGroupBuilder api)
    {
        var tenders = api.MapGroup("/tenders");

        tenders.MapGet("/", async (ITenderStore store, CancellationToken ct) =>
                Results.Ok(await store.ListAsync(ct)))
            .RequireAuthorization(AuthorizationPolicies.Viewer);

        tenders.MapGet("/{tenderId:guid}", async (Guid tenderId, ITenderStore store, CancellationToken ct) =>
                await store.GetAsync(tenderId, ct) is { } dto ? Results.Ok(dto) : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Viewer);

        tenders.MapPost("/", async (
                SaveTenderRequest request, ITenderStore store, ClaimsPrincipal user, CancellationToken ct) =>
            {
                var dto = await store.CreateAsync(request, user.UserId(), ct);
                return Results.Created($"/api/v1/tenders/{dto.Id}", dto);
            })
            .AddEndpointFilter<ValidationFilter<SaveTenderRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        tenders.MapPut("/{tenderId:guid}", async (
                Guid tenderId, SaveTenderRequest request, ITenderStore store,
                ClaimsPrincipal user, CancellationToken ct) =>
                await store.UpdateAsync(tenderId, request, user.UserId(), ct) is { } dto
                    ? Results.Ok(dto)
                    : Results.NotFound())
            .AddEndpointFilter<ValidationFilter<SaveTenderRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        tenders.MapDelete("/{tenderId:guid}", async (
                Guid tenderId, ITenderStore store, ClaimsPrincipal user, CancellationToken ct) =>
                await store.DeleteAsync(tenderId, user.UserId(), ct) ? Results.NoContent() : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Planner);

        tenders.MapGet("/{tenderId:guid}/plan", async (
                Guid tenderId, GetTenderPlan useCase, CancellationToken ct) =>
                await useCase.ExecuteAsync(tenderId, ct) is { } plan ? Results.Ok(plan) : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Viewer);
    }
}
