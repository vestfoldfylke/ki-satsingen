using kisatsingen.Services.KnowledgeFiles.Conversion.Office;
using kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;
using Xunit;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

internal static class ConvertXlsx
{
    private const int GenerousMaxCharacters = 1_000_000;
    private const int AnyMaxEstimatedTokens = 1;

    public static OfficeConversionResult Convert(byte[] xlsx, int maxCharacters = GenerousMaxCharacters, CancellationToken ct = default) =>
        XlsxConverter.Convert(new MemoryStream(xlsx), new OfficeLimits(long.MaxValue, maxCharacters, AnyMaxEstimatedTokens), ct);

    public static string ToMarkdown(byte[] xlsx)
    {
        var result = Convert(xlsx);
        Assert.True(result.Success, $"The conversion failed: {result.ErrorType} {result.Exception}");
        return result.Markdown;
    }
}
