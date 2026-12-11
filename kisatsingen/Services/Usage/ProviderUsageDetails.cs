using kisatsingen.Data.Entities;

namespace kisatsingen.Services.Usage;

// One provider's sums for one kind of usage. CachedInputTokens and
// ReasoningTokens are null when no row reported them, which is not the same
// as a reported 0: a provider that never reports them has no share to show.
public sealed record ProviderKindTokens(
    string Provider,
    UsageKind Kind,
    long InputTokens,
    long EstimatedInputTokens,
    long? CachedInputTokens,
    long OutputTokens,
    long EstimatedOutputTokens,
    long? ReasoningTokens,
    long WebSearchCount);

// Cached is part of Reported, never of Estimated: an estimate has no split.
public sealed record InputTokenTotal(long Reported, long Estimated, long? Cached)
{
    public long Total => Reported + Estimated;
}

// Reasoning is part of Reported, never of Estimated: an estimate has no split.
public sealed record OutputTokenTotal(long Reported, long Estimated, long? Reasoning)
{
    public long Total => Reported + Estimated;
}

// A provider's tokens and web searches in a span. Input and Output cover
// the chat turns and the web searches, whose search model is billed too;
// ConversionTokens is the file conversions' input and output together.
public sealed record ProviderUsageDetails(
    string Provider,
    InputTokenTotal Input,
    OutputTokenTotal Output,
    long ConversionTokens,
    long WebSearchCount)
{
    public static IReadOnlyList<ProviderUsageDetails> ListPerProvider(IReadOnlyCollection<ProviderKindTokens> tokens) =>
    [
        .. tokens
            .GroupBy(kind => kind.Provider)
            .Select(provider => Calculate(provider.Key, [.. provider]))
            .OrderByDescending(provider => provider.Input.Total + provider.Output.Total)
            .ThenBy(provider => provider.Provider, StringComparer.Ordinal),
    ];

    private static ProviderUsageDetails Calculate(string provider, IReadOnlyCollection<ProviderKindTokens> kinds)
    {
        var modelCalls = kinds.Where(kind => kind.Kind is UsageKind.ChatTurn or UsageKind.WebSearch).ToList();
        var conversions = kinds.Where(kind => kind.Kind == UsageKind.KnowledgeFileConversion).ToList();

        return new ProviderUsageDetails(
            provider,
            new InputTokenTotal(
                Reported: modelCalls.Sum(kind => kind.InputTokens),
                Estimated: modelCalls.Sum(kind => kind.EstimatedInputTokens),
                Cached: SumIfReported(modelCalls.Select(kind => kind.CachedInputTokens))),
            new OutputTokenTotal(
                Reported: modelCalls.Sum(kind => kind.OutputTokens),
                Estimated: modelCalls.Sum(kind => kind.EstimatedOutputTokens),
                Reasoning: SumIfReported(modelCalls.Select(kind => kind.ReasoningTokens))),
            ConversionTokens: conversions.Sum(kind =>
                kind.InputTokens + kind.EstimatedInputTokens + kind.OutputTokens + kind.EstimatedOutputTokens),
            WebSearchCount: kinds.Sum(kind => kind.WebSearchCount));
    }

    private static long? SumIfReported(IEnumerable<long?> sums)
    {
        var reported = sums.OfType<long>().ToList();
        return reported.Count == 0 ? null : reported.Sum();
    }
}
