using System.Globalization;
using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UsageQuotaPeriodTests
{
    [Theory]
    [InlineData("2026-01-15T12:00:00Z", "2025-12-31T23:00:00Z", "2026-01-31T23:00:00Z")]
    [InlineData("2026-06-15T12:00:00Z", "2026-05-31T22:00:00Z", "2026-06-30T22:00:00Z")]
    [InlineData("2026-03-15T12:00:00Z", "2026-02-28T23:00:00Z", "2026-03-31T22:00:00Z")]
    [InlineData("2026-10-15T12:00:00Z", "2026-09-30T22:00:00Z", "2026-10-31T23:00:00Z")]
    public void Is_the_calendar_month_in_Oslo_through_winter_summer_and_both_clock_changes(string time, string expectedStart, string expectedEnd)
    {
        var period = UsageQuotaPeriod.Containing(ParseUtc(time));

        Assert.Equal((ParseUtc(expectedStart), ParseUtc(expectedEnd)), (period.Start, period.End));
    }

    [Fact]
    public void Puts_the_last_moment_of_December_in_December()
    {
        var period = UsageQuotaPeriod.Containing(new DateTimeOffset(2026, 12, 31, 22, 59, 59, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero), period.Start);
    }

    [Fact]
    public void Puts_midnight_on_the_first_of_January_in_January_of_the_next_year()
    {
        var period = UsageQuotaPeriod.Containing(new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero));

        Assert.Equal(
            (new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 1, 31, 23, 0, 0, TimeSpan.Zero)),
            (period.Start, period.End));
    }

    private static DateTimeOffset ParseUtc(string time) => DateTimeOffset.Parse(time, CultureInfo.InvariantCulture);
}
