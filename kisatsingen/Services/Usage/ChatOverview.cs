namespace kisatsingen.Services.Usage;

public sealed record ChatOverview(
    UsageStatisticsFilter Filter,
    ChatCounts Chats,
    UsageStatisticsFilter ComparisonSpan,
    ChatCounts ComparisonChats);
