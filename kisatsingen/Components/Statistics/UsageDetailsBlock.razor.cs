using kisatsingen.Data.Repositories;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;
using static kisatsingen.Components.Statistics.StatisticsText;

namespace kisatsingen.Components.Statistics;

// Each provider's tokens and web searches in the month, for checking against
// the providers' own figures.
public partial class UsageDetailsBlock : ComponentBase
{
    // Estimated is null on the rows that are never estimated.
    private sealed record DetailRow(string Label, long Total, long? Estimated, string? Share);

    [Parameter, EditorRequired]
    public required UsageStatisticsFilter Filter { get; set; }

    [Inject]
    public required UsageStatisticsRepository Repository { get; set; }

    private async Task<UsageDetailsOverview> LoadAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        var tokens = await Repository.ListTokensPerProviderAndKindAsync(filter, ct);

        return new UsageDetailsOverview(filter, ProviderUsageDetails.ListPerProvider(tokens));
    }

    private static IReadOnlyList<DetailRow> ListRows(ProviderUsageDetails provider)
    {
        List<DetailRow> rows = [];

        if (provider.Input.Total > 0)
        {
            var share = FormatShareOfReported(provider.Input.Cached, provider.Input.Reported, "fra cache");
            rows.Add(new DetailRow("Inndata-tokens", provider.Input.Total, provider.Input.Estimated, share));
        }

        if (provider.Output.Total > 0)
        {
            var share = FormatShareOfReported(provider.Output.Reasoning, provider.Output.Reported, "resonnering");
            rows.Add(new DetailRow("Utdata-tokens", provider.Output.Total, provider.Output.Estimated, share));
        }

        if (provider.ConversionTokens > 0)
        {
            rows.Add(new DetailRow("Konverteringstokens", provider.ConversionTokens, Estimated: null, Share: null));
        }

        if (provider.WebSearchCount > 0)
        {
            rows.Add(new DetailRow("Nettsøk", provider.WebSearchCount, Estimated: null, Share: null));
        }

        return rows;
    }

    // Null when the provider did not report the part, rather than "0 %".
    private static string? FormatShareOfReported(long? part, long reported, string partLabel) =>
        part is { } reportedPart && reported > 0 ? $"{FormatShare(reportedPart, reported)} {partLabel}" : null;
}
