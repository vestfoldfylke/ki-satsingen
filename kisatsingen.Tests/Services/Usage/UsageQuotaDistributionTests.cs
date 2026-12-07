using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UsageQuotaDistributionTests
{
    private const long Limit = 1_000;

    private static readonly DateTimeOffset HalfwayThroughDecember = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly UsageStatisticsFilter December = UsageStatisticsFilter.ForMonthContaining(HalfwayThroughDecember);

    [Fact]
    public void Counts_the_users_who_spent_the_limit_or_more()
    {
        var distribution = new UsageQuotaDistribution(December, [999, 1_000, 5_000], HalfwayThroughDecember);

        var reaching = distribution.CountUsersReaching(Limit);

        Assert.Equal(2, reaching);
    }

    [Fact]
    public void Puts_each_user_in_the_band_of_the_share_of_the_limit_they_spent()
    {
        var distribution = new UsageQuotaDistribution(December, [0, 199, 200, 799, 800, 999, 1_000, 5_000], HalfwayThroughDecember);

        var bands = distribution.CountUsersPerBand(Limit);

        Assert.Equal(
            [
                new UsageQuotaBand(100, null, 2),
                new UsageQuotaBand(80, 100, 2),
                new UsageQuotaBand(60, 80, 1),
                new UsageQuotaBand(40, 60, 0),
                new UsageQuotaBand(20, 40, 1),
                new UsageQuotaBand(0, 20, 2),
            ],
            bands);
    }

    [Fact]
    public void A_higher_limit_puts_the_same_spend_in_lower_bands()
    {
        var distribution = new UsageQuotaDistribution(December, [1_000], HalfwayThroughDecember);

        var bands = distribution.CountUsersPerBand(limitQuotaUnits: 2_000);

        Assert.Equal(new UsageQuotaBand(40, 60, 1), bands.Single(band => band.UserCount > 0));
    }

    [Fact]
    public void Is_in_progress_when_the_spend_was_read_before_the_month_ended()
    {
        var distribution = new UsageQuotaDistribution(December, [], HalfwayThroughDecember);

        Assert.True(distribution.IsInProgress);
    }

    [Fact]
    public void Is_not_in_progress_when_the_spend_was_read_after_the_month_ended()
    {
        var distribution = new UsageQuotaDistribution(December, [], December.End);

        Assert.False(distribution.IsInProgress);
    }

    [Fact]
    public void Projects_only_the_users_whose_pace_reaches_the_limit_before_the_period_ends()
    {
        var distribution = new UsageQuotaDistribution(December, [0, 100, 600, 1_000], HalfwayThroughDecember);

        var projected = distribution.CountUsersProjectedToReach(Limit);

        Assert.Equal(1, projected);
    }

    [Fact]
    public void Projects_nothing_early_in_the_period()
    {
        var thirdOfDecember = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
        var distribution = new UsageQuotaDistribution(December, [600], thirdOfDecember);

        var projected = distribution.CountUsersProjectedToReach(Limit);

        Assert.Null(projected);
    }

    [Fact]
    public void Projects_nothing_for_a_month_other_than_the_one_in_progress()
    {
        var november = December.ForPreviousMonth();
        var distribution = new UsageQuotaDistribution(november, [900], HalfwayThroughDecember);

        var projected = distribution.CountUsersProjectedToReach(Limit);

        Assert.Null(projected);
    }
}
