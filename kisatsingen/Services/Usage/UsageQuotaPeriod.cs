namespace kisatsingen.Services.Usage;

// The period a user's spend is counted in: the calendar month in Oslo.
// Only this type knows the period is a month, so changing its length is a
// change here alone. Start and End are in UTC, as the database stores them,
// and End is exclusive.
public sealed record UsageQuotaPeriod(DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Length => End - Start;

    public static UsageQuotaPeriod Containing(DateTimeOffset time)
    {
        var osloTime = TimeZoneInfo.ConvertTime(time, DateTimeService.Oslo);
        var monthStart = new DateTime(osloTime.Year, osloTime.Month, 1);

        return new UsageQuotaPeriod(StartOfOsloDay(monthStart), StartOfOsloDay(monthStart.AddMonths(1)));
    }

    private static DateTimeOffset StartOfOsloDay(DateTime date) =>
        new DateTimeOffset(date, DateTimeService.Oslo.GetUtcOffset(date)).ToUniversalTime();
}
