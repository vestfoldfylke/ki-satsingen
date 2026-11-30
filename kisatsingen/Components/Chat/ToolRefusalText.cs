using kisatsingen.AIFunctions;

namespace kisatsingen.Components.Chat;

// A refusal reason in the user's words. Title is null to keep the tool
// call's own title, which can name what was searched for or what could
// not be done; Body says what the refusal means for the user.
internal sealed record ToolRefusalText(string? Title, string Body)
{
    private const string AICorrectsItself = "KI-en får vite hva som var feil, og retter det vanligvis selv.";
    private const string AIMadeMistake = "KI-en gjorde en feil, men retter det vanligvis selv.";

    public static ToolRefusalText For(ToolRefusalReason reason) => reason switch
    {
        ToolRefusalReason.SearchIsOff => new("Kunne ikke søke – nettsøk er av", "Trykk på plusstegnet ved meldingsfeltet hvis du vil slå på «Nettsøk»."),
        ToolRefusalReason.EmptyQuery => new("KI-en sendte et tomt søk", AICorrectsItself),
        ToolRefusalReason.WebAddressInQuery => new("KI-en tok med en nettadresse i søket", AICorrectsItself),
        ToolRefusalReason.NationalIdentityNumberInQuery => new("Stoppet et søk med fødselsnummer eller D-nummer", "Søket ble stoppet før det ble sendt. KI-en søker vanligvis etter temaet i stedet."),
        ToolRefusalReason.SearchUnavailable => new("Nettsøk var ikke tilgjengelig", "Prøv igjen senere hvis du trenger svar fra nettet."),
        ToolRefusalReason.SearchLimitReached => new(Title: null, "Svaret bygger på søkene over. Trenger du mer, kan du be KI-en søke igjen i neste melding."),
        ToolRefusalReason.NoSearchResult => new(Title: null, "KI-en kan prøve andre stikkord."),
        ToolRefusalReason.FileNotFound => new("Fant ikke filen", "KI-en sjekker vanligvis hvilke filer som finnes, og sier fra i svaret hvis filen er borte."),
        ToolRefusalReason.InvalidLineRange => new("KI-en ba om en del av filen som ikke finnes", AICorrectsItself),
        ToolRefusalReason.InvalidOutlineDepth => new(Title: null, AIMadeMistake),
        ToolRefusalReason.InvalidDocumentSpec => new("KI-en fylte ut malen feil", AICorrectsItself),
        ToolRefusalReason.InvalidArguments => new(Title: null, AIMadeMistake),
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "A refusal reason with no text.")
    };
}
