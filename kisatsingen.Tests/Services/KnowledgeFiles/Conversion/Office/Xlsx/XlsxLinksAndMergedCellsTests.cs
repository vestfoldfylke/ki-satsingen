using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.ConvertXlsx;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.TestXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

public sealed class XlsxLinksAndMergedCellsTests
{
    private static string LinkedRow(params TestHyperlink[] hyperlinks)
    {
        var xlsx = WithSheets(new TestSheet("Ark1", TextRow(1, "Side", "Adresse") + TextRow(2, "VG", "Forsiden"), Hyperlinks: hyperlinks));
        return ToMarkdown(xlsx).Split('\n')[^1];
    }

    [Fact]
    public void A_cell_with_a_hyperlink_becomes_a_link_with_its_text()
    {
        var row = LinkedRow(new TestHyperlink("B2", Url: "https://www.vg.no/"));

        Assert.Equal("| VG | [Forsiden](https://www.vg.no/) |", row);
    }

    [Fact]
    public void A_hyperlink_over_a_range_links_each_cell_in_it()
    {
        var row = LinkedRow(new TestHyperlink("A2:B2", Url: "https://www.vg.no/"));

        Assert.Equal("| [VG](https://www.vg.no/) | [Forsiden](https://www.vg.no/) |", row);
    }

    [Fact]
    public void A_hyperlink_keeps_the_fragment_excel_stores_apart_from_its_address()
    {
        var row = LinkedRow(new TestHyperlink("B2", Url: "https://lovdata.no/lov/2005-06-17-62", Location: "KAPITTEL_3"));

        Assert.Equal("| VG | [Forsiden](https://lovdata.no/lov/2005-06-17-62#KAPITTEL_3) |", row);
    }

    [Fact]
    public void A_hyperlink_to_a_place_in_the_workbook_leaves_the_text_plain()
    {
        var row = LinkedRow(new TestHyperlink("B2", Location: "Ark2!A1"));

        Assert.Equal("| VG | Forsiden |", row);
    }

    [Fact]
    public void An_address_with_spaces_and_parentheses_is_escaped_so_the_link_holds()
    {
        var row = LinkedRow(new TestHyperlink("B2", Url: "https://example.com/a b(1)"));

        Assert.Equal("| VG | [Forsiden](https://example.com/a%20b%281%29) |", row);
    }

    [Fact]
    public void A_formatted_cell_keeps_its_formatting_inside_the_link()
    {
        var cell = "<c r=\"A2\" s=\"1\" t=\"inlineStr\"><is><t>Forsiden</t></is></c>";
        var xlsx = WithParts(
            [new TestSheet("Ark1", TextRow(1, "Side") + Row(2, cell), Hyperlinks: [new TestHyperlink("A2", Url: "https://www.vg.no/")])],
            styles: FontStyles("", "<b/>"));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith("| [**Forsiden**](https://www.vg.no/) |", markdown);
    }

    [Fact]
    public void A_cell_merged_across_columns_spans_them_in_the_table()
    {
        var rows = TextRow(1, "Navn", "2025", "2026") + Row(2, TextCell("A2", "Sammenslått"), TextCell("C2", "x"));
        var xlsx = WithSheets(new TestSheet("Ark1", rows, MergedRanges: ["A2:B2"]));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n| Navn | 2025 | 2026 |\n| --- | --- | --- |\n| Sammenslått |  | x |", markdown);
    }

    // Without the merge, column B would be empty and split the table in two.
    [Fact]
    public void A_merged_cell_keeps_together_the_cells_on_either_side_of_the_columns_it_spans()
    {
        var rows = TextRow(1, "Tittel over to kolonner") + Row(2, TextCell("A2", "a"), TextCell("C2", "c"));
        var xlsx = WithSheets(new TestSheet("Ark1", rows, MergedRanges: ["A1:C1"]));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n| Tittel over to kolonner |  |  |\n| --- | --- | --- |\n| a |  | c |", markdown);
    }

    // openpyxl and Google Sheets exports can keep a value in a merged range's
    // other cells; Excel hides it.
    [Fact]
    public void A_value_hidden_inside_a_merged_range_is_left_out()
    {
        var rows = Row(1, TextCell("A1", "Tittel"), TextCell("B1", "skjult"), TextCell("D1", "d")) + TextRow(2, "a", "b", "c", "d");
        var xlsx = WithSheets(new TestSheet("Ark1", rows, MergedRanges: ["A1:C1"]));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n| Tittel |  |  | d |\n| --- | --- | --- | --- |\n| a | b | c | d |", markdown);
    }

    [Fact]
    public void A_value_hidden_in_a_lower_row_of_a_merged_range_is_left_out()
    {
        var rows = TextRow(1, "Gruppe", "Navn") + TextRow(2, "Felles", "a") + TextRow(3, "skjult", "b");
        var xlsx = WithSheets(new TestSheet("Ark1", rows, MergedRanges: ["A2:A3"]));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith("| Felles | a |\n|  | b |", markdown);
    }

    // Markdown can't merge rows; the text stays in the range's first row.
    [Fact]
    public void A_cell_merged_down_rows_stays_in_its_first_row()
    {
        var rows = TextRow(1, "Gruppe", "Navn") + TextRow(2, "Felles", "a") + Row(3, TextCell("B3", "b"));
        var xlsx = WithSheets(new TestSheet("Ark1", rows, MergedRanges: ["A2:A3"]));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith("| Felles | a |\n|  | b |", markdown);
    }

    [Fact]
    public void A_merge_reaching_past_an_excel_table_spans_only_to_its_edge()
    {
        var xlsx = WithSheets(new TestSheet("Ark1", TextRow(1, "a", "b") + TextRow(2, "langt"), Tables: [new TestTable("Tabell1", "A1:B2")], MergedRanges: ["A2:D2"]));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n### Tabell1\n\n| a | b |\n| --- | --- |\n| langt |  |", markdown);
    }
}
