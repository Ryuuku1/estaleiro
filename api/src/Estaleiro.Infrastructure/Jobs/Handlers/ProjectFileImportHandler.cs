using System.Text.Json;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Application.Storage;
using Estaleiro.Infrastructure.Planning;

namespace Estaleiro.Infrastructure.Jobs.Handlers;

/// <summary>
/// Executes <c>import.project-file</c> (FR-2.2): downloads the staged .mpp/.xml from storage, parses
/// it with MPXJ.Net, and maps it into a new head plan revision. Reports progress at coarse
/// milestones (MPXJ's first read pays a JVM cold start).
/// </summary>
public sealed class ProjectFileImportHandler(
    IFileStorage storage,
    IProjectFileReader reader,
    ProjectFilePlanImporter importer) : IJobHandler
{
    public string JobType => "import.project-file";

    public async Task<string?> ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var payload = JsonSerializer.Deserialize<ImportProjectFilePayload>(context.PayloadJson ?? "{}")
            ?? throw new InvalidOperationException("Missing import payload.");

        await context.ReportProgressAsync(5, cancellationToken);

        var tempPath = Path.Combine(
            Path.GetTempPath(), $"estaleiro-import-{context.JobId:N}{Path.GetExtension(payload.FileName)}");
        try
        {
            await using (var source = await storage.OpenReadAsync(payload.Bucket, payload.Path, cancellationToken))
            await using (var file = File.Create(tempPath))
            {
                await source.CopyToAsync(file, cancellationToken);
            }

            await context.ReportProgressAsync(25, cancellationToken);

            // MPXJ.Net is synchronous and CPU-bound — keep it off the worker's async path.
            var model = await Task.Run(() => reader.Read(tempPath), cancellationToken);
            await context.ReportProgressAsync(70, cancellationToken);

            var result = await importer.ImportAsync(payload.TenderId, model, cancellationToken);
            await context.ReportProgressAsync(100, cancellationToken);

            return JsonSerializer.Serialize(new
            {
                revisionId = result.RevisionId,
                taskCount = result.TaskCount,
                linkCount = result.LinkCount,
                droppedFields = model.DroppedFields.Fields
                    .Select(e => new { field = e.FieldName, count = e.Count })
                    .ToList(),
            });
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
