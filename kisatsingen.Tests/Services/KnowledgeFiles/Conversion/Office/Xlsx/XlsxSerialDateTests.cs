using System.Globalization;
using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;
using Xunit;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

public sealed class XlsxSerialDateTests
{
    [Theory]
    [InlineData(1, "1900-01-01 00:00:00")]
    [InlineData(59, "1900-02-28 00:00:00")]
    [InlineData(61, "1900-03-01 00:00:00")]
    [InlineData(46356.25, "2026-11-30 06:00:00")]
    [InlineData(2958465, "9999-12-31 00:00:00")]
    public void A_serial_in_the_1900_date_system_is_the_date_excel_shows(double serial, string expected)
    {
        var date = XlsxSerialDate.ToDateTime(serial, isDate1904: false);

        Assert.Equal(DateTime.Parse(expected, CultureInfo.InvariantCulture), date);
    }

    [Theory]
    [InlineData(0, "1904-01-01 00:00:00")]
    [InlineData(44894, "2026-11-30 00:00:00")]
    public void A_serial_in_the_1904_date_system_counts_from_1904(double serial, string expected)
    {
        var date = XlsxSerialDate.ToDateTime(serial, isDate1904: true);

        Assert.Equal(DateTime.Parse(expected, CultureInfo.InvariantCulture), date);
    }

    // 0.0000057 days is just under half a second, so 12:00 minus it rounds
    // back to 12:00:00.
    [Fact]
    public void A_time_is_rounded_to_the_second()
    {
        var date = XlsxSerialDate.ToDateTime(0.5 - 0.0000057, isDate1904: false);

        Assert.Equal(new TimeSpan(12, 0, 0), date?.TimeOfDay);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(-1)]
    [InlineData(2958466)]
    [InlineData(double.NaN)]
    public void A_serial_no_date_has_gives_no_date(double serial)
    {
        var date = XlsxSerialDate.ToDateTime(serial, isDate1904: false);

        Assert.Null(date);
    }

    [Fact]
    public void A_time_on_the_last_day_that_rounds_up_to_midnight_gives_no_date()
    {
        var date = XlsxSerialDate.ToDateTime(2958465.999999, isDate1904: false);

        Assert.Null(date);
    }

    [Fact]
    public void A_time_on_the_last_day_that_rounds_up_to_midnight_in_the_1904_date_system_gives_no_date()
    {
        var date = XlsxSerialDate.ToDateTime(2957003.999999, isDate1904: true);

        Assert.Null(date);
    }

    [Theory]
    [InlineData(0, false, true)]
    [InlineData(0.75, false, true)]
    [InlineData(1, false, false)]
    [InlineData(0.75, true, false)]
    public void Only_a_serial_below_1_in_the_1900_date_system_is_only_a_time(double serial, bool isDate1904, bool expected)
    {
        var isTimeOnly = XlsxSerialDate.IsTimeOnly(serial, isDate1904);

        Assert.Equal(expected, isTimeOnly);
    }

    [Fact]
    public void A_serial_past_year_9999_in_the_1904_date_system_gives_no_date()
    {
        var date = XlsxSerialDate.ToDateTime(2957004, isDate1904: true);

        Assert.Null(date);
    }
}
