using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;
using Xunit;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

public sealed class XlsxListFormulaTests
{
    [Fact]
    public void A_typed_list_gives_its_options_trimmed()
    {
        var source = XlsxListFormula.Parse("\"Ja, Nei ,Kanskje\"");

        var typed = Assert.IsType<XlsxListSource.Typed>(source);
        Assert.Equal(["Ja", "Nei", "Kanskje"], typed.Options);
    }

    [Fact]
    public void A_quote_written_twice_in_a_typed_list_is_one_quote()
    {
        var source = XlsxListFormula.Parse("\"14\"\" skjerm,Annet\"");

        var typed = Assert.IsType<XlsxListSource.Typed>(source);
        Assert.Equal(["14\" skjerm", "Annet"], typed.Options);
    }

    [Fact]
    public void A_range_without_a_sheet_is_on_the_dropdown_s_own_sheet()
    {
        var source = XlsxListFormula.Parse("$A$1:$A$3");

        Assert.Equal(new XlsxListSource.Reference(null, new XlsxRange(1, 1, 3, 1)), source);
    }

    [Theory]
    [InlineData("Ark8!$A$1:$A$3", "Ark8")]
    [InlineData("'Ark8'!$A$1:$A$3", "Ark8")]
    [InlineData("'Mine valg'!A1:A3", "Mine valg")]
    [InlineData("'Ola''s liste'!A1:A3", "Ola's liste")]
    [InlineData("=Ark8!A1:A3", "Ark8")]
    public void A_range_on_another_sheet_gives_the_sheet_s_name(string formula, string sheet)
    {
        var source = XlsxListFormula.Parse(formula);

        Assert.Equal(new XlsxListSource.Reference(sheet, new XlsxRange(1, 1, 3, 1)), source);
    }

    [Fact]
    public void A_whole_column_is_a_range_down_every_row()
    {
        var source = XlsxListFormula.Parse("Lister!$A:$A");

        Assert.Equal(new XlsxListSource.Reference("Lister", new XlsxRange(1, 1, 1_048_576, 1)), source);
    }

    [Fact]
    public void A_name_is_a_defined_name_to_look_up()
    {
        var source = XlsxListFormula.Parse("Mopeder");

        Assert.Equal(new XlsxListSource.Named("Mopeder"), source);
    }

    [Theory]
    [InlineData("INDIRECT(\"Ark8!A1:A3\")")]
    [InlineData("OFFSET($A$1,0,0,3,1)")]
    [InlineData("")]
    [InlineData(null)]
    public void A_formula_excel_computes_has_no_options_to_read(string? formula)
    {
        var source = XlsxListFormula.Parse(formula);

        Assert.Null(source);
    }
}
