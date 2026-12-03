using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using kisatsingen.Services.Attachments;
using kisatsingen.Services.KnowledgeFiles.Conversion;
using kisatsingen.Services.KnowledgeFiles.Documents;

namespace kisatsingen.Services.KnowledgeFiles.Pipeline;

// A file in, a new knowledge file out, through fixed steps in order:
// convert, check size, outline, summarize. Knows nothing of chats or
// assistants, and never deletes the temp file: whoever owns it does.
[SuppressMessage("Reliability", "CA1001", Justification = "A singleton that lives as long as the app; disposing it at shutdown could break a conversion still in progress.")]
public sealed class KnowledgeFilePipeline(
    DocumentConverterRegistry converters,
    IDocumentSummarizer summarizer,
    AttachmentStorage storage,
    KnowledgeFilePipelineOptions options,
    KnowledgeFilePipelineMetrics metrics,
    int maxEstimatedTokens,
    ILogger<KnowledgeFilePipeline> logger)
{
    private static class PoolLabel
    {
        public const string Local = "local";
        public const string Remote = "remote";
    }

    // Shared by every user's conversions. Separate pools, so remote conversions
    // never hold up local ones, nor the reverse.
    private readonly SemaphoreSlim _localSlots = new(options.MaxConcurrentLocalConversions);
    private readonly SemaphoreSlim _remoteSlots = new(options.MaxConcurrentRemoteConversions);

    internal async Task<KnowledgeFilePipelineResult> RunAsync(ReadyAttachment attachment, CancellationToken ct)
    {
        if (!converters.TryGet(attachment.Type.ContentType, out var converter))
        {
            return new KnowledgeFilePipelineResult.Rejected(PipelineRejections.UnsupportedType, ConversionTokenUsage: null);
        }

        var conversion = await ConvertAsync(converter, attachment, ct);
        if (conversion is ConversionResult.Rejected rejected)
        {
            return new KnowledgeFilePipelineResult.Rejected(rejected.Reason, rejected.TokenUsage);
        }

        var converted = (ConversionResult.Converted)conversion;

        // After converting, before summarizing: the converter's early check
        // only rules out files certain to be too large, and a summary may cost.
        if (TokenEstimate.FromCharacters(converted.Markdown.Length) > maxEstimatedTokens)
        {
            return new KnowledgeFilePipelineResult.Rejected(ConversionRejections.TooManyTokens(maxEstimatedTokens), converted.TokenUsage);
        }

        var outline = DocumentOutline.Build(converted.Markdown);
        var summary = await SummarizeAsync(attachment, converted.Markdown, outline, ct);

        var newFile = new NewKnowledgeFile(
            FileName: attachment.FileName,
            ContentType: attachment.Type.ContentType,
            SizeBytes: attachment.SizeBytes,
            Sha256: attachment.Sha256,
            Markdown: converted.Markdown,
            Origin: converted.Origin,
            PageCount: converted.PageCount,
            Summary: summary);

        return new KnowledgeFilePipelineResult.Completed(newFile, converted.TokenUsage);
    }

    // The timeout starts once a slot is free, so waiting for one never counts
    // against it. The conversion runs off the circuit: on it, a large file
    // would freeze that user's page.
    private async Task<ConversionResult> ConvertAsync(IDocumentConverter converter, ReadyAttachment attachment, CancellationToken ct)
    {
        var (slots, pool) = converter.IsRemote ? (_remoteSlots, PoolLabel.Remote) : (_localSlots, PoolLabel.Local);

        // Not recorded when the turn stops while waiting, like a stopped conversion.
        var slotWait = metrics.StartSlotWait(pool);
        await slots.WaitAsync(ct);
        metrics.Observe(slotWait);

        // With no ended log after it, this names the file when a conversion
        // brings down the process or never returns.
        logger.LogInformation(
            "Converting attachment {AttachmentId} '{FileName}' ({ContentType}, {SizeBytes} bytes) started.",
            attachment.AttachmentId,
            attachment.FileName,
            attachment.Type.ContentType,
            attachment.SizeBytes);

        var outcome = ConversionOutcome.Failed;
        ConversionResult? conversion = null;
        var startedAt = Stopwatch.GetTimestamp();
        var duration = metrics.StartConversion(attachment.Type.ContentType, pool);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.ConversionTimeout);

        try
        {
            conversion = await Task.Run(async () =>
            {
                await using var content = storage.OpenRead(attachment.File);
                var request = new ConversionRequest(attachment.FileName, attachment.Type.ContentType, content, maxEstimatedTokens);
                return await converter.ConvertAsync(request, timeout.Token);
            }, CancellationToken.None);

            outcome = conversion is ConversionResult.Converted ? ConversionOutcome.Converted : ConversionOutcome.Rejected;
            return conversion;
        }
        // The order matters: the turn's own stop is a cancellation, and only
        // the timer left is the timeout.
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            outcome = ConversionOutcome.Stopped;
            throw;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            outcome = ConversionOutcome.TimedOut;
            conversion = new ConversionResult.Rejected(PipelineRejections.TimedOut);
            return conversion;
        }
        finally
        {
            slots.Release();
            metrics.RecordConversionEnded(attachment.Type.ContentType, outcome, duration);
            LogConversionEnded(attachment, outcome, conversion, Stopwatch.GetElapsedTime(startedAt));
        }
    }

    // With the file name, so a user's complaint about a file can be found.
    private void LogConversionEnded(ReadyAttachment attachment, ConversionOutcome outcome, ConversionResult? conversion, TimeSpan elapsed)
    {
        const string messageTemplate = "Converting attachment {AttachmentId} '{FileName}' ({ContentType}, {SizeBytes} bytes) ended as {Outcome} after {ElapsedMilliseconds} ms";
        var level = outcome is ConversionOutcome.TimedOut or ConversionOutcome.Failed ? LogLevel.Warning : LogLevel.Information;
        var elapsedMilliseconds = (long)elapsed.TotalMilliseconds;

        if (conversion is ConversionResult.Rejected rejected)
        {
            logger.Log(level, messageTemplate + ": {RejectionReason}", attachment.AttachmentId, attachment.FileName, attachment.Type.ContentType, attachment.SizeBytes, outcome, elapsedMilliseconds, rejected.Reason);
            return;
        }

        logger.Log(level, messageTemplate + ".", attachment.AttachmentId, attachment.FileName, attachment.Type.ContentType, attachment.SizeBytes, outcome, elapsedMilliseconds);
    }

    // A file is usable without a summary, so a summarizer that fails costs the
    // summary, not the file. Only our own cancellation ends the whole job: a
    // provider's HTTP timeout is also an OperationCanceledException, and
    // letting it through would fail the file over its summary.
    private async Task<string?> SummarizeAsync(ReadyAttachment attachment, string markdown, IReadOnlyList<OutlineEntry> outline, CancellationToken ct)
    {
        try
        {
            return await summarizer.SummarizeAsync(markdown, outline, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Summarizing attachment {AttachmentId} failed; the file is kept without a summary.", attachment.AttachmentId);
            return null;
        }
    }
}
