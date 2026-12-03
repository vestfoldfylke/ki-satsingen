using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.ConvertXlsx;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.TestXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Each test puts the cell under a header, so the cell is the table's only data row.
public sealed class XlsxCellValuesTests
{
    private const string Header = "Verdi";

    private static string DataRowOf(string markdown) => markdown.Split('\n')[^1];

    private static string ConvertCell(string cell, string? sharedStrings = null, string? styles = null, bool isDate1904 = false)
    {
        var xlsx = WithParts([new TestSheet("Ark1", TextRow(1, Header) + Row(2, cell))], sharedStrings, styles, isDate1904);
        return DataRowOf(ToMarkdown(xlsx));
    }

    [Fact]
    public void A_shared_string_cell_shows_its_string()
    {
        var row = ConvertCell(SharedStringCell("A2", 1), sharedStrings: "<si><t>første</t></si><si><t>Blåbær på Ås</t></si>");

        Assert.Equal("| Blåbær på Ås |", row);
    }

    [Fact]
    public void A_rich_text_string_shows_its_runs_together_without_phonetic_guides()
    {
        var row = ConvertCell(
            SharedStringCell("A2", 0),
            sharedStrings: "<si><r><t xml:space=\"preserve\">Delt </t></r><r><rPr><sz val=\"14\"/></rPr><t>tekst</t></r><rPh sb=\"0\" eb=\"1\"><t>uttale</t></rPh></si>");

        Assert.Equal("| Delt tekst |", row);
    }

    [Fact]
    public void A_shared_string_index_outside_the_table_leaves_the_cell_empty()
    {
        var xlsx = WithParts([new TestSheet("Ark1", TextRow(1, Header) + Row(2, SharedStringCell("A2", 5)))], sharedStrings: "<si><t>a</t></si>");

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\nVerdi", markdown);
    }

    [Theory]
    [InlineData("1", "SANN")]
    [InlineData("0", "USANN")]
    public void A_boolean_cell_shows_as_norwegian_excel_shows_it(string stored, string expected)
    {
        var row = ConvertCell(TypedCell("A2", "b", stored));

        Assert.Equal($"| {expected} |", row);
    }

    [Fact]
    public void An_error_cell_shows_its_error()
    {
        var row = ConvertCell(TypedCell("A2", "e", "#DIV/0!"));

        Assert.Equal("| #DIV/0! |", row);
    }

    [Fact]
    public void A_formula_cell_shows_its_cached_result()
    {
        var row = ConvertCell("<c r=\"A2\" t=\"str\"><f>CONCAT(\"a\";\"b\")</f><v>ab</v></c>");

        Assert.Equal("| ab |", row);
    }

    [Theory]
    [InlineData("1234.5")]
    [InlineData("-0.25")]
    [InlineData("1.5E-7")]
    public void A_number_shows_as_stored(string stored)
    {
        var row = ConvertCell(NumberCell("A2", stored));

        Assert.Equal($"| {stored} |", row);
    }

    [Theory]
    [InlineData("0.30000000000000004", "0.3")]
    [InlineData("1234.5600000000001", "1234.56")]
    public void A_number_with_more_digits_than_excel_shows_is_rounded_to_15_significant_digits(string stored, string expected)
    {
        var row = ConvertCell(NumberCell("A2", stored));

        Assert.Equal($"| {expected} |", row);
    }

    [Fact]
    public void A_number_with_a_number_format_that_is_not_a_date_shows_as_stored()
    {
        var row = ConvertCell(NumberCell("A2", "45991", style: 1), styles: NumberFormat(164, "#,##0.00 &quot;kr&quot;") + CellStyles(0, 164));

        Assert.Equal("| 45991 |", row);
    }

    [Fact]
    public void A_number_with_a_built_in_date_format_shows_as_an_iso_date()
    {
        var row = ConvertCell(NumberCell("A2", "46356", style: 1), styles: CellStyles(0, 14));

        Assert.Equal("| 2026-11-30 |", row);
    }

    [Theory]
    [InlineData("dd.mm.yyyy", "46356.5", "2026-11-30")]
    [InlineData("dd.mm.yyyy hh:mm", "46356.5", "2026-11-30 12:00")]
    [InlineData("hh:mm:ss", "0.75", "18:00:00")]
    public void A_number_with_a_custom_date_or_time_format_shows_in_iso_form(string formatCode, string stored, string expected)
    {
        var row = ConvertCell(NumberCell("A2", stored, style: 1), styles: NumberFormat(164, formatCode) + CellStyles(0, 164));

        Assert.Equal($"| {expected} |", row);
    }

    [Fact]
    public void A_time_only_value_with_a_date_and_time_format_shows_only_its_time()
    {
        var row = ConvertCell(NumberCell("A2", "0.5", style: 1), styles: NumberFormat(164, "dd.mm.yyyy hh:mm") + CellStyles(0, 164));

        Assert.Equal("| 12:00 |", row);
    }

    [Fact]
    public void A_time_only_value_with_a_date_format_shows_the_number()
    {
        var row = ConvertCell(NumberCell("A2", "0.5", style: 1), styles: CellStyles(0, 14));

        Assert.Equal("| 0.5 |", row);
    }

    [Fact]
    public void A_date_in_a_workbook_using_the_1904_date_system_counts_from_1904()
    {
        var row = ConvertCell(NumberCell("A2", "44894", style: 1), styles: CellStyles(0, 14), isDate1904: true);

        Assert.Equal("| 2026-11-30 |", row);
    }

    [Fact]
    public void A_date_style_on_a_number_no_date_has_shows_the_number()
    {
        var row = ConvertCell(NumberCell("A2", "-1", style: 1), styles: CellStyles(0, 14));

        Assert.Equal("| -1 |", row);
    }
}
