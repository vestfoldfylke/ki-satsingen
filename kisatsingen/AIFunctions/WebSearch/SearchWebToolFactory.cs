using Microsoft.Extensions.AI;

namespace kisatsingen.AIFunctions.WebSearch;

// A turn's web search: the search_web tool for that turn, the quota that limits
// it and records what it spends, and the model it searches with, which prices
// that spend.
internal sealed record TurnWebSearch(AITool Tool, WebSearchQuota Quota, WebSearchModel Model);

// Gives each turn its own search tool, so each turn's spend is kept apart.
public sealed class SearchWebToolFactory
{
    public static readonly IReadOnlySet<string> ToolNames = new HashSet<string> { SearchWebTool.Name };

    private readonly WebSearchModel? _model;
    private readonly ILogger<SearchWebToolFactory> _logger;

    internal SearchWebToolFactory(WebSearchModel? model, ILogger<SearchWebToolFactory> logger)
    {
        _model = model;
        _logger = logger;
    }

    internal bool IsAvailable => _model is not null;

    // Null when the turn isn't offered search, or there is no search model:
    // the turn goes on without search.
    internal TurnWebSearch? StartTurn(WebSearchAccess access)
    {
        if (_model is null || access is WebSearchAccess.NotOffered)
        {
            return null;
        }

        var quota = new WebSearchQuota();
        return new TurnWebSearch(SearchWebTool.Create(_model, quota, isWebSearchAllowed: access is WebSearchAccess.Allowed, logger: _logger), quota, _model);
    }
}
