namespace kisatsingen.Data.Repositories;

public interface IUserUsageRepository
{
    Task InsertUsageRecordAsync(NewUsageRecord newRecord, CancellationToken ct = default);

    // Rows without quota units count as nothing.
    Task<long> GetQuotaUnitsSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default);
}
