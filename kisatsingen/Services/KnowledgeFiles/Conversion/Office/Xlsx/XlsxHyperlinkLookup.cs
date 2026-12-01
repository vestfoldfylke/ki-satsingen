namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// The address a cell links to. Excel writes almost every link for one cell,
// so those are looked up directly; a link over a range is checked against
// each cell. A link on the cell alone wins over a range covering it; among
// links of the same kind, the first in the file wins.
internal sealed class XlsxHyperlinkLookup
{
    private readonly Dictionary<(long Row, int Column), string> _urlsByCell = [];
    private readonly List<XlsxHyperlink> _rangeLinks = [];

    public XlsxHyperlinkLookup(IReadOnlyList<XlsxHyperlink> hyperlinks)
    {
        foreach (var hyperlink in hyperlinks)
        {
            var range = hyperlink.Range;
            if (range.FirstRow == range.LastRow && range.FirstColumn == range.LastColumn)
            {
                _urlsByCell.TryAdd((range.FirstRow, range.FirstColumn), hyperlink.Url);
            }
            else
            {
                _rangeLinks.Add(hyperlink);
            }
        }
    }

    public string? UrlAt(long row, int column) =>
        _urlsByCell.GetValueOrDefault((row, column)) ??
        _rangeLinks.FirstOrDefault(link => link.Range.Contains(row, column))?.Url;
}
