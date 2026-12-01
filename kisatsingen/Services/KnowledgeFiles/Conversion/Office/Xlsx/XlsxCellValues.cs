using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using static kisatsingen.Services.KnowledgeFiles.Conversion.Office.OpenXmlValues;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// A cell's text, unescaped. Values are written as stored, not as Excel would
// format them: numbers in invariant form, a formula's cached result, and only
// dates turned into something readable, since their stored form is a day count.
internal sealed class XlsxCellValues
{
    // The cell types (t attribute) read here. A cell without one is a number;
    // the rest ("str" formula string, "e" error, "d" ISO date) are written as stored.
    private const string NumberType = "n";
    private const string SharedStringType = "s";
    private const string InlineStringType = "inlineStr";
    private const string BooleanType = "b";

    private const string StoredTrue = "1";
    private const string StoredFalse = "0";

    // As Norwegian Excel shows them.
    private const string TrueText = "SANN";
    private const string FalseText = "USANN";

    private readonly IReadOnlyList<string> _sharedStrings;
    private readonly IReadOnlyList<string?> _datePatternsByStyle;
    private readonly bool _isDate1904;

    private XlsxCellValues(IReadOnlyList<string> sharedStrings, IReadOnlyList<string?> datePatternsByStyle, bool isDate1904)
    {
        _sharedStrings = sharedStrings;
        _datePatternsByStyle = datePatternsByStyle;
        _isDate1904 = isDate1904;
    }

    public static XlsxCellValues FromXml(SharedStringTable? sharedStrings, Stylesheet? stylesheet, bool isDate1904) =>
        new(ReadSharedStrings(sharedStrings), XlsxDateFormats.PatternsByStyle(stylesheet), isDate1904);

    // What the Markdown shows for the cell.
    public string TextOf(Cell cell) => TypeOf(cell) switch
    {
        SharedStringType => SharedStringOf(cell),
        InlineStringType => StringItemText(cell.InlineString),
        BooleanType => BooleanTextOf(StoredValueOf(cell)),
        NumberType => NumberTextOf(cell),
        _ => StoredValueOf(cell)
    };

    // What the cell holds before TextOf reads it, for noticing cells a
    // conversion lost.
    public string StoredTextOf(Cell cell) => TypeOf(cell) switch
    {
        SharedStringType => SharedStringOf(cell),
        InlineStringType => StringItemText(cell.InlineString),
        _ => StoredValueOf(cell)
    };

    private static string TypeOf(Cell cell) => cell.DataType?.InnerText ?? NumberType;

    // A formula without a cached result has no value, and is left empty.
    private static string StoredValueOf(Cell cell) => cell.CellValue?.Text ?? "";

    // An index outside the table is a broken file; the cell is left empty
    // rather than refusing the workbook for one cell.
    private string SharedStringOf(Cell cell) =>
        int.TryParse(StoredValueOf(cell), NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < _sharedStrings.Count
            ? _sharedStrings[index]
            : "";

    private static string BooleanTextOf(string stored) => stored switch
    {
        StoredTrue => TrueText,
        StoredFalse => FalseText,
        _ => stored
    };

    private string NumberTextOf(Cell cell)
    {
        var stored = StoredValueOf(cell);
        if (DatePatternOf(cell) is not { } pattern ||
            !double.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) ||
            XlsxSerialDate.ToDateTime(serial, _isDate1904) is not { } date)
        {
            return stored;
        }

        return date.ToString(pattern, CultureInfo.InvariantCulture);
    }

    private string? DatePatternOf(Cell cell) =>
        ValueOf(cell.StyleIndex) is { } styleIndex && styleIndex < _datePatternsByStyle.Count
            ? _datePatternsByStyle[(int)styleIndex]
            : null;

    private static List<string> ReadSharedStrings(SharedStringTable? table) =>
        [.. table?.Elements<SharedStringItem>().Select(StringItemText) ?? []];

    // A string is either one text element or rich text runs. Phonetic runs
    // (rPh) are reading guides for East Asian text, not part of it.
    private static string StringItemText(OpenXmlElement? item) => item is null
        ? ""
        : string.Concat(item.ChildElements.Select(child => child switch
        {
            Text text => text.Text,
            Run run => run.Text?.Text ?? "",
            _ => ""
        }));
}
