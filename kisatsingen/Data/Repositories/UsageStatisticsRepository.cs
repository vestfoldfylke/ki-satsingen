using kisatsingen.Data.Entities;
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

    // Counts ChatTurn rows as messages, one per message a model answered, fully
    // or in part, the chats they are in, and WebSearch rows with searches as
    // messages that used web search.
    public async Task<ChatCounts> CountChatsAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var rowsInSpan = db.UsageRecords.Where(u => u.Timestamp >= filter.Start && u.Timestamp < filter.End);
        var messages = rowsInSpan.Where(u => u.Kind == UsageKind.ChatTurn);

        var chatCount = await messages.Select(u => u.ChatId).Distinct().CountAsync(ct);
        var messagesPerModel = await messages
            .GroupBy(u => new { u.Provider, u.ModelId })
            .Select(model => new ModelMessageCount(model.Key.Provider, model.Key.ModelId, model.Count()))
            .ToListAsync(ct);
        var messagesWithWebSearchCount = await rowsInSpan.CountAsync(u => u.Kind == UsageKind.WebSearch && u.WebSearchCount > 0, ct);

        return new ChatCounts(chatCount, messagesPerModel, messagesWithWebSearchCount);
    }
}
