using System.Globalization;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.TestPackage;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Builds the smallest .xlsx the Open XML SDK accepts, with sheets and the
// optional parts written as raw SpreadsheetML, so tests control exactly what
// Excel or another tool would write: cell types, references, styles.
internal static class TestXlsx
{
    public const string SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private const string RelationshipsNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string RelationshipTypes = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
    private const string SpreadsheetContentTypes = "application/vnd.openxmlformats-officedocument.spreadsheetml.";

    // SheetDataXml is the <row> elements inside <sheetData>. State is the
    // sheet's visibility as written in workbook.xml, such as "hidden".
    // Tables are the sheet's Excel tables (Insert > Table). MergedRanges are
    // ranges such as "A1:B1". DataValidationsXml is the <dataValidation>
    // elements of <dataValidations>; ExtensionsXml the <ext> elements of the
    // worksheet's extLst, where Excel writes a dropdown with its options on
    // another sheet.
    public sealed record TestSheet(
        string Name,
        string SheetDataXml,
        string? State = null,
        IReadOnlyList<TestTable>? Tables = null,
        IReadOnlyList<string>? MergedRanges = null,
        IReadOnlyList<TestHyperlink>? Hyperlinks = null,
        string? DataValidationsXml = null,
        string? ExtensionsXml = null);

    // Range as written in the table part, such as "A1:C4".
    public sealed record TestTable(string Name, string Range);

    // A link on Reference, such as "B2" or "B2:C3": to Url outside the
    // workbook, or to Location, a place in it, such as "Ark2!A1". With both,
    // Location is Url's #fragment, as Excel writes it.
    public sealed record TestHyperlink(string Reference, string? Url = null, string? Location = null);

    // The feature property bags Excel 365 writes for a workbook with
    // checkboxes, with the checkbox style's xfComplement i="0" pointing at them.
    public const string CheckboxFeaturePropertyBags =
        "<bag type=\"Checkbox\"/><bag type=\"XFControls\"><bagId k=\"CellControl\">0</bagId></bag>" +
        "<bag type=\"XFComplement\"><bagId k=\"XFControls\">1</bagId></bag>" +
        "<bag type=\"XFComplements\" extRef=\"XFComplementsMapperExtRef\"><a k=\"MappedFeaturePropertyBags\"><bagId>2</bagId></a></bag>";

    private const string FeaturePropertyBagsNamespace = "http://schemas.microsoft.com/office/spreadsheetml/2022/featurepropertybag";
    private const string FeaturePropertyBagsRelationshipType = "http://schemas.microsoft.com/office/2022/11/relationships/FeaturePropertyBag";
    private const string FeaturePropertyBagsContentType = "application/vnd.ms-excel.featurepropertybag+xml";

    public static byte[] WithSheetData(string sheetDataXml) => WithSheets(new TestSheet("Ark1", sheetDataXml));

    public static byte[] WithSheets(params TestSheet[] sheets) => WithParts(sheets);

    // sharedStrings is the <si> elements of sharedStrings.xml; styles the
    // elements inside <styleSheet>, such as <numFmts> and <cellXfs>;
    // featurePropertyBags the <bag> elements of featurePropertyBag.xml;
    // definedNames the <definedName> elements of workbook.xml.
    public static byte[] WithParts(
        IReadOnlyList<TestSheet> sheets,
        string? sharedStrings = null,
        string? styles = null,
        bool isDate1904 = false,
        string? featurePropertyBags = null,
        string? definedNames = null)
    {
        var parts = new List<(string Name, string Content)>();
        var relationships = new List<Relationship>();
        var overrides = new List<(string PartName, string ContentType)>
        {
            ("/xl/workbook.xml", SpreadsheetContentTypes + "sheet.main+xml")
        };

        var sheetElements = new List<string>();
        var tableCount = 0;
        for (var index = 0; index < sheets.Count; index++)
        {
            var sheet = sheets[index];
            var name = $"worksheets/sheet{index + 1}.xml";
            var relationshipId = $"rIdSheet{index + 1}";

            var sheetRelationships = new List<Relationship>();
            var tableRelationships = new List<Relationship>();
            foreach (var table in sheet.Tables ?? [])
            {
                tableCount++;
                var tableName = $"tables/table{tableCount}.xml";
                parts.Add(($"xl/{tableName}", $"<table xmlns=\"{SpreadsheetNamespace}\" id=\"{tableCount}\" name=\"{table.Name}\" displayName=\"{table.Name}\" ref=\"{table.Range}\"/>"));
                tableRelationships.Add(new Relationship($"rIdTable{tableCount}", RelationshipTypes + "table", $"../{tableName}"));
                overrides.Add(($"/xl/{tableName}", SpreadsheetContentTypes + "table+xml"));
            }

            var hyperlinkElements = new List<string>();
            foreach (var hyperlink in sheet.Hyperlinks ?? [])
            {
                if (hyperlink.Url is null)
                {
                    hyperlinkElements.Add($"<hyperlink ref=\"{hyperlink.Reference}\" location=\"{hyperlink.Location}\"/>");
                    continue;
                }

                var relationshipIdOfLink = $"rIdLink{sheetRelationships.Count + 1}";
                sheetRelationships.Add(new Relationship(relationshipIdOfLink, RelationshipTypes + "hyperlink", hyperlink.Url, IsExternal: true));
                var locationAttribute = hyperlink.Location is null ? "" : $" location=\"{hyperlink.Location}\"";
                hyperlinkElements.Add($"<hyperlink ref=\"{hyperlink.Reference}\" r:id=\"{relationshipIdOfLink}\"{locationAttribute}/>");
            }

            sheetRelationships.AddRange(tableRelationships);
            if (sheetRelationships.Count > 0)
            {
                parts.Add(($"xl/worksheets/_rels/sheet{index + 1}.xml.rels", Relationships([.. sheetRelationships])));
            }

            var mergeCells = sheet.MergedRanges is { Count: > 0 } merged
                ? $"<mergeCells count=\"{merged.Count}\">{string.Concat(merged.Select(range => $"<mergeCell ref=\"{range}\"/>"))}</mergeCells>"
                : "";
            var dataValidations = sheet.DataValidationsXml is null
                ? ""
                : $"<dataValidations>{sheet.DataValidationsXml}</dataValidations>";
            var extensions = sheet.ExtensionsXml is null
                ? ""
                : $"<extLst>{sheet.ExtensionsXml}</extLst>";
            var hyperlinks = hyperlinkElements.Count > 0
                ? $"<hyperlinks>{string.Concat(hyperlinkElements)}</hyperlinks>"
                : "";
            var tableParts = tableRelationships.Count == 0
                ? ""
                : $"<tableParts count=\"{tableRelationships.Count}\">{string.Concat(tableRelationships.Select(relationship => $"<tablePart r:id=\"{relationship.Id}\"/>"))}</tableParts>";

            parts.Add(($"xl/{name}", $"<worksheet xmlns=\"{SpreadsheetNamespace}\" xmlns:r=\"{RelationshipsNamespace}\"><sheetData>{sheet.SheetDataXml}</sheetData>{mergeCells}{dataValidations}{hyperlinks}{tableParts}{extensions}</worksheet>"));
            relationships.Add(new Relationship(relationshipId, RelationshipTypes + "worksheet", name));
            overrides.Add(($"/xl/{name}", SpreadsheetContentTypes + "worksheet+xml"));

            var state = sheet.State is null ? "" : $" state=\"{sheet.State}\"";
            sheetElements.Add($"<sheet name=\"{sheet.Name}\" sheetId=\"{index + 1}\"{state} r:id=\"{relationshipId}\"/>");
        }

        void AddPart(string? content, string name, string root, string relationshipType, string contentType)
        {
            if (content is null)
            {
                return;
            }

            parts.Add(($"xl/{name}", $"<{root} xmlns=\"{SpreadsheetNamespace}\">{content}</{root}>"));
            relationships.Add(new Relationship($"rIdPart{relationships.Count}", RelationshipTypes + relationshipType, name));
            overrides.Add(($"/xl/{name}", SpreadsheetContentTypes + contentType));
        }

        AddPart(sharedStrings, "sharedStrings.xml", "sst", "sharedStrings", "sharedStrings+xml");
        AddPart(styles, "styles.xml", "styleSheet", "styles", "styles+xml");
        if (featurePropertyBags is not null)
        {
            const string bagsName = "featurePropertyBag/featurePropertyBag.xml";
            parts.Add(($"xl/{bagsName}", $"<FeaturePropertyBags xmlns=\"{FeaturePropertyBagsNamespace}\">{featurePropertyBags}</FeaturePropertyBags>"));
            relationships.Add(new Relationship("rIdBags", FeaturePropertyBagsRelationshipType, bagsName));
            overrides.Add(($"/xl/{bagsName}", FeaturePropertyBagsContentType));
        }

        var workbookProperties = isDate1904 ? "<workbookPr date1904=\"1\"/>" : "";
        var workbookXml = $"<workbook xmlns=\"{SpreadsheetNamespace}\" xmlns:r=\"{RelationshipsNamespace}\">{workbookProperties}<sheets>{string.Concat(sheetElements)}</sheets>{(definedNames is null ? "" : $"<definedNames>{definedNames}</definedNames>")}</workbook>";

        parts.Add(("xl/workbook.xml", workbookXml));
        parts.Add(("xl/_rels/workbook.xml.rels", Relationships([.. relationships])));
        parts.Add(("_rels/.rels", Relationships(new Relationship("rId1", TransitionalOfficeDocument, "xl/workbook.xml"))));
        parts.Add(("[Content_Types].xml", ContentTypes(overrides)));

        return Zip([.. parts]);
    }

    // A row of inline strings from column A, as many tools other than Excel write them.
    public static string TextRow(int rowIndex, params string[] texts) =>
        Row(rowIndex, [.. texts.Select((text, index) => TextCell($"{ColumnLetter(index)}{rowIndex}", text))]);

    public static string Row(int rowIndex, params string[] cells) => $"<row r=\"{rowIndex}\">{string.Concat(cells)}</row>";

    public static string TextCell(string reference, string text) =>
        $"<c r=\"{reference}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{text}</t></is></c>";

    public static string NumberCell(string reference, string value, int? style = null) =>
        $"<c r=\"{reference}\"{(style is null ? "" : $" s=\"{style}\"")}><v>{value}</v></c>";

    public static string TypedCell(string reference, string type, string value) =>
        $"<c r=\"{reference}\" t=\"{type}\"><v>{value}</v></c>";

    public static string SharedStringCell(string reference, int index) => TypedCell(reference, "s", index.ToString(CultureInfo.InvariantCulture));

    // cellXfs with one style per number format ID, so style index i has formatIds[i].
    public static string CellStyles(params int[] formatIds) =>
        $"<cellXfs count=\"{formatIds.Length}\">{string.Concat(formatIds.Select(id => $"<xf numFmtId=\"{id}\"/>"))}</cellXfs>";

    // A font per style, so style index i has fonts[i]. A font is the elements
    // inside <font>, such as "<b/>" or "<i/><u/>".
    public static string FontStyles(params string[] fonts) =>
        $"<fonts count=\"{fonts.Length}\">{string.Concat(fonts.Select(font => $"<font>{font}</font>"))}</fonts>" +
        $"<cellXfs count=\"{fonts.Length}\">{string.Concat(fonts.Select((_, index) => $"<xf numFmtId=\"0\" fontId=\"{index}\"/>"))}</cellXfs>";

    // Style 1 is a checkbox, as Excel 365 writes it, for CheckboxFeaturePropertyBags.
    public const string CheckboxStyles =
        "<cellXfs count=\"2\"><xf numFmtId=\"0\"/><xf numFmtId=\"0\"><extLst>" +
        "<ext uri=\"{C7286773-470A-42A8-94C5-96B5CB345126}\" xmlns:xfpb=\"" + FeaturePropertyBagsNamespace + "\"><xfpb:xfComplement i=\"0\"/></ext>" +
        "</extLst></xf></cellXfs>";

    // A dropdown on reference, such as "B2" or "B2:B9 D4", with formula1 as
    // written in <dataValidations>, such as "\"Ja,Nei\"" or "$A$1:$A$3".
    public static string ListValidation(string reference, string formula) =>
        $"<dataValidation type=\"list\" allowBlank=\"1\" sqref=\"{reference}\"><formula1>{formula}</formula1></dataValidation>";

    // A dropdown as Excel writes one whose options are on another sheet:
    // in the worksheet's extLst, with formula and sqref as elements.
    public static string ListValidationExtension(string reference, string formula) =>
        "<ext uri=\"{CCE6A557-97BC-4b89-ADB6-D9C93CAAB3DF}\" xmlns:x14=\"http://schemas.microsoft.com/office/spreadsheetml/2009/9/main\">" +
        "<x14:dataValidations count=\"1\" xmlns:xm=\"http://schemas.microsoft.com/office/excel/2006/main\">" +
        $"<x14:dataValidation type=\"list\" allowBlank=\"1\"><x14:formula1><xm:f>{formula}</xm:f></x14:formula1><xm:sqref>{reference}</xm:sqref></x14:dataValidation>" +
        "</x14:dataValidations></ext>";

    public static string NumberFormat(int id, string formatCode) => $"<numFmts><numFmt numFmtId=\"{id}\" formatCode=\"{formatCode}\"/></numFmts>";

    private static string ColumnLetter(int index) => ((char)('A' + index)).ToString();

    private static string ContentTypes(IEnumerable<(string PartName, string ContentType)> overrides) =>
        $"""
         <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
         <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/>{string.Concat(overrides.Select(entry => $"<Override PartName=\"{entry.PartName}\" ContentType=\"{entry.ContentType}\"/>"))}</Types>
         """;
}
