using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Infrastructure.Tests.ProjectFiles;

/// <summary>
/// §10.3 harness (a): read sanity of the MPXJ adapter against the validated 90-day MSPDI fixture
/// and the golden <c>schedule.json</c> produced by the field-validated reference pipeline.
/// </summary>
public sealed class ReadSanityTests(ITestOutputHelper output)
{
    private static readonly DateOnly Day0 = new(2026, 6, 1);

    [Fact]
    public void Task_count_matches_golden_schedule_plus_root()
    {
        var model = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);
        var golden = FixtureFiles.GoldenStatsOrSkip();

        // schedule.json has 1,498 tasks; the file adds the id-0 project summary row.
        Assert.Equal(golden.TaskCount + 1, model.Tasks.Count);
        Assert.Equal(1499, model.Tasks.Count);
    }

    [Fact]
    public void Task_id_1498_is_the_total_milestone()
    {
        var model = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);

        var total = Assert.Single(model.Tasks, t => t.Id == 1498);
        Assert.Contains("TOTAL", total.Name, StringComparison.Ordinal);
        Assert.True(total.IsMilestone);
        Assert.Equal(0, total.DurationWorkingMinutes);
    }

    [Fact]
    public void Project_spans_the_90_day_window_on_the_wm_axis()
    {
        var model = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);
        var calendar = WorkCalendar.SevenDayHouse();

        Assert.Equal(new DateTime(2026, 6, 1, 8, 0, 0), model.Properties.StartDate);
        Assert.Equal(new DateTime(2026, 8, 29, 17, 0, 0), model.Properties.FinishDate);
        Assert.Equal(0, calendar.DateTimeToWm(model.Properties.StartDate!.Value, Day0));
        Assert.Equal(90 * calendar.MinutesPerDay, calendar.DateTimeToWm(model.Properties.FinishDate!.Value, Day0));
    }

    [Fact]
    public void Calendar_is_the_seven_day_house_calendar_with_zero_exceptions()
    {
        var model = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);

        Assert.Equal(7, model.Calendar.WeekDays.Count);
        Assert.Equal(480, model.Calendar.MinutesPerDay);
        foreach (var day in model.Calendar.WeekDays)
        {
            Assert.True(day.IsWorking, $"{day.Day} must be a working day on the house calendar (§5).");
            Assert.Equal(480, day.WorkingTimes.Sum(r => r.Minutes));
            Assert.Equal(
                new WorkingTimeRange[]
                {
                    new(new TimeOnly(8, 0), new TimeOnly(12, 0)),
                    new(new TimeOnly(13, 0), new TimeOnly(17, 0)),
                },
                day.WorkingTimes);
        }

        Assert.Empty(model.Calendar.Exceptions);
    }

    [Fact]
    public void Link_type_histogram_matches_golden_schedule()
    {
        var model = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);
        var golden = FixtureFiles.GoldenStatsOrSkip();

        var histogram = model.Links
            .GroupBy(l => l.Type)
            .ToDictionary(g => g.Key, g => g.Count());

        output.WriteLine("link histogram: " + string.Join(
            ", ", histogram.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key.ToAbbreviation()}={kv.Value}")));
        Assert.Equal(golden.LinkHistogram.Count, histogram.Count);
        foreach (var (type, count) in golden.LinkHistogram)
        {
            Assert.Equal(count, histogram.GetValueOrDefault(type));
        }

        Assert.Equal(golden.LinkHistogram.Values.Sum(), model.Links.Count);
    }

    [Fact]
    public void Dropped_fields_report_lists_only_unmapped_fields()
    {
        var model = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);

        // NFR-2: the report must be present and honest — every entry carries a count and the
        // mapped fields (name, dates, duration, links, …) must never be reported as dropped.
        string[] mapped =
        [
            "Task.Task Name", "Task.Start", "Task.Finish", "Task.Duration", "Task.Milestone",
            "Task.Summary", "Task.Unique ID", "Task.ID", "Task.Outline Level", "Task.Constraint Type",
        ];
        foreach (var field in model.DroppedFields.Fields)
        {
            output.WriteLine($"dropped: {field.FieldName} ×{field.Count} (sample: {field.Sample})");
            Assert.True(field.Count > 0);
            Assert.DoesNotContain(field.FieldName, mapped);
        }

        // The fixture is known to carry unmapped bookkeeping fields (WBS, GUID, …).
        Assert.NotEmpty(model.DroppedFields.Fields);
        Assert.Contains(model.DroppedFields.Fields, f => f.FieldName == "Task.WBS");
    }
}
