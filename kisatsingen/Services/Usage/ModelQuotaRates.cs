namespace kisatsingen.Services.Usage;

// Every quota rate: token rates once per model id, shared by every use of that
// model, and fees once per search tool. Which rates a use gets is still chosen
// where its model is defined.
//
// A quota unit is a millionth of a dollar at the list price a model had when
// its rates were set here. That defines the unit; how close it is to today's
// prices is not kept up.
//
// Setting a model's rates:
// - A provider's model: copy the price page's USD per million tokens straight
//   in, with no conversion. "$0.125 / 1M input tokens" is an input rate of
//   0.125m, since a quota unit is a millionth of a dollar.
// - A model without a list price (self-hosted): we choose the rates, relative
//   to the other models. A decision about the quota, not a price.
//
// NOT A PRICE LIST. Updated when asked, not maintained: nobody updates these
// when prices change, nor checks them against invoices. Real costs are in the
// providers' dashboards. Stored quota units keep the rates of their time, so
// changing a rate makes new spend count differently from stored spend and
// from the limit: change one only as a deliberate decision about the quota.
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
