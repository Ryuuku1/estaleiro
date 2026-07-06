using Estaleiro.Application.Exports;
using Estaleiro.Application.Planning;
using Estaleiro.Application.Templates;
using Estaleiro.Application.Tenders;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Estaleiro.Application;

/// <summary>Composition entry point for the Application layer.</summary>
public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Registers use cases (one class per operation, §9 SOLID) and the FluentValidation
    /// validators for every request DTO. Ports are implemented in Infrastructure.
    /// </summary>
    public static IServiceCollection AddEstaleiroApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Plan use cases (M1/M3/M4/M7 subset).
        services.AddScoped<GetTenderPlan>();
        services.AddScoped<SchedulePlan>();
        services.AddScoped<DistributePlan>();
        services.AddScoped<ValidatePlan>();
        services.AddScoped<UpdatePlanTask>();
        services.AddScoped<SetChapterWindow>();
        services.AddScoped<ClearChapterWindow>();
        services.AddScoped<AddPlanLink>();
        services.AddScoped<RemovePlanLink>();
        services.AddScoped<ReorderPlanTasks>();

        // Template use cases (M2.4).
        services.AddScoped<MatchTemplate>();
        services.AddScoped<ApplyTemplate>();

        // Request validators (stateless — singletons).
        services.AddSingleton<IValidator<SaveTenderRequest>, SaveTenderRequestValidator>();
        services.AddSingleton<IValidator<ChapterWindowRequest>, ChapterWindowRequestValidator>();
        services.AddSingleton<IValidator<DistributeRequest>, DistributeRequestValidator>();
        services.AddSingleton<IValidator<UpdateTaskRequest>, UpdateTaskRequestValidator>();
        services.AddSingleton<IValidator<CreateLinkRequest>, CreateLinkRequestValidator>();
        services.AddSingleton<IValidator<ReorderRequest>, ReorderRequestValidator>();
        services.AddSingleton<IValidator<ExportRequest>, ExportRequestValidator>();
        services.AddSingleton<IValidator<ApplyTemplateRequest>, ApplyTemplateRequestValidator>();

        return services;
    }
}
