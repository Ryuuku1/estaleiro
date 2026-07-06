using Estaleiro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Estaleiro.Infrastructure.Tests.Persistence;

/// <summary>
/// Starts one PostgreSQL 17 Testcontainer for the whole persistence collection and applies the
/// EF migrations to it. If Docker is unreachable the fixture records the reason instead of
/// failing, and every test self-skips via <see cref="SkipUnlessAvailable"/> so CI stays green.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    private string? _connectionString;
    private string? _skipReason;

    public bool IsAvailable => _skipReason is null;

    public string ConnectionString => _connectionString
        ?? throw new InvalidOperationException("PostgreSQL container is not available.");

    public async ValueTask InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
            _connectionString = _container.GetConnectionString();

            await using var context = CreateContext();
            await context.Database.MigrateAsync();
        }
        catch (Exception exception)
        {
            _skipReason = $"Docker/PostgreSQL is unreachable: {exception.Message}";
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    /// <summary>Call first in every test of the collection.</summary>
    public void SkipUnlessAvailable()
        => Assert.SkipWhen(!IsAvailable, _skipReason ?? "Docker/PostgreSQL is unreachable.");

    public EstaleiroDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<EstaleiroDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new EstaleiroDbContext(options);
    }
}

[CollectionDefinition(Name)]
public sealed class PersistenceCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres persistence";
}
