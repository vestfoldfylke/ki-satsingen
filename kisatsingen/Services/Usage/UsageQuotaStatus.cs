namespace kisatsingen.Services.Usage;

// Level is a fact: spent against the limit. ProjectedRunOutAt is a forecast
// for the user to read.
public sealed record UsageQuotaStatus(
    long SpentQuotaUnits,
    long LimitQuotaUnits,
    UsageQuotaPeriod Period,
    UsageQuotaLevel Level,
    DateTimeOffset? ProjectedRunOutAt)
{
    public const int FullPercent = 100;

    public const int RunningLowThresholdPercent = 80;

    // Two busy hours early in the period would forecast an absurd pace. A
    // fraction, not a day count, so it holds for any length of period.
    private const double MinimumElapsedFractionOfPeriod = 0.25;

    // Rounded down, so 100 shows only once the quota is used up; capped, since
    // a turn already running finishes past the limit.
    public int SpentPercent => (int)Math.Min(FullPercent, SpentQuotaUnits * FullPercent / LimitQuotaUnits);

    public static UsageQuotaStatus Calculate(long spentQuotaUnits, long limitQuotaUnits, UsageQuotaPeriod period, DateTimeOffset now)
    {
        var level = ClassifyLevel(spentQuotaUnits, limitQuotaUnits);
        var projectedRunOutAt = level == UsageQuotaLevel.Exhausted
            ? null
            : ProjectRunOutAt(spentQuotaUnits, limitQuotaUnits, period, now);

        return new UsageQuotaStatus(spentQuotaUnits, limitQuotaUnits, period, level, projectedRunOutAt);
    }

    // Before MinimumElapsedFractionOfPeriod of the period has passed, a pace
    // says too little to forecast from.
    public static bool HasElapsedEnoughToForecast(UsageQuotaPeriod period, DateTimeOffset now) =>
        (now - period.Start).Ticks >= period.Length.Ticks * MinimumElapsedFractionOfPeriod;

    public static UsageQuotaLevel ClassifyLevel(long spentQuotaUnits, long limitQuotaUnits) => spentQuotaUnits switch
    {
        var spent when spent >= limitQuotaUnits => UsageQuotaLevel.Exhausted,
        var spent when spent * FullPercent >= limitQuotaUnits * RunningLowThresholdPercent => UsageQuotaLevel.RunningLow,
        _ => UsageQuotaLevel.Plenty,
    };

    // Spent so far, carried forward at the same pace. Calendar time, so
    // weekends and holidays pull the date later; fine for a forecast. Compared
    // in ticks as doubles, so a tiny spend against a large limit cannot
    // overflow a TimeSpan.
    private static DateTimeOffset? ProjectRunOutAt(long spentQuotaUnits, long limitQuotaUnits, UsageQuotaPeriod period, DateTimeOffset now)
    {
        if (spentQuotaUnits <= 0 || !HasElapsedEnoughToForecast(period, now))
        {
            return null;
        }

        var ticksUntilRunOut = (now - period.Start).Ticks * ((double)limitQuotaUnits / spentQuotaUnits);
        return ticksUntilRunOut < period.Length.Ticks
            ? period.Start + TimeSpan.FromTicks((long)ticksUntilRunOut)
            : null;
    }
}
