using System.Diagnostics;
using kisatsingen.Data.Entities;
using kisatsingen.Data.Repositories;
using kisatsingen.Services.Attachments;
using kisatsingen.Services.KnowledgeFiles.Pipeline;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components.Forms;

namespace kisatsingen.Services.Assistants;

// The files being added to an assistant on its page, for one tab: listed when
// selected, then uploaded and processed one at a time, and gone from here once
// saved.
//
// No lock: it is only ever used from its circuit's dispatcher, which runs one
// call at a time. Blazor runs UI events, the awaits that resume from them, and
// disposal there.
public sealed class AssistantFileUploads(
    IAuthenticationService authenticationService,
    AttachmentUploader uploader,
    AttachmentQuota quota,
    KnowledgeFilePipeline pipeline,
    IKnowledgeFileRepository knowledgeFiles,
    IUserUsageRepository usageRecords,
    UsageQuota usageQuota,
    AttachmentMetrics metrics,
    ILogger<AssistantFileUploads> logger) : IDisposable
{
    private readonly AssistantFileProcessor _processor = new(pipeline, knowledgeFiles, usageRecords, logger);
    private readonly List<AssistantFileUpload> _uploads = [];

    // Replaced on reset, never disposed: an upload may still be linking to its token.
    private CancellationTokenSource _cancellation = new();

    private Guid? _userId;

    public event Action? Changed;

    // About the selection as a whole, which no single file can carry.
    public string? SelectionNotice { get; private set; }

    public IReadOnlyList<AssistantFileUpload> All => _uploads;

    // Holds the picker: a new selection makes the files of the one still
    // uploading unreadable.
    public bool IsUploading =>
        _uploads.Any(upload => upload.Status != AssistantFileUploadStatus.Rejected);

    // Whether the user may edit the assistant (CanEditAssistant) is authorized
    // before this is called. savedFileCount is how many files the assistant
    // has, for the room left; onFileSaved runs with each saved file, before
    // it leaves All.
    public async Task AddAsync(
        Guid assistantId,
        InputFileChangeEventArgs selection,
        int savedFileCount,
        Func<KnowledgeFileMetadata, Task> onFileSaved)
    {
        // This selection's own, so a reset stops it but not the next one.
        var ct = _cancellation.Token;
        var userId = await EnsureUserIdAsync();

        // Checked before GetMultipleFiles, which throws above its limit.
        if (selection.FileCount > AttachmentOptions.MaxFilesPerSelection)
        {
            logger.LogInformation(
                "Refused a selection of {FileCount} files for assistant {AssistantId}: more than {MaxFilesPerSelection} files",
                selection.FileCount,
                assistantId,
                AttachmentOptions.MaxFilesPerSelection);
            SelectionNotice = UploadRejections.TooManyInSelection(AttachmentOptions.MaxFilesPerSelection).Message;
            Changed?.Invoke();
            return;
        }

        // The whole selection, not only files a model converts: at the limit
        // the user cannot chat to try the assistant, and one rule is easier to
        // explain than which file types still go through.
        var usageQuotaStatus = await ReadUsageQuotaStatusAsync(userId, ct);

        // A reset during the read stops this selection before it is listed.
        if (ct.IsCancellationRequested)
        {
            return;
        }

        if (usageQuotaStatus is { Level: UsageQuotaLevel.Exhausted } exhausted)
        {
            logger.LogInformation(
                "Refused a selection of {FileCount} files for assistant {AssistantId}: the usage quota is exhausted",
                selection.FileCount,
                assistantId);
            SelectionNotice = UploadRejections.UsageQuotaExhausted(exhausted.Period.End).Message;
            Changed?.Invoke();
            return;
        }

        SelectionNotice = null;
        _uploads.RemoveAll(upload => upload.Status == AssistantFileUploadStatus.Rejected);
        var waiting = ListSelection(assistantId, selection, savedFileCount);
        Changed?.Invoke();

        // One at a time: they share the circuit's connection, so in parallel
        // they would only take turns on it.
        foreach (var (upload, file, type) in waiting)
        {
            try
            {
                await AddOneAsync(userId, assistantId, upload, file, type, onFileSaved, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }

            Changed?.Invoke();
        }
    }

    // Stops the selection in progress and drops the files not saved yet; a
    // file already saved stays.
    public void Reset()
    {
        _cancellation.Cancel();
        _cancellation = new CancellationTokenSource();
        _uploads.Clear();
        SelectionNotice = null;
        Changed?.Invoke();
    }

    // Only a refusal: a file still in progress cannot be stopped on its own.
    public void Dismiss(Guid uploadId)
    {
        if (_uploads.Find(upload => upload.Id == uploadId) is { Status: AssistantFileUploadStatus.Rejected } upload)
        {
            _uploads.Remove(upload);
            Changed?.Invoke();
        }
    }

    public void Dispose() => _cancellation.Cancel();

    // All listed up front, so the whole selection shows at once and a file
    // that is not acceptable is refused before any bytes move.
    private List<(AssistantFileUpload Upload, IBrowserFile File, AttachmentType Type)> ListSelection(
        Guid assistantId,
        InputFileChangeEventArgs selection,
        int savedFileCount)
    {
        var roomLeft = Assistant.MaxKnowledgeFiles - savedFileCount;
        var waiting = new List<(AssistantFileUpload Upload, IBrowserFile File, AttachmentType Type)>();
        foreach (var file in selection.GetMultipleFiles(AttachmentOptions.MaxFilesPerSelection))
        {
            var fileName = AttachmentFileName.Normalize(file.Name);
            var upload = new AssistantFileUpload(fileName, file.Size);
            _uploads.Add(upload);

            switch (uploader.Check(fileName, file.Size))
            {
                case UploadCheck.Rejected rejected:
                    Reject(assistantId, upload, rejected.Reason);
                    break;
                case UploadCheck.Accepted when waiting.Count >= roomLeft:
                    MarkRejected(assistantId, upload, KnowledgeFileSaveRejections.AssistantFull);
                    break;
                case UploadCheck.Accepted accepted:
                    waiting.Add((upload, file, accepted.Type));
                    break;
            }
        }

        return waiting;
    }

    // Throws only when cancelled; a save already committed by then stays.
    private async Task AddOneAsync(
        Guid userId,
        Guid assistantId,
        AssistantFileUpload upload,
        IBrowserFile file,
        AttachmentType type,
        Func<KnowledgeFileMetadata, Task> onFileSaved,
        CancellationToken ct)
    {
        // A reset during the previous file's onFileSaved, which takes no
        // token, is first seen here.
        ct.ThrowIfCancellationRequested();

        var attachmentId = Guid.NewGuid();
        var outcome = await UploadWithinQuotaAsync(userId, attachmentId, upload, file, type, ct);
        switch (outcome)
        {
            case UploadOutcome.Rejected rejected:
                Reject(assistantId, upload, rejected.Reason);
                return;
            case UploadOutcome.Stored stored:
                upload.MarkProcessing();
                Changed?.Invoke();
                var attachment = new ReadyAttachment(attachmentId, upload.FileName, type, stored.SizeBytes, stored.Sha256, stored.File);
                await ProcessAsync(userId, assistantId, upload, attachment, onFileSaved, ct);
                return;
            default:
                throw new UnreachableException($"The upload returned {outcome.GetType().Name}, which the assistant's uploads do not handle. Handle it here.");
        }
    }

    private async Task ProcessAsync(
        Guid userId,
        Guid assistantId,
        AssistantFileUpload upload,
        ReadyAttachment attachment,
        Func<KnowledgeFileMetadata, Task> onFileSaved,
        CancellationToken ct)
    {
        var result = await _processor.ProcessAsync(userId, assistantId, attachment, ct);
        switch (result)
        {
            case AssistantFileResult.Rejected rejected:
                MarkRejected(assistantId, upload, rejected.Reason);
                return;
            case AssistantFileResult.Saved saved:
                await onFileSaved(saved.File);
                _uploads.Remove(upload);
                return;
            default:
                throw new UnreachableException($"The processor returned {result.GetType().Name}, which the assistant's uploads do not handle. Handle it here.");
        }
    }

    private async Task<UploadOutcome> UploadWithinQuotaAsync(
        Guid userId,
        Guid attachmentId,
        AssistantFileUpload upload,
        IBrowserFile file,
        AttachmentType type,
        CancellationToken ct)
    {
        if (quota.CheckDeclaredSizeFits(userId, file.Size) is QuotaCheck.Rejected startRejection)
        {
            return new UploadOutcome.Rejected(startRejection.Reason);
        }

        var progress = new UploadProgress(receivedBytes =>
        {
            if (upload.ReportProgress(receivedBytes))
            {
                Changed?.Invoke();
            }
        });
        var outcome = await uploader.UploadAsync(userId, attachmentId, file, type, progress, ct);
        if (outcome is not UploadOutcome.Stored stored)
        {
            return outcome;
        }

        return quota.MarkReadyIfFits(userId, stored) is QuotaCheck.Rejected finishRejection
            ? new UploadOutcome.Rejected(finishRejection.Reason)
            : stored;
    }

    // Every refusal from the upload stack goes through here, so none is left uncounted.
    private void Reject(Guid assistantId, AssistantFileUpload upload, UploadRejection rejection)
    {
        MarkRejected(assistantId, upload, rejection.Message);
        metrics.CountRejected(rejection);
    }

    // Every refusal goes through here, so none is left unlogged.
    private void MarkRejected(Guid assistantId, AssistantFileUpload upload, string reason)
    {
        upload.MarkRejected(reason);
        logger.LogInformation(
            "Refused file {FileName} ({DeclaredSizeBytes} bytes) for assistant {AssistantId}: {RejectionReason}",
            upload.FileName,
            upload.DeclaredSizeBytes,
            assistantId,
            reason);
    }

    // Null when it cannot be read, which lets the selection through: the limit
    // is about fairness, and a database hiccup should not stop an upload.
    private async Task<UsageQuotaStatus?> ReadUsageQuotaStatusAsync(Guid userId, CancellationToken ct)
    {
        try
        {
            return await usageQuota.GetStatusAsync(userId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the usage quota status, so the selection is not checked against the limit");
            return null;
        }
    }

    private async Task<Guid> EnsureUserIdAsync() =>
        _userId ??= await authenticationService.RequireUserObjectIdentifierAsync();
}
