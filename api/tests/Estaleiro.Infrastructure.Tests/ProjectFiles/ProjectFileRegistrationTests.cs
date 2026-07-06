using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Infrastructure.ProjectFiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Estaleiro.Infrastructure.Tests.ProjectFiles;

/// <summary>The project-file ports resolve from the Infrastructure DI extension as singletons.</summary>
public sealed class ProjectFileRegistrationTests
{
    [Fact]
    public void Adapters_are_registered_as_singletons()
    {
        var services = new ServiceCollection();
        services.AddEstaleiroInfrastructure(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        var reader = provider.GetRequiredService<IProjectFileReader>();
        Assert.IsType<MpxjProjectFileReader>(reader);
        Assert.Same(reader, provider.GetRequiredService<IProjectFileReader>());

        var writer = provider.GetRequiredService<IProjectFileWriter>();
        Assert.IsType<MspdiProjectFileWriter>(writer);
        Assert.Same(writer, provider.GetRequiredService<IProjectFileWriter>());
    }
}
