namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Excel stores a date as days since an epoch, the time as the fraction of a
// day. Workbooks use the 1900 date system unless they say date1904.
internal static class XlsxSerialDate
{
    private const double SecondsPerDay = 86_400;

    // Serial 60 is 29 February 1900, which never was: Excel kept Lotus 1-2-3's
    // leap year bug, so from serial 61 on, the serial is one higher than the
    // days since 1899-12-31.
    private const double FictionalLeapDaySerial = 60;

    // The first serial past 9999-12-31, the last day DateTime holds.
    private const double EndSerial1900 = 2_958_466;
    private const double EndSerial1904 = 2_957_004;

    // Serial 1 is 1 January 1900.
    private static readonly DateTime Epoch1900 = new(1899, 12, 31);
    private static readonly DateTime Epoch1900AfterLeapDay = new(1899, 12, 30);

    // Serial 0 is 1 January 1904.
    private static readonly DateTime Epoch1904 = new(1904, 1, 1);

    // Rounded to the second, as Excel shows it. Null for a serial no date
    // has: below zero, past year 9999, or the 1900 system's fictional leap day.
    // A time-only serial (IsTimeOnly) gives its time on 1899-12-31.
    public static DateTime? ToDateTime(double serial, bool isDate1904)
    {
        var endSerial = isDate1904 ? EndSerial1904 : EndSerial1900;
        if (!double.IsFinite(serial) || serial < 0 || serial >= endSerial)
        {
            return null;
        }

        var days = Math.Floor(serial);
        if (!isDate1904 && days == FictionalLeapDaySerial)
        {
            return null;
        }

        var epoch = isDate1904
            ? Epoch1904
            : days < FictionalLeapDaySerial ? Epoch1900 : Epoch1900AfterLeapDay;
        var date = epoch.AddDays(days);
        var seconds = Math.Round((serial - days) * SecondsPerDay);

        // The last day's final second can round up to midnight of year 10000.
        return seconds > (DateTime.MaxValue - date).TotalSeconds
            ? null
            : date.AddSeconds(seconds);
    }

    // The 1900 system's day 0 is 1900-01-00, which Excel shows but no
    // calendar has, so a serial below 1 is only a time. The 1904 system's day 0
    // is 1 January 1904.
    public static bool IsTimeOnly(double serial, bool isDate1904) => !isDate1904 && serial is >= 0 and < 1;
}
