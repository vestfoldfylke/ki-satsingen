using kisatsingen.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace kisatsingen.Data.Repositories;

public sealed class UserUsageRepository(IDbContextFactory<AppDbContext> factory) : IUserUsageRepository
{
    public async Task InsertUsageRecordAsync(NewUsageRecord newRecord, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        db.UsageRecords.Add(new UsageRecord
        {
            Id = Guid.NewGuid(),
            Kind = newRecord.Kind,
            UserId = newRecord.UserId,
            ChatId = newRecord.ChatId,
            TurnId = newRecord.TurnId,
            AssistantId = newRecord.AssistantId,
            Timestamp = DateTimeOffset.UtcNow,
            Provider = newRecord.Provider,
            ModelId = newRecord.ModelId,
            InputTokens = newRecord.Usage.InputTokens,
            OutputTokens = newRecord.Usage.OutputTokens,
            EstimatedInputTokens = newRecord.Usage.EstimatedInputTokens,
            EstimatedOutputTokens = newRecord.Usage.EstimatedOutputTokens,
            CachedInputTokens = newRecord.Usage.CachedInputTokens,
            ReasoningTokens = newRecord.Usage.ReasoningTokens,
            Status = newRecord.Status,
            WebSearchCount = newRecord.WebSearchCount,
            QuotaUnits = newRecord.QuotaUnits
        });

        await db.SaveChangesAsync(ct);
    }

    public async Task<long> GetQuotaUnitsSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await db.UsageRecords
            .Where(u => u.UserId == userId && u.Timestamp >= since)
            .SumAsync(u => u.QuotaUnits, ct) ?? 0;
    }
}
