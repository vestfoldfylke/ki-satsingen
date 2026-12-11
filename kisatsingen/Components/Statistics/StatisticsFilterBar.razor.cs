using System.Globalization;
using kisatsingen.Services;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Statistics;

public partial class StatisticsFilterBar : ComponentBase
{
    private const int SelectableMonthCount = 12;

    [Parameter, EditorRequired]
    public required UsageStatisticsFilter Current { get; set; }

    [Parameter]
    public EventCallback<UsageStatisticsFilter> CurrentChanged { get; set; }

    // Newest first.
    private readonly List<UsageStatisticsFilter> _months = ListSelectableMonths();

    private int SelectedMonthIndex => _months.IndexOf(Current);

    private Task SelectMonthAsync(int index) => CurrentChanged.InvokeAsync(_months[index]);

    private static List<UsageStatisticsFilter> ListSelectableMonths()
    {
        List<UsageStatisticsFilter> months = [UsageStatisticsFilter.ForMonthContaining(DateTimeOffset.UtcNow)];
        while (months.Count < SelectableMonthCount)
        {
            months.Add(months[^1].ForPreviousMonth());
        }

        return months;
    }

    // "Desember 2026": the month stands alone, as in a menu.
    private static string FormatMonth(UsageStatisticsFilter month) =>
        CultureInfo.CurrentCulture.TextInfo.ToTitleCase(DateTimeService.GetTimeZonedDateTimeOffsetString(month.Start, "MMMM yyyy"));
}
