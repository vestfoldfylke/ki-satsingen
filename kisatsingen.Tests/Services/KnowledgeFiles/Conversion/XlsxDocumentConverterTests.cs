using kisatsingen.Services.Attachments;
using kisatsingen.Services.KnowledgeFiles.Conversion;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.TestPackage;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.TestXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion;

public sealed class XlsxDocumentConverterTests
{
    private const int GenerousTokenCap = 1_000_000;

    // A small upload limit keeps the unpacked limit, four times it, easy to reason about.
    private const uint OneMegabyte = 1024 * 1024;

    private static XlsxDocumentConverter CreateConverter() =>
        new(NullLogger<XlsxDocumentConverter>.Instance, new AttachmentOptions { MaxFileBytes = OneMegabyte });

    private static Task<ConversionResult> ConvertAsync(byte[] xlsx, int maxEstimatedTokens = GenerousTokenCap) =>
        CreateConverter().ConvertAsync(
            new ConversionRequest(Guid.NewGuid(), "regneark.xlsx", AttachmentContentTypes.Xlsx.ContentType, new MemoryStream(xlsx), maxEstimatedTokens),
            CancellationToken.None);

    [Fact]
    public void The_converter_handles_the_xlsx_content_type()
    {
        var converter = CreateConverter();

        Assert.Equal([AttachmentContentTypes.Xlsx.ContentType], converter.ContentTypes);
    }

    [Fact]
    public async Task An_xlsx_with_text_becomes_markdown_from_an_xlsx()
    {
        var xlsx = WithSheets(new TestSheet("Budsjett", TextRow(1, "Post")));

        var result = await ConvertAsync(xlsx);

        Assert.Equal(new ConversionResult.Converted("## Budsjett\n\nPost", ContentOrigin.Xlsx, null), result);
    }

    [Fact]
    public async Task An_xlsx_without_text_is_refused_as_empty()
    {
        var xlsx = WithSheetData(Row(1));

        var result = await ConvertAsync(xlsx);

        Assert.Equal(new ConversionResult.Rejected(ConversionRejections.EmptyXlsx), result);
    }

    [Fact]
    public async Task An_xlsx_with_text_only_in_hidden_sheets_is_refused_as_empty()
    {
        var xlsx = WithSheets(new TestSheet("Skjult", TextRow(1, "a"), "hidden"));

        var result = await ConvertAsync(xlsx);

        Assert.Equal(new ConversionResult.Rejected(ConversionRejections.EmptyXlsx), result);
    }

    [Fact]
    public async Task A_file_that_is_not_a_zip_archive_is_refused_as_unreadable()
    {
        var xlsx = "Dette er ikke en Excel-fil."u8.ToArray();

        var result = await ConvertAsync(xlsx);

        Assert.Equal(new ConversionResult.Rejected(ConversionRejections.ErrorParsingXlsx), result);
    }

    // Passes the upload's signature check, since every zip starts with "PK".
    [Fact]
    public async Task A_zip_archive_that_is_not_a_workbook_is_refused_as_unreadable()
    {
        var xlsx = Zip(("notater.txt", "Ikke en Excel-fil"));

        var result = await ConvertAsync(xlsx);

        Assert.Equal(new ConversionResult.Rejected(ConversionRejections.ErrorParsingXlsx), result);
    }

    [Fact]
    public async Task An_xlsx_that_unpacks_to_gigabytes_is_refused_as_too_large()
    {
        const uint threeGigabytes = 3u * 1024 * OneMegabyte;
        var xlsx = WithDeclaredUncompressedSizes(WithSheetData(TextRow(1, "a")), ("xl/worksheets/sheet1.xml", threeGigabytes));

        var result = await ConvertAsync(xlsx);

        Assert.Equal(new ConversionResult.Rejected(ConversionRejections.XlsxTooLargeUncompressed), result);
    }

    [Fact]
    public async Task An_xlsx_with_more_text_than_the_token_cap_is_refused_as_too_many_tokens()
    {
        var xlsx = WithSheetData(TextRow(1, new string('a', 10_000)));

        var result = await ConvertAsync(xlsx, maxEstimatedTokens: 100);

        Assert.Equal(new ConversionResult.Rejected(ConversionRejections.TooManyTokens(100)), result);
    }
}
