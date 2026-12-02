using kisatsingen.Components.Usage;
using kisatsingen.Data.Entities;
using kisatsingen.Data.Repositories;
using kisatsingen.Services;
using kisatsingen.Services.Chat;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Pages;

public partial class MyUsage : ComponentBase, IDisposable
{
    [Inject]
    public required IAuthenticationService AuthenticationService { private get; set; }

    [Inject]
    public required IUserUsageRepository UserUsageRepository { get; set; }

    [Inject]
    public required UsageQuota UsageQuota { get; set; }

    [Inject]
    public required ILogger<MyUsage> Logger { get; set; }

    private UsageQuotaStatus? QuotaStatus { get; set; }
    private string? QuotaLoadError { get; set; }

    private UsageRange Range { get; set; } = UsageRange.Last7Days;
    private string? LoadError { get; set; }
    private CancellationTokenSource? _reloadCts;

    private Guid? _userId;

    private UsageSummary Totals { get; set; } = UsageSummary.Empty;
    private IReadOnlyList<UsageTimeBucket> TimeSeries { get; set; } = [];
    private IReadOnlyList<UsageByKey<TurnStatus>> StatusBreakdown { get; set; } = [];
    private IReadOnlyList<UsageByKey<string>> ProviderBreakdown { get; set; } = [];
    private IReadOnlyList<UsageByKey<string>> ModelBreakdown { get; set; } = [];

    protected override async Task OnInitializedAsync()
    {
        _userId = await AuthenticationService.GetUserObjectIdentifierAsync();
        if (_userId is null)
        {
            throw new UnauthorizedAccessException();
        }

        await LoadQuotaStatusAsync();
        await ReloadAsync();
    }

    // Once per page view, apart from the range: the quota always covers the
    // current period.
    private async Task LoadQuotaStatusAsync()
    {
        if (_userId is not { } userId)
        {
            return;
        }

        QuotaLoadError = null;

        try
        {
            QuotaStatus = await UsageQuota.GetStatusAsync(userId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to load the usage quota status");
            QuotaLoadError = "Kunne ikke laste bruksdata.";
        }
    }

    private Task OnRangeChanged(UsageRange range)
    {
        Range = range;
        return ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        if (_userId is not { } userId)
        {
            return;
        }

        if (_reloadCts is not null)
        {
            await _reloadCts.CancelAsync();
            _reloadCts.Dispose();
        }

        _reloadCts = new CancellationTokenSource();
        var ct = _reloadCts.Token;

        LoadError = null;

        try
        {
            var since = Range.Since();
            var bucket = Range.Bucket();

            var totalsTask = UserUsageRepository.GetTotalsAsync(userId, since, ct);
            var timeSeriesTask = UserUsageRepository.GetTimeSeriesAsync(userId, since, bucket, ct);
            var statusTask = UserUsageRepository.GetUsageByStatusAsync(userId, since, ct);
            var providerTask = UserUsageRepository.GetUsageByProviderAsync(userId, since, ct);
            var modelTask = UserUsageRepository.GetUsageByModelAsync(userId, since, ct);

            await Task.WhenAll(totalsTask, timeSeriesTask, statusTask, providerTask, modelTask);

            Totals = await totalsTask;
            TimeSeries = await timeSeriesTask;
            StatusBreakdown = await statusTask;
            ProviderBreakdown = await providerTask;
            ModelBreakdown = await modelTask;
        }
        catch (OperationCanceledException)
        {
            // A newer reload took over.
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to reload personal token usage for range {Range}", Range);
            LoadError = "Kunne ikke laste forbruk.";
        }
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _reloadCts?.Cancel();
        _reloadCts?.Dispose();
    }
}
