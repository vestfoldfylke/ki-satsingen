using System.Diagnostics;
using kisatsingen.Data.Entities;
using kisatsingen.Data.Repositories;
using kisatsingen.Services.Attachments;
using kisatsingen.Services.KnowledgeFiles.Pipeline;

namespace kisatsingen.Services.Assistants;

internal abstract record AssistantFileResult
{
    private AssistantFileResult() { }

    public sealed record Saved(KnowledgeFileMetadata File) : AssistantFileResult;

    // Shown to the user as is.
    public sealed record Rejected(string Reason) : AssistantFileResult;
}

// Adds one uploaded file to an assistant: runs the pipeline and saves the new
// file. Whether the user may edit the assistant (CanEditAssistant) is
// authorized before this is called. Throws only when cancelled; a save
// already committed by then stays.
internal sealed class AssistantFileProcessor(
    KnowledgeFilePipeline pipeline,
    IKnowledgeFileRepository knowledgeFiles,
    IUserUsageRepository usageRecords,
    ILogger logger)
{
    private const string NotProcessedReason = "Filen kunne ikke behandles. Prøv igjen.";
    private const string NotSavedReason = "Filen kunne ikke lagres. Prøv igjen.";

    // Releases the file once it settles, so it stops counting against the
    // user's quota.
    public async Task<AssistantFileResult> ProcessAsync(Guid userId, Guid assistantId, ReadyAttachment attachment, CancellationToken ct)
    {
        try
        {
            return await RunPipelineAsync(userId, assistantId, attachment, ct);
        }
        finally
        {
            attachment.File.Dispose();
        }
    }

    // A converter bug is that file's reason, not a failure of the page.
    private async Task<AssistantFileResult> RunPipelineAsync(Guid userId, Guid assistantId, ReadyAttachment attachment, CancellationToken ct)
    {
        KnowledgeFilePipelineResult result;
        try
        {
            result = await pipeline.RunAsync(attachment, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not process file {AttachmentId} ({ContentType}, {SizeBytes} bytes) for assistant {AssistantId}.", attachment.AttachmentId, attachment.Type.ContentType, attachment.SizeBytes, assistantId);
            return new AssistantFileResult.Rejected(NotProcessedReason);
        }

        if (result.ConversionTokenUsage is { } conversionTokenUsage)
        {
            await InsertUsageRecordAsync(NewUsageRecord.ForAssistantFileConversion(userId, assistantId, conversionTokenUsage), attachment, assistantId);
        }

        switch (result)
        {
            case KnowledgeFilePipelineResult.Completed completed:
                return await SaveAsync(userId, assistantId, attachment.AttachmentId, completed.File, ct);
            case KnowledgeFilePipelineResult.Rejected pipelineRejection:
                return new AssistantFileResult.Rejected(pipelineRejection.Reason);
            default:
                throw new UnreachableException($"The pipeline returned {result.GetType().Name}, which the assistant file processor does not handle. Handle it here.");
        }
    }

    // Before the file is saved, so a failed save still records the spend.
    // CancellationToken.None: the tokens are spent even if the upload is
    // cancelled now. A failed write costs the row, never the file.
    private async Task InsertUsageRecordAsync(NewUsageRecord newRecord, ReadyAttachment attachment, Guid assistantId)
    {
        try
        {
            await usageRecords.InsertUsageRecordAsync(newRecord, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Could not save token usage for converting file {AttachmentId} for assistant {AssistantId}, so {Usage} is missing from the usage totals. " +
                "Check the exception and the database.",
                attachment.AttachmentId,
                assistantId,
                newRecord.Usage);
        }
    }

    // A failed save, such as the assistant deleted meanwhile, is logged and
    // becomes that file's reason.
    private async Task<AssistantFileResult> SaveAsync(Guid userId, Guid assistantId, Guid attachmentId, NewKnowledgeFile newFile, CancellationToken ct)
    {
        KnowledgeFileSaveResult saveResult;
        try
        {
            saveResult = await knowledgeFiles.CreateFileForAssistantAsync(userId, assistantId, newFile, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not save file {AttachmentId} for assistant {AssistantId}.", attachmentId, assistantId);
            return new AssistantFileResult.Rejected(NotSavedReason);
        }

        switch (saveResult)
        {
            case KnowledgeFileSaveResult.Saved saved:
                return new AssistantFileResult.Saved(saved.File);
            case KnowledgeFileSaveResult.Rejected saveRejection:
                return new AssistantFileResult.Rejected(saveRejection.Reason);
            default:
                throw new UnreachableException($"Saving returned {saveResult.GetType().Name}, which the assistant file processor does not handle. Handle it here.");
        }
    }
}
