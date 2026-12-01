using DocumentFormat.OpenXml.Spreadsheet;
using static kisatsingen.Services.KnowledgeFiles.Conversion.Office.OpenXmlValues;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// A sheet's non-empty cells, ordered by row and then column.
//
// Cells are placed by their reference. The reference is optional, so a cell
// without one comes after the cell before it, and a row without one after the
// row before it. A cell given twice keeps the last.
internal static class XlsxGrid
{
    public static List<XlsxCell> Read(SheetData data, XlsxCellValues cellValues, CancellationToken ct)
    {
        var textByPosition = new SortedDictionary<(long Row, int Column), string>();
        long previousRowIndex = 0;

        foreach (var row in data.Elements<Row>())
        {
            ct.ThrowIfCancellationRequested();

            var rowIndex = ValueOf(row.RowIndex) ?? previousRowIndex + 1;
            previousRowIndex = rowIndex;

            var column = 0;
            foreach (var cell in row.Elements<Cell>())
            {
                column = XlsxCellReference.ColumnOf(cell.CellReference?.Value) ?? column + 1;

                var text = cellValues.TextOf(cell);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    textByPosition[(rowIndex, column)] = text;
                }
            }
        }

        return [.. textByPosition.Select(entry => new XlsxCell(entry.Key.Row, entry.Key.Column, entry.Value))];
    }
}

// 1-based row and column. Text is unescaped.
internal sealed record XlsxCell(long Row, int Column, string Text);
