using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// A cell's value as text and as inline Markdown with its formatting. Values
// are written as stored, not as Excel would format them: numbers in invariant
// form to the 15 significant digits Excel shows, a formula's cached result,
// and only dates turned into something readable, since their stored form is
// a day count.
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

    private const string ShownNumberFormat = "G15";

    private const string CheckedBox = "☑";
    private const string UncheckedBox = "☐";

    private readonly IReadOnlyList<OpenXmlElement> _sharedStrings;
    private readonly XlsxStyles _styles;
    private readonly bool _isDate1904;

    private XlsxCellValues(IReadOnlyList<OpenXmlElement> sharedStrings, XlsxStyles styles, bool isDate1904)
    {
        _sharedStrings = sharedStrings;
        _styles = styles;
        _isDate1904 = isDate1904;
    }

    public static XlsxCellValues FromXml(SharedStringTable? sharedStrings, XlsxStyles styles, bool isDate1904) =>
        new([.. sharedStrings?.Elements<SharedStringItem>() ?? []], styles, isDate1904);

    // What the Markdown shows for the cell.
    public XlsxCellContent ContentOf(Cell cell)
    {
        var formatting = _styles.FormattingOf(cell);
        List<InlinePiece> pieces = TypeOf(cell) switch
        {
            SharedStringType => PiecesOf(SharedStringOf(cell), formatting),
            InlineStringType => PiecesOf(cell.InlineString, formatting),
            BooleanType => [Piece(BooleanTextOf(cell), formatting)],
            NumberType => [Piece(NumberTextOf(cell), formatting)],
            _ => [Piece(StoredValueOf(cell), formatting)]
        };

        return new XlsxCellContent(string.Concat(pieces.Select(piece => piece.Text)), InlineMarkdown.Write(pieces));
    }

    // What the cell holds before ContentOf reads it, for noticing cells a
    // conversion lost. A number is counted as written, so the digits Excel
    // hides, as in 1234.5600000000001, and a time's day fraction don't count
    // as lost.
    public string StoredTextOf(Cell cell) => TypeOf(cell) switch
    {
        SharedStringType => StringItemText(SharedStringOf(cell)),
        InlineStringType => StringItemText(cell.InlineString),
        NumberType => NumberTextOf(cell),
        _ => StoredValueOf(cell)
    };

    private static string TypeOf(Cell cell) => cell.DataType?.InnerText ?? NumberType;

    // A formula without a cached result has no value, and is left empty.
    private static string StoredValueOf(Cell cell) => cell.CellValue?.Text ?? "";

    // An index outside the table is a broken file; the cell is left empty
    // rather than refusing the workbook for one cell.
    private OpenXmlElement? SharedStringOf(Cell cell) =>
        int.TryParse(StoredValueOf(cell), NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < _sharedStrings.Count
            ? _sharedStrings[index]
            : null;

    private string BooleanTextOf(Cell cell)
    {
        var isCheckbox = _styles.IsCheckbox(cell);
        return StoredValueOf(cell) switch
        {
            StoredTrue => isCheckbox ? CheckedBox : TrueText,
            StoredFalse => isCheckbox ? UncheckedBox : FalseText,
            var stored => stored
        };
    }

    private string NumberTextOf(Cell cell)
    {
        var stored = StoredValueOf(cell);
        if (!double.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return stored;
        }

        if (_styles.DatePatternOf(cell) is not { } pattern)
        {
            return ShownNumberOf(stored, number);
        }

        var shownPattern = XlsxSerialDate.IsTimeOnly(number, _isDate1904) ? XlsxDateFormats.TimePartOf(pattern) : pattern;
        if (shownPattern is null || XlsxSerialDate.ToDateTime(number, _isDate1904) is not { } date)
        {
            return ShownNumberOf(stored, number);
        }

        return date.ToString(shownPattern, CultureInfo.InvariantCulture);
    }

    // Excel stores up to 17 significant digits but shows 15, so 0.1 + 0.2 is
    // stored as 0.30000000000000004 and shown as 0.3. A number that 15 digits
    // hold exactly stays as stored, keeping its form, such as 1.5E-7.
    private static string ShownNumberOf(string stored, double number)
    {
        var shown = number.ToString(ShownNumberFormat, CultureInfo.InvariantCulture);
        return double.Parse(shown, CultureInfo.InvariantCulture) == number ? stored : shown;
    }

    // A string is either one text element or rich text runs. A run without
    // properties has the cell's font. Phonetic runs (rPh) are reading guides
    // for East Asian text, not part of it.
    private static List<InlinePiece> PiecesOf(OpenXmlElement? item, RunFormatting cellFormatting) =>
    [
        .. item?.ChildElements.Select(child => child switch
        {
            Text text => Piece(text.Text, cellFormatting),
            Run run => Piece(
                run.Text?.Text ?? "",
                run.RunProperties is { } properties ? XlsxStyles.FormattingOf(properties) : cellFormatting),
            _ => (InlinePiece?)null
        }).OfType<InlinePiece>() ?? []
    ];

    private static string StringItemText(OpenXmlElement? item) => string.Concat(PiecesOf(item, default).Select(piece => piece.Text));

    // Excel writes a line break as "\n", other tools as "\r\n".
    private static InlinePiece Piece(string text, RunFormatting formatting) => new(text.ReplaceLineEndings("\n"), formatting);
}

// Text is the plain value, for telling empty cells and counting what was
// written. Markdown is it as inline Markdown, escaped and with its formatting.
internal sealed record XlsxCellContent(string Text, string Markdown);
