using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.ConvertXlsx;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.TestXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Each test puts the cell under a header, so the cell is the table's only data row.
public sealed class XlsxFormattingTests
{
    private const string Header = "Verdi";

    private static string DataRowOf(string markdown) => markdown.Split('\n')[^1];

    private static string ConvertCell(string cell, string? sharedStrings = null, string? styles = null, string? featurePropertyBags = null)
    {
        var xlsx = WithParts([new TestSheet("Ark1", TextRow(1, Header) + Row(2, cell))], sharedStrings, styles, featurePropertyBags: featurePropertyBags);
        return DataRowOf(ToMarkdown(xlsx));
    }

    private static string StyledCell(string text) => $"<c r=\"A2\" s=\"1\" t=\"inlineStr\"><is><t>{text}</t></is></c>";

    [Theory]
    [InlineData("<b/>", "| **Feit** |")]
    [InlineData("<i/>", "| *Feit* |")]
    [InlineData("<strike/>", "| ~~Feit~~ |")]
    [InlineData("<b/><i/>", "| ***Feit*** |")]
    [InlineData("<vertAlign val=\"superscript\"/>", "| <sup>Feit</sup> |")]
    [InlineData("<vertAlign val=\"subscript\"/>", "| <sub>Feit</sub> |")]
    public void A_cell_shows_the_formatting_of_its_font(string font, string expected)
    {
        var row = ConvertCell(StyledCell("Feit"), styles: FontStyles("", font));

        Assert.Equal(expected, row);
    }

    [Fact]
    public void A_font_that_turns_bold_off_is_not_bold()
    {
        var row = ConvertCell(StyledCell("Vanlig"), styles: FontStyles("", "<b val=\"0\"/>"));

        Assert.Equal("| Vanlig |", row);
    }

    // As in Word documents: <b val="yes"/> isn't a value the SDK reads, but the element is there.
    [Fact]
    public void A_font_toggle_with_an_unreadable_value_is_on()
    {
        var row = ConvertCell(StyledCell("Feit"), styles: FontStyles("", "<b val=\"yes\"/>"));

        Assert.Equal("| **Feit** |", row);
    }

    [Fact]
    public void A_rich_text_run_with_an_unreadable_toggle_value_is_converted()
    {
        var row = ConvertCell(
            SharedStringCell("A2", 0),
            sharedStrings: "<si><r><rPr><i val=\"x\"/></rPr><t>Tekst</t></r></si>");

        Assert.Equal("| *Tekst* |", row);
    }

    [Fact]
    public void A_vertical_alignment_with_an_unreadable_value_is_baseline()
    {
        var row = ConvertCell(StyledCell("Tekst"), styles: FontStyles("", "<vertAlign val=\"foo\"/>"));

        Assert.Equal("| Tekst |", row);
    }

    // Markdown has no way to show them, as Word documents' don't either.
    [Fact]
    public void Underline_colour_and_fill_are_left_out()
    {
        var styles = "<fonts count=\"2\"><font/><font><u/><color rgb=\"FFFF0000\"/></font></fonts>" +
            "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
            "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFFFF00\"/></patternFill></fill></fills>" +
            "<cellXfs count=\"2\"><xf numFmtId=\"0\" fontId=\"0\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\"/></cellXfs>";

        var row = ConvertCell(StyledCell("Rød"), styles: styles);

        Assert.Equal("| Rød |", row);
    }

    [Fact]
    public void A_number_shows_the_formatting_of_its_font()
    {
        var row = ConvertCell(NumberCell("A2", "106", style: 1), styles: FontStyles("", "<b/>"));

        Assert.Equal("| **106** |", row);
    }

    [Fact]
    public void A_rich_text_run_shows_its_own_formatting()
    {
        var row = ConvertCell(
            SharedStringCell("A2", 0),
            sharedStrings: "<si><r><t xml:space=\"preserve\">Ikke </t></r><r><rPr><b/></rPr><t>glem</t></r><r><t xml:space=\"preserve\"> dette</t></r></si>");

        Assert.Equal("| Ikke **glem** dette |", row);
    }

    // A run's properties are its whole font, so a run without <b/> in a bold cell isn't bold.
    [Fact]
    public void A_rich_text_run_without_properties_has_the_cells_font_and_one_with_them_its_own()
    {
        var cell = "<c r=\"A2\" s=\"1\" t=\"s\"><v>0</v></c>";

        var row = ConvertCell(
            cell,
            sharedStrings: "<si><r><t xml:space=\"preserve\">Feit </t></r><r><rPr><i/></rPr><t>kursiv</t></r></si>",
            styles: FontStyles("", "<b/>"));

        Assert.Equal("| **Feit** *kursiv* |", row);
    }

    [Fact]
    public void Formatted_text_that_looks_like_markdown_stays_text()
    {
        var row = ConvertCell(StyledCell("*stjerne*"), styles: FontStyles("", "<b/>"));

        Assert.Equal(@"| **\*stjerne\*** |", row);
    }

    [Theory]
    [InlineData("1", "☑")]
    [InlineData("0", "☐")]
    public void A_checkbox_shows_as_a_box(string stored, string expected)
    {
        var row = ConvertCell($"<c r=\"A2\" s=\"1\" t=\"b\"><v>{stored}</v></c>", styles: CheckboxStyles, featurePropertyBags: CheckboxFeaturePropertyBags);

        Assert.Equal($"| {expected} |", row);
    }

    [Fact]
    public void A_boolean_whose_style_leads_to_no_checkbox_shows_as_a_boolean()
    {
        var bagsWithoutCheckbox = CheckboxFeaturePropertyBags.Replace("type=\"Checkbox\"", "type=\"Annet\"");

        var row = ConvertCell("<c r=\"A2\" s=\"1\" t=\"b\"><v>1</v></c>", styles: CheckboxStyles, featurePropertyBags: bagsWithoutCheckbox);

        Assert.Equal("| SANN |", row);
    }

    [Fact]
    public void A_checkbox_style_in_a_workbook_without_feature_property_bags_shows_as_a_boolean()
    {
        var row = ConvertCell("<c r=\"A2\" s=\"1\" t=\"b\"><v>1</v></c>", styles: CheckboxStyles);

        Assert.Equal("| SANN |", row);
    }
}
