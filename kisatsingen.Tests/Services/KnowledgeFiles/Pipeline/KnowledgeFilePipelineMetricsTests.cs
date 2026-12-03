using kisatsingen.Services.KnowledgeFiles.Pipeline;
using kisatsingen.Tests.Services.Chat;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Pipeline;

public sealed class KnowledgeFilePipelineMetricsTests
{
    private readonly RecordingMetricsService _recorded = new();
    private readonly KnowledgeFilePipelineMetrics _metrics;

    public KnowledgeFilePipelineMetricsTests() =>
        _metrics = new KnowledgeFilePipelineMetrics(_recorded, NullLogger<KnowledgeFilePipelineMetrics>.Instance);

    [Fact]
    public void A_conversion_is_timed_by_content_type_and_pool()
    {
        _metrics.StartConversion("application/pdf", "local");

        var timer = Assert.Single(_recorded.Named("kiweb_knowledge_file_conversion_duration_seconds"));
        Assert.Equal(new Dictionary<string, string> { ["type"] = "application/pdf", ["pool"] = "local" }, timer.Labels);
    }

    [Theory]
    [InlineData(ConversionOutcome.Converted, "converted")]
    [InlineData(ConversionOutcome.Rejected, "rejected")]
    [InlineData(ConversionOutcome.TimedOut, "timed_out")]
    [InlineData(ConversionOutcome.Failed, "failed")]
    public void An_ended_conversion_is_counted_by_content_type_and_result(ConversionOutcome outcome, string resultLabel)
    {
        _metrics.RecordConversionEnded("application/pdf", outcome, timer: null);

        var count = Assert.Single(_recorded.Named("kiweb_knowledge_file_converted_total"));
        Assert.Equal(new Dictionary<string, string> { ["type"] = "application/pdf", ["result"] = resultLabel }, count.Labels);
    }

    [Fact]
    public void A_stopped_conversion_is_not_counted()
    {
        _metrics.RecordConversionEnded("application/pdf", ConversionOutcome.Stopped, timer: null);

        Assert.Empty(_recorded.Named("kiweb_knowledge_file_converted_total"));
    }
}
