using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;
using Xunit;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

public sealed class XlsxDateFormatsTests
{
    [Theory]
    [InlineData("dd.mm.yyyy", "yyyy-MM-dd")]
    [InlineData("d. mmmm yyyy", "yyyy-MM-dd")]
    [InlineData("mmm", "yyyy-MM-dd")]
    [InlineData("[$-414]dd.mm.yyyy;@", "yyyy-MM-dd")]
    [InlineData("dd.mm.yyyy hh:mm", "yyyy-MM-dd HH:mm")]
    [InlineData("hh:mm", "HH:mm")]
    [InlineData("h:mm AM/PM", "HH:mm")]
    [InlineData("mm:ss", "HH:mm:ss")]
    [InlineData("yyyy-mm-dd hh:mm:ss", "yyyy-MM-dd HH:mm:ss")]
    public void A_date_or_time_format_gets_its_iso_pattern(string formatCode, string expected)
    {
        var pattern = XlsxDateFormats.PatternOf(formatCode);

        Assert.Equal(expected, pattern);
    }

    [Theory]
    [InlineData("General")]
    [InlineData("0.00")]
    [InlineData("#,##0 \"kr\"")]
    [InlineData("0.00\" dager\"")]
    [InlineData("0\\d")]
    [InlineData("[Red]0.00")]
    [InlineData("0.00E+00")]
    [InlineData("@")]
    public void A_number_or_text_format_is_not_a_date(string formatCode)
    {
        var pattern = XlsxDateFormats.PatternOf(formatCode);

        Assert.Null(pattern);
    }

    // Elapsed time can pass 24 hours, which no clock time shows.
    [Theory]
    [InlineData("[h]:mm:ss")]
    [InlineData("[mm]:ss")]
    public void An_elapsed_time_format_is_not_a_date(string formatCode)
    {
        var pattern = XlsxDateFormats.PatternOf(formatCode);

        Assert.Null(pattern);
    }

    [Fact]
    public void Only_the_first_section_of_a_format_decides()
    {
        var pattern = XlsxDateFormats.PatternOf("0.00;\"dd\"yyyy");

        Assert.Null(pattern);
    }
}
