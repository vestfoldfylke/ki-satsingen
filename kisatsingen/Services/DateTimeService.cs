using System.Globalization;

namespace kisatsingen.Services;

public static class DateTimeService
{
    public const string OsloTimeZoneId = "Europe/Oslo";

    public static readonly TimeZoneInfo Oslo = TimeZoneInfo.FindSystemTimeZoneById(OsloTimeZoneId);

    public static string GetTimeZonedDateTimeOffsetString(DateTimeOffset dateTimeOffset, string dateTimeFormat = "dd.MM.yyyy HH:mm:ss") =>
        TimeZoneInfo.ConvertTime(dateTimeOffset, Oslo).ToString(dateTimeFormat, CultureInfo.CurrentCulture);

    public static DateTimeOffset GetTimeZonedDateTimeOffset(DateTimeOffset dateTimeOffset) =>
        TimeZoneInfo.ConvertTime(dateTimeOffset, Oslo);
}
