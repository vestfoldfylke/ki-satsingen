namespace kisatsingen.Services.Usage;

public sealed record UsageDetailsOverview(UsageStatisticsFilter Filter, IReadOnlyList<ProviderUsageDetails> Providers);
