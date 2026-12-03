using kisatsingen.Data.Entities;
using kisatsingen.Services;
using Microsoft.EntityFrameworkCore;

namespace kisatsingen.Data.Repositories;

public sealed class UserUsageRepository(
    IDbContextFactory<AppDbContext> factory,
    IUserInfoCache userInfoCache,
    ILogger<UserUsageRepository> logger) : IUserUsageRepository
{
    // Short, since every insert waits for the lookup.
    private static readonly TimeSpan UserInfoLookupTimeout = TimeSpan.FromSeconds(3);

    public async Task InsertUsageRecordAsync(NewUsageRecord newRecord, CancellationToken ct = default)
    {
        var userInfo = await FindUserInfoAsync(newRecord.UserId, ct);

        await using var db = await factory.CreateDbContextAsync(ct);

        db.UsageRecords.Add(new UsageRecord
        {
            Id = Guid.NewGuid(),
            Kind = newRecord.Kind,
            UserId = newRecord.UserId,
            Company = KeepIfItFits(userInfo?.Company, UsageRecord.MaxCompanyLength, nameof(UsageRecord.Company), newRecord.UserId),
            Department = KeepIfItFits(userInfo?.Department, UsageRecord.MaxDepartmentLength, nameof(UsageRecord.Department), newRecord.UserId),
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

    // The row is the record of spend, so a failed lookup costs only company and
    // department, never the row.
    private async Task<UserInfo?> FindUserInfoAsync(Guid userId, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(UserInfoLookupTimeout);

        try
        {
            var userInfos = await userInfoCache.GetUsersByObjectIds([userId], timeout.Token);
            return userInfos.FirstOrDefault();
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            logger.LogWarning(
                ex,
                "Graph did not answer the lookup of company and department for user {UserId} within {Timeout}, so the usage row is saved without them. " +
                "Check Graph's health if this repeats.",
                userId,
                UserInfoLookupTimeout);
            return null;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(
                ex,
                "Could not get company and department for user {UserId} from Graph, so the usage row is saved without them. " +
                "Check that Graph is reachable and that the app still has permission to read users.",
                userId);
            return null;
        }
    }

    // Null rather than cut short: a shortened name would count as a department
    // of its own.
    private string? KeepIfItFits(string? value, int maxLength, string columnName, Guid userId)
    {
        if (value is null || value.Length <= maxLength)
        {
            return value;
        }

        logger.LogWarning(
            "The {ColumnName} of user {UserId} in Entra ID is {Length} characters, longer than the column's {MaxLength}, so the usage row is saved without it. " +
            "Raise the column's max length.",
            columnName,
            userId,
            value.Length,
            maxLength);
        return null;
    }

    public async Task<long> GetQuotaUnitsSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await db.UsageRecords
            .Where(u => u.UserId == userId && u.Timestamp >= since)
            .SumAsync(u => u.QuotaUnits, ct) ?? 0;
    }
}
