using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;
using Xunit;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

public sealed class XlsxCellReferenceTests
{
    [Theory]
    [InlineData("A1", 1)]
    [InlineData("Z9", 26)]
    [InlineData("AA10", 27)]
    [InlineData("bc12", 55)]
    [InlineData("XFD1048576", 16_384)]
    public void A_reference_gives_its_one_based_column(string reference, int expected)
    {
        var column = XlsxCellReference.ColumnOf(reference);

        Assert.Equal(expected, column);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12")]
    [InlineData("ABCD1")]
    [InlineData("XFE1")]
    public void A_reference_without_a_valid_column_gives_none(string? reference)
    {
        var column = XlsxCellReference.ColumnOf(reference);

        Assert.Null(column);
    }

    [Theory]
    [InlineData("A1", 1L)]
    [InlineData("XFD1048576", 1_048_576L)]
    public void A_reference_gives_its_one_based_row(string reference, long expected)
    {
        var row = XlsxCellReference.RowOf(reference);

        Assert.Equal(expected, row);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("A0")]
    [InlineData("A1B")]
    [InlineData("12")]
    public void A_reference_without_a_valid_row_gives_none(string reference)
    {
        var row = XlsxCellReference.RowOf(reference);

        Assert.Null(row);
    }

    [Fact]
    public void A_range_gives_its_corners()
    {
        var range = XlsxCellReference.RangeOf("L2:N5");

        Assert.Equal(new XlsxRange(2, 12, 5, 14), range);
    }

    [Fact]
    public void A_range_given_from_its_far_corner_gives_the_same_corners()
    {
        var range = XlsxCellReference.RangeOf("C6:A3");

        Assert.Equal(new XlsxRange(3, 1, 6, 3), range);
    }

    [Fact]
    public void A_single_cell_is_a_range_of_one_cell()
    {
        var range = XlsxCellReference.RangeOf("B7");

        Assert.Equal(new XlsxRange(7, 2, 7, 2), range);
    }

    [Fact]
    public void Whole_columns_are_a_range_down_every_row()
    {
        var range = XlsxCellReference.RangeOf("C:A");

        Assert.Equal(new XlsxRange(1, 1, 1_048_576, 3), range);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("A1:B2:C3")]
    [InlineData("A1:")]
    [InlineData("A")]
    [InlineData("A:B2")]
    [InlineData("Tabell1")]
    public void A_reference_that_is_not_a_range_gives_none(string? reference)
    {
        var range = XlsxCellReference.RangeOf(reference);

        Assert.Null(range);
    }
}
