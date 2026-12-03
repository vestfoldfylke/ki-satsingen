using System.Text.RegularExpressions;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Reads where a dropdown (a list data validation) gets its options, from its
// formula1. Excel writes one of:
//
//   "Ja,Nei,Kanskje"      the options typed in, separated by commas
//   $A$1:$A$3             a range on the dropdown's own sheet
//   'Ark 8'!$A$1:$A$3     a range on another sheet
//   Lister!$A:$A          a whole column, here on another sheet
//   Mopeder               a defined name for such a range
//
// Anything else, such as =OFFSET(...) or =INDIRECT(...), is computed by Excel
// and has no options to read; it gives null.
internal static partial class XlsxListFormula
{
    private const char Quote = '"';
    private const char OptionSeparator = ',';
    private const char SheetQuote = '\'';

    public static XlsxListSource? Parse(string? formula)
    {
        var text = formula?.Trim().TrimStart('=') ?? "";
        if (text.Length >= 2 && text[0] == Quote && text[^1] == Quote)
        {
            return new XlsxListSource.Typed(OptionsOf(text[1..^1]));
        }

        if (ReferenceOf(text) is { } reference)
        {
            return reference;
        }

        return DefinedName().IsMatch(text)
            ? new XlsxListSource.Named(text)
            : null;
    }

    // A defined name's own formula is a reference, such as 'Ark8'!$A$1:$A$3.
    public static XlsxListSource.Reference? ReferenceOf(string formula)
    {
        var match = Reference().Match(formula.Trim().TrimStart('='));
        if (!match.Success || XlsxCellReference.RangeOf(match.Groups["range"].Value.Replace("$", "")) is not { } range)
        {
            return null;
        }

        var sheet = match.Groups["sheet"] is { Success: true } group
            ? UnquotedSheetName(group.Value)
            : null;

        return new XlsxListSource.Reference(sheet, range);
    }

    // A quote inside the list is written twice.
    private static List<string> OptionsOf(string list) =>
    [
        .. list.Replace($"{Quote}{Quote}", $"{Quote}")
            .Split(OptionSeparator)
            .Select(option => option.Trim())
            .Where(option => option.Length > 0)
    ];

    // 'Ark 8' is quoted because of the space; a quote inside it is written twice.
    private static string UnquotedSheetName(string name) => name.Length >= 2 && name[0] == SheetQuote && name[^1] == SheetQuote
        ? name[1..^1].Replace($"{SheetQuote}{SheetQuote}", $"{SheetQuote}")
        : name;

    [GeneratedRegex(@"^(?:(?<sheet>'(?:[^']|'')+'|[^'!]+)!)?(?<range>\$?[A-Za-z]{1,3}\$?[0-9]+(?::\$?[A-Za-z]{1,3}\$?[0-9]+)?|\$?[A-Za-z]{1,3}:\$?[A-Za-z]{1,3})$")]
    private static partial Regex Reference();

    [GeneratedRegex(@"^[\p{L}_\\][\p{L}\p{N}_.\\]*$")]
    private static partial Regex DefinedName();
}

internal abstract record XlsxListSource
{
    private XlsxListSource()
    {
    }

    public sealed record Typed(IReadOnlyList<string> Options) : XlsxListSource;

    // Sheet is null for the dropdown's own sheet.
    public sealed record Reference(string? Sheet, XlsxRange Range) : XlsxListSource;

    public sealed record Named(string Name) : XlsxListSource;
}
