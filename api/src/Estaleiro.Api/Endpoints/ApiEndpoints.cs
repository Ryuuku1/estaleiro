namespace Estaleiro.Api.Endpoints;

/// <summary>Maps the versioned <c>/api/v1</c> surface (§9 API sketch).</summary>
public static class ApiEndpoints
{
    public static void MapEstaleiroApi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var api = app.MapGroup("/api/v1");

        api.MapTenderEndpoints();
        api.MapPlanEndpoints();
        api.MapImportEndpoints();
        api.MapTemplateEndpoints();
        api.MapExportEndpoints();
        api.MapJobEndpoints();
    }
}
