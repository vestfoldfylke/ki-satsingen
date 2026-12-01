using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;
using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.ConvertXlsx;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.TestXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

public sealed class XlsxDropdownsTests
{
    private static readonly string ChoiceRows = TextRow(1, "Valgt moped", "Suzuki TSX");

    [Fact]
    public void A_cell_with_a_dropdown_references_a_footnote_with_its_options()
    {
        var xlsx = WithSheets(new TestSheet("Ark1", ChoiceRows, DataValidationsXml: ListValidation("B1", "\"Suzuki TSX,Aprilia,Scooter\"")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal(
            "## Ark1\n\n| Valgt moped | Suzuki TSX[^valg1] |\n| --- | --- |\n\n[^valg1]: Valg i nedtrekkslisten: \"Suzuki TSX\", \"Aprilia\", \"Scooter\"",
            markdown);
    }

    // As Excel writes it: a dropdown with options on another sheet is in extLst.
    [Fact]
    public void Options_on_a_hidden_sheet_are_written_without_writing_the_sheet()
    {
        var xlsx = WithSheets(
            new TestSheet("Ark1", ChoiceRows, ExtensionsXml: ListValidationExtension("B1", "'Valg'!$A$1:$A$3")),
            new TestSheet("Valg", TextRow(1, "Suzuki TSX") + TextRow(2, "Aprilia") + TextRow(3, "Scooter"), "hidden"));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal(
            "## Ark1\n\n| Valgt moped | Suzuki TSX[^valg1] |\n| --- | --- |\n\n[^valg1]: Valg i nedtrekkslisten: \"Suzuki TSX\", \"Aprilia\", \"Scooter\"",
            markdown);
    }

    [Fact]
    public void Options_from_a_range_on_the_same_sheet_skip_its_empty_cells()
    {
        var rows = ChoiceRows + TextRow(3, "Aprilia") + TextRow(5, "Scooter");
        var xlsx = WithSheets(new TestSheet("Ark1", rows, DataValidationsXml: ListValidation("B1", "$A$3:$A$6")));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith("[^valg1]: Valg i nedtrekkslisten: \"Aprilia\", \"Scooter\"", markdown);
    }

    [Fact]
    public void Options_from_a_defined_name_are_read_from_its_range()
    {
        var xlsx = WithParts(
            [
                new TestSheet("Ark1", ChoiceRows, DataValidationsXml: ListValidation("B1", "Mopeder")),
                new TestSheet("Valg", TextRow(1, "Aprilia") + TextRow(2, "Scooter"), "hidden")
            ],
            definedNames: "<definedName name=\"Mopeder\">Valg!$A$1:$A$2</definedName>");

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith("[^valg1]: Valg i nedtrekkslisten: \"Aprilia\", \"Scooter\"", markdown);
    }

    [Fact]
    public void A_dropdown_on_a_range_of_cells_is_one_footnote_referenced_from_each_cell()
    {
        var rows = TextRow(1, "Oppgave", "Status") + TextRow(2, "Kjøpe", "Ferdig") + TextRow(3, "Selge", "Pågår");
        var xlsx = WithSheets(new TestSheet("Ark1", rows, DataValidationsXml: ListValidation("B2:B100", "\"Pågår,Ferdig\"")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal(
            "## Ark1\n\n| Oppgave | Status |\n| --- | --- |\n| Kjøpe | Ferdig[^valg1] |\n| Selge | Pågår[^valg1] |\n\n[^valg1]: Valg i nedtrekkslisten: \"Pågår\", \"Ferdig\"",
            markdown);
    }

    // A footnote label must be unique in the whole Markdown.
    [Fact]
    public void Footnotes_are_numbered_across_the_workbook_and_written_after_their_sheet()
    {
        var xlsx = WithSheets(
            new TestSheet("Ark1", TextRow(1, "Ja"), DataValidationsXml: ListValidation("A1", "\"Ja,Nei\"")),
            new TestSheet("Ark2", TextRow(1, "Rød"), DataValidationsXml: ListValidation("A1", "\"Rød,Blå\"")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal(
            "## Ark1\n\nJa[^valg1]\n\n[^valg1]: Valg i nedtrekkslisten: \"Ja\", \"Nei\"\n\n## Ark2\n\nRød[^valg2]\n\n[^valg2]: Valg i nedtrekkslisten: \"Rød\", \"Blå\"",
            markdown);
    }

    [Fact]
    public void A_dropdown_whose_options_excel_computes_adds_nothing()
    {
        var xlsx = WithSheets(new TestSheet("Ark1", ChoiceRows, DataValidationsXml: ListValidation("B1", "INDIRECT(A1)")));

        var markdown = ToMarkdown(xlsx);

        Assert.Equal("## Ark1\n\n| Valgt moped | Suzuki TSX |\n| --- | --- |", markdown);
    }

    [Fact]
    public void Options_that_look_like_markdown_stay_text()
    {
        var xlsx = WithSheets(new TestSheet("Ark1", ChoiceRows, DataValidationsXml: ListValidation("B1", "\"*Ny*,[Gammel]\"")));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith(@"[^valg1]: Valg i nedtrekkslisten: ""\*Ny\*"", ""\[Gammel\]""", markdown);
    }

    [Fact]
    public void Each_option_is_quoted_so_a_comma_in_one_does_not_split_it()
    {
        var rows = ChoiceRows + TextRow(3, "Vestfold, Telemark") + TextRow(4, "Oslo");
        var xlsx = WithSheets(new TestSheet("Ark1", rows, DataValidationsXml: ListValidation("B1", "$A$3:$A$4")));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith("[^valg1]: Valg i nedtrekkslisten: \"Vestfold, Telemark\", \"Oslo\"", markdown);
    }

    [Fact]
    public void A_quote_in_an_option_is_escaped_so_it_does_not_end_the_option()
    {
        var rows = ChoiceRows + TextRow(3, "Sa \"ja\"");
        var xlsx = WithSheets(new TestSheet("Ark1", rows, DataValidationsXml: ListValidation("B1", "$A$3:$A$3")));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith(@"[^valg1]: Valg i nedtrekkslisten: ""Sa \""ja\""""", markdown);
    }

    // Reading a sheet of options whole could fill memory, so one past the limit gives no options.
    [Fact]
    public void A_sheet_of_options_with_more_text_than_the_limit_gives_no_footnote()
    {
        var optionRows = string.Concat(Enumerable.Range(1, 5).Select(row => TextRow(row, new string('x', 100))));
        var xlsx = WithSheets(
            new TestSheet("Ark1", ChoiceRows, ExtensionsXml: ListValidationExtension("B1", "Valg!A1:A5")),
            new TestSheet("Valg", optionRows, "hidden"));

        var result = Convert(xlsx, maxCharacters: 200);

        Assert.Equal("## Ark1\n\n| Valgt moped | Suzuki TSX |\n| --- | --- |", result.Markdown);
    }

    [Fact]
    public void A_list_longer_than_the_limit_is_cut_with_an_ellipsis()
    {
        var optionRows = string.Concat(Enumerable.Range(1, XlsxDropdownReader.MaxOptions + 5).Select(row => TextRow(row, $"v{row}")));
        var xlsx = WithSheets(
            new TestSheet("Ark1", ChoiceRows, ExtensionsXml: ListValidationExtension("B1", $"Valg!A1:A{XlsxDropdownReader.MaxOptions + 5}")),
            new TestSheet("Valg", optionRows, "hidden"));

        var markdown = ToMarkdown(xlsx);

        Assert.EndsWith($"\"v{XlsxDropdownReader.MaxOptions}\", …", markdown);
    }
}
