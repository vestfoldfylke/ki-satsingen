using kisatsingen.Services.Chat;

namespace kisatsingen.Services.Usage;

// How one model's tokens count against the usage quota.
public sealed record UsageQuotaRates(
    decimal QuotaUnitsPerInputToken,
    decimal QuotaUnitsPerCachedInputToken,
    decimal QuotaUnitsPerOutputToken)
{
    // Cached input is part of reported input and counts at its own rate.
    // Estimated input has no cache counts, so it all counts at the full rate.
    // Null when the usage has no counts.
    public long? CalculateQuotaUnits(MessageUsage usage)
    {
        if (usage.CombinedTotalTokens is null && usage.CachedInputTokens is null)
        {
            return null;
        }

        var cachedInputTokens = usage.CachedInputTokens ?? 0;
        var uncachedReportedInputTokens = Math.Max(0, (usage.InputTokens ?? 0) - cachedInputTokens);
        var uncachedInputTokens = uncachedReportedInputTokens + (usage.EstimatedInputTokens ?? 0);
        var outputTokens = usage.CombinedOutputTokens ?? 0;

        var quotaUnits =
            uncachedInputTokens * QuotaUnitsPerInputToken
            + cachedInputTokens * QuotaUnitsPerCachedInputToken
            + outputTokens * QuotaUnitsPerOutputToken;

        return (long)Math.Round(quotaUnits);
    }
}
