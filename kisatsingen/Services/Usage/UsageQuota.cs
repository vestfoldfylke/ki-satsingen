using kisatsingen.Data.Repositories;

namespace kisatsingen.Services.Usage;

// A user's quota status in the current period: what they spent against their
// limit. Read straight from the usage rows, so it is never out of date.
public sealed class UsageQuota(IUserUsageRepository usageRepository, UsageQuotaOptions options, TimeProvider timeProvider)
{
    public async Task<UsageQuotaStatus> GetStatusAsync(Guid userId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var period = UsageQuotaPeriod.Containing(now);
        var spentQuotaUnits = await usageRepository.GetQuotaUnitsSinceAsync(userId, period.Start, ct);

        return UsageQuotaStatus.Calculate(spentQuotaUnits, options.DefaultLimitQuotaUnits, period, now);
    }
}
