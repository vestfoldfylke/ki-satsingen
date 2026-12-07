namespace kisatsingen.Services.Usage;

// A range of spend as a share of the limit, floored as on the meter users
// see. FromPercent is inclusive and ToPercent exclusive; ToPercent is null for
// the users at the limit or above.
public sealed record UsageQuotaBand(int FromPercent, int? ToPercent, int UserCount);

// How spend was spread over the users who used anything under one filter,
// as read at SpentAsOf. The limit is given per question, so any limit can be
// tried on the same spend.
public sealed class UsageQuotaDistribution(
    UsageStatisticsFilter filter,
    IEnumerable<long> quotaUnitsPerUser,
    DateTimeOffset spentAsOf)
{
    private const int BandWidthPercent = 20;

    private readonly long[] _quotaUnitsPerUser = [.. quotaUnitsPerUser];

    public UsageStatisticsFilter Filter { get; } = filter;

    public DateTimeOffset SpentAsOf { get; } = spentAsOf;

    public bool IsInProgress => Filter.End > SpentAsOf;

    public int UserCount => _quotaUnitsPerUser.Length;

    public int CountUsersReaching(long limitQuotaUnits) =>
        _quotaUnitsPerUser.Count(spent => UsageQuotaStatus.ClassifyLevel(spent, limitQuotaUnits) == UsageQuotaLevel.Exhausted);

    // Highest first: the users at the limit, then bands of BandWidthPercent
    // down to 0.
    public IReadOnlyList<UsageQuotaBand> CountUsersPerBand(long limitQuotaUnits)
    {
        var spentPercents = _quotaUnitsPerUser
            .Select(spent => spent * UsageQuotaStatus.FullPercent / limitQuotaUnits)
            .ToArray();

        List<UsageQuotaBand> bands = [new(UsageQuotaStatus.FullPercent, null, CountUsersReaching(limitQuotaUnits))];
        for (var fromPercent = UsageQuotaStatus.FullPercent - BandWidthPercent; fromPercent >= 0; fromPercent -= BandWidthPercent)
        {
            var toPercent = fromPercent + BandWidthPercent;
            var userCount = spentPercents.Count(percent => percent >= fromPercent && percent < toPercent);
            bands.Add(new UsageQuotaBand(fromPercent, toPercent, userCount));
        }

        return bands;
    }

    // The users who have not reached the limit, but will before the period
    // ends at their pace so far. Only the quota period in progress at
    // SpentAsOf has a forecast, so this is null for any other filter, and
    // early in the period, when a pace says too little.
    public int? CountUsersProjectedToReach(long limitQuotaUnits)
    {
        var period = UsageQuotaPeriod.Containing(SpentAsOf);
        if (period.Start != Filter.Start || !UsageQuotaStatus.HasElapsedEnoughToForecast(period, SpentAsOf))
        {
            return null;
        }

        return _quotaUnitsPerUser.Count(spent =>
            UsageQuotaStatus.Calculate(spent, limitQuotaUnits, period, SpentAsOf).ProjectedRunOutAt is not null);
    }
}
