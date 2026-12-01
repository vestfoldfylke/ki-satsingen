using System.Text;

namespace kisatsingen.Services.KnowledgeFiles.Conversion;

// One CSV record per line. A quoted field may hold line breaks, which would
// otherwise split a record over several numbered lines, so a read could start
// mid-record and the header repeated by read_file would not line up with it.
//
// A field only opens quotes when the quote is its first character, as in
// RFC 4180, so a stray quote mid-field (5" rør) is text. Text that ends inside
// quotes is malformed in a way this cannot repair, so it is returned as it
// was rather than with every later line joined into one.
internal static class CsvRecordLines
{
    // Visible, so a model and a reader both see where the field broke.
    public const char QuotedLineBreakMarker = '↵';

    private const char Quote = '"';
    private const char LineBreak = '\n';

    // The delimiters spreadsheets write; Norwegian Excel uses ';'.
    private static readonly char[] CandidateDelimiters = [';', ',', '\t', '|'];

    // Expects line endings already normalised to '\n', as TextDecoder does.
    public static string JoinQuotedLineBreaks(string text)
    {
        if (!text.Contains(Quote))
        {
            return text;
        }

        var delimiter = DetectDelimiter(text);
        var joined = new StringBuilder(text.Length);
        var isInQuotes = false;
        var isAtFieldStart = true;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];

            if (isInQuotes)
            {
                if (character == Quote && index + 1 < text.Length && text[index + 1] == Quote)
                {
                    joined.Append(Quote).Append(Quote);
                    index++;
                    continue;
                }

                isInQuotes = character != Quote;
                joined.Append(character == LineBreak ? QuotedLineBreakMarker : character);
                continue;
            }

            isInQuotes = character == Quote && isAtFieldStart;
            joined.Append(character);
            isAtFieldStart = character == LineBreak || character == delimiter;
        }

        return isInQuotes ? text : joined.ToString();
    }

    // The candidate seen most often on the first line, or null for a
    // single-column file, where only a line's start begins a field.
    private static char? DetectDelimiter(string text)
    {
        var lineEnd = text.IndexOf(LineBreak);
        var firstLine = lineEnd < 0 ? text : text[..lineEnd];

        var (delimiter, count) = CandidateDelimiters
            .Select(candidate => (Candidate: candidate, Count: firstLine.Count(character => character == candidate)))
            .MaxBy(found => found.Count);

        return count > 0 ? delimiter : null;
    }
}
