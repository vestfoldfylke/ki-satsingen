using kisatsingen.Services.KnowledgeFiles.Conversion;
using kisatsingen.Services.KnowledgeFiles.Pipeline;
using kisatsingen.Tests.Services.Attachments;
using kisatsingen.Tests.Services.Chat;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Pipeline;

public sealed class KnowledgeFilePipelineOutcomeTests : IDisposable
{
    private const string ConvertedCounter = "kiweb_knowledge_file_converted_total";

    private readonly AttachmentTestEnvironment _environment = new();
    private readonly RecordingMetricsService _recorded = new();
    private readonly StallingConverter _stalling = new();

    public void Dispose() => _environment.Dispose();

    private KnowledgeFilePipeline Pipeline(KnowledgeFilePipelineOptions? options = null) =>
        new(
            new DocumentConverterRegistry([_stalling, new ThrowingConverter()]),
            new OpeningExcerptSummarizer(),
            _environment.Storage,
            options ?? new KnowledgeFilePipelineOptions(),
            new KnowledgeFilePipelineMetrics(_recorded, NullLogger<KnowledgeFilePipelineMetrics>.Instance),
            maxEstimatedTokens: 1_000_000,
            NullLogger<KnowledgeFilePipeline>.Instance);

    private string CountedResult() => Assert.Single(_recorded.Named(ConvertedCounter)).Label("result");

    [Fact]
    public async Task A_converter_that_throws_is_counted_as_failed()
    {
        var attachment = ReadyAttachments.From(_environment, [1, 2, 3], ThrowingConverter.Type);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Pipeline().RunAsync(attachment, CancellationToken.None));

        Assert.Equal("failed", CountedResult());
    }

    [Fact]
    public async Task A_conversion_that_runs_past_the_timeout_is_counted_as_timed_out()
    {
        var pipeline = Pipeline(new KnowledgeFilePipelineOptions { ConversionTimeout = TimeSpan.FromMilliseconds(50) });

        await pipeline.RunAsync(ReadyAttachments.From(_environment, [1, 2, 3], StallingConverter.Type), CancellationToken.None);

        Assert.Equal("timed_out", CountedResult());
    }

    [Fact]
    public async Task A_stopped_conversion_is_not_counted()
    {
        using var stop = new CancellationTokenSource();
        var conversion = Pipeline().RunAsync(ReadyAttachments.From(_environment, [1, 2, 3], StallingConverter.Type), stop.Token);
        await _stalling.WaitUntilStartedAsync();

        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => conversion);

        Assert.Empty(_recorded.Named(ConvertedCounter));
    }
}
