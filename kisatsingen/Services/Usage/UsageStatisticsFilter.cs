namespace kisatsingen.Services.Usage;

// The month usage statistics are counted for: a calendar month in Oslo.
// Start and End are in UTC, and End is exclusive.
public sealed record UsageStatisticsFilter(DateTimeOffset Start, DateTimeOffset End)
{
    public static UsageStatisticsFilter ForMonthContaining(DateTimeOffset time)
    {
        var osloTime = TimeZoneInfo.ConvertTime(time, DateTimeService.Oslo);
        var monthStart = new DateTime(osloTime.Year, osloTime.Month, 1);

        return new UsageStatisticsFilter(StartOfOsloDay(monthStart), StartOfOsloDay(monthStart.AddMonths(1)));
    }

    public UsageStatisticsFilter ForPreviousMonth() => ForMonthContaining(Start.AddDays(-1));

    private static DateTimeOffset StartOfOsloDay(DateTime date) =>
        new DateTimeOffset(date, DateTimeService.Oslo.GetUtcOffset(date)).ToUniversalTime();
}
