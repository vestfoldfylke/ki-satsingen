using kisatsingen.Data.Repositories;
using kisatsingen.Services.Chat;
using kisatsingen.Tests.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Data.Repositories;

public sealed class NewUsageRecordTests
{
    [Fact]
    public void A_web_search_row_counts_each_search_s_fee_on_top_of_the_search_model_s_tokens()
    {
        var usage = new MessageUsage(2_000, 400);

        var record = WebSearchRecord(usage, webSearchCount: 2);

        Assert.Equal(2_600, record.QuotaUnits);
    }

    [Fact]
    public void A_web_search_row_counts_its_searches_when_the_search_model_reported_no_counts()
    {
        var usage = new MessageUsage(null, null);

        var record = WebSearchRecord(usage, webSearchCount: 3);

        Assert.Equal(300, record.QuotaUnits);
    }

    private static NewUsageRecord WebSearchRecord(MessageUsage usage, int webSearchCount) =>
        NewUsageRecord.ForWebSearch(
            userId: Guid.NewGuid(),
            chatId: Guid.NewGuid(),
            turnId: Guid.NewGuid(),
            assistantId: null,
            provider: "OpenAI",
            modelId: "gpt-6-luna",
            usage: usage,
            quotaRates: TestQuotaRates.OnePerToken,
            quotaUnitsPerWebSearch: 100m,
            webSearchCount: webSearchCount);
}
