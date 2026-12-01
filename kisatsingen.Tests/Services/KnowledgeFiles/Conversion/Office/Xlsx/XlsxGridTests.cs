using DocumentFormat.OpenXml.Spreadsheet;
using kisatsingen.Services.KnowledgeFiles.Conversion.Office;
using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;
using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.TestXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Many cells can share one long string, so the grid checks the limit as it
// reads instead of leaving it to the output.
public sealed class XlsxGridTests
{
    private const string TenCharacters = "abcdefghij";

    private static readonly XlsxCellValues SharedTenCharacters = XlsxCellValues.FromXml(
        new SharedStringTable($"<sst xmlns=\"{SpreadsheetNamespace}\"><si><t>{TenCharacters}</t></si></sst>"),
        XlsxStyles.FromXml(null, null),
        isDate1904: false);

    private static XlsxSheet SheetOfSharedCells(int count) => new(
        "Ark1",
        new SheetData($"<sheetData xmlns=\"{SpreadsheetNamespace}\">{string.Concat(Enumerable.Range(1, count).Select(row => Row(row, SharedStringCell($"A{row}", 0))))}</sheetData>"),
        [],
        [],
        [],
        []);

    [Fact]
    public void Reading_stops_as_soon_as_the_cells_markdown_passes_the_limit()
    {
        var sheet = SheetOfSharedCells(3);

        Assert.Throws<MarkdownTooLongException>(() => XlsxGrid.Read(sheet, SharedTenCharacters, maxCharacters: 25, CancellationToken.None));
    }

    [Fact]
    public void Cells_within_the_limit_are_read()
    {
        var sheet = SheetOfSharedCells(3);

        var cells = XlsxGrid.Read(sheet, SharedTenCharacters, maxCharacters: 30, CancellationToken.None);

        Assert.Equal(3, cells.Count);
    }
}
