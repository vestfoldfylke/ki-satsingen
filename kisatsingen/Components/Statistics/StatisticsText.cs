using System.Globalization;
using kisatsingen.Services;
using kisatsingen.Services.Usage;

namespace kisatsingen.Components.Statistics;

// The texts the statistics blocks share, so a month, a span, a share or a
// count reads the same in every block.
public static class StatisticsText
{
    private const double SmallestRoundedSharePercent = 0.5;

    public static string FormatMonth(UsageStatisticsFilter filter) =>
        DateTimeService.GetTimeZonedDateTimeOffsetString(filter.Start, "MMMM");

    // "November" for a whole month, "1.–7. november" for the first part of
    // one: capitalised, since it starts a line.
    public static string FormatSpan(UsageStatisticsFilter span)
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
    public static string FormatShare(long part, long whole)
    {
        var percent = (double)part * UsageQuotaStatus.FullPercent / whole;
        return part > 0 && percent < SmallestRoundedSharePercent ? "under 1 %" : $"{Math.Round(percent, MidpointRounding.AwayFromZero)} %";
    }

    // "15 277": large counts grouped as Norwegian writes them.
    public static string FormatCount(long count) => count.ToString("N0", CultureInfo.CurrentCulture);
}
