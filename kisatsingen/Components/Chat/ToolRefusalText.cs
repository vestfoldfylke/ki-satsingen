using kisatsingen.AIFunctions;

namespace kisatsingen.Components.Chat;

// A refusal reason in the user's words. Title is null when the reason alone
// does not say what happened; Body says what the refusal means for the user.
internal sealed record ToolRefusalText(string? Title, string Body)
{
    private const string AICorrectsItself = "KI-en får vite hva som var feil, og retter det vanligvis selv.";
    private const string AIMadeMistake = "KI-en gjorde en feil, men retter det vanligvis selv.";

    public static ToolRefusalText For(ToolRefusalReason reason) => reason switch
    {
        ToolRefusalReason.SearchIsOff => new("Kunne ikke søke – nettsøk er av", "Trykk på plusstegnet ved meldingsfeltet hvis du vil slå på «Nettsøk»."),
        ToolRefusalReason.EmptyQuery => new("KI-en sendte et tomt søk", AICorrectsItself),
        ToolRefusalReason.WebAddressInQuery => new("KI-en tok med en nettadresse i søket", AICorrectsItself),
        ToolRefusalReason.NationalIdentityNumberInQuery => new("Søket inneholdt et fødselsnummer", "Nettsøk kan ikke brukes til å søke etter personopplysninger."),
        ToolRefusalReason.SearchUnavailable => new("Nettsøk var ikke tilgjengelig", "Prøv igjen senere hvis du trenger svar fra nettet."),
        ToolRefusalReason.SearchLimitReached => new("KI-en har brukt opp søkene for dette svaret", "Svaret bygger på søkene som alt er gjort."),
        ToolRefusalReason.NoSearchResult => new(Title: null, "KI-en kan prøve andre stikkord."),
        ToolRefusalReason.FileNotFound => new("Fant ikke filen", "KI-en sjekker vanligvis hvilke filer som finnes, og sier fra i svaret hvis filen er borte."),
        ToolRefusalReason.InvalidLineRange => new("KI-en ba om en del av filen som ikke finnes", AICorrectsItself),
        ToolRefusalReason.InvalidOutlineDepth => new(Title: null, AIMadeMistake),
        ToolRefusalReason.InvalidDocumentSpec => new("KI-en fylte ut malen feil", AICorrectsItself),
        ToolRefusalReason.InvalidArguments => new(Title: null, AIMadeMistake),
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "A refusal reason with no text.")
    };
}
