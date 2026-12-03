using Xunit;
using static kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx.ConvertXlsx;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion.Office.Xlsx;

// Hand-built XML tests pass while workbooks from real tools still fail, so
// every workbook in Documents/ is converted and compared with the Markdown
// beside it. Only workbooks with nothing sensitive in them belong there.
//
// To add one: put the .xlsx in Documents/, review its conversion line by
// line, and save that as a .md with the same name.
public sealed class XlsxRealWorkbookTests
{
    private static readonly string DocumentsFolder = Path.Combine(AppContext.BaseDirectory, "Services", "KnowledgeFiles", "Conversion", "Office", "Xlsx", "Documents");

    public static TheoryData<string> DocumentNames()
    {
        var names = new TheoryData<string>();
        foreach (var path in Directory.EnumerateFiles(DocumentsFolder, "*.xlsx"))
        {
            names.Add(Path.GetFileNameWithoutExtension(path));
        }

        return names;
    }

    // The .md file's last newline is an editor's, not part of the Markdown.
    [Theory]
    [MemberData(nameof(DocumentNames))]
    public void A_real_workbook_converts_to_its_reviewed_markdown(string name)
    {
        var xlsx = File.ReadAllBytes(Path.Combine(DocumentsFolder, $"{name}.xlsx"));
        var expected = File.ReadAllText(Path.Combine(DocumentsFolder, $"{name}.md")).ReplaceLineEndings("\n").TrimEnd('\n');

        var markdown = ToMarkdown(xlsx);

        Assert.Equal(expected, markdown);
    }

    // The test above passes vacuously if the workbooks aren't copied to the output.
    [Fact]
    public void There_is_at_least_one_real_workbook_to_compare()
    {
        var names = DocumentNames();

        Assert.NotEmpty(names);
    }
}
