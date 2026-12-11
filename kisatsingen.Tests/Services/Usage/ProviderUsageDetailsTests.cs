using kisatsingen.Data.Entities;
using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class ProviderUsageDetailsTests
{
    [Fact]
    public void Counts_the_search_model_s_tokens_in_its_provider_s_input_and_output()
    {
        ProviderKindTokens[] tokens =
        [
            Tokens(UsageKind.ChatTurn, inputTokens: 100, estimatedInputTokens: 5, outputTokens: 10),
            Tokens(UsageKind.WebSearch, inputTokens: 20, outputTokens: 2, webSearchCount: 3),
        ];

        var details = Assert.Single(ProviderUsageDetails.ListPerProvider(tokens));

        Assert.Equal(
            (new InputTokenTotal(Reported: 120, Estimated: 5, Cached: null), new OutputTokenTotal(Reported: 12, Estimated: 0, Reasoning: null), 3L),
            (details.Input, details.Output, details.WebSearchCount));
    }

    [Fact]
    public void Keeps_the_conversion_tokens_apart_from_input_and_output()
    {
        ProviderKindTokens[] tokens =
        [
            Tokens(UsageKind.ChatTurn, inputTokens: 100, outputTokens: 10),
            Tokens(UsageKind.KnowledgeFileConversion, inputTokens: 40, estimatedInputTokens: 1, outputTokens: 7),
        ];

        var details = Assert.Single(ProviderUsageDetails.ListPerProvider(tokens));

        Assert.Equal((48L, 100L, 10L), (details.ConversionTokens, details.Input.Total, details.Output.Total));
    }

    [Fact]
    public void Leaves_cached_tokens_unknown_when_no_row_reported_them_but_keeps_a_reported_zero()
    {
        ProviderKindTokens[] tokens =
        [
            Tokens(UsageKind.ChatTurn, provider: "Mistral AI", inputTokens: 100),
            Tokens(UsageKind.ChatTurn, provider: "OpenAI", inputTokens: 100, cachedInputTokens: 0),
        ];

        var details = ProviderUsageDetails.ListPerProvider(tokens);

        Assert.Equal([null, 0L], details.Select(provider => provider.Input.Cached));
    }

    [Fact]
    public void Lists_the_provider_with_the_most_input_and_output_tokens_first()
    {
        ProviderKindTokens[] tokens =
        [
            Tokens(UsageKind.ChatTurn, provider: "Mistral AI", inputTokens: 100, outputTokens: 10),
            Tokens(UsageKind.ChatTurn, provider: "OpenAI", inputTokens: 200, outputTokens: 20),
        ];

        var details = ProviderUsageDetails.ListPerProvider(tokens);

        Assert.Equal(["OpenAI", "Mistral AI"], details.Select(provider => provider.Provider));
    }

    private static ProviderKindTokens Tokens(
        UsageKind kind,
        string provider = "OpenAI",
        long inputTokens = 0,
        long estimatedInputTokens = 0,
        long? cachedInputTokens = null,
        long outputTokens = 0,
        long webSearchCount = 0) =>
        new(provider, kind, inputTokens, estimatedInputTokens, cachedInputTokens, outputTokens, EstimatedOutputTokens: 0, ReasoningTokens: null, webSearchCount);
}
