// Composer behavior: Enter-to-send / Shift+Enter-for-newline, the send
// button's enabled state, and the footer message that follows whether there
// is text to send — all handled entirely client-side so a keystroke
// doesn't round-trip over SignalR just to ask "was that Enter" or "is this
// still empty." The textarea is otherwise uncontrolled from Blazor's side;
// its content only reaches the server once, at send (see takeComposerValue).

import { attachPastedImages } from './composer-paste.js';

const SELECTOR_TEXTAREA = '#chat-textarea';
const SELECTOR_SEND_BUTTON = '#composer-send-button';
const SELECTOR_FOOTER = '#chat-footer';

let textareaElement: HTMLTextAreaElement | null = null;
let isBusy = false;
let isEmpty = true;

// A message sent while a file is still uploading would go without it.
let isUploading = false;

let isUsageQuotaExhausted = false;

function sendButton(): HTMLButtonElement | null {
    return document.querySelector<HTMLButtonElement>(SELECTOR_SEND_BUTTON);
}

// Single writer for the send button's `disabled` — Blazor never touches it
// past its static initial markup (see ChatComposer.razor). Busy, uploading and
// the usage limit come from the server via setComposerBusy,
// setComposerUploading and setComposerUsageQuotaExhausted; emptiness is
// tracked locally from keystrokes.
function updateSendButtonDisabled(): void {
    const button = sendButton();
    if (button) {
        button.disabled = isBusy || isEmpty || isUploading || isUsageQuotaExhausted;
    }
}

// Single writer for the footer's `data-composer-has-text`: set while there is
// text to send. Blazor never touches it past the footer's static markup.
function updateFooter(): void {
    document.querySelector<HTMLElement>(SELECTOR_FOOTER)?.toggleAttribute('data-composer-has-text', !isEmpty);
}

function setIsEmpty(isTextareaEmpty: boolean): void {
    isEmpty = isTextareaEmpty;
    updateSendButtonDisabled();
    updateFooter();
}

function onInput(): void {
    setIsEmpty((textareaElement?.value.trim().length ?? 0) === 0);
}

function onKeyDown(e: KeyboardEvent): void {
    // isComposing: Enter during IME composition (e.g. Japanese, Korean input)
    // confirms the candidate — it isn't a send.
    if (e.key !== 'Enter' || e.shiftKey || e.isComposing) {
        return;
    }
    e.preventDefault();

    const button = sendButton();
    if (button && !button.disabled) {
        button.click();
    }
}

export function initComposer(): void {
    const textarea = document.querySelector<HTMLTextAreaElement>(SELECTOR_TEXTAREA);
    if (!textarea) {
        return;
    }

    // Re-sync before the same-node check below: initComposer is only called
    // on firstRender today (see ChatComposer.razor.cs), so this is dormant
    // rather than dead — it keeps the module's cached isEmpty correct on day
    // one if that firstRender gate is ever loosened, instead of quietly going
    // stale again.
    setIsEmpty(textarea.value.trim().length === 0);

    if (textarea === textareaElement) {
        return;
    }

    if (textareaElement) {
        textareaElement.removeEventListener('keydown', onKeyDown);
        textareaElement.removeEventListener('input', onInput);
        textareaElement.removeEventListener('paste', attachPastedImages);
    }

    textareaElement = textarea;
    textarea.addEventListener('keydown', onKeyDown);
    textarea.addEventListener('input', onInput);
    textarea.addEventListener('paste', attachPastedImages);
}

export function setComposerBusy(busy: boolean): void {
    isBusy = busy;
    updateSendButtonDisabled();
}

export function setComposerUploading(uploading: boolean): void {
    isUploading = uploading;
    updateSendButtonDisabled();
}

export function setComposerUsageQuotaExhausted(exhausted: boolean): void {
    isUsageQuotaExhausted = exhausted;
    updateSendButtonDisabled();
}

export function hidePopover(popover: HTMLElement): void {
    popover.hidePopover();
}

// Reads and clears the textarea in one call. Read-then-clear as two separate
// interop round trips would leave a window where a second rapid send reads
// the same not-yet-cleared value; C# owns the actual re-entrancy guard
// (ChatComposer.razor.cs's _isSending) that stops a second call from getting this far
// at all, but this still keeps the state this module owns internally
// consistent within a single call.
export function takeComposerValue(): string {
    if (!textareaElement) {
        return '';
    }

    const value = textareaElement.value;
    textareaElement.value = '';
    setIsEmpty(true);
    return value;
}
