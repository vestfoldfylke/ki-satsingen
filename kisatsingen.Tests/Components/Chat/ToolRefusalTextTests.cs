using kisatsingen.AIFunctions;
using kisatsingen.Components.Chat;
using Xunit;

namespace kisatsingen.Tests.Components.Chat;

public sealed class ToolRefusalTextTests
{
    [Fact]
    public void Every_refusal_reason_has_a_text_for_the_user()
    {
        var reasons = Enum.GetValues<ToolRefusalReason>();

        Assert.All(reasons, reason => ToolRefusalText.For(reason));
    }
}
