using kisatsingen.Services.Chat;

namespace kisatsingen.Data.Entities;

// What each user spent, one row per spend and model. Written once and never
// changed, so it stays the record of spend after chats and assistants are gone.
public sealed class UsageRecord
{
    public const int MaxProviderLength = 64;
    public const int MaxModelIdLength = 128;
    public const int MaxStatusLength = 32;
    public const int MaxKindLength = 32;

    // Entra ID's own limit for companyName and department.
    public const int MaxCompanyLength = 64;
    public const int MaxDepartmentLength = 64;

    public Guid Id { get; init; }
    public required UsageKind Kind { get; init; }
    public required Guid UserId { get; init; }

    // The user's company and department in Entra ID when the row was written,
    // so spend stays with the department that had it after the user moves.
    // Null on rows written before these columns existed, when the user has no
    // value in Entra ID, and when the Graph lookup failed.
    public string? Company { get; init; }
    public string? Department { get; init; }

    // No foreign keys: the row must outlive the chat, turn and assistant it names.
    public Guid? ChatId { get; init; }
    public Guid? TurnId { get; init; }
    public Guid? AssistantId { get; init; }

    public DateTimeOffset Timestamp { get; init; }
    public required string Provider { get; init; }
    public required string ModelId { get; init; }
    public long? InputTokens { get; init; }
    public long? OutputTokens { get; init; }
    public long? EstimatedInputTokens { get; init; }
    public long? EstimatedOutputTokens { get; init; }

    // Part of InputTokens, never added to it.
    public long? CachedInputTokens { get; init; }

    // Part of OutputTokens, never added to it.
    public long? ReasoningTokens { get; init; }

    public int? WebSearchCount { get; init; }

    // Counted with the quota rates of the row's time, so a later change of rates
    // never rewrites what was spent. Null on rows from before quota units, and
    // on rows with nothing to count.
    public long? QuotaUnits { get; init; }

    // Only a ChatTurn row has one.
    public TurnStatus? Status { get; init; }
}
