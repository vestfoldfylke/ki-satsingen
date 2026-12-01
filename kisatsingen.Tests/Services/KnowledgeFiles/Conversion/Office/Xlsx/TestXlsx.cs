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
    // Tables are the sheet's Excel tables (Insert > Table).
    public sealed record TestSheet(string Name, string SheetDataXml, string? State = null, IReadOnlyList<TestTable>? Tables = null);

    // Range as written in the table part, such as "A1:C4".
    public sealed record TestTable(string Name, string Range);

    public static byte[] WithSheetData(string sheetDataXml) => WithSheets(new TestSheet("Ark1", sheetDataXml));

    public static byte[] WithSheets(params TestSheet[] sheets) => WithParts(sheets);

    // sharedStrings is the <si> elements of sharedStrings.xml; styles the
    // elements inside <styleSheet>, such as <numFmts> and <cellXfs>.
    public static byte[] WithParts(IReadOnlyList<TestSheet> sheets, string? sharedStrings = null, string? styles = null, bool isDate1904 = false)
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

            var tableRelationships = new List<Relationship>();
            foreach (var table in sheet.Tables ?? [])
            {
                tableCount++;
                var tableName = $"tables/table{tableCount}.xml";
                parts.Add(($"xl/{tableName}", $"<table xmlns=\"{SpreadsheetNamespace}\" id=\"{tableCount}\" name=\"{table.Name}\" displayName=\"{table.Name}\" ref=\"{table.Range}\"/>"));
                tableRelationships.Add(new Relationship($"rIdTable{tableCount}", RelationshipTypes + "table", $"../{tableName}"));
                overrides.Add(($"/xl/{tableName}", SpreadsheetContentTypes + "table+xml"));
            }

            var tableParts = tableRelationships.Count == 0
                ? ""
                : $"<tableParts count=\"{tableRelationships.Count}\">{string.Concat(tableRelationships.Select(relationship => $"<tablePart r:id=\"{relationship.Id}\"/>"))}</tableParts>";
            if (tableRelationships.Count > 0)
            {
                parts.Add(($"xl/worksheets/_rels/sheet{index + 1}.xml.rels", Relationships([.. tableRelationships])));
            }

            parts.Add(($"xl/{name}", $"<worksheet xmlns=\"{SpreadsheetNamespace}\" xmlns:r=\"{RelationshipsNamespace}\"><sheetData>{sheet.SheetDataXml}</sheetData>{tableParts}</worksheet>"));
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

        var workbookProperties = isDate1904 ? "<workbookPr date1904=\"1\"/>" : "";
        var workbookXml = $"<workbook xmlns=\"{SpreadsheetNamespace}\" xmlns:r=\"{RelationshipsNamespace}\">{workbookProperties}<sheets>{string.Concat(sheetElements)}</sheets></workbook>";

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

    public static string NumberFormat(int id, string formatCode) => $"<numFmts><numFmt numFmtId=\"{id}\" formatCode=\"{formatCode}\"/></numFmts>";

    private static string ColumnLetter(int index) => ((char)('A' + index)).ToString();

    private static string ContentTypes(IEnumerable<(string PartName, string ContentType)> overrides) =>
        $"""
         <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
         <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/>{string.Concat(overrides.Select(entry => $"<Override PartName=\"{entry.PartName}\" ContentType=\"{entry.ContentType}\"/>"))}</Types>
         """;
}
