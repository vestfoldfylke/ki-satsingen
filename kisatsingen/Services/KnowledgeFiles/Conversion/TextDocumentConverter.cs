using kisatsingen.Services.Attachments;

namespace kisatsingen.Services.KnowledgeFiles.Conversion;

// Plain text, Markdown and CSV share this: plain text is valid Markdown for
// our purposes, so all are the decoded text, used as it is. CSV is kept as
// written rather than turned into a table: its delimiter, quoting and header
// row are guesses, and the model reads the raw rows as well as a table. The
// one change is that each CSV record is kept on one line (CsvRecordLines).
public sealed class TextDocumentConverter : IDocumentConverter
{
    // UTF-8 spends at most four bytes on a character, so a file's byte count
    // divided by this is the fewest characters it can hold.
    private const int MaxBytesPerCharacter = 4;

    public IReadOnlyList<string> ContentTypes { get; } =
        [AttachmentContentTypes.PlainText.ContentType, AttachmentContentTypes.Markdown.ContentType, AttachmentContentTypes.Csv.ContentType];

    public bool IsRemote => false;

    public async Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken ct)
    {
        // Refused before reading: even decoded as compactly as possible, a file
        // this large would be over the limit.
        if (request.Content.CanSeek && FewestTokens(request.Content.Length) > request.MaxEstimatedTokens)
        {
            return new ConversionResult.Rejected(ConversionRejections.TooManyTokens(request.MaxEstimatedTokens));
        }

        var bytes = await ReadAllAsync(request.Content, ct);

        return TextDecoder.Decode(bytes) switch
        {
            TextDecodeResult.Decoded decoded => new ConversionResult.Converted(ShapeText(decoded.Text, request.ContentType), ContentOrigin.TextFile, PageCount: null),
            TextDecodeResult.Rejected rejected => new ConversionResult.Rejected(rejected.Reason),
            var other => throw new InvalidOperationException($"TextDocumentConverter has no rule for {other.GetType().Name}.")
        };
    }

    private static string ShapeText(string text, string contentType) =>
        string.Equals(contentType, AttachmentContentTypes.Csv.ContentType, StringComparison.OrdinalIgnoreCase)
            ? CsvRecordLines.JoinQuotedLineBreaks(text)
            : text;

    private static long FewestTokens(long byteCount) =>
        TokenEstimate.FromCharacters(byteCount / MaxBytesPerCharacter);

    // Whole, because decoding needs all of it. Bounded by the early check: a
    // file that passes it is a few MB at most for any sensible token cap. Read
    // straight into an array of the known length where there is one, rather
    // than through a growing buffer and a copy.
    private static async Task<byte[]> ReadAllAsync(Stream content, CancellationToken ct)
    {
        if (content.CanSeek)
        {
            var bytes = new byte[content.Length - content.Position];
            await content.ReadExactlyAsync(bytes, ct);
            return bytes;
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
