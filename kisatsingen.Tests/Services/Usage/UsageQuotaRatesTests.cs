using kisatsingen.Services.Chat;
using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UsageQuotaRatesTests
{
    private static readonly UsageQuotaRates Rates = new(
        QuotaUnitsPerInputToken: 2m,
        QuotaUnitsPerCachedInputToken: 0.5m,
        QuotaUnitsPerOutputToken: 10m);

    [Fact]
    public void Counts_uncached_input_cached_input_and_output_each_at_its_own_rate()
    {
        var usage = new MessageUsage(InputTokens: 1_000, OutputTokens: 200, CachedInputTokens: 400);

        var quotaUnits = Rates.CalculateQuotaUnits(usage);

        Assert.Equal(3_400, quotaUnits);
    }

    [Fact]
    public void Counts_estimated_input_at_the_full_rate_since_cached_input_is_part_of_reported_input_only()
    {
        var usage = new MessageUsage(
            InputTokens: 100,
            OutputTokens: null,
            EstimatedInputTokens: 50,
            EstimatedOutputTokens: 10,
            CachedInputTokens: 100);

        var quotaUnits = Rates.CalculateQuotaUnits(usage);

        Assert.Equal(250, quotaUnits);
    }

    [Fact]
    public void Counts_reasoning_as_part_of_output_not_on_top_of_it()
    {
        var usage = new MessageUsage(InputTokens: 0, OutputTokens: 100, ReasoningTokens: 80);

        var quotaUnits = Rates.CalculateQuotaUnits(usage);

        Assert.Equal(1_000, quotaUnits);
    }

    [Fact]
    public void Counts_cached_input_when_it_is_the_only_count_reported()
    {
        var usage = new MessageUsage(InputTokens: null, OutputTokens: null, CachedInputTokens: 1_000);

        var quotaUnits = Rates.CalculateQuotaUnits(usage);

        Assert.Equal(500, quotaUnits);
    }

    [Fact]
    public void Is_null_when_the_usage_has_no_counts()
    {
        var usage = new MessageUsage(InputTokens: null, OutputTokens: null);

        var quotaUnits = Rates.CalculateQuotaUnits(usage);

        Assert.Null(quotaUnits);
    }
}
