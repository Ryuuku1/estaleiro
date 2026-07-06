using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Application.Profiles;
using Estaleiro.Infrastructure.Jobs;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.ProjectFiles;
using Estaleiro.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Estaleiro.Infrastructure;

/// <summary>Composition entry point for the Infrastructure layer (§9 port implementations).</summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Registers persistence (EF Core → Supabase Postgres), the system clock, the durable
    /// in-process job queue + worker, and profile provisioning. The connection string is
    /// resolved lazily so the host can start (and serve /health) without a database.
    /// </summary>
    public static IServiceCollection AddEstaleiroInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<EstaleiroDbContext>((_, options) =>
        {
            var connectionString = configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException(
                    "Connection string 'Default' is not configured (ConnectionStrings__Default).");
            options.UseNpgsql(connectionString);
        });

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ChannelJobQueue>();
        services.AddSingleton<IJobQueue>(sp => sp.GetRequiredService<ChannelJobQueue>());
        services.AddHostedService<JobWorker>();
        services.AddScoped<IProfileProvisioner, ProfileProvisioner>();

        // Project-file adapters (FR-2.2 / FR-8.1): stateless, so singletons. MPXJ.Net is
        // IKVM-based — the FIRST read/write pays a multi-second JVM cold start. That is
        // acceptable for Phase 0 (imports/exports run as background jobs), so no eager
        // warm-up is wired here.
        services.AddSingleton<IProjectFileReader, MpxjProjectFileReader>();
        services.AddSingleton<IProjectFileWriter, MspdiProjectFileWriter>();

        return services;
    }
}
