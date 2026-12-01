using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Reads the workbook's visible worksheets with what the writer needs of each:
// its cells, Excel tables, merged ranges, hyperlinks and dropdowns. Parts are loaded
// through CheckedParts, like every other part of the file.
internal static class XlsxSheetReader
{
    private const string HiddenState = "hidden";
    private const string VeryHiddenState = "veryHidden";

    // In the workbook's order. Chart and dialog sheets have no cells, so only
    // worksheets are read. Dropdowns are read once every visible sheet is
    // loaded, since their options can be on any of them. maxCharacters bounds
    // the cells read for dropdown options (XlsxDropdownReader).
    public static List<XlsxSheet> ReadVisibleSheets(
        Workbook workbook,
        WorkbookPart workbookPart,
        CheckedParts parts,
        XlsxCellValues cellValues,
        int maxCharacters,
        CancellationToken ct)
    {
        var loaded = new List<(string Name, int Index, Worksheet Worksheet, SheetData Data, WorksheetPart Part)>();

        var index = -1;
        foreach (var sheet in workbook.Sheets?.Elements<Sheet>() ?? [])
        {
            index++;
            if (IsHidden(sheet) || sheet.Id?.Value is not { } relationshipId)
            {
                continue;
            }

            if (!workbookPart.TryGetPartById(relationshipId, out var part) || part is not WorksheetPart worksheetPart)
            {
                continue;
            }

            if (parts.RootOf<Worksheet>(worksheetPart) is { } worksheet && worksheet.GetFirstChild<SheetData>() is { } data)
            {
                loaded.Add((sheet.Name?.Value ?? "", index, worksheet, data, worksheetPart));
            }
        }

        var loadedSheets = new Dictionary<string, SheetData>(StringComparer.OrdinalIgnoreCase);
        foreach (var sheet in loaded)
        {
            loadedSheets.TryAdd(sheet.Name, sheet.Data);
        }

        var dropdowns = new XlsxDropdownReader(workbook, workbookPart, parts, cellValues, loadedSheets, maxCharacters, ct);

        return
        [
            .. loaded.Select(sheet => new XlsxSheet(
                sheet.Name,
                sheet.Data,
                ReadTables(sheet.Part, parts),
                ReadMergedRanges(sheet.Worksheet),
                ReadHyperlinks(sheet.Worksheet, sheet.Part),
                dropdowns.Read(sheet.Worksheet, sheet.Name, sheet.Index)))
        ];
    }

    // A table without a readable range can't be placed, and its cells are
    // written like any others.
    private static List<XlsxTable> ReadTables(WorksheetPart worksheetPart, CheckedParts parts)
    {
        var tables = new List<XlsxTable>();

        foreach (var tablePart in worksheetPart.TableDefinitionParts)
        {
            if (parts.RootOf<Table>(tablePart) is { } table && XlsxCellReference.RangeOf(table.Reference?.Value) is { } range)
            {
                tables.Add(new XlsxTable(table.DisplayName?.Value ?? table.Name?.Value ?? "", range));
            }
        }

        return tables;
    }

    private static List<XlsxRange> ReadMergedRanges(Worksheet worksheet) =>
    [
        .. worksheet.GetFirstChild<MergeCells>()?.Elements<MergeCell>()
            .Select(merge => XlsxCellReference.RangeOf(merge.Reference?.Value))
            .OfType<XlsxRange>() ?? []
    ];

    // Only links to an address outside the workbook have a relationship. A
    // link to a place in the workbook (location) has nothing a reader of the
    // Markdown could follow, and its cell stays plain text. On a link with a
    // relationship, location is the address's #fragment, which Excel keeps
    // out of the relationship.
    private static List<XlsxHyperlink> ReadHyperlinks(Worksheet worksheet, WorksheetPart worksheetPart)
    {
        var urlsById = new Dictionary<string, string>(StringComparer.Ordinal);
        // As written: Uri's own forms change it, such as a slash added after the host.
        foreach (var relationship in worksheetPart.HyperlinkRelationships)
        {
            urlsById.TryAdd(relationship.Id, relationship.Uri.OriginalString);
        }

        var hyperlinks = new List<XlsxHyperlink>();
        foreach (var hyperlink in worksheet.GetFirstChild<Hyperlinks>()?.Elements<Hyperlink>() ?? [])
        {
            if (hyperlink.Id?.Value is { } id && urlsById.TryGetValue(id, out var url) &&
                XlsxCellReference.RangeOf(hyperlink.Reference?.Value) is { } range)
            {
                var address = hyperlink.Location?.Value is { Length: > 0 } fragment ? $"{url}#{fragment}" : url;
                hyperlinks.Add(new XlsxHyperlink(range, address));
            }
        }

        return hyperlinks;
    }

    private static bool IsHidden(Sheet sheet) => sheet.State?.InnerText is HiddenState or VeryHiddenState;
}
