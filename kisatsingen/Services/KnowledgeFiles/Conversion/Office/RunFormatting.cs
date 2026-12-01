namespace kisatsingen.Services.KnowledgeFiles.Conversion.Office;

// The formatting of a stretch of text that Markdown can show, as InlineMarkdown
// writes it. Underline, colour and font have no Markdown, and are left out.
internal readonly record struct RunFormatting(
    bool IsBold,
    bool IsItalic,
    bool IsStruck,
    bool IsCode = false,
    TextPosition VerticalPosition = TextPosition.Baseline);

internal enum TextPosition
{
    Baseline,
    Superscript,
    Subscript
}
