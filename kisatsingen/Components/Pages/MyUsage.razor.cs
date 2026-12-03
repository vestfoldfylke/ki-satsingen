using kisatsingen.Services;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;

namespace kisatsingen.Components.Pages;

public partial class MyUsage : ComponentBase, IDisposable
{
    [Inject]
    public required IAuthenticationService AuthenticationService { private get; set; }

    [Inject]
    public required UsageQuota UsageQuota { get; set; }

    [Inject]
    public required ILogger<MyUsage> Logger { get; set; }

    private readonly CancellationTokenSource _pageLifetime = new();

    private UsageQuotaStatus? QuotaStatus { get; set; }
    private string? QuotaLoadError { get; set; }

    protected override async Task OnInitializedAsync()
    {
        // Read before the first await: Dispose may run during it, and a
        // disposed source no longer gives out its token.
        var ct = _pageLifetime.Token;

        var userId = await AuthenticationService.GetUserObjectIdentifierAsync();
        if (userId is null)
        {
            throw new UnauthorizedAccessException();
        }

        try
        {
            QuotaStatus = await UsageQuota.GetStatusAsync(userId.Value, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The user left the page.
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to load the usage quota status");
            QuotaLoadError = "Kunne ikke laste bruksdata. Last inn siden på nytt for å prøve igjen.";
        }
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _pageLifetime.Cancel();
        _pageLifetime.Dispose();
    }
}
