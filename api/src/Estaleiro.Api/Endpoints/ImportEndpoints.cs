using System.Text.Json;
using Estaleiro.Api.Auth;
using Estaleiro.Api.Options;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Storage;
using Estaleiro.Infrastructure.Jobs.Handlers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Estaleiro.Api.Endpoints;

/// <summary>BOQ / project-file / PT-tipo import endpoints (FR-2.1/2.2/2.4). Uploads stage in storage, then a job runs.</summary>
public static class ImportEndpoints
{
    private const long MaxUploadBytes = 50L * 1024 * 1024;
    private static readonly string[] ProjectExtensions = [".mpp", ".xml"];
    private static readonly string[] BoqExtensions = [".xlsx", ".xls"];
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    public static void MapImportEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/tenders/{tenderId:guid}/imports/project-file", async (
                Guid tenderId, IFormFile file, IFileStorage storage, IJobQueue queue,
                IOptions<SupabaseOptions> options, CancellationToken ct) =>
            {
                if (Validate(file, ProjectExtensions) is { } error)
                {
                    return error;
                }

                var bucket = options.Value.ImportsBucket;
                var path = $"{tenderId:N}/{Guid.CreateVersion7():N}{Path.GetExtension(file.FileName)}";
                await Stage(file, storage, bucket, path, ct);

                var payload = new ImportProjectFilePayload(tenderId, bucket, path, file.FileName);
                var jobId = await queue.EnqueueAsync("import.project-file", JsonSerializer.Serialize(payload), ct);
                return Results.Accepted($"/api/v1/jobs/{jobId}", new { jobId });
            })
            .DisableAntiforgery()
            .RequireAuthorization(AuthorizationPolicies.Planner);

        api.MapPost("/tenders/{tenderId:guid}/imports/boq", async (
                Guid tenderId, IFormFile file, [FromForm] string mapping, IFileStorage storage,
                IJobQueue queue, IOptions<SupabaseOptions> options, CancellationToken ct) =>
            {
                if (Validate(file, BoqExtensions) is { } error)
                {
                    return error;
                }

                BoqMappingPayload? map;
                try
                {
                    map = JsonSerializer.Deserialize<BoqMappingPayload>(mapping, WebJson);
                }
                catch (JsonException)
                {
                    map = null;
                }

                if (map is null || string.IsNullOrWhiteSpace(map.ArticleColumn)
                    || string.IsNullOrWhiteSpace(map.DescriptionColumn))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["mapping"] = ["A coluna de artigo e a coluna de descrição são obrigatórias."],
                    });
                }

                var bucket = options.Value.ImportsBucket;
                var path = $"{tenderId:N}/{Guid.CreateVersion7():N}{Path.GetExtension(file.FileName)}";
                await Stage(file, storage, bucket, path, ct);

                var payload = new ImportBoqPayload(tenderId, bucket, path, file.FileName, map);
                var jobId = await queue.EnqueueAsync("import.boq", JsonSerializer.Serialize(payload), ct);
                return Results.Accepted($"/api/v1/jobs/{jobId}", new { jobId });
            })
            .DisableAntiforgery()
            .RequireAuthorization(AuthorizationPolicies.Planner);
    }

    private static IResult? Validate(IFormFile? file, string[] allowedExtensions)
    {
        if (file is null || file.Length == 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["file"] = ["É necessário enviar um ficheiro."],
            });
        }

        if (file.Length > MaxUploadBytes)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["file"] = ["O ficheiro excede o limite de 50 MB."],
            });
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["file"] = [$"Extensão não suportada. Aceites: {string.Join(", ", allowedExtensions)}."],
            });
        }

        return null;
    }

    private static async Task Stage(
        IFormFile file, IFileStorage storage, string bucket, string path, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        await storage.UploadAsync(bucket, path, stream, file.ContentType ?? "application/octet-stream", ct);
    }
}
