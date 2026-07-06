using Microsoft.Extensions.DependencyInjection;

namespace Estaleiro.Application;

/// <summary>Composition entry point for the Application layer.</summary>
public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Registers Application-layer services. Phase 0 defines ports only (implemented in
    /// Infrastructure); use cases register here as they land in later phases.
    /// </summary>
    public static IServiceCollection AddEstaleiroApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
