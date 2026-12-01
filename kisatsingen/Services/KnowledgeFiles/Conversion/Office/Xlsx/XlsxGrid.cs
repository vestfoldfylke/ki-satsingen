using DocumentFormat.OpenXml.Spreadsheet;
using static kisatsingen.Services.KnowledgeFiles.Conversion.Office.OpenXmlValues;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// A sheet's non-empty cells, ordered by row and then column, each with its
// Markdown: linked when a hyperlink covers it, and spanning the columns of a
// merged range it starts.
//
// Cells are placed by their reference. The reference is optional, so a cell
// without one comes after the cell before it, and a row without one after the
// row before it. A cell given twice keeps the last.
internal static class XlsxGrid
{
    public static List<XlsxCell> Read(XlsxSheet sheet, XlsxCellValues cellValues, CancellationToken ct)
    {
        var cellsByPosition = new SortedDictionary<(long Row, int Column), XlsxCell>();
        var columnSpans = ColumnSpansOf(sheet.MergedRanges);
        var hyperlinks = new XlsxHyperlinkLookup(sheet.Hyperlinks);
        long previousRowIndex = 0;

        foreach (var row in sheet.Data.Elements<Row>())
        {
            ct.ThrowIfCancellationRequested();

            var rowIndex = ValueOf(row.RowIndex) ?? previousRowIndex + 1;
            previousRowIndex = rowIndex;

            var column = 0;
            foreach (var cell in row.Elements<Cell>())
            {
                column = XlsxCellReference.ColumnOf(cell.CellReference?.Value) ?? column + 1;

                var content = cellValues.ContentOf(cell);
                if (string.IsNullOrWhiteSpace(content.Text))
                {
                    continue;
                }

                var markdown = hyperlinks.UrlAt(rowIndex, column) is { } url
                    ? MarkdownLinks.Link(content.Markdown.ReplaceLineEndings(" ").Trim(), url)
                    : content.Markdown;

                cellsByPosition[(rowIndex, column)] = new XlsxCell(
                    rowIndex,
                    column,
                    content.Text,
                    markdown,
                    columnSpans.GetValueOrDefault((rowIndex, column), 1));
            }
        }

        return [.. cellsByPosition.Values];
    }

    // Markdown can't merge rows, so a merged range spans only its columns, and
    // its text stays in its first row.
    private static Dictionary<(long Row, int Column), int> ColumnSpansOf(IReadOnlyList<XlsxRange> mergedRanges)
    {
        var spans = new Dictionary<(long Row, int Column), int>();
        foreach (var range in mergedRanges)
        {
            spans.TryAdd((range.FirstRow, range.FirstColumn), range.LastColumn - range.FirstColumn + 1);
        }

        return spans;
    }
}

// 1-based row and column. Text is the plain value; Markdown is it escaped,
// formatted and linked. A cell of a merged range spans ColumnSpan columns.
internal sealed record XlsxCell(long Row, int Column, string Text, string Markdown, int ColumnSpan = 1)
{
    public int LastColumn => Column + ColumnSpan - 1;
}
