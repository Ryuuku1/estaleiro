using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Estaleiro.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for <c>dotnet ef</c>: lets migrations be added/scripted without a live
/// database or any environment configuration. The connection string is never opened by
/// <c>migrations add</c>; <c>database update</c> targets the local Supabase Postgres (§6.1).
/// </summary>
public sealed class EstaleiroDbContextFactory : IDesignTimeDbContextFactory<EstaleiroDbContext>
{
    public EstaleiroDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<EstaleiroDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=54322;Database=postgres;Username=postgres;Password=postgres")
            .Options;
        return new EstaleiroDbContext(options);
    }
}
