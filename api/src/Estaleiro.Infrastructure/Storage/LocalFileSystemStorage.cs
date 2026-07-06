using Estaleiro.Application.Storage;

namespace Estaleiro.Infrastructure.Storage;

/// <summary>
/// Development fallback for <see cref="IFileStorage"/> when no Supabase <c>service_role</c> key is
/// configured. Stores artifacts under a local base directory (default <c>%TEMP%/estaleiro-artifacts</c>)
/// and returns null signed URLs so callers stream downloads through the API instead. Render's
/// filesystem is ephemeral, so this is NEVER used in production (§6.1).
/// </summary>
public sealed class LocalFileSystemStorage : IFileStorage
{
    private readonly string _baseDirectory;

    public LocalFileSystemStorage(string? baseDirectory = null)
        => _baseDirectory = baseDirectory
            ?? Path.Combine(Path.GetTempPath(), "estaleiro-artifacts");

    public async Task UploadAsync(
        string bucket, string path, Stream content, string contentType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var target = ResolvePath(bucket, path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await using var file = File.Create(target);
        await content.CopyToAsync(file, cancellationToken);
    }

    public Task<Stream> OpenReadAsync(string bucket, string path, CancellationToken cancellationToken)
    {
        var target = ResolvePath(bucket, path);
        if (!File.Exists(target))
        {
            throw new FileNotFoundException($"Artifact not found: {bucket}/{path}", target);
        }

        Stream stream = File.OpenRead(target);
        return Task.FromResult(stream);
    }

    public Task<Uri?> CreateSignedUrlAsync(
        string bucket, string path, TimeSpan timeToLive, CancellationToken cancellationToken)
        => Task.FromResult<Uri?>(null);

    private string ResolvePath(string bucket, string path)
    {
        // Guard against path traversal in the bucket/path segments.
        var safeBucket = SanitizeSegment(bucket);
        var safePath = string.Join(
            Path.DirectorySeparatorChar,
            path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(SanitizeSegment));
        return Path.Combine(_baseDirectory, safeBucket, safePath);
    }

    private static string SanitizeSegment(string segment)
    {
        if (segment is "." or ".." || segment.Contains(':', StringComparison.Ordinal))
        {
            throw new ArgumentException($"Invalid storage path segment '{segment}'.", nameof(segment));
        }

        return segment;
    }
}
