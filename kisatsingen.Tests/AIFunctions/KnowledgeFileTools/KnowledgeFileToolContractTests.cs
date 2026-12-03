using System.Globalization;
using System.Text.Json;
using kisatsingen.AIFunctions;
using kisatsingen.AIFunctions.KnowledgeFileTools;
using kisatsingen.Services.Attachments;
using kisatsingen.Services.KnowledgeFiles.Conversion;
using kisatsingen.Services.KnowledgeFiles.Reading;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace kisatsingen.Tests.AIFunctions.KnowledgeFileTools;

// What the code promises the model: tool names, arguments and result shapes,
// pinned in full. Wording is not pinned, so it can be tuned freely; texts are
// compared through their constants, and descriptions only have to exist and
// state the configured limits.
public sealed class KnowledgeFileToolContractTests
{
    private static readonly KnowledgeFileScope Scope = new(
        UserId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
        ChatId: Guid.Parse("22222222-2222-2222-2222-222222222222"),
        AssistantId: null);
    private static readonly Guid FileId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private const string Markdown = "# Notat\n\nHei.\n";

    private static IReadOnlyList<AIFunction> Tools(ContentOrigin? origin = ContentOrigin.TextFile, KnowledgeFileToolOptions? options = null) =>
        [.. new KnowledgeFileToolFactory(new FakeKnowledgeFileReader(Scope, FileId, Markdown, origin), options ?? new KnowledgeFileToolOptions())
            .Create(Scope)
            .Cast<AIFunction>()];

    private static IEnumerable<(string Name, string? Description)> ArgumentDescriptions(AIFunction tool) =>
        tool.JsonSchema.GetProperty("properties").EnumerateObject()
            .Select(argument => ($"{tool.Name}.{argument.Name}", argument.Value.TryGetProperty("description", out var description) ? description.GetString() : null));

    private static string DescribeArguments(AIFunction tool)
    {
        var required = tool.JsonSchema.TryGetProperty("required", out var names)
            ? names.EnumerateArray().Select(name => name.GetString()).ToHashSet()
            : [];

        var arguments = tool.JsonSchema.GetProperty("properties").EnumerateObject().Select(argument =>
        {
            var schema = argument.Value;
            var type = schema.GetProperty("type") is { ValueKind: JsonValueKind.Array } types
                ? string.Join("|", types.EnumerateArray().Select(entry => entry.GetString()))
                : schema.GetProperty("type").GetString();
            var requiredMark = required.Contains(argument.Name) ? " required" : "";
            var range = schema.TryGetProperty("minimum", out var minimum)
                ? $" {minimum.GetInt32()}..{(schema.TryGetProperty("maximum", out var maximum) && maximum.GetInt32() != int.MaxValue ? maximum.GetInt32().ToString(CultureInfo.InvariantCulture) : "")}"
                : "";
            return $"{argument.Name}: {type}{requiredMark}{range}";
        });

        return $"{tool.Name}({string.Join(", ", arguments)})";
    }

    private const string UnreadableArguments = "kunne ikke leses";

    // Through ToolInvoker, as FunctionInvokingChatClient calls the tools.
    private static async Task<string> InvokeAsync(string toolName, AIFunctionArguments arguments, ContentOrigin? origin = ContentOrigin.TextFile)
    {
        var tool = Tools(origin).Single(tool => tool.Name == toolName);
        var context = new FunctionInvocationContext { Function = tool, Arguments = arguments };
        return Assert.IsType<string>(await new ToolInvoker(NullLogger<ToolInvoker>.Instance).InvokeAsync(context, CancellationToken.None));
    }

    // In the form the provider adapter hands the tools: it parses the model's
    // JSON into a Dictionary<string, object?>, so a value is a JsonElement and
    // a JSON null is null.
    private static AIFunctionArguments Arguments(params (string Name, object? Value)[] values)
    {
        var arguments = new AIFunctionArguments();
        foreach (var (name, value) in values)
        {
            arguments[name] = value is null ? null : JsonSerializer.SerializeToElement(value);
        }

        return arguments;
    }

    [Fact]
    public void The_tools_are_list_files_get_outline_and_read_file()
    {
        Assert.Equal(["list_files", "get_outline", "read_file"], Tools().Select(tool => tool.Name));
    }

    [Fact]
    public void The_tool_names_are_the_names_of_the_tools_made()
    {
        Assert.Equal(Tools().Select(tool => tool.Name).ToHashSet(), KnowledgeFileToolFactory.ToolNames);
    }

    // Wording is free to change; what the code relies on is that every tool and
    // argument is described at all.
    [Fact]
    public void Every_tool_and_every_argument_has_a_description()
    {
        var undescribed = Tools()
            .SelectMany(tool => ArgumentDescriptions(tool).Prepend((Name: tool.Name, Description: tool.Description)))
            .Where(entry => string.IsNullOrWhiteSpace(entry.Description))
            .Select(entry => entry.Name);

        Assert.Empty(undescribed);
    }

    [Fact]
    public void The_descriptions_state_the_configured_read_cap_and_outline_depth()
    {
        var options = new KnowledgeFileToolOptions { MaxReadTokens = 1234, DefaultOutlineDepth = 5 };

        var tools = Tools(options: options);

        Assert.Contains("1234", tools.Single(tool => tool.Name == "read_file").Description);
        Assert.Contains("5", tools.Single(tool => tool.Name == "get_outline").Description);
    }

    // Names, types, ranges and what is required: what the model must send.
    // Argument descriptions are left out, so they can be reworded freely.
    [Fact]
    public void The_tool_arguments_are_pinned()
    {
        Assert.Equal(
            [
                "list_files()",
                "get_outline(fileId: string required, startLine: integer|null 1.., endLine: integer|null 1.., depth: integer|null 1..6)",
                "read_file(fileId: string required, startLine: integer|null 1.., endLine: integer|null 1..)"
            ],
            Tools().Select(DescribeArguments));
    }

    [Fact]
    public async Task The_list_files_result_shape_is_pinned()
    {
        var result = await InvokeAsync("list_files", Arguments());

        Assert.Equal(
            """{"files":[{"fileId":"11111111-1111-1111-1111-111111111111","source":"chat","fileName":"notat.md","lineCount":3,"estimatedTokens":1,"summary":"Utdrag."}]}""",
            result);
    }

    [Fact]
    public async Task The_get_outline_result_shape_is_pinned()
    {
        var result = await InvokeAsync("get_outline", Arguments(("fileId", FileId.ToString())));

        Assert.Equal(
            """{"fileId":"11111111-1111-1111-1111-111111111111","fileName":"notat.md","lineCount":3,"estimatedTokens":1,"entries":[{"startLine":1,"endLine":3,"kind":"heading","level":1,"title":"Notat"}]}""",
            result);
    }

    [Fact]
    public async Task The_read_file_result_shape_is_pinned()
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString()), ("startLine", 1), ("endLine", 3)));

        Assert.Equal(
            $$"""{"fileId":"11111111-1111-1111-1111-111111111111","fileName":"notat.md","startLine":1,"endLine":3,"lineCount":3,"contentNotice":"{{KnowledgeFileToolTexts.ContentNotice}}","content":"1\t# Notat\n2\t\n3\tHei."}""",
            result);
    }

    [Fact]
    public async Task The_read_file_result_for_a_file_too_large_for_one_read_is_pinned()
    {
        var reader = new FakeKnowledgeFileReader(Scope, FileId, "en\nto\ntre", estimatedTokenCount: 9_000);
        var tool = new KnowledgeFileToolFactory(reader, new KnowledgeFileToolOptions { MaxReadTokens = 8_000 }).Create(Scope).Cast<AIFunction>().Single(tool => tool.Name == "read_file");

        var result = await tool.InvokeAsync(Arguments(("fileId", FileId.ToString())));

        Assert.Equal(
            $$"""{"fileId":"11111111-1111-1111-1111-111111111111","fileName":"notat.md","lineCount":3,"estimatedTokens":9000,"continuation":"{{KnowledgeFileToolTexts.ReadTooLarge(9_000)}}"}""",
            result);
    }

    private const string Csv = "Navn;Alder\nKari;42\nOla;7";

    private static async Task<string> ReadCsvAsync(AIFunctionArguments arguments, int maxReadTokens = 8_000, int estimatedTokenCount = 1, string csv = Csv)
    {
        var reader = new FakeKnowledgeFileReader(Scope, FileId, csv, estimatedTokenCount: estimatedTokenCount, fileName: "data.csv", contentType: AttachmentContentTypes.Csv.ContentType);
        var tool = new KnowledgeFileToolFactory(reader, new KnowledgeFileToolOptions { MaxReadTokens = maxReadTokens }).Create(Scope).Cast<AIFunction>().Single(tool => tool.Name == "read_file");

        return Assert.IsType<string>(await tool.InvokeAsync(arguments));
    }

    [Fact]
    public async Task The_read_file_result_for_a_csv_read_past_its_first_line_is_pinned_with_the_header_line()
    {
        var result = await ReadCsvAsync(Arguments(("fileId", FileId.ToString()), ("startLine", 3), ("endLine", 3)));

        Assert.Equal(
            $$"""{"fileId":"11111111-1111-1111-1111-111111111111","fileName":"data.csv","startLine":3,"endLine":3,"lineCount":3,"csvHeader":"1\tNavn;Alder","contentNotice":"{{KnowledgeFileToolTexts.ContentNotice}}","content":"3\tOla;7"}""",
            result);
    }

    [Fact]
    public async Task A_csv_read_from_its_first_line_has_no_separate_header_line()
    {
        var result = await ReadCsvAsync(Arguments(("fileId", FileId.ToString()), ("startLine", 1), ("endLine", 2)));

        Assert.DoesNotContain("csvHeader", result);
    }

    [Fact]
    public async Task A_read_past_the_first_line_of_a_file_that_is_not_csv_has_no_header_line()
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString()), ("startLine", 2), ("endLine", 3)));

        Assert.DoesNotContain("csvHeader", result);
    }

    // The header is paid for out of the cap: without it both rows would fit.
    [Fact]
    public async Task The_header_line_of_a_csv_read_counts_against_the_read_cap()
    {
        var result = await ReadCsvAsync(Arguments(("fileId", FileId.ToString()), ("startLine", 2), ("endLine", 3)), maxReadTokens: 7);

        Assert.Contains(KnowledgeFileToolTexts.ReadContinuationCsv(nextLine: 3, endLine: 3), result);
    }

    [Fact]
    public async Task The_csv_header_line_is_the_first_line_that_is_not_blank_or_an_excel_sep_line()
    {
        var result = await ReadCsvAsync(Arguments(("fileId", FileId.ToString()), ("startLine", 4), ("endLine", 4)), csv: "sep=;\n\nNavn;Alder\nKari;42");

        Assert.Contains("\"csvHeader\":\"3\\tNavn;Alder\"", result);
    }

    // The estimate (24 characters, 8 tokens) leaves out the line numbers,
    // which bring the numbered read to 10 tokens.
    [Fact]
    public async Task A_whole_file_read_that_fits_by_its_estimate_is_not_cut_by_its_line_numbers()
    {
        var result = await ReadCsvAsync(Arguments(("fileId", FileId.ToString())), maxReadTokens: 8, estimatedTokenCount: 8);

        Assert.Contains("\"endLine\":3", result);
    }

    // get_outline is a way to stop early in a CSV, so a cut read only points onward.
    [Fact]
    public async Task A_cut_csv_read_points_only_to_the_next_read()
    {
        var result = await ReadCsvAsync(Arguments(("fileId", FileId.ToString()), ("startLine", 2), ("endLine", 3)), maxReadTokens: 7);

        Assert.DoesNotContain("get_outline", result);
    }

    // get_outline only splits a CSV into blocks of lines, so reading in ranges is the way in.
    [Fact]
    public async Task A_csv_too_large_for_one_read_is_answered_with_how_to_read_it_in_ranges()
    {
        var result = await ReadCsvAsync(Arguments(("fileId", FileId.ToString())), estimatedTokenCount: 9_000);

        Assert.Contains(KnowledgeFileToolTexts.ReadTooLargeCsv(9_000), result);
    }

    // Otherwise a large file could not be read at all.
    [Fact]
    public async Task A_range_of_a_file_too_large_for_one_read_is_read()
    {
        var reader = new FakeKnowledgeFileReader(Scope, FileId, "en\nto\ntre", estimatedTokenCount: 9_000);
        var tool = new KnowledgeFileToolFactory(reader, new KnowledgeFileToolOptions { MaxReadTokens = 8_000 }).Create(Scope).Cast<AIFunction>().Single(tool => tool.Name == "read_file");

        var result = await tool.InvokeAsync(Arguments(("fileId", FileId.ToString()), ("startLine", 2), ("endLine", 3)));

        Assert.Contains("\"content\":\"2\\tto\\n3\\ttre\"", Assert.IsType<string>(result));
    }

    [Fact]
    public async Task A_file_within_the_limit_whose_lines_still_do_not_fit_is_read_in_part()
    {
        var reader = new FakeKnowledgeFileReader(Scope, FileId, "en\nto\ntre", estimatedTokenCount: 1);
        var tool = new KnowledgeFileToolFactory(reader, new KnowledgeFileToolOptions { MaxReadTokens = 1 }).Create(Scope).Cast<AIFunction>().Single(tool => tool.Name == "read_file");

        var result = await tool.InvokeAsync(Arguments(("fileId", FileId.ToString())));

        Assert.Contains(KnowledgeFileToolTexts.ReadContinuation(nextLine: 2, endLine: 3), Assert.IsType<string>(result));
    }

    [Fact]
    public async Task A_read_up_to_an_end_without_a_start_reads_from_the_first_line()
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString()), ("endLine", 2)));

        Assert.Contains("\"content\":\"1\\t# Notat\\n2\\t\"", result);
    }

    [Fact]
    public async Task A_read_without_a_range_returns_the_whole_file_when_it_fits()
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString())));

        Assert.Contains("\"content\":\"1\\t# Notat\\n2\\t\\n3\\tHei.\"", result);
    }

    [Fact]
    public async Task The_error_result_shape_is_pinned()
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", Guid.NewGuid().ToString()), ("startLine", 1), ("endLine", 3)));

        Assert.Equal(
            $$"""{"reason":"FileNotFound","error":"{{KnowledgeFileToolTexts.FileNotFound}}"}""",
            result);
    }

    [Fact]
    public async Task A_file_whose_origin_this_build_does_not_know_still_gets_an_origin_note()
    {
        var result = await InvokeAsync("list_files", Arguments(), origin: null);

        Assert.Contains($"\"originNote\":\"{KnowledgeFileToolTexts.OriginNote(null)}\"", result);
    }

    [Theory]
    [InlineData("budsjett.md")]
    [InlineData(null)]
    public async Task A_malformed_or_null_file_id_is_answered_like_an_unknown_one(string? fileId)
    {
        var result = await InvokeAsync("get_outline", Arguments(("fileId", fileId)));

        Assert.Contains(KnowledgeFileToolTexts.FileNotFound, result);
    }

    [Fact]
    public async Task Line_numbers_sent_as_strings_are_accepted()
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString()), ("startLine", "3"), ("endLine", "3")));

        Assert.Contains("\"content\":\"3\\tHei.\"", result);
    }

    [Fact]
    public async Task A_line_number_below_1_is_refused_with_what_to_send()
    {
        const int start = 0;

        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString()), ("startLine", start), ("endLine", 3)));

        Assert.Contains(KnowledgeFileToolTexts.InvalidLineNumber, result);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData(1.5)]
    public async Task A_line_number_that_is_not_an_integer_is_refused_as_unreadable(object start)
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString()), ("startLine", start), ("endLine", 3)));

        Assert.Contains($"Argumentene til read_file {UnreadableArguments}", result);
    }

    [Fact]
    public async Task An_explicit_null_for_an_optional_argument_means_its_default()
    {
        var result = await InvokeAsync("get_outline", Arguments(("fileId", FileId.ToString()), ("startLine", null), ("endLine", null), ("depth", null)));

        Assert.Contains("\"title\":\"Notat\"", result);
    }

    [Fact]
    public async Task A_read_from_a_start_without_an_end_reads_to_the_end_of_the_file()
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString()), ("startLine", 2)));

        Assert.Contains("\"content\":\"2\\t\\n3\\tHei.\"", result);
    }

    [Fact]
    public async Task A_range_that_ends_before_it_starts_is_refused()
    {
        var result = await InvokeAsync("read_file", Arguments(("fileId", FileId.ToString()), ("startLine", 3), ("endLine", 1)));

        Assert.Contains(KnowledgeFileToolTexts.EndBeforeStart, result);
    }

    [Fact]
    public async Task A_start_past_the_last_line_is_refused_with_the_files_line_count()
    {
        var result = await InvokeAsync("get_outline", Arguments(("fileId", FileId.ToString()), ("startLine", 10)));

        Assert.Contains(KnowledgeFileToolTexts.StartPastLastLine(3), result);
    }

    [Fact]
    public async Task A_capped_outline_names_every_argument_of_the_next_call_including_the_defaults()
    {
        var reader = new FakeKnowledgeFileReader(Scope, FileId, "# A\n# B\n# C");
        var tool = new KnowledgeFileToolFactory(reader, new KnowledgeFileToolOptions { MaxOutlineEntries = 1 }).Create(Scope).Cast<AIFunction>().Single(tool => tool.Name == "get_outline");

        var result = await tool.InvokeAsync(Arguments(("fileId", FileId.ToString())));

        Assert.Contains(KnowledgeFileToolTexts.OutlineContinuation(shownCount: 1, nextLine: 2, endLine: 3, depth: 2), Assert.IsType<string>(result));
    }

    [Fact]
    public async Task A_cut_read_names_the_next_start_and_the_end_clamped_to_the_file()
    {
        var reader = new FakeKnowledgeFileReader(Scope, FileId, "en\nto\ntre");
        var tool = new KnowledgeFileToolFactory(reader, new KnowledgeFileToolOptions { MaxReadTokens = 1 }).Create(Scope).Cast<AIFunction>().Single(tool => tool.Name == "read_file");

        var result = await tool.InvokeAsync(Arguments(("fileId", FileId.ToString()), ("startLine", 1), ("endLine", 50)));

        Assert.Contains(KnowledgeFileToolTexts.ReadContinuation(nextLine: 2, endLine: 3), Assert.IsType<string>(result));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public async Task A_depth_outside_1_to_6_is_refused(int depth)
    {
        var result = await InvokeAsync("get_outline", Arguments(("fileId", FileId.ToString()), ("depth", depth)));

        Assert.Contains(KnowledgeFileToolTexts.InvalidDepth, result);
    }

    [Fact]
    public async Task An_outline_without_a_depth_shows_the_configured_default_depth()
    {
        var reader = new FakeKnowledgeFileReader(Scope, FileId, "# A\n## B\n");
        var tool = new KnowledgeFileToolFactory(reader, new KnowledgeFileToolOptions { DefaultOutlineDepth = 1 }).Create(Scope).Cast<AIFunction>().Single(tool => tool.Name == "get_outline");

        var result = Assert.IsType<string>(await tool.InvokeAsync(Arguments(("fileId", FileId.ToString()))));

        Assert.Contains("\"title\":\"A\"", result);
        Assert.DoesNotContain("\"title\":\"B\"", result);
    }
}
