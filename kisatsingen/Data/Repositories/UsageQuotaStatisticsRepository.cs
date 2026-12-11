using kisatsingen.Services.Usage;
using Microsoft.EntityFrameworkCore;

namespace kisatsingen.Data.Repositories;

public sealed class UsageQuotaStatisticsRepository(IDbContextFactory<AppDbContext> factory)
{
    // One sum per user with any row in the filter's span; rows without quota
    // units count as nothing.
    public async Task<IReadOnlyList<long>> ListQuotaUnitsPerUserAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await db.UsageRecords
            .Where(u => u.Timestamp >= filter.Start && u.Timestamp < filter.End)
            .GroupBy(u => u.UserId)
            .Select(user => user.Sum(u => u.QuotaUnits) ?? 0)
            .ToListAsync(ct);
    }
}
