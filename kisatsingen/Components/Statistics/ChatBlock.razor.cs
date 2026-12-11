using kisatsingen.Data.Repositories;
using kisatsingen.Services.Chat;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Statistics;

// How many chats and messages there were in the month, against the same span
// of the month before, how many messages used web search, and which models
// answered them.
public partial class ChatBlock : ComponentBase
{
    private sealed record ModelRow(string Name, int MessageCount);

    [Parameter, EditorRequired]
    public required UsageStatisticsFilter Filter { get; set; }

    [Inject]
    public required UsageStatisticsRepository Repository { get; set; }

    [Inject]
    public required IChatModelCatalog ModelCatalog { get; set; }

    private async Task<ChatOverview> LoadAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        var comparisonSpan = filter.ForSameSpanOfPreviousMonth(DateTimeOffset.UtcNow);
        var chats = await Repository.CountChatsAsync(filter, ct);
        var comparisonChats = await Repository.CountChatsAsync(comparisonSpan, ct);

        return new ChatOverview(Filter: filter, Chats: chats, ComparisonSpan: comparisonSpan, ComparisonChats: comparisonChats);
    }

    private IEnumerable<ModelRow> ListModelRows(ChatCounts chats) =>
        chats.MessagesPerModel
            .Select(model => new ModelRow(FindDisplayName(model), model.MessageCount))
            .OrderByDescending(model => model.MessageCount)
            .ThenBy(model => model.Name, StringComparer.Ordinal);

    // The name users see in the model picker. A model the catalog doesn't have,
    // because it is no longer offered or not configured here, keeps its id.
    private string FindDisplayName(ModelMessageCount model) =>
        ModelCatalog.Models
            .FirstOrDefault(chatModel => chatModel.Provider == model.Provider && chatModel.ModelId == model.ModelId)
            ?.DisplayName
        ?? model.ModelId;
}
