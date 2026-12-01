using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.ConvertXlsx;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.TestXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

public sealed class XlsxSheetsTests
{
    [Fact]
    public void A_sheet_becomes_a_heading_with_its_name_and_a_table_headed_by_its_first_row()
    {
        var xlsx = WithSheets(new TestSheet("Budsjett", TextRow(1, "Post", "2027") + TextRow(2, "Lønn", "1300")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Budsjett\n\n| Post | 2027 |\n| --- | --- |\n| Lønn | 1300 |", markdown);
    }

    [Fact]
    public void Sheets_are_written_in_the_workbook_s_order_separated_by_a_blank_line()
    {
        var xlsx = WithSheets(new TestSheet("Først", TextRow(1, "a", "b")), new TestSheet("Sist", TextRow(1, "c", "d")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Først\n\n| a | b |\n| --- | --- |\n\n## Sist\n\n| c | d |\n| --- | --- |", markdown);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("veryHidden")]
    public void A_hidden_sheet_is_left_out(string state)
    {
        var xlsx = WithSheets(new TestSheet("Synlig", TextRow(1, "a")), new TestSheet("Oppslag", TextRow(1, "hemmelig"), state));

        var markdown = ToMarkdown(xlsx);

        Assert.DoesNotContain("hemmelig", markdown);
    }

    [Fact]
    public void A_sheet_without_text_is_left_out()
    {
        var xlsx = WithSheets(new TestSheet("Tomt", Row(1, TextCell("A1", "  "))), new TestSheet("Data", TextRow(1, "a")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Data\n\na", markdown);
    }

    [Fact]
    public void A_workbook_without_text_converts_to_nothing()
    {
        var xlsx = WithSheetData("");

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("", markdown);
    }

    [Fact]
    public void Cells_keep_their_columns_when_cells_between_them_are_missing()
    {
        var xlsx = WithSheetData(TextRow(1, "A", "B", "C") + Row(2, TextCell("A2", "første"), TextCell("C2", "tredje")));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith("| første |  | tredje |", markdown);
    }

    [Fact]
    public void A_table_starts_at_the_leftmost_column_with_text()
    {
        var xlsx = WithSheetData(Row(3, TextCell("C3", "Navn"), TextCell("D3", "Alder")) + Row(4, TextCell("C4", "Kari"), TextCell("D4", "40")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n| Navn | Alder |\n| --- | --- |\n| Kari | 40 |", markdown);
    }

    [Fact]
    public void Rows_are_written_in_row_order_whatever_order_the_file_has_them_in()
    {
        var xlsx = WithSheetData(TextRow(2, "andre") + TextRow(1, "første"));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n| første |\n| --- |\n| andre |", markdown);
    }

    // References are optional in SpreadsheetML, and some tools leave them out.
    [Fact]
    public void Cells_and_rows_without_references_follow_the_ones_before_them()
    {
        static string UnreferencedCell(string text) => $"<c t=\"inlineStr\"><is><t>{text}</t></is></c>";
        var xlsx = WithSheetData(
            $"<row>{UnreferencedCell("a")}{UnreferencedCell("b")}</row>" +
            $"<row>{TextCell("B2", "c")}{UnreferencedCell("d")}</row>");

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n| a | b |  |\n| --- | --- | --- |\n|  | c | d |", markdown);
    }

    [Fact]
    public void Tables_separated_by_an_empty_row_are_written_as_separate_tables()
    {
        var xlsx = WithSheetData(TextRow(1, "Utgift", "2026") + TextRow(2, "Lønn", "10") + TextRow(4, "Inngift", "2026") + TextRow(5, "Skatt", "20"));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal(
            "## Ark1\n\n| Utgift | 2026 |\n| --- | --- |\n| Lønn | 10 |\n\n| Inngift | 2026 |\n| --- | --- |\n| Skatt | 20 |",
            markdown);
    }

    // Side by side, their rows would otherwise interleave in one table.
    [Fact]
    public void Tables_separated_by_an_empty_column_are_written_as_separate_tables_left_one_first()
    {
        var xlsx = WithSheetData(
            Row(1, TextCell("A1", "Utgift"), TextCell("B1", "2026"), TextCell("D1", "Kluter"), TextCell("E1", "2026")) +
            Row(2, TextCell("A2", "Lønn"), TextCell("B2", "10"), TextCell("D2", "Neseklut"), TextCell("E2", "6")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal(
            "## Ark1\n\n| Utgift | 2026 |\n| --- | --- |\n| Lønn | 10 |\n\n| Kluter | 2026 |\n| --- | --- |\n| Neseklut | 6 |",
            markdown);
    }

    [Fact]
    public void Tables_are_written_top_to_bottom_by_their_first_row()
    {
        var xlsx = WithSheetData(
            Row(2, TextCell("D2", "høyre"), TextCell("E2", "x")) +
            Row(3, TextCell("A3", "venstre"), TextCell("B3", "y")));

        var markdown = ToMarkdown(xlsx);

        Assert.True(markdown.IndexOf("høyre", StringComparison.Ordinal) < markdown.IndexOf("venstre", StringComparison.Ordinal));
    }

    [Fact]
    public void A_lone_cell_such_as_a_title_is_written_as_a_paragraph()
    {
        var xlsx = WithSheetData(TextRow(1, "Budsjett 2027") + TextRow(3, "Post", "Beløp"));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\nBudsjett 2027\n\n| Post | Beløp |\n| --- | --- |", markdown);
    }

    [Fact]
    public void A_line_break_in_a_lone_cell_stays_a_line_break()
    {
        var xlsx = WithSheetData(TextRow(1, "Adresse:\nStorgata 1\n3126 Tønsberg"));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\nAdresse:  \nStorgata 1  \n3126 Tønsberg", markdown);
    }

    [Fact]
    public void A_lone_cell_that_looks_like_a_markdown_block_stays_text()
    {
        var xlsx = WithSheetData(TextRow(1, "# ikke overskrift\n- ikke liste"));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n\\# ikke overskrift  \n\\- ikke liste", markdown);
    }

    [Fact]
    public void An_excel_table_is_written_under_a_heading_with_its_name()
    {
        var xlsx = WithSheets(new TestSheet("Ark1", TextRow(1, "Post", "Beløp") + TextRow(2, "Lønn", "10"), Tables: [new TestTable("Utgifter", "A1:B2")]));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n### Utgifter\n\n| Post | Beløp |\n| --- | --- |\n| Lønn | 10 |", markdown);
    }

    // A note typed right under a table touches it, but isn't part of it.
    [Fact]
    public void Cells_next_to_an_excel_table_are_not_part_of_it()
    {
        var xlsx = WithSheets(new TestSheet("Ark1", TextRow(1, "Post", "Beløp") + TextRow(2, "Lønn", "10") + TextRow(3, "Merknad"), Tables: [new TestTable("Utgifter", "A1:B2")]));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n### Utgifter\n\n| Post | Beløp |\n| --- | --- |\n| Lønn | 10 |\n\nMerknad", markdown);
    }

    [Fact]
    public void An_excel_table_keeps_its_empty_first_column()
    {
        var xlsx = WithSheets(new TestSheet("Ark1", Row(1, TextCell("B1", "Beløp")) + Row(2, TextCell("B2", "10")), Tables: [new TestTable("Utgifter", "A1:B2")]));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith("|  | Beløp |\n| --- | --- |\n|  | 10 |", markdown);
    }

    [Fact]
    public void Cell_text_that_looks_like_markdown_stays_text()
    {
        var xlsx = WithSheetData(TextRow(1, "*viktig*", "a|b"));

        var markdown = ToMarkdown(xlsx);

        Assert.Contains(@"| \*viktig\* | a\|b |", markdown);
    }

    [Fact]
    public void A_line_break_in_a_table_cell_stays_in_its_row()
    {
        var xlsx = WithSheetData(TextRow(1, "første\nandre", "x"));

        var markdown = ToMarkdown(xlsx);

        Assert.Contains("| første<br>andre | x |", markdown);
    }

    [Fact]
    public void A_sheet_name_that_looks_like_markdown_stays_text()
    {
        var xlsx = WithSheets(new TestSheet("Ark *2* #", TextRow(1, "a")));

        var markdown = ToMarkdown(xlsx);

        Assert.StartsWith(@"## Ark \*2\* \#", markdown);
    }

    [Fact]
    public void A_cell_given_twice_keeps_the_last_and_counts_as_lost_text()
    {
        var xlsx = WithSheetData(Row(1, TextCell("A1", "borte"), TextCell("A1", "beholdt")));

        var result = Convert(xlsx);

        Assert.Equal(("## Ark1\n\nbeholdt", true), (result.Markdown, result.WrittenTextCharacters < result.SourceTextCharacters));
    }

    [Fact]
    public void Digits_excel_hides_in_a_number_do_not_count_as_lost_text()
    {
        var xlsx = WithSheetData(Row(1, NumberCell("A1", "1234.5600000000001")));

        var result = Convert(xlsx);

        Assert.Equal((7, 7), (result.SourceTextCharacters, result.WrittenTextCharacters));
    }
}
