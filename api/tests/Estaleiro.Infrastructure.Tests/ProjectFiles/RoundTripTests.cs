using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Domain.Scheduling;
using Estaleiro.Infrastructure.ProjectFiles;

namespace Estaleiro.Infrastructure.Tests.ProjectFiles;

/// <summary>
/// §10.3.1 — the zero-divergence gate: fixture XML → model → MSPDI written by
/// <see cref="MspdiProjectFileWriter"/> → re-read → task-by-task comparison of name, start/finish
/// (normalized to working minutes: 17:00 of day N ≡ 08:00 of day N+1), duration, milestone flag,
/// outline level, the complete link set (pred uid, succ uid, type, lag wm) and the calendar
/// workweek. ZERO divergences allowed.
/// </summary>
public sealed class RoundTripTests(ITestOutputHelper output)
{
    [Fact]
    public void Read_write_reread_produces_zero_divergences()
    {
        var original = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);

        var tempPath = Path.Combine(Path.GetTempPath(), $"estaleiro-roundtrip-{Guid.NewGuid():N}.xml");
        ProjectFileModel reread;
        try
        {
            new MspdiProjectFileWriter().Write(original, tempPath);
            reread = new MpxjProjectFileReader().Read(tempPath);
        }
        finally
        {
            File.Delete(tempPath);
        }

        var divergences = Compare(original, reread);
        output.WriteLine($"round-trip divergences: {divergences.Count} (tasks: {original.Tasks.Count}, links: {original.Links.Count})");
        if (divergences.Count > 0)
        {
            Assert.Fail(
                $"{divergences.Count} round-trip divergences (zero allowed). First 20:\n" +
                string.Join("\n", divergences.Take(20)));
        }
    }

    private static List<string> Compare(ProjectFileModel original, ProjectFileModel reread)
    {
        var divergences = new List<string>();
        var calendar = WorkCalendar.SevenDayHouse();
        var day0 = DateOnly.FromDateTime(original.Properties.StartDate!.Value);

        CompareTasks(original, reread, calendar, day0, divergences);
        CompareLinks(original, reread, divergences);
        CompareCalendar(original.Calendar, reread.Calendar, divergences);
        return divergences;
    }

    private static void CompareTasks(
        ProjectFileModel original,
        ProjectFileModel reread,
        WorkCalendar calendar,
        DateOnly day0,
        List<string> divergences)
    {
        if (original.Tasks.Count != reread.Tasks.Count)
        {
            divergences.Add($"task count: wrote {original.Tasks.Count}, re-read {reread.Tasks.Count}");
        }

        int? ToWm(DateTime? value) => value is null ? null : calendar.DateTimeToWm(value.Value, day0);

        for (var i = 0; i < Math.Min(original.Tasks.Count, reread.Tasks.Count); i++)
        {
            var a = original.Tasks[i];
            var b = reread.Tasks[i];
            var details = new List<string>();
            if (a.Uid != b.Uid)
            {
                details.Add($"uid {a.Uid} → {b.Uid}");
            }

            if (!string.Equals(a.Name, b.Name, StringComparison.Ordinal))
            {
                details.Add($"name '{a.Name}' → '{b.Name}'");
            }

            if (ToWm(a.Start) != ToWm(b.Start))
            {
                details.Add($"start {a.Start:s} ({ToWm(a.Start)} wm) → {b.Start:s} ({ToWm(b.Start)} wm)");
            }

            if (ToWm(a.Finish) != ToWm(b.Finish))
            {
                details.Add($"finish {a.Finish:s} ({ToWm(a.Finish)} wm) → {b.Finish:s} ({ToWm(b.Finish)} wm)");
            }

            if (a.DurationWorkingMinutes != b.DurationWorkingMinutes)
            {
                details.Add($"duration {a.DurationWorkingMinutes} → {b.DurationWorkingMinutes} wm");
            }

            if (a.IsMilestone != b.IsMilestone)
            {
                details.Add($"milestone {a.IsMilestone} → {b.IsMilestone}");
            }

            if (a.IsSummary != b.IsSummary)
            {
                details.Add($"summary {a.IsSummary} → {b.IsSummary}");
            }

            if (a.OutlineLevel != b.OutlineLevel)
            {
                details.Add($"outline level {a.OutlineLevel} → {b.OutlineLevel}");
            }

            if (details.Count > 0)
            {
                divergences.Add($"task uid {a.Uid} ('{a.Name}'): {string.Join("; ", details)}");
            }
        }
    }

    private static void CompareLinks(ProjectFileModel original, ProjectFileModel reread, List<string> divergences)
    {
        static HashSet<(int Pred, int Succ, LinkType Type, int LagWm)> LinkSet(ProjectFileModel model)
            => model.Links
                .Select(l => (l.PredecessorUid, l.SuccessorUid, l.Type, l.LagWorkingMinutes))
                .ToHashSet();

        var originalLinks = LinkSet(original);
        var rereadLinks = LinkSet(reread);
        foreach (var missing in originalLinks.Except(rereadLinks))
        {
            divergences.Add($"link lost on round-trip: {missing.Pred} → {missing.Succ} {missing.Type.ToAbbreviation()}+{missing.LagWm}wm");
        }

        foreach (var extra in rereadLinks.Except(originalLinks))
        {
            divergences.Add($"link invented on round-trip: {extra.Pred} → {extra.Succ} {extra.Type.ToAbbreviation()}+{extra.LagWm}wm");
        }
    }

    private static void CompareCalendar(ProjectFileCalendar original, ProjectFileCalendar reread, List<string> divergences)
    {
        static string Render(ProjectFileWeekDay day)
            => $"{day.Day}:{(day.IsWorking ? "W" : "-")}[{string.Join(",", day.WorkingTimes.Select(r => $"{r.Start:HH\\:mm}-{r.End:HH\\:mm}"))}]";

        foreach (var (a, b) in original.WeekDays.Zip(reread.WeekDays))
        {
            if (Render(a) != Render(b))
            {
                divergences.Add($"calendar workweek: {Render(a)} → {Render(b)}");
            }
        }

        if (original.Exceptions.Count != reread.Exceptions.Count)
        {
            divergences.Add($"calendar exceptions: {original.Exceptions.Count} → {reread.Exceptions.Count}");
        }
    }
}
