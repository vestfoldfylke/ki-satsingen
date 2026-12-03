using DocumentFormat.OpenXml.Spreadsheet;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Everything the writer needs, loaded and checked while the file was open.
// The trees stay usable after the package is disposed. Only visible worksheets
// are in Sheets.
internal sealed record XlsxContent(IReadOnlyList<XlsxSheet> Sheets, XlsxCellValues CellValues);

internal sealed record XlsxSheet(
    string Name,
    SheetData Data,
    IReadOnlyList<XlsxTable> Tables,
    IReadOnlyList<XlsxRange> MergedRanges,
    IReadOnlyList<XlsxHyperlink> Hyperlinks,
    IReadOnlyList<XlsxDropdown> Dropdowns);

// A range formatted as a table in Excel (Insert > Table), by the name Excel shows.
internal sealed record XlsxTable(string Name, XlsxRange Range);

// A link to an address outside the workbook on the cells of Range. Url is as
// written in the file.
internal sealed record XlsxHyperlink(XlsxRange Range, string Url);
