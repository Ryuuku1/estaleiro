using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Tests.Persistence;

[Collection(PersistenceCollection.Name)]
public sealed class ProfileProvisionerTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Provisioning_is_idempotent_and_never_overwrites()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;
        var userId = Guid.NewGuid();

        await using var context = fixture.CreateContext();
        var provisioner = new ProfileProvisioner(context, new SystemClock());

        await provisioner.EnsureProfileAsync(userId, "diogo@atriis.com", null, cancellationToken);
        // Second call with different data must be a no-op (ON CONFLICT DO NOTHING).
        await provisioner.EnsureProfileAsync(userId, "attacker@evil.example", "Mallory", cancellationToken);

        var profile = await context.Profiles.AsNoTracking()
            .SingleAsync(p => p.Id == userId, cancellationToken);
        Assert.Equal("diogo@atriis.com", profile.Email);
        Assert.Null(profile.DisplayName);
        Assert.Equal(TenantDefaults.DefaultTenantId, profile.TenantId);
    }

    [Fact]
    public async Task Concurrent_first_requests_are_race_safe()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;
        var userId = Guid.NewGuid();

        // Ten simultaneous "first requests", each with its own context (as in real scopes).
        var tasks = Enumerable.Range(0, 10).Select(async _ =>
        {
            await using var context = fixture.CreateContext();
            var provisioner = new ProfileProvisioner(context, new SystemClock());
            await provisioner.EnsureProfileAsync(userId, "race@estaleiro.pt", null, cancellationToken);
        });

        await Task.WhenAll(tasks); // no exception = no unique-key violation surfaced

        await using var verification = fixture.CreateContext();
        var count = await verification.Profiles.CountAsync(p => p.Id == userId, cancellationToken);
        Assert.Equal(1, count);
    }
}
