using System.Text;
using System.Text.Json;
using Estaleiro.Api.Options;
using Estaleiro.Application.Exports;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Planning;
using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Application.Storage;
using Estaleiro.Application.Tenders;
using Microsoft.Extensions.Options;

namespace Estaleiro.Infrastructure.Jobs.Handlers;

/// <summary>
/// Executes <c>export</c> (FR-8.1/8.3/8.6): loads the revision, runs a fresh CPM pass, and produces
/// the MSPDI XML (free path — the user converts to .mpp externally) or the tender PDF pack, uploading
/// the artifact to the exports bucket and advertising it in the job result for signed-URL download.
/// </summary>
public sealed class ExportJobHandler(
    IPlanRepository planRepository,
    ITenderStore tenderStore,
    IProjectFileWriter projectFileWriter,
    IPlanPdfRenderer pdfRenderer,
    IFileStorage storage,
    IOptions<SupabaseOptions> options) : IJobHandler
{
    private readonly SupabaseOptions _options = options.Value;

    public string JobType => "export";

    public async Task<string?> ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var payload = JsonSerializer.Deserialize<ExportJobPayload>(context.PayloadJson ?? "{}")
            ?? throw new InvalidOperationException("Missing export payload.");

        var snapshot = await planRepository.GetAsync(payload.RevisionId, cancellationToken)
            ?? throw new InvalidOperationException($"Revision {payload.RevisionId} not found.");
        var tender = await tenderStore.GetAsync(snapshot.TenderId, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {snapshot.TenderId} not found.");

        await context.ReportProgressAsync(20, cancellationToken);

        var safeRef = Sanitize(tender.Reference);
        byte[] bytes;
        string fileName;
        string contentType;

        if (string.Equals(payload.Format, ExportFormats.Pdf, StringComparison.Ordinal))
        {
            var document = PlanPdfDocumentBuilder.Build(snapshot, tender, payload.ProjectStart);
            await context.ReportProgressAsync(55, cancellationToken);
            bytes = await Task.Run(() => pdfRenderer.Render(document), cancellationToken);
            fileName = $"{safeRef} - Plano de Trabalhos.pdf";
            contentType = "application/pdf";
        }
        else
        {
            var model = PlanExportModelBuilder.Build(snapshot, payload.Profile, payload.ProjectStart);
            await context.ReportProgressAsync(55, cancellationToken);
            var tempPath = Path.Combine(Path.GetTempPath(), $"estaleiro-export-{context.JobId:N}.xml");
            try
            {
                await Task.Run(() => projectFileWriter.Write(model, tempPath), cancellationToken);
                bytes = await File.ReadAllBytesAsync(tempPath, cancellationToken);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }

            fileName = $"{safeRef} - Plano de Trabalhos.xml";
            contentType = "application/xml";
        }

        await context.ReportProgressAsync(80, cancellationToken);

        var storagePath = $"{payload.RevisionId:N}/{fileName}";
        await using (var stream = new MemoryStream(bytes))
        {
            await storage.UploadAsync(_options.ExportsBucket, storagePath, stream, contentType, cancellationToken);
        }

        var signedUrl = await storage.CreateSignedUrlAsync(
            _options.ExportsBucket, storagePath, TimeSpan.FromHours(1), cancellationToken);

        await context.ReportProgressAsync(100, cancellationToken);

        return JsonSerializer.Serialize(new
        {
            artifact = new
            {
                bucket = _options.ExportsBucket,
                path = storagePath,
                fileName,
                contentType,
                downloadUrl = signedUrl?.ToString(),
            },
        });
    }

    private static string Sanitize(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            builder.Append(char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' ? c : '-');
        }

        return builder.ToString().Trim();
    }
}
