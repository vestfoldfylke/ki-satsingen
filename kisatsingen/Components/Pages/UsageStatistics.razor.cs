using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Pages;

public partial class UsageStatistics : ComponentBase
{
    private UsageStatisticsFilter Filter { get; set; } = UsageStatisticsFilter.ForMonthContaining(DateTimeOffset.UtcNow);
}
