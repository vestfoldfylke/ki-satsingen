using System.Globalization;
using kisatsingen.Services;
using kisatsingen.Services.KnowledgeFiles.Documents;

namespace kisatsingen.AIFunctions.KnowledgeFileTools;

// Content is the lines numbered like `cat -n`, the form models already know
// from reading code. ContinueFromLine is set when the cap cut the range short.
// RangeEndLine is endLine clamped to the file and extended to a table's end.
internal sealed record LineWindowResult(int StartLine, int EndLine, string Content, int? ContinueFromLine, int RangeEndLine);

// Which lines one read_file call returns. Pure: the tool validates the range
// before calling, so startLine is a line of the file and endLine is not before it.
internal static class LineWindow
{
    public static LineWindowResult Read(string[] lines, IReadOnlyList<OutlineEntry> outline, int startLine, int endLine, int maxTokens, int maxLineCharacters)
    {
        var rangeEnd = ExtendToTableEnd(outline, Math.Min(endLine, lines.Length));
        var numberedLines = new List<string>();
        var characterCount = 0;
        var lastRead = startLine - 1;

        for (var lineNumber = startLine; lineNumber <= rangeEnd; lineNumber++)
        {
            var numbered = NumberLine(lines, lineNumber, maxLineCharacters);

            // The first line is always returned, so every call makes progress;
            // the line cap keeps it far below the token cap.
            var countWithLine = characterCount + numbered.Length + 1;
            if (numberedLines.Count > 0 && TokenEstimate.FromCharacters(countWithLine) > maxTokens)
            {
                break;
            }

            numberedLines.Add(numbered);
            characterCount = countWithLine;
            lastRead = lineNumber;
        }

        int? continueFromLine = null;
        if (lastRead < rangeEnd)
        {
            continueFromLine = lastRead + 1;
        }

        return new LineWindowResult(startLine, lastRead, string.Join('\n', numberedLines), continueFromLine, rangeEnd);
    }

    // One line as Content shows it: numbered, and cut if it is too long.
    public static string NumberLine(string[] lines, int lineNumber, int maxLineCharacters) =>
        $"{lineNumber}\t{TruncateLongLine(lines[lineNumber - 1], maxLineCharacters)}";

    // What numbering adds to a file's text when every line is read: each
    // line's number and tab, and the newline Read counts after the last line.
    public static long NumberingCharacters(int lineCount)
    {
        long characterCount = 1;
        for (var lineNumber = 1; lineNumber <= lineCount; lineNumber++)
        {
            characterCount += DigitCount(lineNumber) + 1;
        }

        return characterCount;
    }

    // The longest line Read can count: a cut line with the largest number.
    public static int MaxNumberedLineCharacters(int maxLineCharacters) =>
        DigitCount(int.MaxValue) + 1 + maxLineCharacters + KnowledgeFileToolTexts.LineCutMarker(int.MaxValue, int.MaxValue).Length + 1;

    private static int DigitCount(int number) => number.ToString(CultureInfo.InvariantCulture).Length;

    // A read that stops mid-table leaves rows without the header that names
    // their columns, so it runs on to the table's end; the token cap still
    // applies, and a table too big for it is cut like any other text.
    private static int ExtendToTableEnd(IReadOnlyList<OutlineEntry> outline, int endLine)
    {
        var tableAroundEnd = outline.FirstOrDefault(entry => entry.Kind == OutlineKind.Table && entry.Line <= endLine && endLine < entry.EndLine);
        return tableAroundEnd?.EndLine ?? endLine;
    }

    private static string TruncateLongLine(string line, int maxLineCharacters)
    {
        if (line.Length <= maxLineCharacters)
        {
            return line;
        }

        var kept = TextTruncation.Prefix(line, maxLineCharacters);
        return kept + KnowledgeFileToolTexts.LineCutMarker(kept.Length, line.Length);
    }
}
