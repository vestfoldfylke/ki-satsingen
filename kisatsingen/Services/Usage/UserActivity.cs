namespace kisatsingen.Services.Usage;

// A day in Oslo on which a user has a usage row.
public sealed record UserDay(Guid UserId, DateOnly Day);

// How many users were active in a span, and how many of them on enough days
// to count as regular or frequent users.
public sealed record UserActivity(int ActiveUserCount, int RegularUserCount, int FrequentUserCount)
{
    public const int RegularDayCount = 4;
    public const int FrequentDayCount = 10;

    public static UserActivity Count(IReadOnlyCollection<UserDay> userDays)
    {
        var dayCounts = userDays
            .GroupBy(userDay => userDay.UserId)
            .Select(user => user.Select(userDay => userDay.Day).Distinct().Count())
            .ToList();

        return new UserActivity(
            ActiveUserCount: dayCounts.Count,
            RegularUserCount: dayCounts.Count(dayCount => dayCount >= RegularDayCount),
            FrequentUserCount: dayCounts.Count(dayCount => dayCount >= FrequentDayCount));
    }
}
