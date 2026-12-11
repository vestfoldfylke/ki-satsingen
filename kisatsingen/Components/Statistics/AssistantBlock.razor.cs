using kisatsingen.Data.Repositories;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Statistics;

// How many messages were sent in an assistant in the month, how many private
// assistants were in use, and which shared assistants were used.
public partial class AssistantBlock : ComponentBase
{
    [Parameter, EditorRequired]
    public required UsageStatisticsFilter Filter { get; set; }

    [Inject]
    public required UsageStatisticsRepository Repository { get; set; }

    private async Task<AssistantOverview> LoadAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        var comparisonSpan = filter.ForSameSpanOfPreviousMonth(DateTimeOffset.UtcNow);
        var messageCount = await Repository.CountMessagesAsync(filter, ct);
        var userUsages = await Repository.ListAssistantUserUsagesAsync(filter, ct);
        var privateAssistantCount = await Repository.CountPrivateAssistantsAsync(createdBefore: filter.End, ct);
        var comparisonUserUsages = await Repository.ListAssistantUserUsagesAsync(comparisonSpan, ct);

        return new AssistantOverview(
            Filter: filter,
            MessageCount: messageCount,
            ByAssistant: UsageByAssistant.Calculate(userUsages),
            PrivateAssistantCount: privateAssistantCount,
            ComparisonSpan: comparisonSpan,
            ComparisonByAssistant: UsageByAssistant.Calculate(comparisonUserUsages));
    }

    private static IReadOnlyList<NamedAssistantUsage> ListRows(UsageByAssistant byAssistant)
    {
        List<NamedAssistantUsage> rows = [.. byAssistant.Shared];

        if (byAssistant.Private is { } privateUsage)
        {
            rows.Add(new NamedAssistantUsage("Private assistenter", privateUsage));
        }

        if (byAssistant.Deleted is { } deleted)
        {
            rows.Add(new NamedAssistantUsage("Slettede assistenter", deleted));
        }

        return rows;
    }
}
