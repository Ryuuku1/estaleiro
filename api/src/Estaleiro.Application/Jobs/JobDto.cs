using System.Text.Json;

namespace Estaleiro.Application.Jobs;

/// <summary>Contract string values for the job lifecycle.</summary>
public static class JobStatuses
{
    public const string Queued = "queued";
    public const string Running = "running";
    public const string Done = "done";
    public const string Failed = "failed";
}

/// <summary>Artifact info surfaced on <see cref="JobDto"/>: file name + optional signed URL.</summary>
public sealed record JobArtifactDto(string FileName, string? DownloadUrl);

/// <summary>REST contract representation of a background job (FR-8.6).</summary>
public sealed record JobDto(
    Guid Id,
    string Type,
    string Status,
    int Progress,
    string? Error,
    JobArtifactDto? Artifact,
    JsonElement? Result);

/// <summary>
/// Where a job handler stored its artifact. Handlers advertise it inside their JSON result under
/// the <c>artifact</c> property: <c>{"artifact":{"bucket":"exports","path":"...","fileName":"...",
/// "contentType":"..."}}</c>.
/// </summary>
public sealed record JobArtifactRef(string Bucket, string Path, string FileName, string ContentType);

/// <summary>Parses the artifact convention out of a stored job result.</summary>
public static class JobResultParser
{
    public static JobArtifactRef? TryParseArtifact(string? resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(resultJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("artifact", out var artifact)
                || artifact.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var bucket = GetString(artifact, "bucket");
            var path = GetString(artifact, "path");
            if (bucket is null || path is null)
            {
                return null;
            }

            var fileName = GetString(artifact, "fileName") ?? System.IO.Path.GetFileName(path);
            var contentType = GetString(artifact, "contentType") ?? "application/octet-stream";
            return new JobArtifactRef(bucket, path, fileName, contentType);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? GetString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
