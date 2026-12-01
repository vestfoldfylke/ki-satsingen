using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// A workbook's visible sheets as Markdown: each sheet a heading with its name
// and a table whose header is the sheet's first non-empty row.
internal static class XlsxConverter
{
    private const string HiddenState = "hidden";
    private const string VeryHiddenState = "veryHidden";

    public static OfficeConversionResult Convert(Stream stream, OfficeLimits limits, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        XlsxContent content;

        try
        {
            if (PackageCheck.CanUnpackToMoreThan(stream, limits.MaxUncompressedBytes))
            {
                return OfficeConversionResult.TooLarge(ConversionRejections.XlsxTooLargeUncompressed);
            }

            content = Load(stream, ct);
        }
        catch (Exception ex) when (IsUnreadableFile(ex))
        {
            return OfficeConversionResult.Unreadable(ConversionRejections.ErrorParsingXlsx, ex);
        }

        var output = new MarkdownOutput(limits.MaxCharacters);

        try
        {
            var writtenTextCharacters = XlsxSheetWriter.Write(content, output, ct);
            var sourceTextCharacters = XlsxTextCount.Of(content, ct);

            return OfficeConversionResult.Converted(output.ToString().TrimEnd('\n'), writtenTextCharacters, sourceTextCharacters);
        }
        catch (MarkdownTooLongException ex)
        {
            return OfficeConversionResult.TooLong(ConversionRejections.TooManyTokens(limits.MaxEstimatedTokens), ex);
        }
    }

    // The only code that touches the file. A missing workbook part is a broken
    // file, not a null for the writer to check.
    private static XlsxContent Load(Stream stream, CancellationToken ct)
    {
        stream.Position = 0;

        using var document = SpreadsheetDocument.Open(stream, isEditable: false, CheckedParts.OpenSettings);

        var workbookPart = document.WorkbookPart ?? throw new InvalidDataException("The package has no workbook part.");
        var parts = new CheckedParts(ct);
        var workbook = parts.RootOf<Workbook>(workbookPart) ?? throw new InvalidDataException("The workbook part has no workbook.");

        var cellValues = XlsxCellValues.FromXml(
            parts.RootOf<SharedStringTable>(workbookPart.SharedStringTablePart),
            parts.RootOf<Stylesheet>(workbookPart.WorkbookStylesPart),
            IsDate1904(workbook));

        return new XlsxContent(ReadVisibleSheets(workbook, workbookPart, parts), cellValues);
    }

    // In the workbook's order. Chart and dialog sheets have no cells, so only
    // worksheets are read.
    private static List<XlsxSheet> ReadVisibleSheets(Workbook workbook, WorkbookPart workbookPart, CheckedParts parts)
    {
        var sheets = new List<XlsxSheet>();

        foreach (var sheet in workbook.Sheets?.Elements<Sheet>() ?? [])
        {
            if (IsHidden(sheet) || sheet.Id?.Value is not { } relationshipId)
            {
                continue;
            }

            if (!workbookPart.TryGetPartById(relationshipId, out var part) || part is not WorksheetPart worksheetPart)
            {
                continue;
            }

            if (parts.RootOf<Worksheet>(worksheetPart)?.GetFirstChild<SheetData>() is { } data)
            {
                sheets.Add(new XlsxSheet(sheet.Name?.Value ?? "", data, ReadTables(worksheetPart, parts)));
            }
        }

        return sheets;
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

    private static bool IsHidden(Sheet sheet) => sheet.State?.InnerText is HiddenState or VeryHiddenState;

    private static bool IsDate1904(Workbook workbook) => workbook.WorkbookProperties?.Date1904 is { HasValue: true, Value: true };

    // What the SDK and our checks throw on a broken file. Anything else is a
    // bug in this code and must reach the caller as one.
    private static bool IsUnreadableFile(Exception exception) => exception is
        FileFormatException or InvalidDataException or XmlException or
        InvalidMCContentException or OpenXmlPackageException or
        UriFormatException or InvalidOperationException;
}
