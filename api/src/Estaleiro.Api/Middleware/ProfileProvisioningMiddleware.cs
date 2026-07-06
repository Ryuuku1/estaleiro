using System.Collections.Concurrent;
using System.Security.Claims;
using Estaleiro.Application.Profiles;

namespace Estaleiro.Api.Middleware;

/// <summary>
/// Auto-provisions the <c>profiles</c> row from the JWT <c>sub</c>/<c>email</c> claims on the
/// first authenticated request (§9). Provisioning is idempotent and race-safe at the database
/// (<c>ON CONFLICT DO NOTHING</c>); a per-process cache keeps the hot path free of DB round
/// trips. A provisioning failure never fails the request.
/// </summary>
public sealed partial class ProfileProvisioningMiddleware(
    RequestDelegate next, ILogger<ProfileProvisioningMiddleware> logger)
{
    private readonly ConcurrentDictionary<Guid, bool> _provisioned = new();

    public async Task InvokeAsync(HttpContext context, IProfileProvisioner provisioner)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(provisioner);

        var user = context.User;
        if (user.Identity is { IsAuthenticated: true })
        {
            var sub = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
            if (Guid.TryParse(sub, out var userId) && !_provisioned.ContainsKey(userId))
            {
                var email = user.FindFirstValue(ClaimTypes.Email)
                    ?? user.FindFirstValue("email")
                    ?? string.Empty;
                try
                {
                    await provisioner.EnsureProfileAsync(userId, email, null, context.RequestAborted);
                    _provisioned.TryAdd(userId, true);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    LogProvisioningFailure(logger, exception, userId);
                }
            }
        }

        await next(context);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Profile auto-provisioning failed for user {UserId}; will retry on the next request.")]
    private static partial void LogProvisioningFailure(ILogger logger, Exception exception, Guid userId);
}
