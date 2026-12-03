using kisatsingen.Services.Attachments;
using kisatsingen.Services.KnowledgeFiles.Conversion.Office;
using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

namespace kisatsingen.Services.KnowledgeFiles.Conversion;

public class XlsxDocumentConverter : IDocumentConverter
{
    // As for docx: only zip bombs and workbooks that would be refused anyway
    // are stopped. Tied to the upload limit so the two cannot drift apart.
    private const int MaxUncompressedToUploadRatio = 4;

    // The Markdown holds every cell's text, so writing less than this share
    // of it means cells were lost, such as two cells with the same reference.
    private const double MinWrittenToSourceTextRatio = 0.9;

    private readonly ILogger<XlsxDocumentConverter> _logger;
    private readonly long _maxUncompressedBytes;

    public IReadOnlyList<string> ContentTypes { get; } = [AttachmentContentTypes.Xlsx.ContentType];

    public bool IsRemote => false;

    public XlsxDocumentConverter(ILogger<XlsxDocumentConverter> logger, AttachmentOptions attachmentOptions)
    {
        _logger = logger;
        _maxUncompressedBytes = attachmentOptions.MaxFileBytes * MaxUncompressedToUploadRatio;
    }

    public Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken ct) => Task.FromResult(Convert(request, ct));

    private ConversionResult Convert(ConversionRequest request, CancellationToken ct)
    {
        var limits = new OfficeLimits(_maxUncompressedBytes, TokenEstimate.MaxCharacters(request.MaxEstimatedTokens), request.MaxEstimatedTokens);
        var conversionResult = XlsxConverter.Convert(request.Content, limits, ct);

        if (conversionResult.Success)
        {
            if (conversionResult.Markdown.Length == 0)
            {
                return new ConversionResult.Rejected(ConversionRejections.EmptyXlsx);
            }

            WarnWhenTextWasLost(request, conversionResult);
            return new ConversionResult.Converted(conversionResult.Markdown, ContentOrigin.Xlsx, null);
        }

        if (conversionResult.ErrorType == OfficeConversionResultErrorType.TooLarge)
        {
            _logger.LogWarning(
                "Xlsx workbook {AttachmentId} with ContentType '{ContentType}' unpacks to more than {MaxUncompressedBytes} bytes.",
                request.AttachmentId,
                request.ContentType,
                _maxUncompressedBytes
            );

            return new ConversionResult.Rejected(conversionResult.Error ?? ConversionRejections.XlsxTooLargeUncompressed);
        }

        if (conversionResult.ErrorType == OfficeConversionResultErrorType.TooLong)
        {
            _logger.LogWarning(
                "Converting xlsx workbook {AttachmentId} with ContentType '{ContentType}' to Markdown would exceed the limit for MaxEstimatedTokens ({MaxEstimatedTokens}).",
                request.AttachmentId,
                request.ContentType,
                request.MaxEstimatedTokens
            );

            return new ConversionResult.Rejected(conversionResult.Error ?? ConversionRejections.TooManyTokens(request.MaxEstimatedTokens));
        }

        _logger.LogWarning(
            conversionResult.Exception,
            "Xlsx workbook {AttachmentId} with ContentType '{ContentType}' is unreadable.",
            request.AttachmentId,
            request.ContentType
        );

        return new ConversionResult.Rejected(conversionResult.Error ?? ConversionRejections.ErrorParsingXlsx);
    }

    // The file is still accepted: this is how workbooks the converter doesn't
    // handle are found, since nobody notices cells that are silently missing.
    private void WarnWhenTextWasLost(ConversionRequest request, OfficeConversionResult conversionResult)
    {
        if (conversionResult.WrittenTextCharacters >= conversionResult.SourceTextCharacters * MinWrittenToSourceTextRatio)
        {
            return;
        }

        _logger.LogWarning(
            "Converting xlsx workbook {AttachmentId} wrote {WrittenTextCharacters} of the visible sheets' {SourceTextCharacters} text characters. Find which cells the converter skips, using a copy of the workbook without sensitive content.",
            request.AttachmentId,
            conversionResult.WrittenTextCharacters,
            conversionResult.SourceTextCharacters
        );
    }
}
