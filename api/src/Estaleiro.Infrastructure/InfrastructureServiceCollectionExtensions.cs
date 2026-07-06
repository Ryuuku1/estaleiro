using Estaleiro.Api.Options;
using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Planning;
using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Application.Profiles;
using Estaleiro.Application.Exports;
using Estaleiro.Application.Storage;
using Estaleiro.Application.Templates;
using Estaleiro.Application.Tenders;
using Estaleiro.Infrastructure.Jobs;
using Estaleiro.Infrastructure.Jobs.Handlers;
using Estaleiro.Infrastructure.Pdf;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Repositories;
using Estaleiro.Infrastructure.Planning;
using Estaleiro.Infrastructure.ProjectFiles;
using Estaleiro.Infrastructure.Storage;
using Estaleiro.Infrastructure.Templates;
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
        services.AddScoped<IJobStore, JobStore>();

        // Background job handlers (resolved by JobType, §9).
        services.AddScoped<IJobHandler, ProjectFileImportHandler>();
        services.AddScoped<IJobHandler, BoqImportHandler>();
        services.AddScoped<IJobHandler, TemplateExtractHandler>();
        services.AddScoped<IJobHandler, ExportJobHandler>();

        // Templates (FR-2.4) + PDF pack (FR-8.3).
        services.AddScoped<ITemplateStore, TemplateStore>();
        services.AddSingleton<IPlanPdfRenderer, PdfPlanRenderer>();

        // Project-file adapters (FR-2.2 / FR-8.1): stateless, so singletons. MPXJ.Net is
        // IKVM-based — the FIRST read/write pays a multi-second JVM cold start. That is
        // acceptable for Phase 0 (imports/exports run as background jobs), so no eager
        // warm-up is wired here.
        services.AddSingleton<IProjectFileReader, MpxjProjectFileReader>();
        services.AddSingleton<IProjectFileWriter, MspdiProjectFileWriter>();

        // Persistence ports (§9).
        services.AddScoped<ITenderStore, TenderStore>();
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<ProjectFilePlanImporter>();

        // Artifact storage (§6.1): Supabase Storage when a service_role key is configured,
        // otherwise the local-filesystem dev fallback (Render's disk is ephemeral — prod always
        // has the key). The key is server-side only and never reaches the browser.
        var serviceRoleKey = configuration.GetSection(SupabaseOptions.SectionName)["ServiceRoleKey"];
        if (!string.IsNullOrWhiteSpace(serviceRoleKey))
        {
            services.AddHttpClient<IFileStorage, SupabaseFileStorage>();
        }
        else
        {
            services.AddSingleton<IFileStorage>(new LocalFileSystemStorage());
        }

        return services;
    }
}
