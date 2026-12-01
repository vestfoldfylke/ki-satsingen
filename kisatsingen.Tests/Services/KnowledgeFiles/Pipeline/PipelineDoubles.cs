using System.Security.Cryptography;
using kisatsingen.Services.Attachments;
using kisatsingen.Services.Chat;
using kisatsingen.Services.KnowledgeFiles.Conversion;
using kisatsingen.Tests.Services.Attachments;
using kisatsingen.Tests.Services.Usage;

namespace kisatsingen.Tests.Services.KnowledgeFiles.Pipeline;

// Holds every conversion until released or cancelled, so a test can act while
// a conversion is genuinely running.
internal sealed class StallingConverter(bool isRemote = false) : IDocumentConverter
{
    public static readonly AttachmentType Type = new("test/stall", Signature: null);
    public static readonly AttachmentType RemoteType = new("test/stall-remote", Signature: null);

    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly SemaphoreSlim _started = new(0);
    private int _startedCount;

    public IReadOnlyList<string> ContentTypes { get; } = [isRemote ? RemoteType.ContentType : Type.ContentType];

    public bool IsRemote => isRemote;

    public int StartedCount => Volatile.Read(ref _startedCount);

    public void Release() => _release.TrySetResult();

    // Fails the test rather than hanging it when a conversion never starts.
    public async Task WaitUntilStartedAsync()
    {
        if (!await _started.WaitAsync(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException("No conversion started within 5 seconds.");
        }
    }

    public async Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken ct)
    {
        Interlocked.Increment(ref _startedCount);
        _started.Release();
        await _release.Task.WaitAsync(ct);
        return new ConversionResult.Converted("# Ferdig\n\nInnhold.", ContentOrigin.TextFile, PageCount: null);
    }
}

// Holds its conversion until released and ignores cancellation, so a test can
// keep a slot busy for longer than the timeout.
internal sealed class SlotHoldingConverter : IDocumentConverter
{
    public static readonly AttachmentType Type = new("test/hold", Signature: null);

    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyList<string> ContentTypes { get; } = [Type.ContentType];

    public bool IsRemote => false;

    public Task WaitUntilStartedAsync() => _started.Task.WaitAsync(TimeSpan.FromSeconds(5));

    public void Release() => _release.TrySetResult();

    public async Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken ct)
    {
        _started.TrySetResult();
        await _release.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        return new ConversionResult.Converted("# Ferdig\n\nInnhold.", ContentOrigin.TextFile, PageCount: null);
    }
}

// A converter that calls a model: it reports what it spent, whether it converts
// the file or, with Rejection set, refuses it.
internal sealed class TokenSpendingConverter : IDocumentConverter
{
    public static readonly AttachmentType Type = new("test/spend", Signature: null);
    public static readonly ConversionTokenUsage Spent = new("Mistral AI", "mistral-large-latest", new MessageUsage(1_000, 300), TestQuotaRates.OnePerToken);

    public IReadOnlyList<string> ContentTypes { get; } = [Type.ContentType];

    public bool IsRemote => true;

    public string? Rejection { get; set; }

    public Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken ct) =>
        Task.FromResult<ConversionResult>(Rejection is null
            ? new ConversionResult.Converted("# Bilde\n\nTeksten i bildet.", ContentOrigin.TextFile, PageCount: null, Spent)
            : new ConversionResult.Rejected(Rejection, Spent));
}

// A bug in a converter, as opposed to a file it refuses.
internal sealed class ThrowingConverter : IDocumentConverter
{
    public static readonly AttachmentType Type = new("test/throw", Signature: null);

    public IReadOnlyList<string> ContentTypes { get; } = [Type.ContentType];

    public bool IsRemote => false;

    public Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken ct) =>
        throw new InvalidOperationException("Converter bug.");
}

internal static class ReadyAttachments
{
    // A real temp file in the environment's storage, so tests can see it deleted.
    public static ReadyAttachment From(AttachmentTestEnvironment environment, byte[] content, AttachmentType type, string fileName = "fil.md")
    {
        var (file, stream) = environment.Storage.CreateFile(Guid.NewGuid(), Guid.NewGuid());
        using (stream)
        {
            stream.Write(content);
        }

        return new ReadyAttachment(Guid.NewGuid(), fileName, type, content.Length, Convert.ToHexStringLower(SHA256.HashData(content)), file);
    }
}

internal static class Eventually
{
    // For effects that finish after the caller has already returned.
    public static async Task TrueAsync(Func<bool> condition, string failure)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException(failure);
            }

            await Task.Delay(10);
        }
    }
}

// Every call throws, the way Prometheus does on a registration conflict.
internal sealed class BrokenMetricsService : Vestfold.Extensions.Metrics.Services.IMetricsService
{
    private static InvalidOperationException Broken() => new("Metrics are broken.");

    public void Count(string name, string? description, int value = 1) => throw Broken();
    public void Count(string name, string? description, params (string, string)[] labels) => throw Broken();
    public void Count(string name, string? description, int value, params (string, string)[] labels) => throw Broken();
    public void Gauge(string name, double value) => throw Broken();
    public void Gauge(string name, string description, double value) => throw Broken();
    public void Gauge(string name, double value, params (string, string)[] labels) => throw Broken();
    public void Gauge(string name, string description, double value, params (string, string)[] labels) => throw Broken();
    public Prometheus.ITimer Histogram(string name, string? description) => throw Broken();
    public Prometheus.ITimer Histogram(string name, params (string, string)[] labels) => throw Broken();
    public Prometheus.ITimer Histogram(string name, string? description, params (string, string)[] labels) => throw Broken();
}
