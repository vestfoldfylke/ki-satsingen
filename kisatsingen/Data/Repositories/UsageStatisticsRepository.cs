using kisatsingen.Services;
using kisatsingen.Services.Usage;
using Microsoft.EntityFrameworkCore;

namespace kisatsingen.Data.Repositories;

public sealed class UsageStatisticsRepository(IDbContextFactory<AppDbContext> factory)
{
    // One sum per user and unit with any row in the filter's span; rows
    // without quota units count as nothing.
    public async Task<IReadOnlyList<UnitSpend>> GetSpendPerUserAndUnitAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await db.UsageRecords
            .Where(u => u.Timestamp >= filter.Start && u.Timestamp < filter.End)
            .GroupBy(u => new { u.UserId, u.Company, u.Department })
            .Select(spend => new UnitSpend(spend.Key.UserId, spend.Key.Company, spend.Key.Department, spend.Sum(u => u.QuotaUnits) ?? 0))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<UserDay>> ListUserDaysAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var userDays = await db.UsageRecords
            .Where(u => u.Timestamp >= filter.Start && u.Timestamp < filter.End)
            .Select(u => new
            {
                u.UserId,
                Day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(u.Timestamp.UtcDateTime, DateTimeService.OsloTimeZoneId)),
            })
            .Distinct()
            .ToListAsync(ct);

        return [.. userDays.Select(userDay => new UserDay(userDay.UserId, userDay.Day))];
    }
}
