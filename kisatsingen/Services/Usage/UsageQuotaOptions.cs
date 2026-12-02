namespace kisatsingen.Services.Usage;

// Defaults in code, overridable per environment under this section name.
public sealed class UsageQuotaOptions
{
    public const string SectionName = "UsageQuota";

    // A guess until the calibration month shows real use. About $10 at the
    // list prices in ModelQuotaRates, which are not kept current: not a
    // budget, and not what a user costs.
    public long DefaultLimitQuotaUnits { get; init; } = 10_000_000;

    public void Validate()
    {
        if (DefaultLimitQuotaUnits <= 0)
        {
            throw new InvalidOperationException(
                $"'{SectionName}:DefaultLimitQuotaUnits' must be positive, but is {DefaultLimitQuotaUnits}: every user would have used up their quota. Check the '{SectionName}' section in configuration.");
        }
    }
}
