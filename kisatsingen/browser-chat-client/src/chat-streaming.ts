// Client-side Markdown renderer for chat.
//
// A stream is one text segment, keyed by its id: text either side of a tool call
// is two streams. Lifecycle for one segment:
//   streamStart(id)                → init buffer for a new stream (once).
//   streamAppend(id, text) × N     → server pushes tokens over SignalR.
//   streamEnd(id)                  → drop buffer. The stream-{id} div stays;
//                                    Blazor's <TextBlock> now renders it
//                                    from the segment's text via renderMarkdown.
//   renderMarkdown(el, source)     → final render of a finished segment,
//                                    with hljs syntax highlighting and code-copy
//                                    buttons injected per <pre>.
//
// Streaming skips hljs on purpose: re-highlighting every code block on every
// token is O(n²) in response length. hljs and copy buttons run once on commit.

import MarkdownIt, { type RendererRule } from 'markdown-it';
import DOMPurify from 'dompurify';
import hljs from 'highlight.js/lib/core';
import './code-theme.css';
import './copy-button.css';
import { initChatLog } from './chat-scroll.js';
import { hidePopover, initComposer, setComposerBusy, setComposerUploading, setComposerUsageQuotaExhausted, takeComposerValue } from './chat-composer.js';
import { markComposerSelectionRead } from './composer-file-input.js';
import './composer-drop.js';
import './sidebar-panel.js';
import { showPlainText } from './file-viewer.js';
import { downloadFile } from './file-download.js';

import bash from 'highlight.js/lib/languages/bash';
import csharp from 'highlight.js/lib/languages/csharp';
import javascript from 'highlight.js/lib/languages/javascript';
import json from 'highlight.js/lib/languages/json';
import python from 'highlight.js/lib/languages/python';
import sql from 'highlight.js/lib/languages/sql';
import typescript from 'highlight.js/lib/languages/typescript';
import xml from 'highlight.js/lib/languages/xml';
import yaml from 'highlight.js/lib/languages/yaml';

hljs.registerLanguage('bash', bash);
hljs.registerLanguage('csharp', csharp);
hljs.registerLanguage('cs', csharp);
hljs.registerLanguage('javascript', javascript);
hljs.registerLanguage('js', javascript);
hljs.registerLanguage('json', json);
hljs.registerLanguage('python', python);
hljs.registerLanguage('py', python);
hljs.registerLanguage('sql', sql);
hljs.registerLanguage('typescript', typescript);
hljs.registerLanguage('ts', typescript);
hljs.registerLanguage('html', xml);
hljs.registerLanguage('xml', xml);
hljs.registerLanguage('yaml', yaml);
hljs.registerLanguage('yml', yaml);

// No `highlight` callback: during streaming, code blocks emit plain
// <pre><code class="language-xxx"> and hljs runs once against the finalized DOM
// in renderInto({highlight: true}). Avoids re-highlighting every code block on
// every token — the dominant O(n²) cost during a stream.
const md = new MarkdownIt({
    html: false,        // no raw HTML in source
    linkify: true,      // auto-detect URLs
    breaks: false,      // require explicit hard breaks
    typographer: false,
});

// An image shows as "[Bilde: alt text]", so rendered Markdown never makes the
// browser fetch anything (the CSP would block other sites' images anyway), and
// the reader still sees that an image was there.
md.renderer.rules.image = (tokens, index) => {
    const altText = tokens[index]?.content.trim() ?? '';
    return md.utils.escapeHtml(altText ? `[Bilde: ${altText}]` : '[Bilde]');
};

// Chat answers are not page titles, so headings stay small.
// Sizes are Designsystemet's data-size scale.
type HeadingTag = 'h1' | 'h2' | 'h3' | 'h4' | 'h5' | 'h6';
type DsSize = '2xs' | 'xs' | 'sm' | 'md' | 'lg' | 'xl' | '2xl';

const DS_HEADING_SIZES: Record<HeadingTag, DsSize> = {
    h1: 'md',
    h2: 'sm',
    h3: 'xs',
    h4: '2xs',
    h5: '2xs',
    h6: '2xs',
};

// add designsystemet classes and data-size to rendered blocks for consistent styling
// https://github.com/markdown-it/markdown-it/blob/master/src/rules_block/
function styleRendererRule(className: string, sizes?: Record<HeadingTag, DsSize>): RendererRule {
    return (tokens, index, options, _env, self) => {
        const openingTag = tokens[index];
        if (!openingTag) throw new Error(`${className} is missing token at index ${index} (undefined)`);

        openingTag.attrJoin('class', className);
        if (sizes) {
            openingTag.attrSet('data-size', sizes[openingTag.tag as HeadingTag] ?? 'xs');
        }

        return self.renderToken(tokens, index, options);
    };
}

md.renderer.rules.heading_open = styleRendererRule('ds-heading', DS_HEADING_SIZES);
md.renderer.rules.paragraph_open = styleRendererRule('ds-paragraph');
md.renderer.rules.table_open = styleRendererRule('ds-table');
md.renderer.rules.ordered_list_open = styleRendererRule('ds-list');
md.renderer.rules.bullet_list_open = styleRendererRule('ds-list');

// linkify-it 6 (markdown-it 15) only links URLs with a scheme by default. The
// model often writes addresses as "www.vestfoldfylke.no" or "udir.no", so keep
// linking those as before.
md.linkify.set({ fuzzyLink: true });

const WEB_LINK = /^https?:\/\//i;
const MAIL_OR_PHONE_LINK = /^(mailto|tel):/i;

// A web link opens in a new tab: leaving the page would stop an answer still
// being written. Other links, such as a document's relative or #-links, lead
// nowhere here, so they stay as text.
DOMPurify.addHook('afterSanitizeAttributes', node => {
    if (!(node instanceof HTMLAnchorElement)) {
        return;
    }

    // The raw attribute: node.href would turn a relative link into a full URL.
    const href = node.getAttribute('href');
    if (href === null) {
        return;
    }

    if (MAIL_OR_PHONE_LINK.test(href)) {
        node.classList.add('ds-link');
        return;
    }

    if (WEB_LINK.test(href)) {
        node.classList.add('ds-link');
        node.setAttribute('target', '_blank');
        node.setAttribute('rel', 'noopener noreferrer');
        return;
    }

    node.removeAttribute('href');
});

interface StreamState {
    id: string;
    buffer: string;
    el: HTMLElement | null;
    rafHandle: number;
}

const streamStates = new Map<string, StreamState>();
const COPIED_FEEDBACK_MS = 1200;

function markCopied(button: HTMLElement): void {
    button.classList.add('is-copied');
    setTimeout(() => button.classList.remove('is-copied'), COPIED_FEEDBACK_MS);
}

async function copyPlainTextToClipboard(text: string, button: HTMLElement): Promise<void> {
    if (!text) {
        return;
    }

    try {
        await navigator.clipboard.writeText(text);
        markCopied(button);
    } catch (err) {
        console.warn('Copy failed', err);
    }
}

async function copyRichToClipboard(markdown: string, button: HTMLElement): Promise<void> {
    if (!markdown) {
        return;
    }

    const html = DOMPurify.sanitize(md.render(markdown));

    try {
        await navigator.clipboard.write([
            new ClipboardItem({
                'text/html': new Blob([html], {type: 'text/html'}),
                'text/plain': new Blob([markdown], {type: 'text/plain'}),
            }),
        ]);

        markCopied(button);
    } catch (err) {
        console.warn('Rich copy failed, falling back to plain text', err);
        await copyPlainTextToClipboard(markdown, button);
    }
}

// Wrap each <pre> in a positioned container and drop a copy button in.
// Idempotent: skips already-wrapped <pre> so re-renders of the same content
// don't stack duplicates.
function injectCodeBlockCopy(el: HTMLElement): void {
    el.querySelectorAll('pre').forEach(pre => {
        if (pre.parentElement?.classList.contains('chat-code-block')) {
            return;
        }

        const wrapper = document.createElement('div');
        wrapper.className = 'chat-code-block';
        pre.parentNode?.insertBefore(wrapper, pre);
        wrapper.appendChild(pre);

        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'ds-button chat-code-copy';
        button.dataset.icon = 'true';
        button.dataset.variant = 'tertiary';
        button.dataset.size = 'sm';
        button.dataset.tooltip = 'Kopier kode';
        button.setAttribute('aria-label', 'Kopier kode');
        button.innerHTML =
            '<span class="material-symbols-outlined icon-copy-confirm" aria-hidden="true">check</span>' +
            '<span class="material-symbols-outlined icon-copy" aria-hidden="true">content_copy</span>';
        button.addEventListener('click', () => {
            const code = pre.querySelector('code');
            copyPlainTextToClipboard(code?.textContent ?? '', button);
        });
        wrapper.appendChild(button);
    });
}

// Message-level copy: read joined prose from the turn's .markdown-fallback divs.
// Delegated at document to catch any AssistantTurn Blazor inserts later.
document.addEventListener('click', event => {
    const button = event.target instanceof Element
        ? event.target.closest<HTMLElement>('[data-copy-turn-id]')
        : null;
    if (!button) {
        return;
    }

    const turn = button.closest<HTMLElement>('.assistant-turn');
    if (!turn) {
        return;
    }

    const parts = turn.querySelectorAll('.markdown-fallback');

    const text = Array.from(parts)
        .map(el => el.textContent)
        .filter(t => t)
        .join('\n\n');

    copyRichToClipboard(text, button);
});

function renderInto(el: HTMLElement | null, source: string | null | undefined, { highlight = false }: { highlight?: boolean } = {}): void {
    if (!el) {
        return;
    }
    const html = md.render(source ?? '');
    el.innerHTML = DOMPurify.sanitize(html);
    if (highlight) {
        // prevents highlightjs from "guessing" which language to style
        el.querySelectorAll('pre code[class*="language-"]').forEach(node => hljs.highlightElement(node as HTMLElement));
        injectCodeBlockCopy(el);
    }
    // No scroll call: chat-scroll.ts reacts to size after layout instead of
    // forcing one right after this write.
}

function elForStream(id: string): HTMLElement | null {
    return document.getElementById(`stream-${id}`);
}

// Coalesce rapid streamAppend calls into one render per animation frame.
// Bounds work at display refresh (~60Hz) regardless of token arrival rate.
// rafHandle: 0 = no frame queued; a positive integer = frame in flight.
// Element lookup is deferred to render time: the DOM node may not exist yet
// when streamStart/streamAppend arrive (Blazor's render batch and this JS
// interop call race over SignalR).
function scheduleRender(state: StreamState): void {
    if (state.rafHandle) {
        return;
    }
    state.rafHandle = requestAnimationFrame(() => {
        state.rafHandle = 0;
        state.el ??= elForStream(state.id);
        renderInto(state.el, state.buffer);
    });
}

export function streamStart(id: string): void {
    streamStates.set(id, { id, buffer: '', el: null, rafHandle: 0 });
}

export function streamAppend(id: string, text: string): void {
    let state = streamStates.get(id);
    if (!state) {
        state = { id, buffer: '', el: null, rafHandle: 0 };
        streamStates.set(id, state);
    }
    state.buffer += text;
    scheduleRender(state);
}

// Paints before dropping rather than cancelling the frame: the last chunk usually
// arrives just before this, and Blazor's final render waits on a database write.
// Painting now also stops a late frame landing over that render.
export function streamEnd(id: string): void {
    const state = streamStates.get(id);
    if (state?.rafHandle) {
        cancelAnimationFrame(state.rafHandle);
        state.rafHandle = 0;
        state.el ??= elForStream(state.id);
        renderInto(state.el, state.buffer);
    }
    streamStates.delete(id);
}

// Called by TextBlock for each finished segment. The only path that runs
// hljs and injects copy buttons.
export function renderMarkdown(element: HTMLElement | null, source: string): void {
    renderInto(element, source, {highlight: true});
}

declare global {
    interface Window {
        chatClient: {
            streamStart: typeof streamStart;
            streamAppend: typeof streamAppend;
            streamEnd: typeof streamEnd;
            renderMarkdown: typeof renderMarkdown;
            initChatLog: typeof initChatLog;
            initComposer: typeof initComposer;
            setComposerBusy: typeof setComposerBusy;
            setComposerUploading: typeof setComposerUploading;
            setComposerUsageQuotaExhausted: typeof setComposerUsageQuotaExhausted;
            takeComposerValue: typeof takeComposerValue;
            markComposerSelectionRead: typeof markComposerSelectionRead;
            hidePopover: typeof hidePopover;
            showPlainText: typeof showPlainText;
            downloadFile: typeof downloadFile;
        };
    }
}

window.chatClient = {
    streamStart,
    streamAppend,
    streamEnd,
    renderMarkdown,
    initChatLog,
    initComposer,
    setComposerBusy,
    setComposerUploading,
    setComposerUsageQuotaExhausted,
    takeComposerValue,
    markComposerSelectionRead,
    hidePopover,
    showPlainText,
    downloadFile,
};
