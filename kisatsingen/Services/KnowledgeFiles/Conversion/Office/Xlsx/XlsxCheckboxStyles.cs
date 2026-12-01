using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using static kisatsingen.Services.KnowledgeFiles.Conversion.Office.OpenXmlValues;

namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// The cell styles that show a boolean as a checkbox (Insert > Checkbox in
// Excel 365). A style says so through the workbook's feature property bags:
//
//   cellXfs xf > extLst > xfComplement i="0"
//     -> the XFComplements bag's MappedFeaturePropertyBags, item 0: a bag ID
//     -> that XFComplement bag's XFControls: a bag ID
//     -> that XFControls bag's CellControl: a bag ID
//     -> a bag of type Checkbox.
//
// Bags are numbered by their order in the part. Elements are matched by name,
// so a link that is missing or points nowhere just means no checkbox.
internal static class XlsxCheckboxStyles
{
    private const string BagElement = "bag";
    private const string BagIdElement = "bagId";
    private const string ArrayElement = "a";
    private const string ComplementElement = "xfComplement";
    private const string TypeAttribute = "type";
    private const string KeyAttribute = "k";
    private const string IndexAttribute = "i";

    private const string ComplementsType = "XFComplements";
    private const string CheckboxType = "Checkbox";
    private const string MappedBagsKey = "MappedFeaturePropertyBags";
    private const string ControlsKey = "XFControls";
    private const string CellControlKey = "CellControl";

    public static HashSet<int> Of(Stylesheet? stylesheet, OpenXmlElement? featurePropertyBags)
    {
        var styles = new HashSet<int>();
        var bags = featurePropertyBags?.Elements().Where(element => element.LocalName == BagElement).ToList() ?? [];
        if (bags.Count == 0)
        {
            return styles;
        }

        var mappedBagIds = bags.FirstOrDefault(bag => AttributeOf(bag, TypeAttribute) == ComplementsType)?
            .Elements().FirstOrDefault(element => element.LocalName == ArrayElement && AttributeOf(element, KeyAttribute) == MappedBagsKey)?
            .Elements().Where(element => element.LocalName == BagIdElement)
            .ToList() ?? [];

        var index = 0;
        foreach (var style in stylesheet?.CellFormats?.Elements<CellFormat>() ?? [])
        {
            var complement = style.Descendants().FirstOrDefault(element => element.LocalName == ComplementElement);
            if (NumberOf(AttributeOf(complement, IndexAttribute)) is { } mapped && mapped < mappedBagIds.Count)
            {
                var controls = LinkedBag(bags, BagAt(bags, mappedBagIds[mapped]), ControlsKey);
                if (AttributeOf(LinkedBag(bags, controls, CellControlKey), TypeAttribute) == CheckboxType)
                {
                    styles.Add(index);
                }
            }

            index++;
        }

        return styles;
    }

    // The bag that bag's bagId with key points to.
    private static OpenXmlElement? LinkedBag(List<OpenXmlElement> bags, OpenXmlElement? bag, string key) =>
        bag?.Elements().FirstOrDefault(element => element.LocalName == BagIdElement && AttributeOf(element, KeyAttribute) == key) is { } bagId
            ? BagAt(bags, bagId)
            : null;

    private static OpenXmlElement? BagAt(List<OpenXmlElement> bags, OpenXmlElement bagId) =>
        NumberOf(bagId.InnerText) is { } index && index < bags.Count
            ? bags[index]
            : null;

    private static int? NumberOf(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
