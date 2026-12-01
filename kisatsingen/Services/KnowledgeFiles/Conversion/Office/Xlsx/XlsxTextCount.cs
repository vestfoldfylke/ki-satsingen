using DocumentFormat.OpenXml.Spreadsheet;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// How much text the visible sheets' cells hold as stored, for noticing cells a
// conversion lost without a sound. Whitespace isn't counted, since the
// Markdown trims it.
internal static class XlsxTextCount
{
    public static int Of(XlsxContent content, CancellationToken ct)
    {
        var characters = 0;

        foreach (var sheet in content.Sheets)
        {
            foreach (var row in sheet.Data.Elements<Row>())
            {
                ct.ThrowIfCancellationRequested();

                characters += row.Elements<Cell>().Sum(cell => NonWhitespaceCharacters(content.CellValues.StoredTextOf(cell)));
            }
        }

        return characters;
    }

    public static int NonWhitespaceCharacters(string text) => text.Count(character => !char.IsWhiteSpace(character));
}
