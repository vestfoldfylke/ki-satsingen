namespace kisatsingen.Services.Usage;

public sealed record UsageOverview(
    UsageStatisticsFilter Filter,
    UsageByUnit ByUnit,
    UsageStatisticsFilter ComparisonSpan,
    int ComparisonActiveUserCount);
