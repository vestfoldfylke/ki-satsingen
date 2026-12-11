using kisatsingen.Data;
using kisatsingen.Data.Entities;
using kisatsingen.Data.Repositories;
using kisatsingen.Services.Chat;
using kisatsingen.Services.Usage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace kisatsingen.Tests.Data.Repositories;

[Collection(PostgresCollection.Name)]
public sealed class UsageStatisticsRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly UsageStatisticsFilter December = new(
        new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero));

    private IDbContextFactory<AppDbContext> Factory => fixture.Factory;

    private UsageStatisticsRepository Repo => new(Factory);

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task SeedRowAsync(Guid userId, DateTimeOffset timestamp, long? quotaUnits, string? company = null, string? department = null)
    {
        await using var db = await Factory.CreateDbContextAsync();
        db.UsageRecords.Add(new UsageRecord
        {
            Id = Guid.NewGuid(),
            Kind = UsageKind.ChatTurn,
            UserId = userId,
            Company = company,
            Department = department,
            Timestamp = timestamp,
            Provider = "openai",
            ModelId = "gpt-5-mini",
            Status = TurnStatus.Completed,
            QuotaUnits = quotaUnits
        });
        await db.SaveChangesAsync();
    }

    private async Task SeedRowOfKindAsync(
        UsageKind kind,
        DateTimeOffset timestamp,
        Guid? chatId = null,
        string modelId = "gpt-6-luna",
        int webSearchCount = 1,
        Guid? userId = null,
        Guid? assistantId = null)
    {
        await using var db = await Factory.CreateDbContextAsync();
        db.UsageRecords.Add(new UsageRecord
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            UserId = userId ?? UserId,
            ChatId = chatId ?? Guid.NewGuid(),
            AssistantId = assistantId,
            Timestamp = timestamp,
            Provider = "OpenAI",
            ModelId = modelId,
            Status = kind == UsageKind.ChatTurn ? TurnStatus.Completed : null,
            WebSearchCount = kind == UsageKind.WebSearch ? webSearchCount : null,
        });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> SeedAssistantAsync(string name, AssistantVisibility visibility, DateTimeOffset? createdAt = null)
    {
        await using var db = await Factory.CreateDbContextAsync();
        var assistant = new Assistant
        {
            Id = Guid.NewGuid(),
            OwnerId = UserId,
            Name = name,
            Visibility = visibility,
            CreatedAt = createdAt ?? December.Start,
            UpdatedAt = createdAt ?? December.Start,
        };
        db.Assistants.Add(assistant);
        await db.SaveChangesAsync();
        return assistant.Id;
    }

    [Fact]
    public async Task Lists_each_user_s_chats_and_messages_per_assistant_inside_the_span_with_the_assistant_as_it_is_now()
    {
        var sharedId = await SeedAssistantAsync("Klarspråkhjelpen", AssistantVisibility.Organization);
        var deletedId = Guid.NewGuid();
        var chatId = Guid.NewGuid();
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start, chatId, userId: UserId, assistantId: sharedId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddDays(1), chatId, userId: UserId, assistantId: sharedId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.End.AddMicroseconds(-1), userId: UserId, assistantId: sharedId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddDays(1), userId: OtherUserId, assistantId: sharedId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddDays(1), userId: OtherUserId, assistantId: deletedId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddDays(2), userId: OtherUserId, assistantId: deletedId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.End, assistantId: sharedId);
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.Start.AddDays(1), assistantId: sharedId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddDays(1));

        var userUsages = await Repo.ListAssistantUserUsagesAsync(December, CancellationToken.None);

        Assert.Equal(
            [
                new AssistantUserUsage(sharedId, "Klarspråkhjelpen", AssistantVisibility.Organization, UserId, IsOwner: true, ChatCount: 2, MessageCount: 3),
                new AssistantUserUsage(deletedId, Name: null, Visibility: null, OtherUserId, IsOwner: false, ChatCount: 2, MessageCount: 2),
                new AssistantUserUsage(sharedId, "Klarspråkhjelpen", AssistantVisibility.Organization, OtherUserId, IsOwner: false, ChatCount: 1, MessageCount: 1),
            ],
            userUsages.OrderByDescending(usage => usage.MessageCount));
    }

    [Fact]
    public async Task Counts_the_private_assistants_created_before_the_given_time()
    {
        await SeedAssistantAsync("Min assistent", AssistantVisibility.Private, createdAt: December.Start);
        await SeedAssistantAsync("Mitt utkast", AssistantVisibility.Private, createdAt: December.End.AddMicroseconds(-1));
        await SeedAssistantAsync("Mitt nye utkast", AssistantVisibility.Private, createdAt: December.End);
        await SeedAssistantAsync("Klarspråkhjelpen", AssistantVisibility.Organization, createdAt: December.Start);

        var privateAssistantCount = await Repo.CountPrivateAssistantsAsync(createdBefore: December.End, CancellationToken.None);

        Assert.Equal(2, privateAssistantCount);
    }

    [Fact]
    public async Task Counts_the_chat_turns_inside_the_span_as_messages()
    {
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.End.AddMicroseconds(-1));
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.End);
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.Start.AddDays(1));

        var messageCount = await Repo.CountMessagesAsync(December, CancellationToken.None);

        Assert.Equal(2, messageCount);
    }

    [Fact]
    public async Task Counts_each_chat_with_a_message_inside_the_span_once()
    {
        var chatId = Guid.NewGuid();
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start, chatId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddDays(1), chatId);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.End.AddMicroseconds(-1));
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.End);
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.Start.AddDays(1));

        var chats = await Repo.CountChatsAsync(December, CancellationToken.None);

        Assert.Equal(2, chats.ChatCount);
    }

    [Fact]
    public async Task Counts_the_chat_turns_inside_the_span_as_messages_per_model()
    {
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start, modelId: "gpt-6-luna");
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.End.AddMicroseconds(-1), modelId: "gpt-6-luna");
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddDays(1), modelId: "gpt-6-mini");
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddMicroseconds(-1));
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.End);
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.Start.AddDays(1));
        await SeedRowOfKindAsync(UsageKind.KnowledgeFileConversion, December.Start.AddDays(1));

        var chats = await Repo.CountChatsAsync(December, CancellationToken.None);

        Assert.Equal(
            [new ModelMessageCount("OpenAI", "gpt-6-luna", 2), new ModelMessageCount("OpenAI", "gpt-6-mini", 1)],
            chats.MessagesPerModel.OrderByDescending(model => model.MessageCount));
    }

    [Fact]
    public async Task Counts_the_web_search_rows_with_searches_inside_the_span_as_messages_with_web_search()
    {
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.Start, webSearchCount: 1);
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.End.AddMicroseconds(-1), webSearchCount: 3);
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.Start.AddDays(1), webSearchCount: 0);
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.Start.AddMicroseconds(-1));
        await SeedRowOfKindAsync(UsageKind.WebSearch, December.End);
        await SeedRowOfKindAsync(UsageKind.ChatTurn, December.Start.AddDays(1));

        var chats = await Repo.CountChatsAsync(December, CancellationToken.None);

        Assert.Equal(2, chats.MessagesWithWebSearchCount);
    }

    [Fact]
    public async Task Sums_each_user_s_rows_inside_the_span_per_unit()
    {
        await SeedRowAsync(UserId, December.Start, quotaUnits: 100, "Utdanning", "Fagopplæring");
        await SeedRowAsync(UserId, December.End.AddMicroseconds(-1), quotaUnits: 20, "Utdanning", "Fagopplæring");
        await SeedRowAsync(UserId, December.Start.AddDays(2), quotaUnits: null, "Utdanning", "Skoleutvikling");
        await SeedRowAsync(UserId, December.Start.AddMicroseconds(-1), quotaUnits: 4_000, "Utdanning", "Fagopplæring");
        await SeedRowAsync(UserId, December.End, quotaUnits: 4_000, "Utdanning", "Fagopplæring");

        var spends = await Repo.ListSpendPerUserAndUnitAsync(December, CancellationToken.None);

        Assert.Equal(
            [new UnitSpend(UserId, "Utdanning", "Fagopplæring", 120), new UnitSpend(UserId, "Utdanning", "Skoleutvikling", 0)],
            spends.OrderByDescending(spend => spend.QuotaUnits));
    }

    [Fact]
    public async Task Lists_each_user_s_days_in_oslo_inside_the_span_once()
    {
        await SeedRowAsync(UserId, December.Start, quotaUnits: 10);
        await SeedRowAsync(UserId, December.Start.AddHours(23).AddMinutes(59), quotaUnits: 10);
        await SeedRowAsync(UserId, December.Start.AddDays(1), quotaUnits: null);
        await SeedRowAsync(OtherUserId, December.End.AddMicroseconds(-1), quotaUnits: 10);
        await SeedRowAsync(Guid.NewGuid(), December.Start.AddMicroseconds(-1), quotaUnits: 10);
        await SeedRowAsync(Guid.NewGuid(), December.End, quotaUnits: 10);

        var userDays = await Repo.ListUserDaysAsync(December, CancellationToken.None);

        Assert.Equal(
            [new UserDay(UserId, new DateOnly(2026, 12, 1)), new UserDay(UserId, new DateOnly(2026, 12, 2)), new UserDay(OtherUserId, new DateOnly(2026, 12, 31))],
            userDays.OrderBy(userDay => userDay.Day));
    }

    [Fact]
    public async Task Sums_the_tokens_inside_the_span_per_provider_and_kind_keeping_unreported_columns_null()
    {
        await SeedTokenRowAsync(UsageKind.ChatTurn, "OpenAI", December.Start, inputTokens: 100, cachedInputTokens: 40, outputTokens: 10, reasoningTokens: 3);
        await SeedTokenRowAsync(UsageKind.ChatTurn, "OpenAI", December.End.AddMicroseconds(-1), inputTokens: 50, estimatedInputTokens: 5, estimatedOutputTokens: 7);
        await SeedTokenRowAsync(UsageKind.WebSearch, "OpenAI", December.Start.AddDays(1), inputTokens: 20, webSearchCount: 2);
        await SeedTokenRowAsync(UsageKind.ChatTurn, "Mistral AI", December.Start.AddDays(1), inputTokens: 30);
        await SeedTokenRowAsync(UsageKind.ChatTurn, "OpenAI", December.End, inputTokens: 1_000);

        var tokens = await Repo.ListTokensPerProviderAndKindAsync(December, CancellationToken.None);

        Assert.Equal(
            [
                new ProviderKindTokens("Mistral AI", UsageKind.ChatTurn, 30, 0, CachedInputTokens: null, 0, 0, ReasoningTokens: null, 0),
                new ProviderKindTokens("OpenAI", UsageKind.ChatTurn, 150, 5, CachedInputTokens: 40, 10, 7, ReasoningTokens: 3, 0),
                new ProviderKindTokens("OpenAI", UsageKind.WebSearch, 20, 0, CachedInputTokens: null, 0, 0, ReasoningTokens: null, 2),
            ],
            tokens.OrderBy(kind => kind.Provider, StringComparer.Ordinal).ThenBy(kind => kind.Kind));
    }

    private async Task SeedTokenRowAsync(
        UsageKind kind,
        string provider,
        DateTimeOffset timestamp,
        long? inputTokens = null,
        long? estimatedInputTokens = null,
        long? cachedInputTokens = null,
        long? outputTokens = null,
        long? estimatedOutputTokens = null,
        long? reasoningTokens = null,
        int? webSearchCount = null)
    {
        await using var db = await Factory.CreateDbContextAsync();
        db.UsageRecords.Add(new UsageRecord
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            UserId = UserId,
            Timestamp = timestamp,
            Provider = provider,
            ModelId = "gpt-6-luna",
            InputTokens = inputTokens,
            EstimatedInputTokens = estimatedInputTokens,
            CachedInputTokens = cachedInputTokens,
            OutputTokens = outputTokens,
            EstimatedOutputTokens = estimatedOutputTokens,
            ReasoningTokens = reasoningTokens,
            Status = kind == UsageKind.ChatTurn ? TurnStatus.Completed : null,
            WebSearchCount = webSearchCount,
        });
        await db.SaveChangesAsync();
    }
}
