using System.Security.Claims;
using Estaleiro.Api.Auth;
using Estaleiro.Application.Planning;

namespace Estaleiro.Api.Endpoints;

/// <summary>Plan revision editing + scheduling endpoints (FR-3.2/3.3/3.4, FR-4, FR-7 subset).</summary>
public static class PlanEndpoints
{
    public static void MapPlanEndpoints(this RouteGroupBuilder api)
    {
        var plan = api.MapGroup("/plan/revisions/{revisionId:guid}");

        plan.MapPut("/chapters/{taskId:int}/window", async (
                Guid revisionId, int taskId, ChapterWindowRequest request,
                SetChapterWindow useCase, ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, taskId, request, user.UserId(), ct)
                    ? Results.NoContent()
                    : Results.NotFound())
            .AddEndpointFilter<ValidationFilter<ChapterWindowRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        plan.MapDelete("/chapters/{taskId:int}/window", async (
                Guid revisionId, int taskId, ClearChapterWindow useCase, ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, taskId, user.UserId(), ct)
                    ? Results.NoContent()
                    : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Planner);

        plan.MapPost("/distribute", async (
                Guid revisionId, DistributeRequest request, DistributePlan useCase,
                ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, request.WeightStrategy, user.UserId(), ct) is { } dto
                    ? Results.Ok(dto)
                    : Results.NotFound())
            .AddEndpointFilter<ValidationFilter<DistributeRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        plan.MapPost("/reorder", async (
                Guid revisionId, ReorderRequest request, ReorderPlanTasks useCase,
                ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, request.OrderedIds, user.UserId(), ct) is { } dto
                    ? Results.Ok(dto)
                    : Results.NotFound())
            .AddEndpointFilter<ValidationFilter<ReorderRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        plan.MapPost("/schedule", async (
                Guid revisionId, SchedulePlan useCase, ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, user.UserId(), ct) is { } dto
                    ? Results.Ok(dto)
                    : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Planner);

        plan.MapPost("/validate", async (Guid revisionId, ValidatePlan useCase, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, ct) is { } result ? Results.Ok(result) : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Viewer);

        plan.MapPut("/tasks/{taskId:int}", async (
                Guid revisionId, int taskId, UpdateTaskRequest request, UpdatePlanTask useCase,
                ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, taskId, request, user.UserId(), ct) is { } dto
                    ? Results.Ok(dto)
                    : Results.NotFound())
            .AddEndpointFilter<ValidationFilter<UpdateTaskRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        plan.MapPost("/links", async (
                Guid revisionId, CreateLinkRequest request, AddPlanLink useCase,
                ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, request, user.UserId(), ct) is { } dto
                    ? Results.Created($"/api/v1/plan/revisions/{revisionId}/links", dto)
                    : Results.NotFound())
            .AddEndpointFilter<ValidationFilter<CreateLinkRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        plan.MapDelete("/links", async (
                Guid revisionId, int predecessorId, int successorId, string? type,
                RemovePlanLink useCase, ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, predecessorId, successorId, type, user.UserId(), ct)
                    ? Results.NoContent()
                    : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Planner);
    }
}
