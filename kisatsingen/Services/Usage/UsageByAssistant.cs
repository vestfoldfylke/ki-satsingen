using kisatsingen.Data.Entities;

namespace kisatsingen.Services.Usage;

// One user's chats and messages in one assistant. Name and Visibility are
// null when the assistant has been deleted, and IsOwner is then false: the
// owner is unknown.
public sealed record AssistantUserUsage(
    Guid AssistantId,
    string? Name,
    AssistantVisibility? Visibility,
    Guid UserId,
    bool IsOwner,
    int ChatCount,
    int MessageCount);

public sealed record AssistantUsage(int ActiveUserCount, int ChatCount, int MessageCount);

public sealed record NamedAssistantUsage(string Name, AssistantUsage Usage);

// Use per assistant. Every shared assistant gets a row with its name and its
// use by others than its owner, so an owner's own testing or use does not
// count as reach; one only its owner used has no row. The private ones and
// the deleted ones each merge into one row, so no private assistant is
// named. All is every use, owners included.
public sealed record UsageByAssistant(
    AssistantUsage All,
    IReadOnlyList<NamedAssistantUsage> Shared,
    AssistantUsage? Private,
    AssistantUsage? Deleted,
    int PrivateInUseCount)
{
    public static UsageByAssistant Calculate(IReadOnlyCollection<AssistantUserUsage> userUsages)
    {
        var privateUsages = userUsages.Where(usage => usage.Visibility == AssistantVisibility.Private).ToList();

        return new UsageByAssistant(
            All: Sum(userUsages),
            Shared:
            [
                .. userUsages
                    .Where(usage => usage.Visibility == AssistantVisibility.Organization && !usage.IsOwner)
                    .GroupBy(usage => usage.AssistantId)
                    .Select(assistant => new NamedAssistantUsage(assistant.First().Name!, Sum(assistant)))
                    .OrderByDescending(assistant => assistant.Usage.MessageCount)
                    .ThenBy(assistant => assistant.Name, StringComparer.Ordinal),
            ],
            Private: SumIfAny(privateUsages),
            Deleted: SumIfAny(userUsages.Where(usage => usage.Visibility is null)),
            PrivateInUseCount: privateUsages.Select(usage => usage.AssistantId).Distinct().Count());
    }

    private static AssistantUsage? SumIfAny(IEnumerable<AssistantUserUsage> userUsages)
    {
        var usageList = userUsages.ToList();
        return usageList.Count == 0 ? null : Sum(usageList);
    }

    // A chat belongs to one assistant and one user, so chats add up; a user
    // can use several assistants, so users are counted distinct.
    private static AssistantUsage Sum(IEnumerable<AssistantUserUsage> userUsages)
    {
        var usageList = userUsages.ToList();
        return new AssistantUsage(
            ActiveUserCount: usageList.Select(usage => usage.UserId).Distinct().Count(),
            ChatCount: usageList.Sum(usage => usage.ChatCount),
            MessageCount: usageList.Sum(usage => usage.MessageCount));
    }
}
