using System.Text.Json;
using kisatsingen.AIFunctions.WebSearch;
using kisatsingen.Tests.Services.Usage;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OpenAI.Responses;
using Xunit;
using AiMessage = Microsoft.Extensions.AI.ChatMessage;

#pragma warning disable OPENAI001 // The Responses API is experimental in the OpenAI SDK.

namespace kisatsingen.Tests.AIFunctions.WebSearch;

// The tool against a scripted search model. The raw responses are built from
// OpenAI's wire JSON, so the billed count is pinned to the action types OpenAI
// documents, not to the SDK's internal classes.
public sealed class SearchWebToolTests
{
    private readonly FakeSearchClient _client = new();
    private readonly WebSearchQuota _quota = new();
    private readonly WarningCapture _logger = new();

    private AIFunction Tool(bool isWebSearchAllowed = true) =>
        SearchWebTool.Create(
            new WebSearchModel("openai", "search-under-test", TestQuotaRates.OnePerToken, TestQuotaRates.OnePerWebSearch, _client, new ChatOptions()),
            _quota,
            isWebSearchAllowed: isWebSearchAllowed,
            logger: _logger);

    private async Task<string> SearchAsync(string? query, CancellationToken ct = default) =>
        await SearchAsync(Tool(), query, ct);

    private static async Task<string> SearchAsync(AIFunction tool, string? query, CancellationToken ct = default)
    {
        var arguments = new AIFunctionArguments { ["query"] = query is null ? null : JsonSerializer.SerializeToElement(query) };
        return Assert.IsType<string>(await tool.InvokeAsync(arguments, ct));
    }

    [Fact]
    public void The_tool_is_search_web_with_one_required_query()
    {
        var schema = Tool().JsonSchema;

        Assert.Equal(
            ("search_web", "query", "string", "query"),
            (Tool().Name,
                Assert.Single(schema.GetProperty("properties").EnumerateObject()).Name,
                schema.GetProperty("properties").GetProperty("query").GetProperty("type").GetString(),
                Assert.Single(schema.GetProperty("required").EnumerateArray()).GetString()));
    }

    [Fact]
    public void The_description_states_the_search_limit()
    {
        Assert.Contains($"{WebSearchQuota.MaxSearchWebCallsPerTurn} searches", Tool().Description);
    }

    // The query leaves for OpenAI and a search engine, and the query's own
    // description is what the model reads while it writes one.
    [Fact]
    public void The_query_description_forbids_personal_data()
    {
        var queryDescription = Tool().JsonSchema.GetProperty("properties").GetProperty("query").GetProperty("description").GetString();

        Assert.Contains("Never include personal data", queryDescription);
    }

    [Fact]
    public void The_tool_description_says_not_to_search_for_a_private_person()
    {
        Assert.Contains("Do not search for a private person", Tool().Description);
    }

    [Fact]
    public async Task The_result_shape_is_pinned()
    {
        _client.Response = Answer(
            Text("Skyssgrensen er fire kilometer.",
                Citation("https://lovdata.no/forskrift", "Forskrift om skoleskyss"),
                Citation("https://www.vestfoldfylke.no/skyss", title: null)),
            SearchCall("skoleskyss grense"));

        var result = await SearchAsync("skoleskyss");

        Assert.Equal(
            $$"""{"queries":["skoleskyss grense"],"sources":[{"url":"https://lovdata.no/forskrift","title":"Forskrift om skoleskyss"},{"url":"https://www.vestfoldfylke.no/skyss"}],"contentNotice":"{{SearchWebTexts.ContentNotice}}","content":"Skyssgrensen er fire kilometer."}""",
            result);
    }

    [Fact]
    public async Task A_source_cited_twice_is_listed_once()
    {
        _client.Response = Answer(Text("Svar.",
            Citation("https://lovdata.no/forskrift", "Forskrift"),
            Citation("https://lovdata.no/forskrift", "Forskrift")));

        var result = await SearchAsync("skoleskyss");

        Assert.Single(JsonElement.Parse(result).GetProperty("sources").EnumerateArray());
    }

    [Fact]
    public async Task A_citation_with_an_empty_title_is_listed_without_a_title()
    {
        _client.Response = Answer(Text("Svar.", Citation("https://lovdata.no/forskrift", title: "")));

        var result = await SearchAsync("skoleskyss");

        Assert.Equal(
            """[{"url":"https://lovdata.no/forskrift"}]""",
            JsonElement.Parse(result).GetProperty("sources").GetRawText());
    }

    [Fact]
    public async Task A_citation_with_a_relative_link_is_left_out_of_the_sources()
    {
        _client.Response = Answer(Text("Svar.",
            new CitationAnnotation { Url = new Uri("forskrift", UriKind.Relative), Title = "Forskrift" }));

        var result = await SearchAsync("skoleskyss");

        Assert.Empty(JsonElement.Parse(result).GetProperty("sources").EnumerateArray());
    }

    [Fact]
    public async Task The_query_asked_is_shown_when_the_provider_names_none()
    {
        _client.Response = Answer(Text("Svar."));

        var result = await SearchAsync("skoleskyss");

        Assert.Equal(["skoleskyss"], JsonElement.Parse(result).GetProperty("queries").EnumerateArray().Select(query => query.GetString()));
    }

    // Otherwise the query asked would be shown in its place, and a broken
    // mapping would look like a working one.
    [Fact]
    public async Task Searches_whose_queries_cannot_be_read_are_warned_about()
    {
        _client.Response = Answer(Text("Svar."), raw: RawSearchResponse.WithActions("""{"type":"search"}"""));

        await SearchAsync("skoleskyss");

        Assert.Single(_logger.Warnings);
    }

    [Fact]
    public async Task An_answer_without_searches_is_not_warned_about()
    {
        _client.Response = Answer(Text("Svar."), raw: RawSearchResponse.WithActions());

        await SearchAsync("skoleskyss");

        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public async Task Only_search_actions_are_counted_as_billed_searches()
    {
        _client.Response = Answer(Text("Svar."), raw: RawSearchResponse.WithActions(
            """{"type":"search","query":"skoleskyss"}""",
            """{"type":"open_page","url":"https://lovdata.no/forskrift"}""",
            """{"type":"find_in_page","url":"https://lovdata.no/forskrift","pattern":"kilometer"}""",
            """{"type":"search","query":"skyssgrense"}"""));

        await SearchAsync("skoleskyss");

        Assert.Equal(2, _quota.BilledSearches);
    }

    [Fact]
    public async Task A_search_call_with_an_action_type_openai_does_not_document_is_counted_as_billed()
    {
        _client.Response = Answer(Text("Svar."), raw: RawSearchResponse.WithActions("""{"type":"search_preview","query":"skoleskyss"}"""));

        await SearchAsync("skoleskyss");

        Assert.Equal(1, _quota.BilledSearches);
    }

    [Fact]
    public async Task A_search_call_whose_action_cannot_be_read_is_counted_as_billed()
    {
        _client.Response = Answer(Text("Svar."), raw: RawSearchResponse.WithActions(actionJsons: [null]));

        await SearchAsync("skoleskyss");

        Assert.Equal(1, _quota.BilledSearches);
    }

    [Fact]
    public async Task Without_the_raw_openai_response_every_search_call_is_counted_as_billed()
    {
        _client.Response = Answer(Text("Svar."), SearchCall("skoleskyss"), SearchCall("skyssgrense"));

        await SearchAsync("skoleskyss");

        Assert.Equal(2, _quota.BilledSearches);
    }

    [Fact]
    public async Task The_tokens_of_every_search_in_the_turn_are_added_together()
    {
        _client.Response = Answer(Text("Svar."), usage: new UsageDetails { InputTokenCount = 100, OutputTokenCount = 20 });

        await SearchAsync("skoleskyss");
        await SearchAsync("skyssgrense");

        Assert.Equal((200L, 40L), (_quota.Usage?.InputTokens, _quota.Usage?.OutputTokens));
    }

    [Theory]
    [InlineData("https://lovdata.no/forskrift")]
    [InlineData("www.lovdata.no")]
    [InlineData("lovdata.no/forskrift skoleskyss")]
    [InlineData("evil.example?x=hemmelig")]
    [InlineData("evil.example:8080")]
    [InlineData("203.0.113.5/x?d=hemmelig")]
    [InlineData("10.0.0.1:8080")]
    [InlineData("[2606:4700::1111]/collect?d=hemmelig")]
    [InlineData("ola@[2001:db8::1]")]
    [InlineData("[a]@[2606:4700::1111]/collect?d=hemmelig")]
    [InlineData("evil.example%2Fp%3Fd%3Dhemmelig")]
    [InlineData("evil.example\\p")]
    [InlineData("ola@evil.example")]
    [InlineData("site:evil.example?x=hemmelig")]
    public async Task A_query_with_a_web_address_is_refused_without_searching(string query)
    {
        var result = await SearchAsync(query);

        Assert.Equal(($$"""{"reason":"WebAddressInQuery","error":"{{SearchWebTexts.WebAddressRefused}}"}""", 0), (result, _client.CallCount));
    }

    [Theory]
    [InlineData("site:lovdata.no skoleskyss")]
    [InlineData("budsjett 2025/2026")]
    [InlineData("åpningstider kl. 10:30")]
    [InlineData("åpningstider kl.12:00")]
    [InlineData("satser 1.000/mnd")]
    [InlineData("pause 12.30/13.00")]
    [InlineData("frist 01.08.2026:")]
    [InlineData("tilskudd 1.000.000/år")]
    [InlineData("økning 50%")]
    public async Task A_query_without_a_web_address_is_searched(string query)
    {
        _client.Response = Answer(Text("Svar."));

        await SearchAsync(query);

        Assert.Equal(1, _client.CallCount);
    }

    [Theory]
    [InlineData("skoleskyss 01019012480")]
    [InlineData("41019012393")]
    [InlineData("elev 150585 32107")]
    [InlineData("elev 010190-12480")]
    [InlineData("01019012499")]
    public async Task A_query_with_a_national_identity_number_is_refused_without_searching(string query)
    {
        var result = await SearchAsync(query);

        Assert.Equal(($$"""{"reason":"NationalIdentityNumberInQuery","error":"{{SearchWebTexts.NationalIdentityNumberRefused}}"}""", 0), (result, _client.CallCount));
    }

    [Theory]
    [InlineData("saksnummer 12345678901")]
    [InlineData("01019012300")]
    [InlineData("01019012481")]
    public async Task A_query_with_eleven_digits_that_fail_the_check_digits_is_searched(string query)
    {
        _client.Response = Answer(Text("Svar."));

        await SearchAsync(query);

        Assert.Equal(1, _client.CallCount);
    }

    [Theory]
    [InlineData("referanse 010190124801")]
    [InlineData("referanse 101019012480")]
    public async Task A_valid_national_identity_number_inside_a_longer_number_is_searched(string query)
    {
        _client.Response = Answer(Text("Svar."));

        await SearchAsync(query);

        Assert.Equal(1, _client.CallCount);
    }

    [Fact]
    public async Task A_search_while_search_is_off_is_refused_without_searching()
    {
        var result = await SearchAsync(Tool(isWebSearchAllowed: false), "skoleskyss");

        Assert.Equal(($$"""{"reason":"SearchIsOff","error":"{{SearchWebTexts.SearchIsOff}}"}""", 0), (result, _client.CallCount));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task An_empty_query_is_refused_without_searching(string? query)
    {
        var result = await SearchAsync(query);

        Assert.Equal(($$"""{"reason":"EmptyQuery","error":"{{SearchWebTexts.EmptyQuery}}"}""", 0), (result, _client.CallCount));
    }

    [Fact]
    public async Task A_search_over_the_limit_is_refused_without_searching()
    {
        _client.Response = Answer(Text("Svar."));
        for (var search = 0; search < WebSearchQuota.MaxSearchWebCallsPerTurn; search++)
        {
            await SearchAsync("skoleskyss");
        }

        var result = await SearchAsync("skoleskyss");

        Assert.Equal(
            ($$"""{"reason":"SearchLimitReached","error":"{{SearchWebTexts.LimitReached(WebSearchQuota.MaxSearchWebCallsPerTurn)}}"}""", WebSearchQuota.MaxSearchWebCallsPerTurn),
            (result, _client.CallCount));
    }

    [Fact]
    public async Task A_failed_search_counts_towards_the_limit()
    {
        _client.Failure = new HttpRequestException("Provider down.");
        for (var search = 0; search < WebSearchQuota.MaxSearchWebCallsPerTurn; search++)
        {
            await SearchAsync("skoleskyss");
        }

        var result = await SearchAsync("skoleskyss");

        Assert.Contains(SearchWebTexts.LimitReached(WebSearchQuota.MaxSearchWebCallsPerTurn), result);
    }

    [Fact]
    public async Task A_failing_provider_is_answered_as_not_available()
    {
        _client.Failure = new HttpRequestException("Provider down.");

        var result = await SearchAsync("skoleskyss");

        Assert.Equal($$"""{"reason":"SearchUnavailable","error":"{{SearchWebTexts.NotAvailable}}"}""", result);
    }

    // What the SDK throws when its own timeout runs out, while the turn goes on.
    [Fact]
    public async Task A_provider_timeout_is_answered_as_not_available()
    {
        _client.Failure = new TaskCanceledException("The request timed out.");

        var result = await SearchAsync("skoleskyss");

        Assert.Equal($$"""{"reason":"SearchUnavailable","error":"{{SearchWebTexts.NotAvailable}}"}""", result);
    }

    [Fact]
    public async Task A_search_stopped_by_the_user_is_cancelled_rather_than_answered()
    {
        using var stop = new CancellationTokenSource();
        _client.Failure = new OperationCanceledException(stop.Token);
        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SearchAsync("skoleskyss", stop.Token));
    }

    [Fact]
    public async Task A_search_without_text_is_answered_as_no_result()
    {
        _client.Response = Answer(Text("  "));

        var result = await SearchAsync("skoleskyss");

        Assert.Equal($$"""{"reason":"NoSearchResult","error":"{{SearchWebTexts.NoResult}}"}""", result);
    }

    [Fact]
    public void A_factory_without_a_search_model_starts_no_search()
    {
        var factory = new SearchWebToolFactory(model: null, NullLogger<SearchWebToolFactory>.Instance);

        Assert.Null(factory.StartTurn(access: WebSearchAccess.Allowed));
    }

    private static TextContent Text(string text, params CitationAnnotation[] citations) =>
        new(text) { Annotations = [.. citations] };

    private static CitationAnnotation Citation(string url, string? title) =>
        new() { Url = new Uri(url), Title = title };

    private static WebSearchToolCallContent SearchCall(string query) =>
        new(callId: $"ws-{query}") { Queries = [query] };

    private static ChatResponse Answer(TextContent text, params WebSearchToolCallContent[] calls) =>
        Answer(text, raw: null, usage: null, calls);

    private static ChatResponse Answer(TextContent text, ResponseResult? raw = null, UsageDetails? usage = null, params WebSearchToolCallContent[] calls) =>
        new(new AiMessage(ChatRole.Assistant, [.. calls, text])) { RawRepresentation = raw, Usage = usage };

    private sealed class WarningCapture : ILogger
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }
}
