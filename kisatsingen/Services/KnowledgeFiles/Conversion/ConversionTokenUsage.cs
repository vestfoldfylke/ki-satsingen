using kisatsingen.Services.Chat;
using kisatsingen.Services.Usage;

namespace kisatsingen.Services.KnowledgeFiles.Conversion;

// What a converter that calls a model spent, with the provider and model it is
// priced by, and how that model counts against the usage quota.
public sealed record ConversionTokenUsage(string Provider, string ModelId, MessageUsage Usage, UsageQuotaRates QuotaRates);
