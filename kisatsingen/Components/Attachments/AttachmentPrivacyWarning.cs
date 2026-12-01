namespace kisatsingen.Components.Attachments;

public static class AttachmentPrivacyWarning
{
    public const string Text =
        "Sjekk at filene ikke inneholder sensitive personopplysninger eller taushetsbelagt informasjon, som helseopplysninger eller personlige forhold i elev- og personalsaker.";

    // An assistant's files reach everyone who uses it, so even ordinary
    // personal data goes further than in the user's own chat.
    public const string AssistantFilesText =
        Text + " Alle som bruker assistenten, får tilgang til innholdet i filene.";
}
