using System.Globalization;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Cell references such as "BC12" and ranges such as "A3:C6".
internal static class XlsxCellReference
{
    // XFD, the last column Excel has.
    private const int MaxColumn = 16_384;
    private const int MaxColumnLetters = 3;
    private const int LettersInAlphabet = 26;
    private const char RangeSeparator = ':';

    // 1-based, so A is 1. Null when the reference doesn't start with a column.
    public static int? ColumnOf(string? reference)
    {
        if (reference is null)
        {
            return null;
        }

        var column = 0;
        var letterCount = 0;

        foreach (var character in reference)
        {
            if (!char.IsAsciiLetter(character))
            {
                break;
            }

            letterCount++;
            if (letterCount > MaxColumnLetters)
            {
                return null;
            }

            column = column * LettersInAlphabet + (char.ToUpperInvariant(character) - 'A' + 1);
        }

        return letterCount == 0 || column > MaxColumn
            ? null
            : column;
    }

    // 1-based. Null when the reference has no column, or no row number after it.
    public static long? RowOf(string? reference)
    {
        if (reference is null || ColumnOf(reference) is null)
        {
            return null;
        }

        var digits = reference.AsSpan(reference.TakeWhile(char.IsAsciiLetter).Count());
        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var row) && row > 0
            ? row
            : null;
    }

    // "A3:C6", or one cell such as "A3". Null when either end isn't a cell.
    public static XlsxRange? RangeOf(string? reference)
    {
        if (reference is null)
        {
            return null;
        }

        var ends = reference.Split(RangeSeparator);
        if (ends.Length > 2)
        {
            return null;
        }

        var first = ends[0];
        var last = ends[^1];
        if (RowOf(first) is not { } firstRow || ColumnOf(first) is not { } firstColumn ||
            RowOf(last) is not { } lastRow || ColumnOf(last) is not { } lastColumn)
        {
            return null;
        }

        return new XlsxRange(
            Math.Min(firstRow, lastRow), Math.Min(firstColumn, lastColumn),
            Math.Max(firstRow, lastRow), Math.Max(firstColumn, lastColumn));
    }
}

// Inclusive, 1-based.
internal sealed record XlsxRange(long FirstRow, int FirstColumn, long LastRow, int LastColumn)
{
    public bool Contains(XlsxCell cell) => Contains(cell.Row, cell.Column);

    public bool Contains(long row, int column) =>
        row >= FirstRow && row <= LastRow && column >= FirstColumn && column <= LastColumn;
}
