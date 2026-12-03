using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Office.Y2022.FeaturePropertyBag;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// A workbook's visible sheets as Markdown: each sheet a heading with its name,
// followed by its tables and lone cells (XlsxSheetWriter).
internal static class XlsxConverter
{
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

            content = Load(stream, limits.MaxCharacters, ct);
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
    private static XlsxContent Load(Stream stream, int maxCharacters, CancellationToken ct)
    {
        stream.Position = 0;

        using var document = SpreadsheetDocument.Open(stream, isEditable: false, CheckedParts.OpenSettings);

        var workbookPart = document.WorkbookPart ?? throw new InvalidDataException("The package has no workbook part.");
        var parts = new CheckedParts(ct);
        var workbook = parts.RootOf<Workbook>(workbookPart) ?? throw new InvalidDataException("The workbook part has no workbook.");

        var styles = XlsxStyles.FromXml(
            parts.RootOf<Stylesheet>(workbookPart.WorkbookStylesPart),
            parts.RootOf<FeaturePropertyBags>(workbookPart.FeaturePropertyBagsPart));
        var cellValues = XlsxCellValues.FromXml(
            parts.RootOf<SharedStringTable>(workbookPart.SharedStringTablePart),
            styles,
            IsDate1904(workbook));

        return new XlsxContent(XlsxSheetReader.ReadVisibleSheets(workbook, workbookPart, parts, cellValues, maxCharacters, ct), cellValues);
    }

    private static bool IsDate1904(Workbook workbook) => workbook.WorkbookProperties?.Date1904 is { HasValue: true, Value: true };

    // What the SDK and our checks throw on a broken file. Anything else is a
    // bug in this code and must reach the caller as one.
    private static bool IsUnreadableFile(Exception exception) => exception is
        FileFormatException or InvalidDataException or XmlException or
        InvalidMCContentException or OpenXmlPackageException or
        UriFormatException or InvalidOperationException;
}
