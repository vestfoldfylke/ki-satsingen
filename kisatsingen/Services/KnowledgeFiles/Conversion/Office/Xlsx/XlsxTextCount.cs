using DocumentFormat.OpenXml.Spreadsheet;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// How much text the visible sheets' cells hold as stored, for noticing cells a
// conversion lost without a sound. Whitespace isn't counted, since the
// Markdown trims it.
internal static class XlsxTextCount
{
    // Summed as a long, since a workbook's cells can hold more text than an
    // int counts; the total is capped at int.MaxValue.
    public static int Of(XlsxContent content, CancellationToken ct)
    {
        long characters = 0;

        foreach (var sheet in content.Sheets)
        {
            foreach (var row in sheet.Data.Elements<Row>())
            {
                ct.ThrowIfCancellationRequested();

                characters += row.Elements<Cell>().Sum(cell => (long)NonWhitespaceCharacters(content.CellValues.StoredTextOf(cell)));
            }
        }

        return (int)Math.Min(characters, int.MaxValue);
    }

    public static int NonWhitespaceCharacters(string text) => text.Count(character => !char.IsWhiteSpace(character));
}
