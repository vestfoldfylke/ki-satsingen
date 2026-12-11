using System.Globalization;
using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UsageStatisticsFilterTests
{
    [Theory]
    [InlineData("2026-01-15T12:00:00Z", "2025-12-31T23:00:00Z", "2026-01-31T23:00:00Z")]
    [InlineData("2026-03-15T12:00:00Z", "2026-02-28T23:00:00Z", "2026-03-31T22:00:00Z")]
    [InlineData("2026-10-15T12:00:00Z", "2026-09-30T22:00:00Z", "2026-10-31T23:00:00Z")]
    public void Selects_the_calendar_month_in_Oslo_through_both_clock_changes(string time, string expectedStart, string expectedEnd)
    {
        var filter = UsageStatisticsFilter.ForMonthContaining(ParseUtc(time));

        Assert.Equal((ParseUtc(expectedStart), ParseUtc(expectedEnd)), (filter.Start, filter.End));
    }

    [Fact]
    public void The_month_before_January_is_December_of_the_year_before()
    {
        var january = UsageStatisticsFilter.ForMonthContaining(ParseUtc("2026-01-15T12:00:00Z"));

        var previous = january.ForPreviousMonth();

        Assert.Equal((ParseUtc("2025-11-30T23:00:00Z"), ParseUtc("2025-12-31T23:00:00Z")), (previous.Start, previous.End));
    }

    [Fact]
    public void Compares_with_all_of_the_month_before_once_the_month_has_ended()
    {
        var december = UsageStatisticsFilter.ForMonthContaining(ParseUtc("2026-12-15T12:00:00Z"));

        var span = december.ForSameSpanOfPreviousMonth(asOf: ParseUtc("2027-01-02T12:00:00Z"));

        Assert.Equal(december.ForPreviousMonth(), span);
    }

    [Fact]
    public void Compares_with_as_much_of_the_month_before_as_has_passed_of_the_month()
    {
        var december = UsageStatisticsFilter.ForMonthContaining(ParseUtc("2026-12-15T12:00:00Z"));

        var span = december.ForSameSpanOfPreviousMonth(asOf: ParseUtc("2026-12-07T12:00:00Z"));

        Assert.Equal((ParseUtc("2026-10-31T23:00:00Z"), ParseUtc("2026-11-07T12:00:00Z")), (span.Start, span.End));
    }

    [Fact]
    public void Cuts_the_span_at_the_end_of_a_shorter_month_before()
    {
        var march = UsageStatisticsFilter.ForMonthContaining(ParseUtc("2026-03-15T12:00:00Z"));

        var span = march.ForSameSpanOfPreviousMonth(asOf: ParseUtc("2026-03-31T12:00:00Z"));

        Assert.Equal(march.ForPreviousMonth(), span);
    }

    private static DateTimeOffset ParseUtc(string time) => DateTimeOffset.Parse(time, CultureInfo.InvariantCulture);
}
