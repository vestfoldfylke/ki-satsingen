using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UserActivityTests
{
    [Fact]
    public void Counts_users_from_four_days_as_regular_and_from_ten_days_as_frequent()
    {
        UserDay[] userDays =
        [
            .. Days(Guid.NewGuid(), dayCount: 3),
            .. Days(Guid.NewGuid(), dayCount: 4),
            .. Days(Guid.NewGuid(), dayCount: 9),
            .. Days(Guid.NewGuid(), dayCount: 10),
        ];

        var activity = UserActivity.Count(userDays);

        Assert.Equal(new UserActivity(ActiveUserCount: 4, RegularUserCount: 3, FrequentUserCount: 1), activity);
    }

    private static IEnumerable<UserDay> Days(Guid userId, int dayCount) =>
        Enumerable.Range(1, dayCount).Select(day => new UserDay(userId, new DateOnly(2026, 12, day)));
}
