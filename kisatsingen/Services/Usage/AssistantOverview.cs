namespace kisatsingen.Services.Usage;

// MessageCount is every message in the month, with or without an assistant;
// PrivateAssistantCount is the private assistants that existed at the end of
// the month and still exist.
public sealed record AssistantOverview(
    UsageStatisticsFilter Filter,
    int MessageCount,
    UsageByAssistant ByAssistant,
    int PrivateAssistantCount,
    UsageStatisticsFilter ComparisonSpan,
    UsageByAssistant ComparisonByAssistant);
