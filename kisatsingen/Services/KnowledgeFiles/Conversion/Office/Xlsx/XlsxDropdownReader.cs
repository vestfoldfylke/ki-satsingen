using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using static kisatsingen.Services.KnowledgeFiles.Conversion.Office.OpenXmlValues;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Reads a sheet's dropdowns (list data validations) with their options, so a
// reader of the Markdown knows what a cell could have been set to.
//
// Excel writes a dropdown in <dataValidations>, or in the worksheet's extLst
// (x14:dataValidation) when its options are on another sheet. Both are read
// by element name, since the x14 form has its sqref and formula as child
// elements and the main form has sqref as an attribute.
//
// Options on another sheet are read even when that sheet is hidden: a hidden
// sheet of option lists is a common way to build a form, and the options are
// what the dropdown shows. The sheet itself is still not written.
//
// A sheet of options with more Markdown than maxCharacters has no options
// read, so its dropdowns get no footnote; reading it whole could fill memory.
internal sealed class XlsxDropdownReader(
    Workbook workbook,
    WorkbookPart workbookPart,
    CheckedParts parts,
    XlsxCellValues cellValues,
    IReadOnlyDictionary<string, SheetData> loadedSheets,
    int maxCharacters,
    CancellationToken ct)
{
    // A list longer than this is cut, so one long list can't fill the token budget.
    public const int MaxOptions = 100;

    private const string ValidationElement = "dataValidation";
    private const string FormulaElement = "formula1";
    private const string ReferencesElement = "sqref";
    private const string TypeAttribute = "type";
    private const string ListType = "list";

    private readonly Dictionary<string, List<XlsxCell>> _cellsBySheet = new(StringComparer.OrdinalIgnoreCase);

    // sheetIndex is the sheet's position among all the workbook's sheets,
    // which is how a defined name says which sheet it belongs to.
    public List<XlsxDropdown> Read(Worksheet worksheet, string sheetName, int sheetIndex)
    {
        var validations = (worksheet.GetFirstChild<DataValidations>()?.Elements() ?? [])
            .Concat(worksheet.GetFirstChild<WorksheetExtensionList>()?.Descendants() ?? [])
            .Where(element => element.LocalName == ValidationElement && AttributeOf(element, TypeAttribute) == ListType);

        var dropdowns = new List<XlsxDropdown>();
        foreach (var validation in validations)
        {
            ct.ThrowIfCancellationRequested();

            var ranges = RangesOf(validation);
            var formula = validation.Elements().FirstOrDefault(element => element.LocalName == FormulaElement)?.InnerText;
            if (ranges.Count == 0 || XlsxListFormula.Parse(formula) is not { } source)
            {
                continue;
            }

            var options = OptionsOf(source, sheetName, sheetIndex);
            if (options.Count > 0)
            {
                dropdowns.Add(new XlsxDropdown(ranges, options));
            }
        }

        return dropdowns;
    }

    // sqref is a space-separated list of ranges, such as "B2:B9 D4".
    private static List<XlsxRange> RangesOf(OpenXmlElement validation)
    {
        var references = AttributeOf(validation, ReferencesElement) ??
            validation.Elements().FirstOrDefault(element => element.LocalName == ReferencesElement)?.InnerText ?? "";

        return [.. references.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(XlsxCellReference.RangeOf).OfType<XlsxRange>()];
    }

    private List<string> OptionsOf(XlsxListSource source, string sheetName, int sheetIndex)
    {
        var options = source switch
        {
            XlsxListSource.Typed typed => typed.Options,
            XlsxListSource.Reference reference => OptionsIn(reference.Sheet ?? sheetName, reference.Range),
            XlsxListSource.Named named => ReferenceOf(named.Name, sheetIndex) is { } reference
                ? OptionsIn(reference.Sheet ?? sheetName, reference.Range)
                : [],
            _ => []
        };

        return [.. options.Take(MaxOptions + 1)];
    }

    // A name defined for this sheet wins over one for the whole workbook.
    private XlsxListSource.Reference? ReferenceOf(string name, int sheetIndex)
    {
        var definitions = workbook.DefinedNames?.Elements<DefinedName>()
            .Where(definition => string.Equals(definition.Name?.Value, name, StringComparison.OrdinalIgnoreCase))
            .ToList() ?? [];

        var definition = definitions.FirstOrDefault(definition => ValueOf(definition.LocalSheetId) == sheetIndex) ??
            definitions.FirstOrDefault(definition => definition.LocalSheetId is null);

        return definition is null ? null : XlsxListFormula.ReferenceOf(definition.Text);
    }

    // Up to one more than MaxOptions, so XlsxDropdown can tell the list was cut.
    private List<string> OptionsIn(string sheetName, XlsxRange range) =>
    [
        .. CellsOf(sheetName)
            .Where(range.Contains)
            .Select(cell => cell.Text.ReplaceLineEndings(" ").Trim())
            .Take(MaxOptions + 1)
    ];

    private List<XlsxCell> CellsOf(string sheetName)
    {
        if (_cellsBySheet.TryGetValue(sheetName, out var cached))
        {
            return cached;
        }

        var cells = SheetDataOf(sheetName) is { } data ? ReadCells(sheetName, data) : [];

        _cellsBySheet[sheetName] = cells;
        return cells;
    }

    private List<XlsxCell> ReadCells(string sheetName, SheetData data)
    {
        try
        {
            return XlsxGrid.Read(new XlsxSheet(sheetName, data, [], [], [], []), cellValues, maxCharacters, ct);
        }
        catch (MarkdownTooLongException)
        {
            return [];
        }
    }

    // A sheet already loaded for writing is reused, so its part isn't loaded
    // and counted against the file's limits twice.
    private SheetData? SheetDataOf(string sheetName)
    {
        if (loadedSheets.TryGetValue(sheetName, out var loaded))
        {
            return loaded;
        }

        var sheet = workbook.Sheets?.Elements<Sheet>()
            .FirstOrDefault(sheet => string.Equals(sheet.Name?.Value, sheetName, StringComparison.OrdinalIgnoreCase));

        if (sheet?.Id?.Value is not { } relationshipId ||
            !workbookPart.TryGetPartById(relationshipId, out var part) || part is not WorksheetPart worksheetPart)
        {
            return null;
        }

        return parts.RootOf<Worksheet>(worksheetPart)?.GetFirstChild<SheetData>();
    }
}

// The options of a dropdown on the cells of Ranges, in the order Excel lists
// them. More than MaxOptions means the list was cut there.
internal sealed record XlsxDropdown(IReadOnlyList<XlsxRange> Ranges, IReadOnlyList<string> Options)
{
    public bool IsCut => Options.Count > XlsxDropdownReader.MaxOptions;

    public IEnumerable<string> ShownOptions => Options.Take(XlsxDropdownReader.MaxOptions);
}
