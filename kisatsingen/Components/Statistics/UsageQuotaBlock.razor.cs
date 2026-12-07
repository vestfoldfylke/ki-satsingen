using kisatsingen.Data.Repositories;
using kisatsingen.Services;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Statistics;

// How many users reached the limit in force, and how spend spread against it
// or against any other limit an admin tries. Trying a limit changes nothing
// for users.
public partial class UsageQuotaBlock : ComponentBase
{
    private static readonly int[] SelectableLimitPercents = [25, 50, 75, 100, 125, 150, 175, 200, 250, 300];

    [Parameter, EditorRequired]
    public required UsageStatisticsFilter Filter { get; set; }

    [Inject]
    public required UsageQuotaStatisticsRepository Repository { get; set; }

    [Inject]
    public required UsageQuotaOptions Options { get; set; }

    private int _selectedLimitPercent = UsageQuotaStatus.FullPercent;

    private long LimitInForce => Options.DefaultLimitQuotaUnits;

    private long LimitToShow => LimitInForce * _selectedLimitPercent / UsageQuotaStatus.FullPercent;

    private async Task<UsageQuotaDistribution> LoadAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        var spentAsOf = DateTimeOffset.UtcNow;
        var quotaUnitsPerUser = await Repository.GetQuotaUnitsPerUserAsync(filter, ct);

        return new UsageQuotaDistribution(filter, quotaUnitsPerUser, spentAsOf);
    }

    private static string FormatMonth(UsageQuotaDistribution distribution) =>
        DateTimeService.GetTimeZonedDateTimeOffsetString(distribution.Filter.Start, "MMMM yyyy");

    private static string FormatLimitChoice(int limitPercent) =>
        limitPercent == UsageQuotaStatus.FullPercent ? "Dagens grense (100 %)" : $"{limitPercent} %";

    private static string FormatLimit(int limitPercent) =>
        limitPercent == UsageQuotaStatus.FullPercent ? "dagens grense" : $"{limitPercent} % av dagens grense";

    private static string FormatBand(UsageQuotaBand band) => band switch
    {
        { ToPercent: null } => "Har nådd grensen",
        { FromPercent: 0 } => $"Under {band.ToPercent} %",
        _ => $"{band.FromPercent}–{band.ToPercent - 1} %",
    };
}
