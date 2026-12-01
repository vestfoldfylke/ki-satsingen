namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Writes each sheet with text as a heading with the sheet's name, followed by
// its blocks (XlsxBlocks): an Excel table under a heading with its name, a
// lone cell as a paragraph, and other blocks as tables. The options of the
// sheet's dropdowns follow as footnotes (XlsxDropdownNotes). A table's header is
// its first row, since a Markdown table needs one and that is where column
// titles are.
internal static class XlsxSheetWriter
{
    private const string SheetHeadingMarker = "## ";
    private const string TableHeadingMarker = "### ";
    private const char HeadingClosingMarker = '#';
    private const string HardLineBreak = "  \n";

    // Returns how many non-whitespace characters of cell text it wrote, to
    // compare with XlsxTextCount.
    public static int Write(XlsxContent content, MarkdownOutput output, CancellationToken ct)
    {
        var writtenTextCharacters = 0;
        var dropdownNotes = new XlsxDropdownNotes();

        foreach (var sheet in content.Sheets)
        {
            writtenTextCharacters += WriteSheet(sheet, content.CellValues, dropdownNotes, output, ct);
        }

        return writtenTextCharacters;
    }

    private static int WriteSheet(XlsxSheet sheet, XlsxCellValues cellValues, XlsxDropdownNotes dropdownNotes, MarkdownOutput output, CancellationToken ct)
    {
        var cells = XlsxGrid.Read(sheet, cellValues, output.MaxCharacters, ct);
        if (cells.Count == 0)
        {
            return 0;
        }

        output.Append($"{SheetHeadingMarker}{HeadingText(sheet.Name)}\n\n");

        foreach (var block in XlsxBlocks.Of(cells, sheet.Tables, ct))
        {
            var referenced = block with { Cells = [.. block.Cells.Select(cell => dropdownNotes.AddFootnoteReference(cell, sheet.Dropdowns, ct))] };
            WriteBlock(referenced, output, ct);
        }

        dropdownNotes.WriteDefinitions(output);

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
            output.Append($"{ParagraphText(block.Cells[0].Markdown)}\n\n");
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

    // The cell's Markdown is inline, so a line that starts like a block, such
    // as "# ", is escaped. Lines are trimmed, since four leading spaces would
    // make a code block, and blank lines dropped, since they would end the
    // paragraph. A line break is a hard one, since a plain newline in a
    // paragraph is a space.
    private static string ParagraphText(string markdown) => string.Join(
        HardLineBreak,
        markdown
            .Split('\n')
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => MarkdownEscape.BlockStart(line.Trim())));

    // The empty columns between cells become one cell spanning them, so the
    // rows hold only the cells the sheet has. A merged cell spans its columns.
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

                row.Add(new MarkdownTableCell(cell.Markdown, cell.ColumnSpan));
                nextColumn = Math.Max(nextColumn, cell.LastColumn + 1);
            }

            rows.Add(row);
        }

        return rows;
    }
}
