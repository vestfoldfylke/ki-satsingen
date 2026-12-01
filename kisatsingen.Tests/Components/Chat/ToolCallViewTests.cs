using System.Text.Json;
using kisatsingen.AIFunctions;
using kisatsingen.AIFunctions.KnowledgeFileTools;
using kisatsingen.AIFunctions.WebSearch;
using kisatsingen.Components.Chat;
using kisatsingen.Services.Chat;
using kisatsingen.Services.GeneratedFiles;
using kisatsingen.Services.Presentations;
using Xunit;

namespace kisatsingen.Tests.Components.Chat;

public sealed class ToolCallViewTests
{
    public static TheoryData<string> ToolNamesTheChatOffers =>
        new([.. FileGenerationTools.All.Select(tool => tool.Name), .. KnowledgeFileToolFactory.ToolNames, .. SearchWebToolFactory.ToolNames]);

    [Fact]
    public void A_read_of_part_of_a_file_is_titled_with_the_lines_read_and_the_line_count()
    {
        var view = Build("read_file", """{"fileName":"Budsjett.xlsx","startLine":1,"endLine":80,"lineCount":400,"content":""}""");

        Assert.Equal("Leste linje 1 til 80 av 400 i «Budsjett.xlsx»", view.Title);
    }

    [Fact]
    public void A_read_of_every_line_is_titled_as_the_whole_file()
    {
        var view = Build("read_file", """{"fileName":"skjermbilde.png","startLine":1,"endLine":12,"lineCount":12,"content":""}""");

        Assert.Equal("Leste hele «skjermbilde.png»", view.Title);
    }

    [Fact]
    public void A_read_of_every_line_with_a_cut_line_is_not_titled_as_the_whole_file()
    {
        var content = $"1\tKort.\n2\tLang{KnowledgeFileToolTexts.LineCutMarker(shownCharacters: 4, totalCharacters: 3_000)}";
        var result = JsonSerializer.Serialize(new { fileName = "notat.md", startLine = 1, endLine = 2, lineCount = 2, content });

        var view = Build("read_file", result);

        Assert.Equal("Leste linje 1 til 2 av 2 i «notat.md» (lange linjer er kuttet)", view.Title);
    }

    [Fact]
    public void A_read_of_a_file_too_large_for_one_read_says_the_ai_reads_parts_of_it_instead()
    {
        var view = Build("read_file", """{"fileName":"rapport.pdf","lineCount":4210,"estimatedTokens":48000,"continuation":"Bruk get_outline."}""");

        Assert.Equal(
            ("«rapport.pdf» er for stor til å leses på én gang", "KI-en leser vanligvis heller de relevante delene."),
            (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_finished_read_shows_the_content_without_line_numbers()
    {
        var view = Build("read_file", """{"fileName":"notat.md","startLine":1,"endLine":3,"content":"1\t# Notat\n2\t\n3\tHei."}""");

        Assert.Equal("# Notat\n\nHei.", view.UserFriendlyResult);
    }

    [Theory]
    [InlineData("""{"startLine":1,"endLine":80}""")]
    [InlineData("""{"fileName":"notat.md","startLine":1,"endLine":2}""")]
    public void A_finished_read_missing_what_its_texts_need_falls_back_to_the_plain_title(string result)
    {
        var view = Build("read_file", result);

        Assert.Equal(("Leste filen", null), (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_finished_outline_whose_result_lacks_the_entries_falls_back_instead_of_failing()
    {
        var view = Build("get_outline", """{"fileName":"notat.md"}""");

        Assert.Equal(("Laget innholdsfortegnelse", null), (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void An_outline_without_entries_says_it_is_empty()
    {
        var view = Build("get_outline", """{"fileName":"notat.md","entries":[]}""");

        Assert.Equal("Innholdsfortegnelsen er tom", view.UserFriendlyResult);
    }

    [Fact]
    public void A_refusal_is_titled_with_its_reason_and_says_what_happens_next()
    {
        var view = Build("read_file", """{"reason":"InvalidLineRange","error":"Filen har 12 linjer. Velg startLine mellom 1 og 12."}""");

        Assert.Equal(
            (ToolOutcome.Refused,
                "KI-en ba om en del av filen som ikke finnes",
                "KI-en får vite hva som var feil, og retter det vanligvis selv."),
            (view.Outcome, view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_refusal_whose_reason_does_not_say_what_happened_is_titled_with_what_the_tool_could_not_do()
    {
        var view = Build("read_file", """{"reason":"InvalidArguments","error":"Argumentene til read_file kunne ikke leses."}""");

        Assert.Equal(
            ("Kunne ikke lese filen", "KI-en gjorde en feil, men retter det vanligvis selv."),
            (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_refusal_stored_without_a_reason_is_titled_with_what_the_tool_could_not_do()
    {
        var view = Build("read_file", """{"error":"Fant ikke filen."}""");

        Assert.Equal(
            (ToolOutcome.Refused, "Kunne ikke lese filen", (string?)null),
            (view.Outcome, view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_finished_outline_lists_its_entries_with_their_lines()
    {
        var view = Build("get_outline", """
            {"fileName":"notat.md","entries":[
                {"startLine":1,"endLine":3,"kind":"heading","level":1,"title":"Notat"},
                {"startLine":2,"endLine":3,"kind":"heading","level":2,"title":"Del"}]}
            """);

        Assert.Equal("Notat (linje 1 til 3)\nDel (linje 2 til 3)", view.UserFriendlyResult);
    }

    [Fact]
    public void A_finished_file_list_lists_the_file_names()
    {
        var view = Build("list_files", """{"files":[{"fileName":"budsjett.md"},{"fileName":"notat.txt"}]}""");

        Assert.Equal("budsjett.md\nnotat.txt", view.UserFriendlyResult);
    }

    [Fact]
    public void A_file_list_without_files_says_so()
    {
        var view = Build("list_files", """{"files":[]}""");

        Assert.Equal("Ingen filer", view.UserFriendlyResult);
    }

    [Fact]
    public void An_interrupted_call_says_what_was_interrupted()
    {
        var view = Build("read_file", result: null, ToolStatus.Interrupted);

        Assert.Equal("Leser filen (avbrutt)", view.Title);
    }

    [Fact]
    public void A_failed_call_says_what_could_not_be_done_and_that_the_model_is_told()
    {
        var view = Build("read_file", "Error: Function failed.", ToolStatus.Failed);

        Assert.Equal(
            ("Kunne ikke lese filen – noe gikk galt", "KI-en får vite at det ikke gikk."),
            (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void An_unknown_tool_is_named_in_its_title()
    {
        var view = Build("get_weather", "\"sol\"");

        Assert.Equal("Brukte verktøyet get_weather", view.Title);
    }

    [Fact]
    public void A_running_search_is_titled_with_the_query_asked()
    {
        var view = Build("search_web", result: null, ToolStatus.Running, arguments: """{"query":"skoleskyss Vestfold"}""");

        Assert.Equal("Søker etter «skoleskyss Vestfold» på nettet", view.Title);
    }

    [Fact]
    public void A_search_limited_to_a_site_names_the_site_after_the_keywords()
    {
        var view = Build("search_web", result: null, ToolStatus.Running, arguments: """{"query":"site:vestfoldfylke.no skoleskyss"}""");

        Assert.Equal("Søker etter «skoleskyss» på vestfoldfylke.no", view.Title);
    }

    [Fact]
    public void A_search_without_a_query_is_titled_as_a_search_on_the_web()
    {
        var view = Build("search_web", result: null, ToolStatus.Running, arguments: "{}");

        Assert.Equal("Søker på nettet", view.Title);
    }

    [Fact]
    public void A_finished_search_lists_what_the_provider_searched_for_and_its_sources()
    {
        var view = Build("search_web", """
            {"queries":["skoleskyss Vestfold","skyssgrense"],"sources":[
                {"url":"https://www.vestfoldfylke.no/skyss","title":"Skoleskyss"},
                {"url":"https://lovdata.no/forskrift","title":null}],
             "contentNotice":"","content":""}
            """, arguments: SearchArguments);

        Assert.Equal(
            ("Søkte etter «skoleskyss» på nettet",
                "Søkte etter:\nskoleskyss Vestfold\nskyssgrense\n\nKilder:\nSkoleskyss – https://www.vestfoldfylke.no/skyss\nhttps://lovdata.no/forskrift"),
            (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_search_without_sources_says_so()
    {
        var view = Build("search_web", """{"queries":["skoleskyss"],"sources":[],"contentNotice":"","content":""}""", arguments: SearchArguments);

        Assert.EndsWith("Kilder:\nIngen", view.UserFriendlyResult);
    }

    [Fact]
    public void A_finished_search_whose_result_lacks_the_queries_falls_back_to_the_title_alone()
    {
        var view = Build("search_web", """{"sources":[]}""", arguments: SearchArguments);

        Assert.Equal(("Søkte etter «skoleskyss» på nettet", null), (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_search_refused_because_search_is_off_tells_the_user_how_to_turn_it_on()
    {
        var view = Build("search_web", """{"reason":"SearchIsOff","error":"Nettsøk er av."}""", arguments: SearchArguments);

        Assert.Equal(
            ("Kunne ikke søke – nettsøk er av", "Trykk på plusstegnet ved meldingsfeltet hvis du vil slå på «Nettsøk»."),
            (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_search_that_found_nothing_is_titled_as_a_search_that_ran()
    {
        var view = Build("search_web", """{"reason":"NoSearchResult","error":"Søket ga ikke noe svar."}""", arguments: SearchArguments);

        Assert.Equal(
            ("Søkte etter «skoleskyss» på nettet – ingen treff", "KI-en kan prøve andre stikkord."),
            (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_search_over_the_limit_names_the_skipped_query_and_the_limit()
    {
        var view = Build("search_web", """{"reason":"SearchLimitReached","error":"Grensen er nådd."}""", arguments: SearchArguments);

        Assert.Equal(
            ("Søkte ikke etter «skoleskyss» på nettet – maks 3 søk per svar", "Svaret bygger på søkene over. Trenger du mer, kan du be KI-en søke igjen i neste melding."),
            (view.Title, view.UserFriendlyResult));
    }

    [Fact]
    public void A_picture_list_is_titled_with_how_many_pictures_there_are()
    {
        var view = Build("list_presentation_pictures", """{"pictures":[{"pictureId":"fjord","description":"A fjord"},{"pictureId":"skog","description":"A forest"}]}""", arguments: "{}");

        Assert.Equal("Så hvilke bilder presentasjonen kan bruke (2 bilder)", view.Title);
    }

    [Fact]
    public void A_picture_list_shows_each_picture_by_its_id()
    {
        var view = Build("list_presentation_pictures", """{"pictures":[{"pictureId":"fjord","description":"A fjord"},{"pictureId":"skog","description":"A forest"}]}""", arguments: "{}");

        Assert.Equal("fjord\nskog", view.UserFriendlyResult);
    }

    private const string SearchArguments = """{"query":"skoleskyss"}""";

    private const string PresentationArguments = """
        { "title": "Budsjett", "theme": "VannFjord", "slides": [ { "kind": "Chapter", "title": "Innledning" } ] }
        """;

    private const string PresentationResult = """{"fileName":"Budsjett.pptx","slideCount":1}""";

    [Fact]
    public void A_created_presentation_offers_its_slides_for_download_under_its_file_name()
    {
        var view = Build("create_presentation", PresentationResult, arguments: PresentationArguments);

        var download = Assert.IsType<GeneratedFile.Presentation>(view.Download);
        Assert.Equal(
            ("Budsjett.pptx", "Budsjett", PresentationTheme.VannFjord, "Innledning"),
            (download.FileName, download.Spec.Title, download.Spec.Theme, download.Spec.Slides[0].Title));
    }

    [Fact]
    public void A_created_presentation_says_which_colour_theme_it_uses()
    {
        var view = Build("create_presentation", PresentationResult, arguments: PresentationArguments);

        Assert.Equal("Presentasjonen bruker fargetemaet «Vann og fjord».", view.UserFriendlyResult);
    }

    [Fact]
    public void A_refused_presentation_offers_no_download()
    {
        var view = Build("create_presentation", """{"error":"Lysbilde 1: title er tom."}""", arguments: PresentationArguments);

        Assert.Null(view.Download);
    }

    [Fact]
    public void A_stored_presentation_whose_arguments_no_longer_make_a_presentation_offers_no_download()
    {
        var view = Build("create_presentation", PresentationResult, arguments: """{ "title": "Budsjett", "theme": "VannFjord", "slides": [ { "kind": "Picture", "title": "Bilde" } ] }""");

        Assert.Equal(("Laget presentasjon", null), (view.Title, view.Download));
    }

    private const string WordDocumentArguments = """
        { "title": "Notat", "template": "Simple", "blocks": [ { "kind": "Heading1", "text": "Notat om skolebruksplan" } ] }
        """;

    private const string WordDocumentResult = """{"fileName":"Notat.docx","blockCount":1}""";

    [Fact]
    public void A_created_word_document_is_titled_with_its_file_name()
    {
        var view = Build("create_word_document", WordDocumentResult, arguments: WordDocumentArguments);

        Assert.Equal("Laget Word-dokumentet «Notat.docx»", view.Title);
    }

    [Fact]
    public void A_created_word_document_offers_its_blocks_for_download_under_its_file_name()
    {
        var view = Build("create_word_document", WordDocumentResult, arguments: WordDocumentArguments);

        var download = Assert.IsType<GeneratedFile.WordDocument>(view.Download);
        Assert.Equal(("Notat.docx", "Notat", "Notat om skolebruksplan"), (download.FileName, download.Spec.Title, download.Spec.Blocks[0].Text));
    }

    [Fact]
    public void A_created_word_document_says_which_template_it_uses()
    {
        var view = Build("create_word_document", WordDocumentResult, arguments: WordDocumentArguments);

        Assert.Equal("Dokumentet bruker den enkle malen.", view.UserFriendlyResult);
    }

    [Fact]
    public void A_refused_word_document_offers_no_download()
    {
        var view = Build("create_word_document", """{"error":"Blokk 1: text er tom."}""", arguments: WordDocumentArguments);

        Assert.Null(view.Download);
    }

    [Fact]
    public void A_stored_word_document_whose_arguments_no_longer_make_a_document_offers_no_download()
    {
        var view = Build("create_word_document", WordDocumentResult, arguments: """{ "title": "Notat", "blocks": [ { "kind": "Picture", "text": "Bilde" } ] }""");

        Assert.Equal(("Laget Word-dokument", null), (view.Title, view.Download));
    }

    [Fact]
    public void A_created_meeting_document_offers_its_form_for_download_under_its_file_name()
    {
        var view = Build(
            "create_meeting_document",
            """{"fileName":"Referat.docx","agendaItemCount":1}""",
            arguments: """{ "title": "Referat", "kind": "Minutes", "meeting": "Styremøte", "agendaItems": [ { "item": "1", "description": "Budsjett" } ] }""");

        var download = Assert.IsType<GeneratedFile.MeetingDocument>(view.Download);
        Assert.Equal(("Laget møtedokumentet «Referat.docx»", "Styremøte"), (view.Title, download.Spec.Meeting));
    }

    [Theory]
    [InlineData("Notice", "Dokumentet er en møteinnkalling.")]
    [InlineData("Minutes", "Dokumentet er et referat.")]
    public void A_created_meeting_document_says_whether_it_is_a_notice_or_minutes(string kind, string expected)
    {
        var view = Build(
            "create_meeting_document",
            """{"fileName":"Møte.docx","agendaItemCount":1}""",
            arguments: $$"""{ "title": "Møte", "kind": "{{kind}}", "agendaItems": [ { "description": "Budsjett" } ] }""");

        Assert.Equal(expected, view.UserFriendlyResult);
    }

    [Theory]
    [MemberData(nameof(ToolNamesTheChatOffers))]
    public void Every_tool_the_chat_offers_has_a_title_of_its_own(string toolName)
    {
        var view = Build(toolName, result: null, ToolStatus.Running);

        Assert.DoesNotContain(toolName, view.Title);
    }

    [Fact]
    public void The_tool_call_json_holds_the_tool_its_status_its_arguments_and_its_result()
    {
        var view = Build("read_file", """{"error":"Fant ikke filen."}""");

        var toolCall = JsonElement.Parse(view.FormatToolCallJson());
        Assert.Equal(
            ("read_file", "Completed", "f", "Fant ikke filen."),
            (toolCall.GetProperty("tool").GetString(),
                toolCall.GetProperty("status").GetString(),
                toolCall.GetProperty("arguments").GetProperty("fileId").GetString(),
                toolCall.GetProperty("result").GetProperty("error").GetString()));
    }

    [Fact]
    public void A_result_that_is_not_json_is_kept_as_text_in_the_tool_call_json()
    {
        var view = Build("read_file", "Error: Function failed.", ToolStatus.Failed);

        var toolCall = JsonElement.Parse(view.FormatToolCallJson());
        Assert.Equal("Error: Function failed.", toolCall.GetProperty("result").GetString());
    }

    private static ToolCallView Build(string toolName, string? result, ToolStatus status = ToolStatus.Completed, string arguments = """{"fileId":"f"}""") =>
        ToolCallView.Build(new ToolCall(
            Guid.NewGuid(),
            Round: 0,
            CallId: "call-1",
            toolName,
            JsonElement.Parse(arguments),
            status,
            result));
}
