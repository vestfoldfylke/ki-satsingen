using System.Globalization;
using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UsageOverviewTests
{
    private static readonly UsageStatisticsFilter December = UsageStatisticsFilter.ForMonthContaining(ParseUtc("2026-12-15T12:00:00Z"));

    [Fact]
    public void Reaches_the_fourth_day_of_a_month_in_progress_at_midnight_in_oslo()
    {
        var lastMinuteOfTheThird = Overview(asOf: ParseUtc("2026-12-03T22:59:00Z"));
        var midnightOfTheFourth = Overview(asOf: ParseUtc("2026-12-03T23:00:00Z"));

        Assert.Equal((false, true), (lastMinuteOfTheThird.HasReachedDayOfMonth(4), midnightOfTheFourth.HasReachedDayOfMonth(4)));
    }

    [Fact]
    public void Has_reached_every_day_of_a_past_month()
    {
        var overview = Overview(asOf: ParseUtc("2027-01-01T12:00:00Z"));

        Assert.True(overview.HasReachedDayOfMonth(31));
    }

    private static UsageOverview Overview(DateTimeOffset asOf)
    {
        var noActivity = new UserActivity(ActiveUserCount: 0, RegularUserCount: 0, FrequentUserCount: 0);
        var noUsage = new UsageByUnit(new UnitUsage(0, 0), Departments: [], SmallUnits: null, UnknownUnit: null);
        return new UsageOverview(December, asOf, noUsage, noActivity, December.ForSameSpanOfPreviousMonth(asOf), noActivity);
    }

    private static DateTimeOffset ParseUtc(string time) => DateTimeOffset.Parse(time, CultureInfo.InvariantCulture);
}
