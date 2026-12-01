using DocumentFormat.OpenXml.Spreadsheet;
using kisatsingen.Services.KnowledgeFiles.Conversion.Office;
using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;
using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.TestXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// The pipeline's timeout works through ct, so every phase that walks a whole
// sheet checks it.
public sealed class XlsxCancellationTests
{
    private static readonly CancellationToken Cancelled = new(canceled: true);

    private static XlsxContent ContentWithRow() => new(
        [new XlsxSheet("Ark1", new SheetData($"<sheetData xmlns=\"{SpreadsheetNamespace}\">{TextRow(1, "a")}</sheetData>"), [], [], [], [])],
        XlsxCellValues.FromXml(null, XlsxStyles.FromXml(null, null), isDate1904: false));

    // Before the file is even opened, so a broken file isn't reported as unreadable.
    [Fact]
    public void A_cancelled_conversion_stops_before_reading_the_file()
    {
        var notAnXlsx = "Ikke en Excel-fil"u8.ToArray();

        Assert.Throws<OperationCanceledException>(() =>
            XlsxConverter.Convert(new MemoryStream(notAnXlsx), new OfficeLimits(long.MaxValue, int.MaxValue, 1), Cancelled));
    }

    [Fact]
    public void Writing_the_sheets_stops_when_it_is_cancelled()
    {
        var content = ContentWithRow();

        Assert.Throws<OperationCanceledException>(() => XlsxSheetWriter.Write(content, new MarkdownOutput(int.MaxValue), Cancelled));
    }

    [Fact]
    public void Adding_a_footnote_reference_stops_when_it_is_cancelled()
    {
        var cell = new XlsxCell(1, 1, "a", "a");

        Assert.Throws<OperationCanceledException>(() => new XlsxDropdownNotes().AddFootnoteReference(cell, [], Cancelled));
    }

    [Fact]
    public void Counting_the_sheets_text_stops_when_it_is_cancelled()
    {
        var content = ContentWithRow();

        Assert.Throws<OperationCanceledException>(() => XlsxTextCount.Of(content, Cancelled));
    }
}
