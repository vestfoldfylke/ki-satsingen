using kisatsingen.Data.Repositories;
using kisatsingen.Services;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Statistics;

// How many used the tool in the month, against the same span of the month
// before, and each unit's share of the use.
public partial class UsageBlock : ComponentBase
{
    // Company is null for the rows that span companies.
    private sealed record UnitRow(string? Company, string Name, UnitUsage Usage);

    private const double SmallestRoundedSharePercent = 0.5;

    private static readonly string SmallUnitsName = $"Enheter med under {UsageByUnit.MinimumGroupSize} brukere";

    [Parameter, EditorRequired]
    public required UsageStatisticsFilter Filter { get; set; }

    [Inject]
    public required UsageStatisticsRepository Repository { get; set; }

    private async Task<UsageOverview> LoadAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        var asOf = DateTimeOffset.UtcNow;
        var comparisonSpan = filter.ForSameSpanOfPreviousMonth(asOf);
        var spends = await Repository.GetSpendPerUserAndUnitAsync(filter, ct);
        var userDays = await Repository.ListUserDaysAsync(filter, ct);
        var comparisonUserDays = await Repository.ListUserDaysAsync(comparisonSpan, ct);

        return new UsageOverview(
            filter,
            asOf,
            UsageByUnit.Calculate(spends),
            UserActivity.Count(userDays),
            comparisonSpan,
            UserActivity.Count(comparisonUserDays));
    }

    private static IEnumerable<UnitRow> ListRows(UsageByUnit byUnit)
    {
        foreach (var department in byUnit.Departments)
        {
            var name = department.IsSmallDepartments ? SmallUnitsName : department.Department ?? "Uten Department";
            yield return new UnitRow(department.Company, name, department.Usage);
        }

        if (byUnit.SmallUnits is { } smallUnits)
        {
            yield return new UnitRow(Company: null, SmallUnitsName, smallUnits);
        }

        if (byUnit.UnknownUnit is { } unknownUnit)
        {
            yield return new UnitRow(Company: null, "Ukjent enhet", unknownUnit);
        }
    }

    private static string FormatMonth(UsageStatisticsFilter filter) =>
        DateTimeService.GetTimeZonedDateTimeOffsetString(filter.Start, "MMMM");

    // "November" for a whole month, "1.–7. november" for the first part of
    // one: capitalised, since it starts a line.
    private static string FormatSpan(UsageStatisticsFilter span)
    {
        var month = FormatMonth(span);
        if (span == UsageStatisticsFilter.ForMonthContaining(span.Start))
        {
            return string.Concat(month[..1].ToUpperInvariant(), month[1..]);
        }

        var lastDay = DateTimeService.GetTimeZonedDateTimeOffset(span.End.AddTicks(-1)).Day;
        return lastDay == 1 ? $"1. {month}" : $"1.–{lastDay}. {month}";
    }

    // "under 1 %" rather than "0 %" for a part that isn't zero.
    private static string FormatShare(long part, long whole)
    {
        var percent = (double)part * UsageQuotaStatus.FullPercent / whole;
        return part > 0 && percent < SmallestRoundedSharePercent ? "under 1 %" : $"{Math.Round(percent, MidpointRounding.AwayFromZero)} %";
    }
}
