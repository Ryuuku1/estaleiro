using System.Text.Json;
using Estaleiro.Api.Auth;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Storage;

namespace Estaleiro.Api.Endpoints;

/// <summary>Background-job status, artifact download and SSE progress (FR-8.6).</summary>
public static class JobEndpoints
{
    public static void MapJobEndpoints(this RouteGroupBuilder api)
    {
        var jobs = api.MapGroup("/jobs");

        jobs.MapGet("/{jobId:guid}", async (Guid jobId, IJobStore store, CancellationToken ct) =>
                await store.GetAsync(jobId, ct) is { } job ? Results.Ok(ToDto(job)) : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Viewer);

        jobs.MapGet("/{jobId:guid}/artifact", async (
            Guid jobId, IJobStore store, IFileStorage storage, CancellationToken ct) =>
        {
            var job = await store.GetAsync(jobId, ct);
            if (job is null)
            {
                return Results.NotFound();
            }

            var artifact = JobResultParser.TryParseArtifact(job.ResultJson);
            if (artifact is null)
            {
                return Results.NotFound();
            }

            var stream = await storage.OpenReadAsync(artifact.Bucket, artifact.Path, ct);
            return Results.File(stream, artifact.ContentType, artifact.FileName);
        })
            .RequireAuthorization(AuthorizationPolicies.Viewer);

        jobs.MapGet("/{jobId:guid}/events", async (
            Guid jobId, IJobStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.ContentType = "text/event-stream";
            http.Response.Headers.CacheControl = "no-cache";

            string? lastPayload = null;
            while (!ct.IsCancellationRequested)
            {
                var job = await store.GetAsync(jobId, ct);
                if (job is null)
                {
                    await http.Response.WriteAsync("event: error\ndata: {}\n\n", ct);
                    break;
                }

                var payload = JsonSerializer.Serialize(ToDto(job));
                if (payload != lastPayload)
                {
                    await http.Response.WriteAsync($"data: {payload}\n\n", ct);
                    await http.Response.Body.FlushAsync(ct);
                    lastPayload = payload;
                }

                if (job.Status is JobStatuses.Done or JobStatuses.Failed)
                {
                    break;
                }

                await Task.Delay(TimeSpan.FromSeconds(1), ct);
            }
        })
            .RequireAuthorization(AuthorizationPolicies.Viewer);
    }

    private static JobDto ToDto(JobRecord job)
    {
        JobArtifactDto? artifact = null;
        JsonElement? result = null;

        if (!string.IsNullOrWhiteSpace(job.ResultJson))
        {
            try
            {
                using var document = JsonDocument.Parse(job.ResultJson);
                result = document.RootElement.Clone();

                var reference = JobResultParser.TryParseArtifact(job.ResultJson);
                if (reference is not null)
                {
                    string? downloadUrl = null;
                    if (document.RootElement.TryGetProperty("artifact", out var art)
                        && art.TryGetProperty("downloadUrl", out var url)
                        && url.ValueKind == JsonValueKind.String)
                    {
                        downloadUrl = url.GetString();
                    }

                    artifact = new JobArtifactDto(reference.FileName, downloadUrl);
                }
            }
            catch (JsonException)
            {
                // Non-JSON results are surfaced as no artifact / no structured result.
            }
        }

        return new JobDto(job.Id, job.Type, job.Status, job.Progress, job.Error, artifact, result);
    }
}
