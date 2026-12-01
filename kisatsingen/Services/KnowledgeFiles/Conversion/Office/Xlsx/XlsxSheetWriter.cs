namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Writes each sheet with text as a heading with the sheet's name, followed by
// its blocks (XlsxBlocks): an Excel table under a heading with its name, a
// lone cell as a paragraph, and other blocks as tables. A table's header is
// its first row, since a Markdown table needs one and that is where column
// titles are.
internal static class XlsxSheetWriter
{
    private const string SheetHeadingMarker = "## ";
    private const string TableHeadingMarker = "### ";
    private const char HeadingClosingMarker = '#';

    // Returns how many non-whitespace characters of cell text it wrote, to
    // compare with XlsxTextCount.
    public static int Write(XlsxContent content, MarkdownOutput output, CancellationToken ct)
    {
        var writtenTextCharacters = 0;

        foreach (var sheet in content.Sheets)
        {
            writtenTextCharacters += WriteSheet(sheet, content.CellValues, output, ct);
        }

        return writtenTextCharacters;
    }

    private static int WriteSheet(XlsxSheet sheet, XlsxCellValues cellValues, MarkdownOutput output, CancellationToken ct)
    {
        var cells = XlsxGrid.Read(sheet.Data, cellValues, ct);
        if (cells.Count == 0)
        {
            return 0;
        }

        output.Append($"{SheetHeadingMarker}{HeadingText(sheet.Name)}\n\n");

        foreach (var block in XlsxBlocks.Of(cells, sheet.Tables, ct))
        {
            WriteBlock(block, output, ct);
        }

        return cells.Sum(cell => XlsxTextCount.NonWhitespaceCharacters(cell.Text));
    }

    private static void WriteBlock(XlsxBlock block, MarkdownOutput output, CancellationToken ct)
    {
        if (block.TableName is { } tableName)
        {
            output.Append($"{TableHeadingMarker}{HeadingText(tableName)}\n\n");
        }

        if (block.IsLoneCell)
        {
            output.Append($"{ParagraphText(block.Cells[0].Text)}\n\n");
            return;
        }

        MarkdownTable.Write(TableRowsOf(block, ct), output);
        output.Append("\n");
    }

    // A heading ending in # would lose it, since CommonMark reads a final run
    // of # after a space as the heading's optional closing marker.
    private static string HeadingText(string name)
    {
        var text = MarkdownEscape.Inline(name.Trim());
        return text.EndsWith(HeadingClosingMarker)
            ? text.Insert(text.Length - 1, "\\")
            : text;
    }

    // Lines are trimmed, since four leading spaces would make a code block,
    // and blank lines dropped, since they would end the paragraph.
    private static string ParagraphText(string text) => string.Join(
        "\n",
        text.ReplaceLineEndings("\n")
            .Split('\n')
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => MarkdownEscape.BlockStart(MarkdownEscape.Inline(line.Trim()))));

    // The empty columns between cells become one cell spanning them, so the
    // rows hold only the cells the sheet has.
    private static List<IReadOnlyList<MarkdownTableCell>> TableRowsOf(XlsxBlock block, CancellationToken ct)
    {
        var rows = new List<IReadOnlyList<MarkdownTableCell>>();

        foreach (var cellsInRow in block.Cells.GroupBy(cell => cell.Row))
        {
            ct.ThrowIfCancellationRequested();

            var row = new List<MarkdownTableCell>();
            var nextColumn = block.FirstColumn;

            foreach (var cell in cellsInRow)
            {
                if (cell.Column > nextColumn)
                {
                    row.Add(new MarkdownTableCell("", cell.Column - nextColumn));
                }

                row.Add(new MarkdownTableCell(MarkdownEscape.Inline(cell.Text)));
                nextColumn = cell.Column + 1;
            }

            rows.Add(row);
        }

        return rows;
    }
}
