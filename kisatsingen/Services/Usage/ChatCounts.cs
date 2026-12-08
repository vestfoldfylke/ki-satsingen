namespace kisatsingen.Services.Usage;

public sealed record ModelMessageCount(string Provider, string ModelId, int MessageCount);

// The chats with a message in a span, the messages a model answered in them
// per chat model, and how many of those messages used web search.
public sealed record ChatCounts(int ChatCount, IReadOnlyList<ModelMessageCount> MessagesPerModel, int MessagesWithWebSearchCount)
{
    public int MessageCount => MessagesPerModel.Sum(model => model.MessageCount);
}
