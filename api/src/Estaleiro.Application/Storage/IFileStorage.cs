namespace Estaleiro.Application.Storage;

/// <summary>
/// Artifact storage port (§9): Supabase Storage in production, local filesystem in development.
/// Buckets are private; downloads happen through short-lived signed URLs when the backend can
/// mint them, with API streaming as the fallback.
/// </summary>
public interface IFileStorage
{
    /// <summary>Uploads (upserts) <paramref name="content"/> to <c>bucket/path</c>.</summary>
    Task UploadAsync(
        string bucket, string path, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>Opens a read stream over <c>bucket/path</c>. Throws <see cref="FileNotFoundException"/> when absent.</summary>
    Task<Stream> OpenReadAsync(string bucket, string path, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a short-lived signed download URL, or null when the adapter cannot mint one
    /// (local development fallback — callers stream through the API instead).
    /// </summary>
    Task<Uri?> CreateSignedUrlAsync(
        string bucket, string path, TimeSpan timeToLive, CancellationToken cancellationToken);
}
