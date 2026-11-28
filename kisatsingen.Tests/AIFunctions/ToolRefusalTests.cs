using System.Text.Json;
using kisatsingen.AIFunctions;
using Xunit;

namespace kisatsingen.Tests.AIFunctions;

public sealed class ToolRefusalTests
{
    [Fact]
    public void A_result_with_an_error_is_a_refusal()
    {
        var result = JsonElement.Parse("""{"error":"Fant ikke filen."}""");

        Assert.True(ToolRefusal.IsRefusal(result));
    }

    [Fact]
    public void A_result_without_an_error_is_not_a_refusal()
    {
        var result = JsonElement.Parse("""{"fileName":"Budsjett.xlsx"}""");

        Assert.False(ToolRefusal.IsRefusal(result));
    }

    [Fact]
    public void A_result_whose_error_is_null_is_not_a_refusal()
    {
        var result = JsonElement.Parse("""{"error":null,"items":[]}""");

        Assert.False(ToolRefusal.IsRefusal(result));
    }

    [Fact]
    public void A_result_that_is_not_an_object_is_not_a_refusal()
    {
        var result = JsonElement.Parse("""["error"]""");

        Assert.False(ToolRefusal.IsRefusal(result));
    }

    [Fact]
    public void A_refusal_whose_reason_is_a_number_is_not_read()
    {
        var result = JsonElement.Parse("""{"reason":7,"error":"Fant ikke filen."}""");

        var refusal = ToolFunction.ReadResult<ToolRefusal>(result);

        Assert.Null(refusal);
    }

    [Fact]
    public void A_refusal_stored_before_reasons_existed_reads_with_no_reason()
    {
        var result = JsonElement.Parse("""{"error":"Fant ikke filen."}""");

        var refusal = ToolFunction.ReadResult<ToolRefusal>(result);

        Assert.Equal(new ToolRefusal(Reason: null, Message: "Fant ikke filen."), refusal);
    }
}
