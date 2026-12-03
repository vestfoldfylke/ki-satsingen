using Xunit;

namespace kisatsingen.Tests.Services.Chat;

public sealed class ChatSessionUsageQuotaTests
{
    private const long RunningLowSpend = 800;

    [Fact]
    public async Task A_user_at_the_limit_cannot_send_once_a_chat_is_opened()
    {
        await using var harness = new ChatSessionHarness();
        harness.UserUsageRepository.QuotaUnitsSpent = ChatSessionHarness.UsageQuotaLimitUnderTest;

        await harness.Session.StartNewPlainChatAsync();

        Assert.False(harness.Session.CanSend);
    }

    [Fact]
    public async Task A_user_running_low_can_still_send()
    {
        await using var harness = new ChatSessionHarness();
        harness.UserUsageRepository.QuotaUnitsSpent = RunningLowSpend;

        await harness.Session.StartNewPlainChatAsync();

        Assert.True(harness.Session.CanSend);
    }

    // Spend in another tab is only seen by reading the status again.
    [Fact]
    public async Task A_message_is_not_sent_once_a_new_read_finds_the_user_at_the_limit()
    {
        await using var harness = new ChatSessionHarness();
        await harness.Session.StartNewPlainChatAsync();
        harness.UserUsageRepository.QuotaUnitsSpent = ChatSessionHarness.UsageQuotaLimitUnderTest;

        await harness.Session.RefreshUsageQuotaAsync();
        await harness.Session.SendAsync("Hei");

        Assert.Empty(harness.Session.Transcript);
    }

    // As after the reset on the 1st, or an increase.
    [Fact]
    public async Task A_user_at_the_limit_can_send_again_once_a_new_read_finds_room()
    {
        await using var harness = new ChatSessionHarness();
        harness.UserUsageRepository.QuotaUnitsSpent = ChatSessionHarness.UsageQuotaLimitUnderTest;
        await harness.Session.StartNewPlainChatAsync();
        harness.UserUsageRepository.QuotaUnitsSpent = 0;

        await harness.Session.RefreshUsageQuotaAsync();

        Assert.True(harness.Session.CanSend);
    }

    [Fact]
    public async Task A_user_can_send_when_the_status_has_never_been_read()
    {
        await using var harness = new ChatSessionHarness();
        harness.UserUsageRepository.QuotaUnitsReadFailure = new InvalidOperationException("The database is down.");

        await harness.Session.StartNewPlainChatAsync();

        Assert.True(harness.Session.CanSend);
    }

    [Fact]
    public async Task A_failed_read_keeps_the_last_status()
    {
        await using var harness = new ChatSessionHarness();
        harness.UserUsageRepository.QuotaUnitsSpent = ChatSessionHarness.UsageQuotaLimitUnderTest;
        await harness.Session.StartNewPlainChatAsync();
        harness.UserUsageRepository.QuotaUnitsReadFailure = new InvalidOperationException("The database is down.");

        await harness.Session.RefreshUsageQuotaAsync();

        Assert.True(harness.Session.IsUsageQuotaExhausted);
    }
}
