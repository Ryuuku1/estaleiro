using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

public sealed class LinkTypeTests
{
    [Theory]
    [InlineData(LinkType.FinishToStart, "")]
    [InlineData(LinkType.StartToStart, "II")]
    [InlineData(LinkType.FinishToFinish, "CC")]
    [InlineData(LinkType.StartToFinish, "IC")]
    public void Pt_notation_matches_ms_project_pt(LinkType type, string expected)
    {
        Assert.Equal(expected, type.ToPtNotation());
    }

    [Theory]
    [InlineData(LinkType.FinishToStart, "FS")]
    [InlineData(LinkType.StartToStart, "SS")]
    [InlineData(LinkType.FinishToFinish, "FF")]
    [InlineData(LinkType.StartToFinish, "SF")]
    public void Abbreviations_round_trip(LinkType type, string abbreviation)
    {
        Assert.Equal(abbreviation, type.ToAbbreviation());
        Assert.Equal(type, LinkTypeExtensions.ParseAbbreviation(abbreviation));
    }

    [Fact]
    public void Unknown_values_throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((LinkType)99).ToPtNotation());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((LinkType)99).ToAbbreviation());
        Assert.Throws<FormatException>(() => LinkTypeExtensions.ParseAbbreviation("XX"));
    }

    [Fact]
    public void DayLink_converts_to_working_minutes()
    {
        var calendar = WorkCalendar.SevenDayHouse();
        var link = new DayLink(1, LinkType.StartToStart, 90).ToTaskLink(calendar);
        Assert.Equal(new TaskLink(1, LinkType.StartToStart, 43200), link);

        var lead = new DayLink(7, LinkType.FinishToStart, -2).ToTaskLink(calendar);
        Assert.Equal(new TaskLink(7, LinkType.FinishToStart, -960), lead);
    }
}
