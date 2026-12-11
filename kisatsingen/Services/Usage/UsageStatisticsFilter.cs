namespace kisatsingen.Services.Usage;

// The span usage statistics are counted for: a calendar month in Oslo, or the
// first part of one to compare with. Start and End are in UTC, and End is
// exclusive.
public sealed record UsageStatisticsFilter(DateTimeOffset Start, DateTimeOffset End)
{
    public static UsageStatisticsFilter ForMonthContaining(DateTimeOffset time)
    {
        var osloTime = TimeZoneInfo.ConvertTime(time, DateTimeService.Oslo);
        var monthStart = new DateTime(osloTime.Year, osloTime.Month, 1);

        return new UsageStatisticsFilter(StartOfOsloDay(monthStart), StartOfOsloDay(monthStart.AddMonths(1)));
    }

    public UsageStatisticsFilter ForPreviousMonth() => ForMonthContaining(Start.AddDays(-1));

    // All of the month before once this month has ended at asOf; otherwise as
    // much of it as has passed of this month, cut at the end of the month
    // before when that month is shorter.
    public UsageStatisticsFilter ForSameSpanOfPreviousMonth(DateTimeOffset asOf)
    {
        var previousMonth = ForPreviousMonth();
        if (asOf >= End)
        {
            return previousMonth;
        }

        var end = previousMonth.Start + (asOf - Start);
        return previousMonth with { End = end < previousMonth.End ? end : previousMonth.End };
    }

    private static DateTimeOffset StartOfOsloDay(DateTime date) =>
        new DateTimeOffset(date, DateTimeService.Oslo.GetUtcOffset(date)).ToUniversalTime();
}
