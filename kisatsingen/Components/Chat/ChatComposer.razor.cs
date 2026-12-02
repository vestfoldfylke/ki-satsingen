using kisatsingen.Services;
using kisatsingen.Services.Chat;
using kisatsingen.Services.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace kisatsingen.Components.Chat;

public sealed partial class ChatComposer : ComponentBase, IDisposable
{
    private ElementReference _textarea;
    private bool? _previousIsBusy;
    private bool? _previousIsUploading;
    private bool? _previousIsUsageQuotaExhausted;
    private bool _isSending;

    [Inject]
    public required ChatSession Session { get; set; }

    [Inject]
    public required ChatAttachments Attachments { get; set; }

    [Inject]
    public required IJSRuntime JS { get; set; }

    [Inject]
    public required ILogger<ChatComposer> Logger { get; set; }

    // Held while files upload, since picking again would make the files still
    // uploading from the last pick unreadable. Not held during a turn: a file
    // attached now goes with the next message.
    private bool IsPickerDisabled => Attachments.IsUploading;

    // In parts, so the visible rule can link the term and still say the same
    // as FooterRuleText.
    private const string FooterRuleStart = "Husk å ikke legge inn";
    private const string FooterRuleTerm = "sensitive personopplysninger eller taushetsbelagt informasjon";
    private const string FooterRule = $"{FooterRuleStart} {FooterRuleTerm}.";

    // With web search on, the footer rule also asks for care with ordinary
    // personal data, since search queries are written from the conversation.
    private const string FooterWebSearchRule = "Nettsøk er på, vær varsom med personopplysninger.";

    private string? ShownFooterWebSearchRule => Session.IsWebSearchAllowed ? FooterWebSearchRule : null;

    private string FooterRuleText => ShownFooterWebSearchRule is { } webSearchRule ? $"{FooterRule} {webSearchRule}" : FooterRule;

    private enum ComposerNoticeKind
    {
        UsageQuotaExhausted,
        ContextOverflowing,
        ContextNearlyFull,
        ContextFilling,
        UsageQuotaRunningLow
    }

    private sealed record ComposerNoticeLink(string Text, string Href);

    // Without DismissText the notice cannot be closed.
    private sealed record ComposerNotice(ComposerNoticeKind Kind, string Color, string Text, ComposerNoticeLink Link, string? DismissText);

    // Closed per chat, so a notice closed in one chat still shows in the next,
    // and a different notice in the same chat shows too. Held by this
    // instance, not the session: a new composer starts with none closed, so a
    // page change, as from a new chat to its saved one, can show a closed
    // notice once more. Accepted, to keep composer state in the composer.
    private readonly HashSet<(ComposerNoticeKind Kind, Guid ChatId)> _dismissedNotices = [];

    private static readonly ComposerNoticeLink UsageLink = new("Se bruken din", "/usage");

    private const string ContinueText = "Lukk og fortsett";

    // One notice at a time: the usage limit first, since it stops sending,
    // then the context, which can make the answer fail.
    private ComposerNotice? Notice =>
        new[] { ExhaustedNotice, ContextNotice, RunningLowNotice }
            .FirstOrDefault(notice => notice is not null && !_dismissedNotices.Contains((notice.Kind, Session.ChatId)));

    private ComposerNotice? ExhaustedNotice =>
        Session.UsageQuotaStatus is { Level: UsageQuotaLevel.Exhausted } status
            ? new(ComposerNoticeKind.UsageQuotaExhausted, "danger", $"Du har nådd bruksgrensen. Den nullstilles {FormatDate(status.Period.End)}. Trenger du mer før det, ta kontakt med IT.", UsageLink, DismissText: null)
            : null;

    private ComposerNotice? RunningLowNotice =>
        Session.UsageQuotaStatus is { Level: UsageQuotaLevel.RunningLow } status
            ? new(ComposerNoticeKind.UsageQuotaRunningLow, "warning", $"Du har brukt {status.SpentPercent} % av bruksgrensen din. Den nullstilles {FormatDate(status.Period.End)}.", UsageLink, DismissText: ContinueText)
            : null;

    private ComposerNotice? ContextNotice
    {
        get
        {
            var model = Session.SelectedModel;
            var newChatLink = new ComposerNoticeLink("Start ny samtale", NewChatHref);
            return model.ClassifyContext(Session.EstimatedContextTokens) switch
            {
                ContextFillLevel.Overflowing => new(ComposerNoticeKind.ContextOverflowing, "danger", $"Samtalen er trolig for lang for {model.DisplayName}. Svaret kan feile. Start en ny samtale eller bytt modell.", newChatLink, DismissText: ContinueText),
                ContextFillLevel.NearlyFull => new(ComposerNoticeKind.ContextNearlyFull, "danger", $"Samtalen er nesten full for {model.DisplayName}. Start en ny samtale snart.", newChatLink, DismissText: ContinueText),
                ContextFillLevel.Filling => new(ComposerNoticeKind.ContextFilling, "warning", $"Samtalen nærmer seg grensen for {model.DisplayName}.", newChatLink, DismissText: ContinueText),
                _ => null,
            };
        }
    }

    // A new chat with the same assistant, if the chat has one.
    private string NewChatHref => Session.AssistantId is { } assistantId ? $"/assistants/{assistantId}" : "/new";

    private void DismissNotice(ComposerNotice notice) => _dismissedNotices.Add((notice.Kind, Session.ChatId));

    private static string FormatDate(DateTimeOffset time) =>
        DateTimeService.GetTimeZonedDateTimeOffsetString(time, "d. MMMM");

    // Raised just before a message is sent to the chat session.
    [Parameter]
    public EventCallback OnSending { get; set; }

    // Re-renders itself when the session or the attachments change: the composer
    // reads their state directly rather than receiving it as parameters.
    protected override void OnInitialized()
    {
        Session.StateChanged += OnStateChanged;
        Attachments.Changed += OnStateChanged;
    }

    private async Task SendAsync()
    {
        // Checked before any await, so a quick double send (e.g. Enter and a click
        // at the same time) is turned away before the text is read from the browser.
        // Uploading is checked here even though the browser already blocks sending
        // during an upload, since the browser's check can't be relied on.
        // Session.CanSend is checked so that a message the session would refuse
        // stays in the composer and OnSending is not raised.
        if (_isSending || Attachments.IsUploading || !Session.CanSend)
        {
            return;
        }

        _isSending = true;
        try
        {
            // Read afresh before the text is taken, so a message refused at the
            // usage limit stays in the composer, and a turn in another tab that
            // crossed the limit counts here too.
            await Session.RefreshUsageQuotaAsync();
            if (!Session.CanSend)
            {
                return;
            }

            // One call, not a read and a clear: see takeComposerValue in chat-composer.ts.
            var text = await JS.InvokeAsync<string>("chatClient.takeComposerValue");
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            await OnSending.InvokeAsync();

            await Session.SendAsync(text);
        }
        finally
        {
            _isSending = false;
        }
    }

    private async Task AttachQueuedFilesAsync(InputFileChangeEventArgs selection)
    {
        try
        {
            await Attachments.AttachAsync(selection);
        }
        finally
        {
            await MarkSelectionReadAsync();
        }
    }

    // Lets the browser put the next pasted or dropped selection on the file input.
    // Every interop failure is caught: an exception thrown from an event handler
    // ends the circuit, so a connection that dropped for a moment would not be
    // able to reconnect.
    private async Task MarkSelectionReadAsync()
    {
        try
        {
            await JS.InvokeVoidAsync("chatClient.markComposerSelectionRead");
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException)
        {
            Logger.LogWarning(ex, "ChatComposer could not tell the browser the pasted or dropped files were read, so further pasted or dropped files wait until another chat is opened or the page is reloaded");
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            // Once is enough: a new textarea always comes with a new instance.
            if (firstRender)
            {
                await JS.InvokeVoidAsync("chatClient.initComposer");
            }

            // Re-rendered on every session change, but IsBusy only flips at turn
            // start and end — don't resend what the client already has.
            var isBusy = Session.IsBusy;
            if (firstRender || isBusy != _previousIsBusy)
            {
                var completingTurn = _previousIsBusy == true && !isBusy;
                _previousIsBusy = isBusy;
                await JS.InvokeVoidAsync("chatClient.setComposerBusy", isBusy);

                // A message sent with the button leaves focus on the button, which
                // the turn disables; the textarea gets it back so the next message
                // can be typed without clicking.
                if (completingTurn)
                {
                    await _textarea.FocusAsync();
                }
            }

            var isUploading = Attachments.IsUploading;
            if (firstRender || isUploading != _previousIsUploading)
            {
                _previousIsUploading = isUploading;
                await JS.InvokeVoidAsync("chatClient.setComposerUploading", isUploading);
            }

            var isUsageQuotaExhausted = Session.IsUsageQuotaExhausted;
            if (firstRender || isUsageQuotaExhausted != _previousIsUsageQuotaExhausted)
            {
                _previousIsUsageQuotaExhausted = isUsageQuotaExhausted;
                await JS.InvokeVoidAsync("chatClient.setComposerUsageQuotaExhausted", isUsageQuotaExhausted);
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "ChatComposer JS interop failed");
        }
    }

    private void OnStateChanged() => InvokeAsync(StateHasChanged);

    public void Dispose()
    {
        Session.StateChanged -= OnStateChanged;
        Attachments.Changed -= OnStateChanged;
    }
}
