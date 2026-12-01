namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Writes dropdowns as GFM footnotes: a cell with a dropdown gets a reference,
// "Suzuki TSX[^valg1]", and its options are written once after its sheet,
// "[^valg1]: Valg i nedtrekkslisten: "Suzuki TSX", "Aprilia", "Scooter"". Each
// option is quoted, since an option can have a comma in it. A column
// with the same dropdown on every row repeats only the reference, not the list.
//
// Labels are numbered across the workbook, in the order first referenced,
// since a footnote label must be unique in the whole Markdown.
internal sealed class XlsxDropdownNotes
{
    private const string LabelPrefix = "valg";
    private const string OptionsIntro = "Valg i nedtrekkslisten: ";
    private const string OptionSeparator = ", ";
    private const string CutMarker = "…";
    private const string Quote = "\"";
    private const string EscapedQuote = "\\\"";

    private readonly Dictionary<XlsxDropdown, int> _numbers = new(ReferenceEqualityComparer.Instance);
    private readonly List<(int Number, XlsxDropdown Dropdown)> _unwritten = [];

    // The cell with a reference to its dropdown's footnote, or as it is when
    // it has none. A dropdown referenced for the first time gets the next
    // number, and its footnote waits for WriteDefinitions. When dropdowns
    // overlap, the first in the sheet wins, as in Excel.
    public XlsxCell AddFootnoteReference(XlsxCell cell, IReadOnlyList<XlsxDropdown> dropdowns, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var dropdown = dropdowns.FirstOrDefault(dropdown => dropdown.Ranges.Any(range => range.Contains(cell)));
        if (dropdown is null)
        {
            return cell;
        }

        if (!_numbers.TryGetValue(dropdown, out var number))
        {
            number = _numbers.Count + 1;
            _numbers[dropdown] = number;
            _unwritten.Add((number, dropdown));
        }

        return cell with { Markdown = $"{cell.Markdown}{LabelOf(number)}" };
    }

    // The footnotes referenced since the last call, each a paragraph.
    public void WriteDefinitions(MarkdownOutput output)
    {
        foreach (var (number, dropdown) in _unwritten)
        {
            output.Append($"{LabelOf(number)}: {OptionsIntro}{OptionsText(dropdown)}\n\n");
        }

        _unwritten.Clear();
    }

    private static string LabelOf(int number) => $"[^{LabelPrefix}{number}]";

    // A quote in the option is escaped, so it can't end the option early.
    private static string QuotedOption(string option) =>
        $"{Quote}{MarkdownEscape.Inline(option).Replace(Quote, EscapedQuote)}{Quote}";

    private static string OptionsText(XlsxDropdown dropdown)
    {
        var options = string.Join(OptionSeparator, dropdown.ShownOptions.Select(QuotedOption));
        return dropdown.IsCut
            ? $"{options}{OptionSeparator}{CutMarker}"
            : options;
    }
}
