using System.Globalization;

namespace kisatsingen.Services.KnowledgeFiles.Conversion;

// Every reason a conversion can refuse a file, shown to the user as is.
// Written in advance and never built from an exception.
internal static class ConversionRejections
{
    private static readonly CultureInfo Norwegian = CultureInfo.GetCultureInfo("nb-NO");

    public const string Binary =
        "Filen ser ikke ut til å være tekst. Sjekk at den ikke har fått feil filendelse.";

    public const string InvalidCharacters =
        "Filen har ugyldige tegn. Lagre den som UTF-8 og prøv igjen.";

    public const string Empty = "Filen inneholder ingen tekst.";

    public const string MalformedImage = "Bildet kunne ikke leses. Filen kan være skadet.";

    public static string TooManyTokens(int maxEstimatedTokens) => string.Create(
        Norwegian,
        $"Filen har mer tekst enn grensen på omtrent {maxEstimatedTokens:N0} tokens. Del den opp og legg ved delene hver for seg.");

    public static string ImageTooLarge(long width, long height) =>
        $"Bildet er for stort ({width} x {height} piksler). Last opp en mindre versjon.";

    public static string ImageFileTooLarge(long maxBytes) =>
        $"Bildet er større enn grensen på {ByteSize.Format(maxBytes)} for bilder. Last opp en mindre versjon.";

    public const string ImageNotRead = "Bildet kunne ikke tolkes nå. Prøv igjen om litt.";

    // For a refusal that trying again will not change, such as a content filter.
    public const string ImageNotReadable = "Bildet kunne ikke tolkes. Prøv med et annet bilde.";

    public const string ImageTextTooLong =
        "Bildet har mer tekst enn det kan tolkes på én gang. Prøv med et annet bilde med mindre tekst.";

    public const string ErrorParsingPdf =
        "PDF-filen kunne ikke leses. Den kan være skadet eller passordbeskyttet. Fjern passordet, eller lagre den på nytt som PDF og prøv igjen.";

    public const string EmptyPdf =
        "Fant ingen tekst i PDF-filen. Den er trolig skannet. Bruk en PDF med tekst, for eksempel eksportert fra Word.";

    public const string ErrorParsingDocx =
        "Word-filen kunne ikke leses. Den kan være skadet eller lagret i et format som bare ligner på Word. Åpne den i Word og lagre den på nytt som .docx.";

    public const string EmptyDocx =
        "Fant ingen tekst i Word-filen. Den inneholder trolig bare bilder. Bruk et dokument der teksten er skrevet inn.";

    public const string DocxTooLargeUncompressed =
        "Word-filen blir for stor når den pakkes ut. Komprimer bildene i dokumentet, eller del det opp, og prøv igjen.";

    public const string ErrorParsingXlsx =
        "Excel-filen kunne ikke leses. Den kan være skadet eller lagret i et format som bare ligner på Excel. Åpne den i Excel og lagre den på nytt som .xlsx.";

    public const string EmptyXlsx =
        "Fant ingen tekst i Excel-filen. Synlige ark uten innhold og skjulte ark blir ikke tatt med. Bruk en fil der dataene står i synlige ark.";

    public const string XlsxTooLargeUncompressed =
        "Excel-filen blir for stor når den pakkes ut. Fjern bilder eller ark som ikke trengs, eller del den opp, og prøv igjen.";
}
