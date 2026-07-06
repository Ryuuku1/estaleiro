using System.Text.Json;
using Estaleiro.Api.Auth;
using Estaleiro.Application.Exports;
using Estaleiro.Application.Jobs;
using Estaleiro.Infrastructure.Jobs.Handlers;

namespace Estaleiro.Api.Endpoints;

/// <summary>Export endpoint (FR-8.1/8.3/8.6): enqueues an export job and returns its id.</summary>
public static class ExportEndpoints
{
    public static void MapExportEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/plan/revisions/{revisionId:guid}/export", async (
                Guid revisionId, ExportRequest request, IJobQueue queue, CancellationToken ct) =>
            {
                var payload = new ExportJobPayload(
                    revisionId, request.Format, request.Profile, request.ProjectStart);
                var jobId = await queue.EnqueueAsync("export", JsonSerializer.Serialize(payload), ct);
                return Results.Accepted($"/api/v1/jobs/{jobId}", new { jobId });
            })
            .AddEndpointFilter<ValidationFilter<ExportRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);
    }
}
