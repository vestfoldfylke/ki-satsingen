using DocumentFormat.OpenXml;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office;

// Values from a file, read without throwing: .Value throws on a value the
// SDK can't parse, such as w:val="abc", so HasValue is checked first.
internal static class OpenXmlValues
{
    // Null when absent or not a number.
    public static int? ValueOf(Int32Value? number) => number is { HasValue: true }
        ? number.Value
        : null;

    // Null when absent or not a number.
    public static uint? ValueOf(UInt32Value? number) => number is { HasValue: true }
        ? number.Value
        : null;

    // Null when absent or not a number.
    public static long? ValueOf(IntegerValue? number) => number is { HasValue: true }
        ? number.Value
        : null;

    // An attribute by local name, or null. GetAttribute throws for a missing
    // attribute; this reads both declared and unknown ones, so it also works
    // on elements the SDK has no class for.
    public static string? AttributeOf(OpenXmlElement? element, string localName) =>
        element?.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == localName).Value;
}
