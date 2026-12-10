using kisatsingen.Data.Entities;
using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UsageByAssistantTests
{
    [Fact]
    public void Shows_every_shared_assistant_by_name_sorted_by_messages()
    {
        AssistantUserUsage[] userUsages =
        [
            .. Shared("Møtereferat").UsedByNewUsers(userCount: 5, chatsEach: 1, messagesEach: 2),
            .. Shared("Klarspråkhjelpen").UsedByNewUsers(userCount: 5, chatsEach: 2, messagesEach: 3),
            .. Shared("Tannhelse-FAQ").UsedByNewUsers(userCount: 1, chatsEach: 1, messagesEach: 1),
        ];

        var usage = UsageByAssistant.Calculate(userUsages);

        Assert.Equal(
            [
                new NamedAssistantUsage("Klarspråkhjelpen", new AssistantUsage(ActiveUserCount: 5, ChatCount: 10, MessageCount: 15)),
                new NamedAssistantUsage("Møtereferat", new AssistantUsage(ActiveUserCount: 5, ChatCount: 5, MessageCount: 10)),
                new NamedAssistantUsage("Tannhelse-FAQ", new AssistantUsage(ActiveUserCount: 1, ChatCount: 1, MessageCount: 1)),
            ],
            usage.Shared);
    }

    [Fact]
    public void Leaves_the_owner_s_use_out_of_a_shared_assistant_s_row_but_not_out_of_the_total()
    {
        var meetingNotes = Shared("Møtereferat");
        AssistantUserUsage[] userUsages =
        [
            meetingNotes.UsedByOwner(chatCount: 2, messageCount: 10),
            .. meetingNotes.UsedByNewUsers(userCount: 2, chatsEach: 1, messagesEach: 1),
        ];

        var usage = UsageByAssistant.Calculate(userUsages);

        Assert.Equal(
            (new AssistantUsage(ActiveUserCount: 2, ChatCount: 2, MessageCount: 2), new AssistantUsage(ActiveUserCount: 3, ChatCount: 4, MessageCount: 12)),
            (Assert.Single(usage.Shared).Usage, usage.All));
    }

    [Fact]
    public void Shows_no_row_for_a_shared_assistant_only_its_owner_used()
    {
        AssistantUserUsage[] userUsages = [Shared("Møtereferat").UsedByOwner(chatCount: 1, messageCount: 3)];

        var usage = UsageByAssistant.Calculate(userUsages);

        Assert.Empty(usage.Shared);
    }

    [Fact]
    public void Merges_the_private_assistants_into_one_row()
    {
        AssistantUserUsage[] userUsages =
        [
            .. Private().UsedByNewUsers(userCount: 1, chatsEach: 2, messagesEach: 4),
            .. Private().UsedByNewUsers(userCount: 1, chatsEach: 1, messagesEach: 2),
        ];

        var usage = UsageByAssistant.Calculate(userUsages);

        Assert.Equal(new AssistantUsage(ActiveUserCount: 2, ChatCount: 3, MessageCount: 6), usage.Private);
    }

    [Fact]
    public void Gives_no_private_assistant_a_named_row()
    {
        AssistantUserUsage[] userUsages = [.. Private().UsedByNewUsers(userCount: 5, chatsEach: 1, messagesEach: 1)];

        var usage = UsageByAssistant.Calculate(userUsages);

        Assert.Empty(usage.Shared);
    }

    [Fact]
    public void Counts_each_private_assistant_in_use_once()
    {
        AssistantUserUsage[] userUsages =
        [
            .. Private().UsedByNewUsers(userCount: 2, chatsEach: 1, messagesEach: 1),
            .. Private().UsedByNewUsers(userCount: 1, chatsEach: 1, messagesEach: 1),
        ];

        var usage = UsageByAssistant.Calculate(userUsages);

        Assert.Equal(2, usage.PrivateInUseCount);
    }

    [Fact]
    public void Merges_the_deleted_assistants_apart_from_the_private_ones()
    {
        AssistantUserUsage[] userUsages =
        [
            .. Deleted().UsedByNewUsers(userCount: 2, chatsEach: 1, messagesEach: 3),
            .. Private().UsedByNewUsers(userCount: 1, chatsEach: 1, messagesEach: 1),
        ];

        var usage = UsageByAssistant.Calculate(userUsages);

        Assert.Equal(
            (new AssistantUsage(ActiveUserCount: 2, ChatCount: 2, MessageCount: 6), new AssistantUsage(ActiveUserCount: 1, ChatCount: 1, MessageCount: 1)),
            (usage.Deleted, usage.Private));
    }

    [Fact]
    public void Counts_a_user_of_two_private_assistants_once_but_adds_up_their_chats()
    {
        var userId = Guid.NewGuid();
        AssistantUserUsage[] userUsages =
        [
            Private().UsedBy(userId, chatCount: 1, messageCount: 1),
            Private().UsedBy(userId, chatCount: 2, messageCount: 3),
        ];

        var usage = UsageByAssistant.Calculate(userUsages);

        Assert.Equal(new AssistantUsage(ActiveUserCount: 1, ChatCount: 3, MessageCount: 4), usage.Private);
    }

    private static TestAssistant Shared(string name) => new(name, AssistantVisibility.Organization);

    private static TestAssistant Private() => new("Min assistent", AssistantVisibility.Private);

    private static TestAssistant Deleted() => new(Name: null, Visibility: null);

    private sealed record TestAssistant(string? Name, AssistantVisibility? Visibility)
    {
        private readonly Guid _id = Guid.NewGuid();
        private readonly Guid _ownerId = Guid.NewGuid();

        public AssistantUserUsage UsedBy(Guid userId, int chatCount, int messageCount) =>
            new(_id, Name, Visibility, userId, IsOwner: false, chatCount, messageCount);

        public AssistantUserUsage UsedByOwner(int chatCount, int messageCount) =>
            new(_id, Name, Visibility, _ownerId, IsOwner: true, chatCount, messageCount);

        public IEnumerable<AssistantUserUsage> UsedByNewUsers(int userCount, int chatsEach, int messagesEach) =>
            Enumerable.Range(0, userCount).Select(_ => UsedBy(Guid.NewGuid(), chatsEach, messagesEach));
    }
}
