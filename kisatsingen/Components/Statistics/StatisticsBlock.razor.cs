using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Statistics;

// One block of the usage statistics page: loads its own numbers for the
// selected filter, and shows them, a loading text or an error with a retry.
public partial class StatisticsBlock<TStatistics> : ComponentBase, IDisposable
{
    [Parameter, EditorRequired]
    public required string Title { get; set; }

    [Parameter, EditorRequired]
    public required UsageStatisticsFilter Filter { get; set; }

    [Parameter, EditorRequired]
    public required Func<UsageStatisticsFilter, CancellationToken, Task<TStatistics>> Load { get; set; }

    [Parameter, EditorRequired]
    public required RenderFragment<TStatistics> ChildContent { get; set; }

    [Inject]
    public required ILogger<StatisticsBlock<TStatistics>> Logger { get; set; }

    private CancellationTokenSource? _loadCts;
    private UsageStatisticsFilter? _requestedFilter;
    private TStatistics? _statistics;
    private bool _isLoading;
    private bool _hasLoadFailed;

    // Only a new Filter starts a load, not a new Load delegate: a method
    // group gives a new delegate on every render.
    protected override Task OnParametersSetAsync() =>
        Filter == _requestedFilter ? Task.CompletedTask : LoadAsync();

    // The numbers shown stay until new ones arrive, so the page does not
    // jump while a new month loads.
    private async Task LoadAsync()
    {
        if (_loadCts is not null)
        {
            await _loadCts.CancelAsync();
            _loadCts.Dispose();
        }

        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;
        var filter = Filter;
        _requestedFilter = filter;
        _hasLoadFailed = false;
        _isLoading = true;

        // A cancelled load changes nothing, however it ends: a newer load, or
        // leaving the page, took over.
        try
        {
            var statistics = await Load(filter, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            _statistics = statistics;
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Could not load the usage statistics block {Title} from {Start} to {End}", Title, filter.Start, filter.End);
            _statistics = null;
            _hasLoadFailed = true;
        }

        _isLoading = false;
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _loadCts?.Cancel();
        _loadCts?.Dispose();
    }
}
