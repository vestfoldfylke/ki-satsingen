using DocumentFormat.OpenXml.Spreadsheet;
using static kisatsingen.Services.KnowledgeFiles.Conversion.Office.OpenXmlValues;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// A sheet's non-empty cells, ordered by row and then column, each with its
// Markdown: linked when a hyperlink covers it, and spanning the columns of a
// merged range it starts.
//
// Cells are placed by their reference. The reference is optional, so a cell
// without one comes after the cell before it, and a row without one after the
// row before it. A cell given twice keeps the last. A cell inside a merged
// range, other than its first, is left out, as Excel hides it.
//
// Throws MarkdownTooLongException as soon as the cells' Markdown passes
// maxCharacters, so many cells sharing one long string can't fill memory
// before the output's own check.
internal static class XlsxGrid
{
    public static List<XlsxCell> Read(XlsxSheet sheet, XlsxCellValues cellValues, int maxCharacters, CancellationToken ct)
    {
        var cellsByPosition = new SortedDictionary<(long Row, int Column), XlsxCell>();
        var columnSpans = ColumnSpansOf(sheet.MergedRanges);
        var hyperlinks = new XlsxHyperlinkLookup(sheet.Hyperlinks);
        long previousRowIndex = 0;
        long markdownCharacters = 0;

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

                markdownCharacters += markdown.Length;
                if (markdownCharacters > maxCharacters)
                {
                    throw new MarkdownTooLongException(maxCharacters);
                }

                cellsByPosition[(rowIndex, column)] = new XlsxCell(
                    rowIndex,
                    column,
                    content.Text,
                    markdown,
                    columnSpans.GetValueOrDefault((rowIndex, column), 1));
            }
        }

        return WithoutCellsHiddenByMerges(cellsByPosition.Values, sheet.MergedRanges, ct);
    }

    // cells are ordered by row, so the ranges are swept down the rows,
    // checking each cell only against the ranges covering its row.
    private static List<XlsxCell> WithoutCellsHiddenByMerges(IEnumerable<XlsxCell> cells, IReadOnlyList<XlsxRange> mergedRanges, CancellationToken ct)
    {
        var rangesByFirstRow = mergedRanges.OrderBy(range => range.FirstRow).ToList();
        var activeRanges = new List<XlsxRange>();
        var nextRange = 0;
        var shownCells = new List<XlsxCell>();

        foreach (var cell in cells)
        {
            ct.ThrowIfCancellationRequested();

            activeRanges.RemoveAll(range => range.LastRow < cell.Row);
            while (nextRange < rangesByFirstRow.Count && rangesByFirstRow[nextRange].FirstRow <= cell.Row)
            {
                activeRanges.Add(rangesByFirstRow[nextRange++]);
            }

            if (!activeRanges.Any(range => IsHiddenBy(range, cell)))
            {
                shownCells.Add(cell);
            }
        }

        return shownCells;
    }

    private static bool IsHiddenBy(XlsxRange range, XlsxCell cell) =>
        range.Contains(cell) && (cell.Row, cell.Column) != (range.FirstRow, range.FirstColumn);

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
