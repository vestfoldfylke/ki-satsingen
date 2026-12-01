using System.Text;
using DocumentFormat.OpenXml.Spreadsheet;
using static kisatsingen.Services.KnowledgeFiles.Conversion.Office.OpenXmlValues;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Which number formats show a date or time, and the ISO pattern written for
// it: yyyy-MM-dd, with HH:mm when the format has hours, and :ss when it has
// seconds. Elapsed time ([h]:mm) can pass 24 hours, which no clock time
// shows, so it stays a number.
internal static class XlsxDateFormats
{
    private const string DatePattern = "yyyy-MM-dd";
    private const string TimePattern = "HH:mm";
    private const string TimeWithSecondsPattern = "HH:mm:ss";

    private const char Quote = '"';
    private const char Backslash = '\\';
    private const char SectionSeparator = ';';
    private const char BracketStart = '[';
    private const char BracketEnd = ']';

    // Characters that take the next character with them: _ adds space as wide
    // as it, * repeats it to fill the cell.
    private const string NextCharacterIsLiteral = "\\_*";

    // The letters of an elapsed time section such as [h] or [mm].
    private const string ElapsedTimeLetters = "hms";

    // The format IDs Excel has without writing them to the file. 46 is
    // [h]:mm:ss, elapsed time.
    private static readonly Dictionary<uint, string> BuiltInPatterns = new()
    {
        [14] = DatePattern,
        [15] = DatePattern,
        [16] = DatePattern,
        [17] = DatePattern,
        [18] = TimePattern,
        [19] = TimeWithSecondsPattern,
        [20] = TimePattern,
        [21] = TimeWithSecondsPattern,
        [22] = $"{DatePattern} {TimePattern}",
        [45] = TimeWithSecondsPattern,
        [47] = TimeWithSecondsPattern,
    };

    // The pattern's time part, for a time-only serial (XlsxSerialDate.IsTimeOnly),
    // or null when the pattern has none.
    public static string? TimePartOf(string pattern) => pattern.StartsWith(DatePattern, StringComparison.Ordinal)
        ? pattern.Length > DatePattern.Length ? pattern[(DatePattern.Length + 1)..] : null
        : pattern;

    // The date pattern of each cell style (cellXfs), by its index, or null
    // for a style that isn't a date.
    public static List<string?> PatternsByStyle(Stylesheet? stylesheet)
    {
        var formatCodes = new Dictionary<uint, string>();
        foreach (var format in stylesheet?.NumberingFormats?.Elements<NumberingFormat>() ?? [])
        {
            if (ValueOf(format.NumberFormatId) is { } id && format.FormatCode?.Value is { } code)
            {
                formatCodes.TryAdd(id, code);
            }
        }

        return [.. stylesheet?.CellFormats?.Elements<CellFormat>().Select(style => PatternOf(ValueOf(style.NumberFormatId), formatCodes)) ?? []];
    }

    // A format the file writes out wins over a built-in one with the same ID.
    private static string? PatternOf(uint? formatId, Dictionary<uint, string> formatCodes)
    {
        if (formatId is not { } id)
        {
            return null;
        }

        return formatCodes.TryGetValue(id, out var code)
            ? PatternOf(code)
            : BuiltInPatterns.GetValueOrDefault(id);
    }

    // Reads the format's first section, the one for positive numbers, which
    // is the one a date uses.
    public static string? PatternOf(string formatCode)
    {
        if (CodeLetters(formatCode) is not { } letters)
        {
            return null;
        }

        var hasSeconds = letters.Contains('s');
        var hasTime = letters.Contains('h') || hasSeconds;
        // m alone is months; next to h or s it is minutes.
        var hasDate = letters.Contains('y') || letters.Contains('d') || (letters.Contains('m') && !hasTime);

        var timePattern = hasSeconds ? TimeWithSecondsPattern : TimePattern;
        return (hasDate, hasTime) switch
        {
            (true, true) => $"{DatePattern} {timePattern}",
            (true, false) => DatePattern,
            (false, true) => timePattern,
            _ => null
        };
    }

    // The first section's format letters in lowercase, without literal text
    // and bracketed sections such as [Red] or [$-414]. Null for elapsed time.
    private static string? CodeLetters(string formatCode)
    {
        var letters = new StringBuilder();

        for (var index = 0; index < formatCode.Length; index++)
        {
            var character = formatCode[index];

            if (character == SectionSeparator)
            {
                break;
            }

            if (character == Quote)
            {
                index = EndOf(formatCode, index, Quote);
                continue;
            }

            if (NextCharacterIsLiteral.Contains(character))
            {
                index++;
                continue;
            }

            if (character == BracketStart)
            {
                var end = EndOf(formatCode, index, BracketEnd);
                if (IsElapsedTime(formatCode.AsSpan(index + 1, Math.Max(end - index - 1, 0))))
                {
                    return null;
                }

                index = end;
                continue;
            }

            letters.Append(char.ToLowerInvariant(character));
        }

        return letters.ToString();
    }

    // The index of the closing character, or the code's end when it has none.
    private static int EndOf(string formatCode, int start, char closing)
    {
        var end = formatCode.IndexOf(closing, start + 1);
        return end < 0 ? formatCode.Length : end;
    }

    private static bool IsElapsedTime(ReadOnlySpan<char> bracketContent)
    {
        if (bracketContent.IsEmpty)
        {
            return false;
        }

        foreach (var character in bracketContent)
        {
            if (!ElapsedTimeLetters.Contains(char.ToLowerInvariant(character)))
            {
                return false;
            }
        }

        return true;
    }
}
