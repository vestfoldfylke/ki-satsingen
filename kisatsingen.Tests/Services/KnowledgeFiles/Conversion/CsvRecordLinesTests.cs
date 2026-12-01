using kisatsingen.Services.KnowledgeFiles.Conversion;
using Xunit;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Conversion;

public sealed class CsvRecordLinesTests
{
    [Fact]
    public void A_line_break_inside_a_quoted_field_is_replaced_so_the_record_is_one_line()
    {
        var joined = CsvRecordLines.JoinQuotedLineBreaks("Navn;Adresse\nKari;\"Gateveien 1\n3100 Tønsberg\"\nOla;Torget");

        Assert.Equal("Navn;Adresse\nKari;\"Gateveien 1↵3100 Tønsberg\"\nOla;Torget", joined);
    }

    [Fact]
    public void Line_breaks_between_records_are_kept()
    {
        const string csv = "Navn,Alder\nKari,42\nOla,7";

        var joined = CsvRecordLines.JoinQuotedLineBreaks(csv);

        Assert.Equal(csv, joined);
    }

    [Fact]
    public void An_escaped_quote_inside_a_quoted_field_does_not_end_the_field()
    {
        var joined = CsvRecordLines.JoinQuotedLineBreaks("Notat\n\"Han sa \"\"hei\"\"\nog gikk\"\nNeste");

        Assert.Equal("Notat\n\"Han sa \"\"hei\"\"↵og gikk\"\nNeste", joined);
    }

    // 5" is inches, not the start of a quoted field.
    [Fact]
    public void A_quote_in_the_middle_of_a_field_is_text_and_joins_nothing()
    {
        const string csv = "Vare;Mål\nRør;5\" lang\nKran;2\" kort";

        var joined = CsvRecordLines.JoinQuotedLineBreaks(csv);

        Assert.Equal(csv, joined);
    }

    [Fact]
    public void A_file_that_ends_inside_quotes_is_returned_unchanged()
    {
        const string csv = "Navn;Notat\nKari;\"ikke lukket\nOla;mer";

        var joined = CsvRecordLines.JoinQuotedLineBreaks(csv);

        Assert.Equal(csv, joined);
    }

    [Fact]
    public void A_quoted_field_in_a_single_column_file_is_joined_from_the_start_of_the_line()
    {
        var joined = CsvRecordLines.JoinQuotedLineBreaks("Notat\n\"to\nlinjer\"\nslutt");

        Assert.Equal("Notat\n\"to↵linjer\"\nslutt", joined);
    }

    // The delimiter comes from the first line, so a comma inside a
    // semicolon-separated file does not start a field.
    [Fact]
    public void Only_the_files_own_delimiter_starts_a_field()
    {
        const string csv = "Navn;Notat\nKari;a,\"b\nOla;c";

        var joined = CsvRecordLines.JoinQuotedLineBreaks(csv);

        Assert.Equal(csv, joined);
    }
}
