using kisatsingen.Data.Repositories;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Statistics;

// How many used the tool in the month, against the same span of the month
// before, and each unit's share of the use.
public partial class UsageBlock : ComponentBase
{
    // Company is null for the rows that span companies.
    private sealed record UnitRow(string? Company, string Name, UnitUsage Usage);

    private static readonly string SmallUnitsName = $"Enheter med under {UsageByUnit.MinimumGroupSize} brukere";

    [Parameter, EditorRequired]
    public required UsageStatisticsFilter Filter { get; set; }

    [Inject]
    public required UsageStatisticsRepository Repository { get; set; }

    private async Task<UsageOverview> LoadAsync(UsageStatisticsFilter filter, CancellationToken ct)
    {
        var asOf = DateTimeOffset.UtcNow;
        var comparisonSpan = filter.ForSameSpanOfPreviousMonth(asOf);
        var spends = await Repository.ListSpendPerUserAndUnitAsync(filter, ct);
        var userDays = await Repository.ListUserDaysAsync(filter, ct);
        var comparisonUserDays = await Repository.ListUserDaysAsync(comparisonSpan, ct);

        return new UsageOverview(
            Filter: filter,
            AsOf: asOf,
            ByUnit: UsageByUnit.Calculate(spends),
            Activity: UserActivity.Count(userDays),
            ComparisonSpan: comparisonSpan,
            ComparisonActivity: UserActivity.Count(comparisonUserDays));
    }

    private static IReadOnlyList<UnitRow> ListRows(UsageByUnit byUnit)
    {
        List<UnitRow> rows =
        [
            .. byUnit.Departments.Select(department => new UnitRow(
                department.Company,
                department.IsSmallDepartments ? SmallUnitsName : department.Department ?? "Uten Department",
                department.Usage)),
        ];

        if (byUnit.SmallUnits is { } smallUnits)
        {
            rows.Add(new UnitRow(Company: null, SmallUnitsName, smallUnits));
        }

        if (byUnit.UnknownUnit is { } unknownUnit)
        {
            rows.Add(new UnitRow(Company: null, "Ukjent enhet", unknownUnit));
        }

        return rows;
    }
}
