using System.Text.Json;
using Estaleiro.Api.Auth;
using Estaleiro.Api.Options;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Storage;
using Estaleiro.Application.Templates;
using Estaleiro.Infrastructure.Jobs.Handlers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Estaleiro.Api.Endpoints;

/// <summary>PT-tipo duration-template endpoints (FR-2.4): list, extract, fuzzy-match, apply.</summary>
public static class TemplateEndpoints
{
    private const long MaxUploadBytes = 50L * 1024 * 1024;
    private static readonly string[] TemplateExtensions = [".mpp", ".xml"];

    public static void MapTemplateEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/duration-templates", async (ITemplateStore store, CancellationToken ct) =>
                Results.Ok(await store.ListAsync(ct)))
            .RequireAuthorization(AuthorizationPolicies.Viewer);

        api.MapPost("/duration-templates/extract", async (
                IFormFile file, [FromForm] string name, IFileStorage storage, IJobQueue queue,
                IOptions<SupabaseOptions> options, CancellationToken ct) =>
            {
                if (file is null || file.Length == 0 || file.Length > MaxUploadBytes
                    || !TemplateExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["file"] = ["Envie um ficheiro .mpp ou .xml até 50 MB."],
                    });
                }

                var templateName = string.IsNullOrWhiteSpace(name)
                    ? Path.GetFileNameWithoutExtension(file.FileName)
                    : name.Trim();

                var bucket = options.Value.ImportsBucket;
                var path = $"templates/{Guid.CreateVersion7():N}{Path.GetExtension(file.FileName)}";
                await using (var stream = file.OpenReadStream())
                {
                    await storage.UploadAsync(
                        bucket, path, stream, file.ContentType ?? "application/octet-stream", ct);
                }

                var payload = new ExtractTemplatePayload(templateName, bucket, path, file.FileName);
                var jobId = await queue.EnqueueAsync("template.extract", JsonSerializer.Serialize(payload), ct);
                return Results.Accepted($"/api/v1/jobs/{jobId}", new { jobId });
            })
            .DisableAntiforgery()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        api.MapPost("/plan/revisions/{revisionId:guid}/template-match", async (
                Guid revisionId, TemplateMatchRequest request, MatchTemplate useCase, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, request.TemplateId, ct) is { } result
                    ? Results.Ok(result)
                    : Results.NotFound())
            .RequireAuthorization(AuthorizationPolicies.Viewer);

        api.MapPost("/plan/revisions/{revisionId:guid}/apply-template", async (
                Guid revisionId, ApplyTemplateRequest request, ApplyTemplate useCase,
                System.Security.Claims.ClaimsPrincipal user, CancellationToken ct) =>
                await useCase.ExecuteAsync(revisionId, request, user.UserId(), ct) is { } dto
                    ? Results.Ok(dto)
                    : Results.NotFound())
            .AddEndpointFilter<ValidationFilter<ApplyTemplateRequest>>()
            .RequireAuthorization(AuthorizationPolicies.Planner);
    }
}
