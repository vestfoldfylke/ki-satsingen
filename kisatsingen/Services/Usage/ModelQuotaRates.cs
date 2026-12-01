namespace kisatsingen.Services.Usage;

// Every quota rate: token rates once per model id, shared by every use of that
// model, and fees once per search tool. Which rates a use gets is still chosen
// where its model is defined.
//
// Token rates are the provider's list price in USD per million tokens, so a
// quota unit is a millionth of a dollar at list price. Set once, not kept
// current: stored quota units keep the rates of their time, so a changed rate
// makes new spend count differently from stored spend and from the limit.
internal static class ModelQuotaRates
{
    // The search tool's own fee in USD per search × 1 000 000, billed on top of
    // the tokens of the model that runs it.
    public const decimal QuotaUnitsPerOpenAIWebSearch = 10_000m;

    // Input at the 30-minute cache write price: OpenAI writes uncached input to
    // the cache by default.
    public static readonly UsageQuotaRates GptLuna = new(
        QuotaUnitsPerInputToken: 0.125m,
        QuotaUnitsPerCachedInputToken: 0.01m,
        QuotaUnitsPerOutputToken: 0.5m);

    public static readonly UsageQuotaRates MistralLarge = new(
        QuotaUnitsPerInputToken: 0.7m,
        QuotaUnitsPerCachedInputToken: 0.07m,
        QuotaUnitsPerOutputToken: 2.1m);

    // No cached price listed, so cached input counts at the input price.
    public static readonly UsageQuotaRates MistralSmall = new(
        QuotaUnitsPerInputToken: 0.15m,
        QuotaUnitsPerCachedInputToken: 0.15m,
        QuotaUnitsPerOutputToken: 0.6m);
}
