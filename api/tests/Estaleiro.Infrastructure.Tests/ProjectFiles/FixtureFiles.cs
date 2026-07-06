using System.Collections.Concurrent;
using System.Text.Json;
using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Domain.Scheduling;
using Estaleiro.Infrastructure.ProjectFiles;

namespace Estaleiro.Infrastructure.Tests.ProjectFiles;

/// <summary>
/// Locator + cache for the gitignored real-client fixtures (§10.3.3): resolves the fixtures
/// directory from <c>ESTALEIRO_FIXTURES</c> or by walking up from the test base directory to a
/// folder containing <c>fixtures/</c>. Every test self-skips when a fixture is absent so CI
/// stays green without the (non-committable) client files. Parsed models are cached because the
/// first MPXJ.Net use pays the IKVM cold start and the plan has ~1,500 tasks.
/// </summary>
internal static class FixtureFiles
{
    public const string PlanXml = "PT Final - Planeamento 90 dias.xml";
    public const string PlanMpp = "PT Final.mpp";
    public const string TipoMpp = "11_6_PT_tipo_058-25.mpp";
    public const string ScheduleJson = "schedule.json";

    private static readonly Lazy<string?> FixturesDirectory = new(FindFixturesDirectory);

    private static readonly ConcurrentDictionary<string, Lazy<ProjectFileModel>> ModelCache =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<string, Lazy<GoldenStats>> GoldenCache =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Full path of a fixture, or a dynamic skip when it is not available locally.</summary>
    public static string PathOrSkip(string fileName)
    {
        var directory = FixturesDirectory.Value;
        Assert.SkipWhen(
            directory is null,
            "fixtures/ directory not found (set ESTALEIRO_FIXTURES or place it at the repo root) — test skipped.");
        var path = Path.Combine(directory!, fileName);
        Assert.SkipWhen(!File.Exists(path), $"fixture '{fileName}' not found — test skipped.");
        return path;
    }

    /// <summary>Reads a fixture through the real adapter, caching the model across tests.</summary>
    public static ProjectFileModel ReadModelOrSkip(string fileName)
    {
        var path = PathOrSkip(fileName);
        return ModelCache
            .GetOrAdd(path, p => new Lazy<ProjectFileModel>(() => new MpxjProjectFileReader().Read(p)))
            .Value;
    }

    /// <summary>Task count and link-type histogram of the golden <c>schedule.json</c>.</summary>
    public static GoldenStats GoldenStatsOrSkip()
    {
        var path = PathOrSkip(ScheduleJson);
        return GoldenCache.GetOrAdd(path, p => new Lazy<GoldenStats>(() => LoadGoldenStats(p))).Value;
    }

    private static GoldenStats LoadGoldenStats(string path)
    {
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream);
        var histogram = new Dictionary<LinkType, int>();
        var taskCount = 0;
        foreach (var task in document.RootElement.GetProperty("tasks").EnumerateArray())
        {
            taskCount++;
            foreach (var pred in task.GetProperty("preds").EnumerateArray())
            {
                var type = LinkTypeExtensions.ParseAbbreviation(pred[1].GetString()!);
                histogram[type] = histogram.GetValueOrDefault(type) + 1;
            }
        }

        return new GoldenStats(taskCount, histogram);
    }

    private static string? FindFixturesDirectory()
    {
        var env = Environment.GetEnvironmentVariable("ESTALEIRO_FIXTURES");
        if (!string.IsNullOrWhiteSpace(env) && Directory.Exists(env))
        {
            return Path.GetFullPath(env);
        }

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "fixtures");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}

/// <summary>Aggregates of the golden schedule used by the read-sanity assertions.</summary>
internal sealed record GoldenStats(int TaskCount, IReadOnlyDictionary<LinkType, int> LinkHistogram);
