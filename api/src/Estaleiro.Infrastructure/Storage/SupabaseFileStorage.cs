using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Estaleiro.Api.Options;
using Estaleiro.Application.Storage;
using Microsoft.Extensions.Options;

namespace Estaleiro.Infrastructure.Storage;

/// <summary>
/// Supabase Storage implementation of <see cref="IFileStorage"/> (§6.1). Uses the server-only
/// <c>service_role</c> key against the Storage REST API; buckets are private and downloads are
/// short-lived signed URLs. The key never reaches the browser.
/// </summary>
public sealed class SupabaseFileStorage(HttpClient httpClient, IOptions<SupabaseOptions> options)
    : IFileStorage
{
    private readonly SupabaseOptions _options = options.Value;

    public async Task UploadAsync(
        string bucket, string path, Stream content, string contentType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;

        using var payload = new StreamContent(buffer);
        payload.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{StorageBase}/object/{bucket}/{path}")
        {
            Content = payload,
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ServiceRoleKey);
        // Upsert so re-runs overwrite an existing artifact.
        request.Headers.TryAddWithoutValidation("x-upsert", "true");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<Stream> OpenReadAsync(string bucket, string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{StorageBase}/object/{bucket}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ServiceRoleKey);

        var response = await httpClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            response.Dispose();
            throw new FileNotFoundException($"Artifact not found: {bucket}/{path}");
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStreamAsync(cancellationToken);
    }

    public async Task<Uri?> CreateSignedUrlAsync(
        string bucket, string path, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{StorageBase}/object/sign/{bucket}/{path}")
        {
            Content = JsonContent.Create(new { expiresIn = (int)timeToLive.TotalSeconds }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ServiceRoleKey);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(cancellationToken));
        if (!document.RootElement.TryGetProperty("signedURL", out var signed)
            || signed.GetString() is not string relative)
        {
            return null;
        }

        // The API returns a relative path like "/object/sign/...?token=..." — resolve against the base.
        return new Uri(new Uri(_options.Url.TrimEnd('/') + "/storage/v1/"), relative.TrimStart('/'));
    }

    private string StorageBase => $"{_options.Url.TrimEnd('/')}/storage/v1";
}
