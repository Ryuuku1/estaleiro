using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Infrastructure.Tests.ProjectFiles;

/// <summary>
/// §10.3 harness (d): binary .mpp read smoke through <c>UniversalProjectReader</c> — the base
/// plan must expose the same WBS as its MSPDI export, and the tender-issued PT tipo must yield
/// the chapter-duration data FR-2.4 extracts into DurationTemplates.
/// </summary>
public sealed class MppSmokeTests(ITestOutputHelper output)
{
    [Fact]
    public void Pt_final_mpp_reads_the_same_task_count_as_the_xml()
    {
        var mpp = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanMpp);
        var xml = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);

        Assert.Equal(1499, mpp.Tasks.Count);
        Assert.Equal(xml.Tasks.Count, mpp.Tasks.Count);
    }

    [Fact]
    public void Pt_tipo_exposes_the_chapter_durations()
    {
        var tipo = FixtureFiles.ReadModelOrSkip(FixtureFiles.TipoMpp);
        var wmPerDay = tipo.Calendar.MinutesPerDay;

        output.WriteLine($"PT tipo tasks: {tipo.Tasks.Count}, links: {tipo.Links.Count}, wm/day: {wmPerDay}");
        Assert.Contains(tipo.Tasks, t =>
            t.Name == "DEMOLIÇÕES" && t.DurationWorkingMinutes == 30 * wmPerDay);
        Assert.Contains(tipo.Tasks, t =>
            t.Name == "ARQUITECTURA" && t.DurationWorkingMinutes == 75 * wmPerDay);
    }

    [Fact]
    public void Pt_tipo_has_an_inter_chapter_ss_link_with_lag()
    {
        var tipo = FixtureFiles.ReadModelOrSkip(FixtureFiles.TipoMpp);

        // Chapter rows of the 058/25 PT tipo live at outline level 3 (leaf rows named after the
        // specialty chapters). At least one SS + lag link between chapters seeds the FR-2.4
        // DurationTemplate extraction (e.g. ESTRUTURAS ← DEMOLIÇÕES SS+7d).
        var chapterUids = tipo.Tasks
            .Where(t => t.OutlineLevel == 3 && !t.IsSummary)
            .Select(t => t.Uid)
            .ToHashSet();
        Assert.NotEmpty(chapterUids);

        var interChapterWithLag = tipo.Links
            .Where(l => l.Type == LinkType.StartToStart
                && l.LagWorkingMinutes > 0
                && chapterUids.Contains(l.PredecessorUid)
                && chapterUids.Contains(l.SuccessorUid))
            .ToList();

        foreach (var link in interChapterWithLag)
        {
            output.WriteLine(
                $"inter-chapter SS+lag: {link.PredecessorUid} → {link.SuccessorUid} " +
                $"lag {link.LagWorkingMinutes} wm ({link.LagWorkingMinutes / (double)tipo.Calendar.MinutesPerDay:0.#}d)");
        }

        Assert.NotEmpty(interChapterWithLag);
    }
}
