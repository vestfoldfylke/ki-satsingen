using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using static kisatsingen.Services.KnowledgeFiles.Conversion.Office.OpenXmlValues;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// What a cell's style says about how its value is written: the formatting of
// its font, the date pattern of its number format, and whether it is a
// checkbox. The style is the cell's s attribute, an index into cellXfs; a
// cell without one has the first style.
internal sealed class XlsxStyles
{
    private readonly IReadOnlyList<RunFormatting> _formattingByStyle;
    private readonly IReadOnlyList<string?> _datePatternsByStyle;
    private readonly IReadOnlySet<int> _checkboxStyles;

    private XlsxStyles(IReadOnlyList<RunFormatting> formattingByStyle, IReadOnlyList<string?> datePatternsByStyle, IReadOnlySet<int> checkboxStyles)
    {
        _formattingByStyle = formattingByStyle;
        _datePatternsByStyle = datePatternsByStyle;
        _checkboxStyles = checkboxStyles;
    }

    // featurePropertyBags is the workbook's FeaturePropertyBags part, which
    // only files with checkboxes have.
    public static XlsxStyles FromXml(Stylesheet? stylesheet, OpenXmlElement? featurePropertyBags)
    {
        var fonts = stylesheet?.Fonts?.Elements<Font>().Select(FormattingOf).ToList() ?? [];
        var formattingByStyle = stylesheet?.CellFormats?.Elements<CellFormat>()
            .Select(style => ValueOf(style.FontId) is { } fontId && fontId < fonts.Count ? fonts[(int)fontId] : default)
            .ToList() ?? [];

        return new XlsxStyles(
            formattingByStyle,
            XlsxDateFormats.PatternsByStyle(stylesheet),
            XlsxCheckboxStyles.Of(stylesheet, featurePropertyBags));
    }

    public RunFormatting FormattingOf(Cell cell) => StyleOf(cell) is { } style && style < _formattingByStyle.Count
        ? _formattingByStyle[style]
        : default;

    public string? DatePatternOf(Cell cell) => StyleOf(cell) is { } style && style < _datePatternsByStyle.Count
        ? _datePatternsByStyle[style]
        : null;

    public bool IsCheckbox(Cell cell) => StyleOf(cell) is { } style && _checkboxStyles.Contains(style);

    // A cell's font (font) or a rich text run's (rPr), which have the same
    // children. A run's rPr is its whole font, not changes to the cell's.
    public static RunFormatting FormattingOf(OpenXmlElement font) => new(
        IsOn(font.GetFirstChild<Bold>()),
        IsOn(font.GetFirstChild<Italic>()),
        IsOn(font.GetFirstChild<Strike>()),
        VerticalPosition: PositionOf(font.GetFirstChild<VerticalTextAlignment>()));

    // An index past int can't be in the lists, and is no style.
    private static int? StyleOf(Cell cell) => (ValueOf(cell.StyleIndex) ?? 0) is var style and <= int.MaxValue
        ? (int)style
        : null;

    // <b/> is on; <b val="0"/> is off. A value the SDK can't parse counts as
    // on, as in DocxToggle; .Value would throw on it.
    private static bool IsOn(BooleanPropertyType? property) =>
        property is not null && (property.Val is not { HasValue: true } value || value.Value);

    private static TextPosition PositionOf(VerticalTextAlignment? alignment)
    {
        VerticalAlignmentRunValues? position = alignment?.Val is { HasValue: true } value ? value.Value : null;
        return position == VerticalAlignmentRunValues.Superscript ? TextPosition.Superscript
            : position == VerticalAlignmentRunValues.Subscript ? TextPosition.Subscript
            : TextPosition.Baseline;
    }
}
