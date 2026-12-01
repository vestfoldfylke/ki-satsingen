using kisatsingen.Services.Usage;

namespace kisatsingen.Tests.Services.Usage;

// For tests that are not about the rates.
internal static class TestQuotaRates
{
    public static readonly UsageQuotaRates OnePerToken = new(
        QuotaUnitsPerInputToken: 1m,
        QuotaUnitsPerCachedInputToken: 1m,
        QuotaUnitsPerOutputToken: 1m);

    public const decimal OnePerWebSearch = 1m;
}
