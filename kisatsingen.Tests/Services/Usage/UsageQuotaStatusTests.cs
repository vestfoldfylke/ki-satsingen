using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UsageQuotaStatusTests
{
    private const long Limit = 1_000;

    // December in Oslo: 31 days.
    private static readonly UsageQuotaPeriod December = new(
        Start: new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero),
        End: new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero));

    private static readonly DateTimeOffset TenDaysIn = December.Start.AddDays(10);

    [Theory]
    [InlineData(0, UsageQuotaLevel.Plenty)]
    [InlineData(799, UsageQuotaLevel.Plenty)]
    [InlineData(800, UsageQuotaLevel.RunningLow)]
    [InlineData(999, UsageQuotaLevel.RunningLow)]
    [InlineData(1_000, UsageQuotaLevel.Exhausted)]
    [InlineData(1_500, UsageQuotaLevel.Exhausted)]
    public void Classifies_the_level_by_spent_against_the_limit(long spent, UsageQuotaLevel expectedLevel)
    {
        var status = UsageQuotaStatus.Calculate(spent, Limit, December, TenDaysIn);

        Assert.Equal(expectedLevel, status.Level);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(999, 99)]
    [InlineData(1_000, 100)]
    [InlineData(1_500, 100)]
    public void Shows_the_spent_share_rounded_down_and_capped_at_100_percent(long spent, int expectedPercent)
    {
        var status = UsageQuotaStatus.Calculate(spent, Limit, December, TenDaysIn);

        Assert.Equal(expectedPercent, status.SpentPercent);
    }

    [Fact]
    public void Projects_the_run_out_date_from_the_pace_so_far()
    {
        var status = UsageQuotaStatus.Calculate(500, Limit, December, TenDaysIn);

        Assert.Equal(new DateTimeOffset(2026, 12, 20, 23, 0, 0, TimeSpan.Zero), status.ProjectedRunOutAt);
    }

    [Fact]
    public void Projects_nothing_when_the_pace_lasts_past_the_period()
    {
        var status = UsageQuotaStatus.Calculate(1, Limit, December, TenDaysIn);

        Assert.Null(status.ProjectedRunOutAt);
    }

    [Fact]
    public void Projects_nothing_before_a_quarter_of_the_period_has_passed()
    {
        var status = UsageQuotaStatus.Calculate(700, Limit, December, December.Start.AddDays(7));

        Assert.Null(status.ProjectedRunOutAt);
    }

    [Fact]
    public void Projects_nothing_when_nothing_is_spent()
    {
        var status = UsageQuotaStatus.Calculate(0, Limit, December, TenDaysIn);

        Assert.Null(status.ProjectedRunOutAt);
    }

    [Fact]
    public void Projects_nothing_once_the_quota_is_used_up()
    {
        var status = UsageQuotaStatus.Calculate(Limit, Limit, December, TenDaysIn);

        Assert.Null(status.ProjectedRunOutAt);
    }
}
