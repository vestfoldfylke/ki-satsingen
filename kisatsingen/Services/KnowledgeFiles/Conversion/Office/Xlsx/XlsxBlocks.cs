namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Splits a sheet's cells into the blocks a reader sees: one sheet often holds
// a title and several tables, side by side or one under the other. Written as
// one table, their rows would interleave.
//
// A range formatted as an Excel table is a block of its own, named. The other
// cells are split wherever a whole row or column between them is empty,
// again within each part, until no part splits further.
internal static class XlsxBlocks
{
    // In reading order: top to bottom, then left to right.
    public static List<XlsxBlock> Of(IReadOnlyList<XlsxCell> cells, IReadOnlyList<XlsxTable> tables, CancellationToken ct)
    {
        var blocks = new List<XlsxBlock>();
        var remaining = cells;

        foreach (var table in tables)
        {
            ct.ThrowIfCancellationRequested();

            var inTable = remaining.Where(table.Range.Contains).ToList();
            if (inTable.Count == 0)
            {
                continue;
            }

            remaining = [.. remaining.Where(cell => !table.Range.Contains(cell))];
            blocks.Add(new XlsxBlock(NameOf(table), [.. inTable.Select(cell => WithinColumns(cell, table.Range))], table.Range.FirstColumn));
        }

        foreach (var part in SplitAtEmptyRowsAndColumns(remaining, ct))
        {
            blocks.Add(new XlsxBlock(null, part, part.Min(cell => cell.Column)));
        }

        return [.. blocks.OrderBy(block => block.Cells.Min(cell => cell.Row)).ThenBy(block => block.FirstColumn)];
    }

    // Excel doesn't merge cells in a table, but a file can say so; the span
    // stops at the table's edge.
    private static XlsxCell WithinColumns(XlsxCell cell, XlsxRange range) => cell.LastColumn > range.LastColumn
        ? cell with { ColumnSpan = range.LastColumn - cell.Column + 1 }
        : cell;

    private static string? NameOf(XlsxTable table) => string.IsNullOrWhiteSpace(table.Name)
        ? null
        : table.Name;

    // Each part's cells ordered by row and then column, as the input is.
    private static List<List<XlsxCell>> SplitAtEmptyRowsAndColumns(IReadOnlyList<XlsxCell> cells, CancellationToken ct)
    {
        var finished = new List<List<XlsxCell>>();
        var pending = new Stack<List<XlsxCell>>();
        if (cells.Count > 0)
        {
            pending.Push([.. cells]);
        }

        while (pending.TryPop(out var part))
        {
            ct.ThrowIfCancellationRequested();

            var split = SplitAtGaps(part, cell => cell.Row, cell => cell.Row);
            if (split.Count == 1)
            {
                split = SplitAtGaps(part, cell => cell.Column, cell => cell.LastColumn);
            }

            if (split.Count == 1)
            {
                finished.Add([.. part.OrderBy(cell => cell.Row).ThenBy(cell => cell.Column)]);
                continue;
            }

            foreach (var smaller in split)
            {
                pending.Push(smaller);
            }
        }

        return finished;
    }

    // Cuts wherever a row or column is empty: no cell covers it. A merged
    // cell covers every column it spans, so it isn't cut from the cells it
    // spans over.
    private static List<List<XlsxCell>> SplitAtGaps(List<XlsxCell> cells, Func<XlsxCell, long> startOf, Func<XlsxCell, long> endOf)
    {
        var parts = new List<List<XlsxCell>> { new() };
        long? coveredUntil = null;

        foreach (var cell in cells.OrderBy(startOf))
        {
            if (coveredUntil is { } covered && startOf(cell) > covered + 1)
            {
                parts.Add([]);
            }

            parts[^1].Add(cell);
            coveredUntil = Math.Max(coveredUntil ?? long.MinValue, endOf(cell));
        }

        return parts;
    }
}

// TableName is the Excel table's name, or null for cells that aren't one.
// FirstColumn is where the block's table starts: an Excel table's first
// column, even when empty, otherwise the leftmost column with text.
internal sealed record XlsxBlock(string? TableName, IReadOnlyList<XlsxCell> Cells, int FirstColumn)
{
    // A title or a note beside the tables, not a table.
    public bool IsLoneCell => TableName is null && Cells.Count == 1;
}
