namespace kisatsingen.Services.Usage;

public sealed record UsageOverview(
    UsageStatisticsFilter Filter,
    DateTimeOffset AsOf,
    UsageByUnit ByUnit,
    UserActivity Activity,
    UsageStatisticsFilter ComparisonSpan,
    UserActivity ComparisonActivity)
{
    public bool IsInProgress => Filter.End > AsOf;

    // On the 4th, a user can have used vfKI on 4 days, today included.
    public bool HasReachedDayOfMonth(int day) =>
        !IsInProgress || DateTimeService.GetTimeZonedDateTimeOffset(AsOf).Day >= day;
}
