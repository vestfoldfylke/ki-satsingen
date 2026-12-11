using kisatsingen.Data.Entities;
using kisatsingen.Services;
using kisatsingen.Services.Usage;
using Microsoft.EntityFrameworkCore;

namespace kisatsingen.Data.Repositories;

public sealed class UsageStatisticsRepository(IDbContextFactory<AppDbContext> factory)
{
    // One sum per user and unit with any row in the filter's span; rows
    // without quota units count as nothing.
    public async Task<IReadOnlyList<UnitSpend>> ListSpendPerUserAndUnitAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await db.UsageRecords
            .Where(u => u.Timestamp >= filter.Start && u.Timestamp < filter.End)
            .GroupBy(u => new { u.UserId, u.Company, u.Department })
            .Select(spend => new UnitSpend(
                UserId: spend.Key.UserId,
                Company: spend.Key.Company,
                Department: spend.Key.Department,
                QuotaUnits: spend.Sum(u => u.QuotaUnits) ?? 0))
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

    public async Task<int> CountMessagesAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await QueryMessages(db, filter).CountAsync(ct);
    }

    // The chats with a message, the messages per model, and the WebSearch rows
    // with searches as messages that used web search.
    public async Task<ChatCounts> CountChatsAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var messages = QueryMessages(db, filter);

        var chatCount = await messages.Select(u => u.ChatId).Distinct().CountAsync(ct);
        var messagesPerModel = await messages
            .GroupBy(u => new { u.Provider, u.ModelId })
            .Select(model => new ModelMessageCount(model.Key.Provider, model.Key.ModelId, model.Count()))
            .ToListAsync(ct);
        var messagesWithWebSearchCount = await db.UsageRecords.CountAsync(
            u => u.Timestamp >= filter.Start && u.Timestamp < filter.End && u.Kind == UsageKind.WebSearch && u.WebSearchCount > 0,
            ct);

        return new ChatCounts(chatCount, messagesPerModel, messagesWithWebSearchCount);
    }

    // The chats and messages per assistant and user in the span, with the
    // assistant's name and visibility as they are now.
    public async Task<IReadOnlyList<AssistantUserUsage>> ListAssistantUserUsagesAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await QueryMessages(db, filter)
            .Where(u => u.AssistantId != null)
            .GroupBy(u => new { u.AssistantId, u.UserId })
            .Select(messages => new
            {
                AssistantId = messages.Key.AssistantId!.Value,
                messages.Key.UserId,
                ChatCount = messages.Select(u => u.ChatId).Distinct().Count(),
                MessageCount = messages.Count(),
            })
            .LeftJoin(
                db.Assistants,
                usage => usage.AssistantId,
                assistant => assistant.Id,
                (usage, assistant) => new AssistantUserUsage(
                    usage.AssistantId,
                    assistant == null ? null : assistant.Name,
                    assistant == null ? null : assistant.Visibility,
                    usage.UserId,
                    assistant != null && assistant.OwnerId == usage.UserId,
                    usage.ChatCount,
                    usage.MessageCount))
            .ToListAsync(ct);
    }

    // The private assistants created before the given time that still exist:
    // a deleted one is gone.
    public async Task<int> CountPrivateAssistantsAsync(DateTimeOffset createdBefore, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await db.Assistants.CountAsync(
            assistant => assistant.Visibility == AssistantVisibility.Private && assistant.CreatedAt < createdBefore,
            ct);
    }

    public async Task<IReadOnlyList<ProviderKindTokens>> ListTokensPerProviderAndKindAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await db.UsageRecords
            .Where(u => u.Timestamp >= filter.Start && u.Timestamp < filter.End)
            .GroupBy(u => new { u.Provider, u.Kind })
            .Select(rows => new ProviderKindTokens(
                Provider: rows.Key.Provider,
                Kind: rows.Key.Kind,
                InputTokens: rows.Sum(u => u.InputTokens) ?? 0,
                EstimatedInputTokens: rows.Sum(u => u.EstimatedInputTokens) ?? 0,
                CachedInputTokens: rows.Count(u => u.CachedInputTokens != null) == 0 ? null : rows.Sum(u => u.CachedInputTokens),
                OutputTokens: rows.Sum(u => u.OutputTokens) ?? 0,
                EstimatedOutputTokens: rows.Sum(u => u.EstimatedOutputTokens) ?? 0,
                ReasoningTokens: rows.Count(u => u.ReasoningTokens != null) == 0 ? null : rows.Sum(u => u.ReasoningTokens),
                WebSearchCount: rows.Sum(u => (long?)u.WebSearchCount) ?? 0))
            .ToListAsync(ct);
    }

    // A message is a ChatTurn row: one per message a model answered, fully or
    // in part.
    private static IQueryable<UsageRecord> QueryMessages(AppDbContext db, UsageStatisticsFilter filter) =>
        db.UsageRecords.Where(u => u.Timestamp >= filter.Start && u.Timestamp < filter.End && u.Kind == UsageKind.ChatTurn);
}
