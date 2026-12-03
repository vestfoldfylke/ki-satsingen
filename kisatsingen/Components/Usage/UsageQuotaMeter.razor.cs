using kisatsingen.Services;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Usage;

public partial class UsageQuotaMeter : ComponentBase
{
    [Parameter, EditorRequired]
    public required UsageQuotaStatus Status { get; init; }

    private static string FormatDate(DateTimeOffset time) =>
        DateTimeService.GetTimeZonedDateTimeOffsetString(time, "d. MMMM");
}
