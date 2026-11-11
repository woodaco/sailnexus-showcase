<script lang="ts">
    import { logger } from '$lib/utils/logger';
    import { onDestroy, tick } from 'svelte';
    import type { ExtractedElement } from '$lib/types/extractionReview';
    import * as reviewService from '$lib/services/extractionReviewService';
    import * as enrichmentService from '$lib/services/boatSubmissionDomService';
    import { safeCssAttrValue, highlightElements, injectHighlightStyles as injectHighlightCss, matchQuality, type MatchInfo } from '$lib/utils/extraction/highlightManager';
    import { processHtml as processHtmlUrls } from '$lib/utils/extraction/htmlProcessor';
    import { createPanController } from '$lib/utils/extraction/panController';
    import ViewportControls from './ViewportControls.svelte';
    import ElementsPanel from './ElementsPanel.svelte';
    import BoundingBoxOverlay from './BoundingBoxOverlay.svelte';

    interface Props {
        captureId?: number;
        boatId?: number;
        sourceUrl?: string;
        onElementClick?: (element: ExtractedElement) => void;
        onElementSelect?: (element: ExtractedElement | null) => void;
        onLoadStateChange?: (state: { loading: boolean; error: string | null; elementCount: number }) => void;
        initialSelectedField?: string;
    }

    let {
        captureId,
        boatId,
        sourceUrl,
        onElementClick,
        onElementSelect,
        onLoadStateChange,
        initialSelectedField
    }: Props = $props();

    // State
    let loading = $state(true);
    let retrying = $state(false);
    let error = $state<string | null>(null);
    let html = $state<string | null>(null);
    let processedHtml = $state<string | null>(null);
    let elements = $state<ExtractedElement[]>([]);
    let selectedElement = $state<ExtractedElement | null>(null);
    let hoveredElement = $state<ExtractedElement | null>(null);
    let showHighlights = $state(true);
    let iframeRef = $state<HTMLIFrameElement | null>(null);
    let containerRef = $state<HTMLDivElement | null>(null);
    let viewportRef = $state<HTMLDivElement | null>(null);
    let scale = $state(0.6);
    let highlightMode = $state<'bounding-box' | 'xpath'>('xpath');

    // Pan/drag state — wiring lives in panController; this flag drives cursor styling.
    let isPanning = $state(false);

    // Content dimensions
    const contentWidth = 1400;
    let contentHeight = $state(2000);

    // Track highlighting results — live truth for located/fuzzy/unmatched status.
    let highlightResults = $state<Map<string, MatchInfo>>(new Map());

    // Computed
    let highlightedCount = $derived(
        [...highlightResults.values()].filter(v => matchQuality(v) !== 'unmatched').length
    );
    let failedHighlights = $derived(
        [...highlightResults.entries()]
            .filter(([_, v]) => matchQuality(v) === 'unmatched')
            .map(([k, _]) => k)
    );

    // Timer tracking for cleanup
    let iframeLoadTimers: ReturnType<typeof setTimeout>[] = [];

    let propsValid = $derived(captureId !== undefined || boatId !== undefined);

    // Load data on mount AND when captureId/boatId changes
    let loadGeneration = 0;

    $effect(() => {
        const cid = captureId;
        const bid = boatId;
        if (cid !== undefined || bid !== undefined) {
            const thisGeneration = ++loadGeneration;
            loadData().then(() => {
                if (thisGeneration !== loadGeneration) return;
            });
        }
    });

    $effect(() => {
        onLoadStateChange?.({ loading, error, elementCount: elements.length });
    });

    $effect(() => {
        if (initialSelectedField && elements.length > 0 && !loading) {
            const element = elements.find(el => el.fieldName === initialSelectedField);
            if (element && selectedElement?.fieldName !== initialSelectedField) {
                handleElementClick(element);
            }
        }
    });

    async function loadData() {
        loading = true;
        error = null;
        highlightResults = new Map<string, MatchInfo>();

        try {
            let htmlResult: string;
            let elementsResult: ExtractedElement[];

            if (boatId) {
                [htmlResult, elementsResult] = await Promise.all([
                    enrichmentService.getBoatDecompressedHtml(boatId),
                    enrichmentService.getBoatExtractedElements(boatId)
                ]);
            } else if (captureId) {
                [htmlResult, elementsResult] = await Promise.all([
                    reviewService.getDecompressedHtml(captureId),
                    reviewService.getExtractedElements(captureId)
                ]);
            } else {
                throw new Error('Either captureId or boatId must be provided');
            }

            html = htmlResult;
            elements = elementsResult;

            const hasBoundingBoxes = elementsResult.some(
                (el: ExtractedElement) => el.boundingBox && el.boundingBox.width > 0
            );
            highlightMode = hasBoundingBoxes ? 'bounding-box' : 'xpath';

            if (htmlResult) {
                const addHighlights = highlightMode === 'xpath';
                processedHtml = buildProcessedHtml(htmlResult, elementsResult, addHighlights);
            } else {
                processedHtml = htmlResult;
            }
        } catch (e) {
            const baseError = e instanceof Error ? e.message : 'Failed to load DOM replay';
            if (baseError.includes('404') || baseError.includes('not found')) {
                error = 'DOM capture not found. The capture may have been deleted or never created.';
            } else if (baseError.includes('401') || baseError.includes('403') || baseError.includes('unauthorized')) {
                error = 'Access denied. You may not have permission to view this capture.';
            } else if (baseError.includes('network') || baseError.includes('fetch') || baseError.includes('ECONNREFUSED')) {
                error = 'Network error. Please check your connection and try again.';
            } else if (baseError.includes('timeout')) {
                error = 'Request timed out. The server may be busy or the capture is very large.';
            } else {
                error = baseError;
            }
            logger.error('Failed to load DOM replay:', { captureId, boatId, error: baseError });
        } finally {
            loading = false;
            retrying = false;
        }
    }

    async function retryLoad() {
        if (retrying) return;
        retrying = true;
        await loadData();
    }

    /**
     * Build the final HTML string: rewrite URLs, then optionally inject highlight styles
     * and mark elements. Uses shared utilities from highlightManager and htmlProcessor.
     */
    function buildProcessedHtml(rawHtml: string, elementsToHighlight: ExtractedElement[], addHighlights: boolean): string {
        // Step 1: Rewrite relative URLs using shared utility
        let result = processHtmlUrls(rawHtml, sourceUrl);

        // Step 2: Optionally inject highlights
        if (addHighlights && elementsToHighlight.length > 0) {
            const parser = new DOMParser();
            const doc = parser.parseFromString(result, 'text/html');

            // Inject highlight CSS classes
            injectHighlightCss(doc);

            // Find and highlight elements, get results map
            highlightResults = highlightElements(doc, elementsToHighlight);

            result = doc.documentElement.outerHTML;
        }

        return result;
    }

    // Re-process when highlight toggle changes
    let prevShowHighlights = $state<boolean | undefined>(undefined);
    $effect(() => {
        const current = showHighlights;
        if (prevShowHighlights !== undefined && prevShowHighlights !== current && html) {
            processedHtml = buildProcessedHtml(html, elements, current && highlightMode === 'xpath');
        }
        prevShowHighlights = current;
    });

    /**
     * Re-run element location against the live iframe DOM. Useful after a
     * reviewer edits a corrected value or after dynamic content has
     * rendered into the captured page.
     */
    function reLocateAll() {
        if (!iframeRef?.contentDocument) return;
        const doc = iframeRef.contentDocument;
        // Reset existing data-sdfi-field markers so stale matches don't win
        // the Strategy-0 fast path.
        doc.querySelectorAll('[data-sdfi-field]').forEach(el => {
            el.removeAttribute('data-sdfi-field');
        });
        // Clear highlight classes; highlightElements will re-add them.
        const classes = [
            'sdfi-highlight', 'sdfi-highlight-flagged', 'sdfi-highlight-fuzzy',
            'sdfi-highlight-low-confidence', 'sdfi-highlight-high-confidence'
        ];
        for (const cls of classes) {
            doc.querySelectorAll(`.${cls}`).forEach(el => el.classList.remove(cls));
        }
        highlightResults = highlightElements(doc, elements);
    }

    // Element interaction handlers

    function handleElementClick(element: ExtractedElement) {
        selectedElement = element;
        onElementClick?.(element);
        onElementSelect?.(element);
        updateIframeHighlight(element.fieldName, 'selected');

        if (iframeRef?.contentDocument) {
            const targetEl = iframeRef.contentDocument.querySelector(`[data-sdfi-field="${safeCssAttrValue(element.fieldName)}"]`);
            if (targetEl) targetEl.scrollIntoView({ behavior: 'smooth', block: 'center' });
        }
    }

    function clearSelection() {
        selectedElement = null;
        onElementSelect?.(null);
        clearIframeHighlight('selected');
    }

    function handleElementHover(element: ExtractedElement | null) {
        hoveredElement = element;
        if (highlightMode === 'xpath' && iframeRef?.contentDocument) {
            if (element) {
                updateIframeHighlight(element.fieldName, 'hover');
            } else {
                clearIframeHighlight('hover');
            }
        }
    }

    function updateIframeHighlight(fieldName: string, type: 'hover' | 'selected') {
        if (!iframeRef?.contentDocument) return;
        const doc = iframeRef.contentDocument;
        const className = type === 'hover' ? 'sdfi-highlight-hover' : 'sdfi-highlight-selected';
        doc.querySelectorAll(`.${className}`).forEach(el => el.classList.remove(className));
        const targetEl = doc.querySelector(`[data-sdfi-field="${safeCssAttrValue(fieldName)}"]`);
        if (targetEl) targetEl.classList.add(className);
    }

    function clearIframeHighlight(type: 'hover' | 'selected' | 'all') {
        if (!iframeRef?.contentDocument) return;
        const doc = iframeRef.contentDocument;
        if (type === 'all' || type === 'hover') {
            doc.querySelectorAll('.sdfi-highlight-hover').forEach(el => el.classList.remove('sdfi-highlight-hover'));
        }
        if (type === 'all' || type === 'selected') {
            doc.querySelectorAll('.sdfi-highlight-selected').forEach(el => el.classList.remove('sdfi-highlight-selected'));
        }
    }

    // Zoom / Pan

    function resetZoom() {
        scale = 0.6;
        if (viewportRef) {
            viewportRef.scrollLeft = (viewportRef.scrollWidth - viewportRef.clientWidth) / 2;
            viewportRef.scrollTop = 0;
        }
    }

    async function fitToWidth() {
        if (viewportRef) {
            scale = Math.min(Math.max((viewportRef.clientWidth - 48) / contentWidth, 0.25), 1.2);
            await tick();
            if (viewportRef) { viewportRef.scrollLeft = 0; viewportRef.scrollTop = 0; }
        }
    }

    const panController = createPanController({
        getViewport: () => viewportRef,
        getScale: () => scale,
        setScale: (s) => { scale = s; },
        setIsPanning: (p) => { isPanning = p; },
        resetZoom
    });

    function pannable(node: HTMLElement) {
        return panController.attach(node);
    }

    // Iframe content height

    function updateContentHeight() {
        if (!iframeRef?.contentDocument?.body) return;
        try {
            const doc = iframeRef.contentDocument;
            const scrollHeight = Math.max(
                doc.body.scrollHeight, doc.documentElement.scrollHeight,
                doc.body.offsetHeight, doc.documentElement.offsetHeight
            );
            const newHeight = Math.max(scrollHeight + 100, 800);
            if (Math.abs(newHeight - contentHeight) > 50) contentHeight = newHeight;
        } catch (e) {
            logger.warn('Could not measure iframe content height', { error: e instanceof Error ? e.message : String(e) });
        }
    }

    // Reverse-hover: when the reviewer hovers an annotated element inside the
    // iframe, highlight its matching row in the panel. Re-bound per iframe
    // load to survive srcdoc refreshes.
    function attachIframeHoverBridge() {
        const doc = iframeRef?.contentDocument;
        if (!doc) return;

        const findFieldFromTarget = (el: EventTarget | null): string | null => {
            let node: Element | null = (el as Element) ?? null;
            while (node && node.nodeType === Node.ELEMENT_NODE) {
                const f = node.getAttribute?.('data-sdfi-field');
                if (f) return f;
                node = node.parentElement;
            }
            return null;
        };

        const onMove = (e: Event) => {
            if (highlightMode !== 'xpath') return;
            const field = findFieldFromTarget(e.target);
            if (!field) return;
            const match = elements.find(el => el.fieldName === field);
            if (match && hoveredElement?.fieldName !== field) {
                handleElementHover(match);
            }
        };
        const onLeave = () => {
            if (hoveredElement) handleElementHover(null);
        };
        const onClick = (e: MouseEvent) => {
            if (highlightMode !== 'xpath') return;
            const field = findFieldFromTarget(e.target);
            if (!field) return;
            const match = elements.find(el => el.fieldName === field);
            if (match) {
                e.preventDefault();
                handleElementClick(match);
            }
        };

        doc.addEventListener('mousemove', onMove);
        doc.addEventListener('mouseleave', onLeave);
        doc.addEventListener('click', onClick);
    }

    function handleIframeLoad() {
        iframeLoadTimers.forEach(t => clearTimeout(t));
        iframeLoadTimers = [
            setTimeout(updateContentHeight, 100),
            setTimeout(updateContentHeight, 500),
            setTimeout(updateContentHeight, 1500)
        ];
        attachIframeHoverBridge();
    }

    onDestroy(() => { iframeLoadTimers.forEach(t => clearTimeout(t)); });
</script>

<!-- MAIN CONTAINER -->
<div class="dom-replay-viewer flex flex-col h-[calc(100vh-200px)]" bind:this={containerRef}>
    <ViewportControls
        {scale}
        {showHighlights}
        {highlightMode}
        {highlightedCount}
        totalElements={elements.length}
        {failedHighlights}
        onScaleChange={(s) => scale = s}
        onHighlightsToggle={(v) => showHighlights = v}
        onHighlightModeChange={(m) => highlightMode = m}
        onFitToWidth={fitToWidth}
        onResetZoom={resetZoom}
    />

    {#if !propsValid}
        <div class="flex flex-col items-center justify-center flex-1 bg-slate-900 p-8">
            <div class="text-center max-w-md">
                <svg class="w-16 h-16 text-amber-400 mx-auto mb-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" />
                </svg>
                <h3 class="text-lg font-semibold text-amber-400 mb-2">Configuration Required</h3>
                <p class="text-slate-400 text-sm">
                    Either a <code class="px-1 py-0.5 bg-slate-700 rounded text-cyan-300">captureId</code> or
                    <code class="px-1 py-0.5 bg-slate-700 rounded text-cyan-300">boatId</code> must be provided.
                </p>
            </div>
        </div>
    {:else if loading}
        <div class="flex flex-col items-center justify-center flex-1 bg-slate-900 p-8">
            <svg class="animate-spin w-12 h-12 text-cyan-500" xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24">
                <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
                <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
            </svg>
            <p class="text-slate-400 mt-4 text-sm">Loading DOM replay...</p>
            <p class="text-slate-500 text-xs mt-1">
                {#if captureId}Capture ID: {captureId}{:else if boatId}Boat ID: {boatId}{/if}
            </p>
        </div>
    {:else if error}
        <div class="flex flex-col items-center justify-center flex-1 bg-slate-900 p-8">
            <div class="text-center max-w-md">
                <svg class="w-16 h-16 text-red-400 mx-auto mb-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" />
                </svg>
                <h3 class="text-lg font-semibold text-red-400 mb-2">Failed to Load DOM Replay</h3>
                <p class="text-slate-400 text-sm mb-4">{error}</p>
                <div class="flex flex-col gap-3">
                    <button type="button"
                        class="px-4 py-2 bg-slate-700 rounded text-sm text-slate-200 hover:bg-slate-600 transition-colors disabled:opacity-50 disabled:cursor-not-allowed flex items-center justify-center gap-2"
                        onclick={retryLoad}
                        disabled={retrying}
                    >
                        {#if retrying}
                            <svg class="animate-spin w-4 h-4" xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24">
                                <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
                                <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
                            </svg>
                            Retrying...
                        {:else}
                            <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15" />
                            </svg>
                            Retry Loading
                        {/if}
                    </button>
                    {#if sourceUrl}
                        <a href={sourceUrl} target="_blank" rel="noopener noreferrer"
                            class="px-4 py-2 bg-cyan-600 rounded text-sm text-white hover:bg-cyan-500 transition-colors text-center">
                            View Original Page
                        </a>
                    {/if}
                </div>
                <p class="text-xs text-slate-500 mt-4">
                    {#if captureId}Capture ID: {captureId}{:else if boatId}Boat ID: {boatId}{/if}
                </p>
            </div>
        </div>
    {:else if processedHtml}
        <!-- SIDE-BY-SIDE LAYOUT -->
        <div class="flex flex-1 overflow-hidden">
            <!-- LEFT: DOM Preview Viewport -->
            <div
                use:pannable
                bind:this={viewportRef}
                class="dom-viewport flex-1 min-w-0 overflow-auto bg-slate-900 relative"
                style="cursor: {isPanning ? 'grabbing' : 'grab'};"
                role="application"
                aria-label="DOM preview viewport - drag to pan, use Ctrl+/- to zoom"
            >
                <div class="sticky top-4 left-4 z-20 inline-block">
                    <span class="text-xs px-2 py-1 bg-cyan-600/90 text-white rounded font-medium shadow-lg">
                        {highlightMode === 'xpath' ? 'XPath Highlighting' : 'Bounding Box'}
                    </span>
                </div>

                <div class="dom-content-wrapper flex justify-center p-6 pt-2 min-h-full">
                    <div
                        class="dom-scaled-content relative bg-white shadow-2xl rounded-lg overflow-hidden flex-shrink-0"
                        style="width: {contentWidth}px; transform: scale({scale}); transform-origin: top center; margin-bottom: {contentHeight * (scale - 1)}px;"
                    >
                        <!-- SECURITY: allow-same-origin required for contentDocument highlight access.
                             Script execution blocked by server-side CSP (script-src 'none') on HTML endpoints. -->
                        <iframe
                            bind:this={iframeRef}
                            srcdoc={processedHtml}
                            class="w-full border-0 bg-white"
                            style="height: {contentHeight}px; pointer-events: {highlightMode === 'xpath' && !isPanning ? 'auto' : 'none'};"
                            sandbox="allow-same-origin"
                            title="Page Preview"
                            onload={handleIframeLoad}
                        ></iframe>

                        {#if showHighlights && highlightMode === 'bounding-box'}
                            <BoundingBoxOverlay
                                {elements}
                                {selectedElement}
                                {hoveredElement}
                                {scale}
                                viewportWidth={contentWidth}
                                viewportHeight={contentHeight}
                                onElementClick={handleElementClick}
                                onElementHover={handleElementHover}
                            />
                        {/if}
                    </div>
                </div>
            </div>

            <ElementsPanel
                {elements}
                {selectedElement}
                {hoveredElement}
                {highlightResults}
                onElementClick={handleElementClick}
                onElementHover={handleElementHover}
                onClearSelection={clearSelection}
                onReLocateAll={reLocateAll}
            />
        </div>

        <!-- Floating Tooltip for Hovered Element -->
        {#if hoveredElement}
            <div class="fixed bottom-4 left-4 bg-slate-800 border border-orange-500/50 rounded-lg shadow-xl p-4 max-w-sm z-50">
                <div class="font-semibold text-sm text-orange-300">{hoveredElement.fieldName}</div>
                <div class="text-sm text-slate-200 mt-1">{hoveredElement.extractedValue || '(empty)'}</div>
                <div class="text-xs text-slate-400 mt-2">
                    Confidence: {(hoveredElement.confidence * 100).toFixed(0)}%
                    {#if hoveredElement.isFlagged}
                        <span class="text-red-400 ml-2">Flagged: {hoveredElement.flagReason}</span>
                    {/if}
                </div>
                {#if hoveredElement.xpath}
                    <div class="text-xs text-slate-500 mt-2 truncate">XPath: {hoveredElement.xpath}</div>
                {/if}
            </div>
        {/if}
    {:else}
        <div class="flex flex-col items-center justify-center flex-1 bg-slate-900 p-8">
            <div class="text-center max-w-md">
                <svg class="w-16 h-16 text-slate-600 mx-auto mb-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z" />
                </svg>
                <h3 class="text-lg font-semibold text-slate-400 mb-2">No DOM Capture Available</h3>
                <p class="text-slate-500 text-sm mb-4">The page HTML was not captured during extraction.</p>
                <ul class="text-slate-500 text-xs text-left list-disc list-inside mb-4 space-y-1">
                    <li>The extraction used a legacy code path</li>
                    <li>DOM capture was disabled for this scraper</li>
                    <li>The page loaded dynamically and capture failed</li>
                </ul>
                {#if sourceUrl}
                    <a href={sourceUrl} target="_blank" rel="noopener noreferrer"
                        class="inline-flex items-center gap-2 px-4 py-2 bg-cyan-600 rounded text-sm text-white hover:bg-cyan-500 transition-colors">
                        <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M10 6H6a2 2 0 00-2 2v10a2 2 0 002 2h10a2 2 0 002-2v-4M14 4h6m0 0v6m0-6L10 14" />
                        </svg>
                        View Original Page
                    </a>
                {:else}
                    <p class="text-slate-600 text-xs">No source URL available</p>
                {/if}
                <p class="text-xs text-slate-600 mt-4">
                    {#if captureId}Capture ID: {captureId}{:else if boatId}Boat ID: {boatId}{:else}No capture or boat ID provided{/if}
                </p>
            </div>
        </div>
    {/if}
</div>

<style>
    .dom-replay-viewer {
        background-color: rgb(15 23 42);
        border-radius: 0.5rem;
        box-shadow: 0 20px 25px -5px rgb(0 0 0 / 0.1), 0 8px 10px -6px rgb(0 0 0 / 0.1);
        overflow: hidden;
    }
    .dom-viewport {
        scroll-behavior: auto;
        user-select: none;
        -webkit-user-select: none;
    }
    .dom-viewport:focus {
        outline: 2px solid rgb(6, 182, 212);
        outline-offset: -2px;
    }
    .dom-content-wrapper { min-width: max-content; }
    .dom-scaled-content { transition: transform 0.15s ease-out; }
    .dom-replay-viewer ::-webkit-scrollbar { width: 12px; height: 12px; }
    .dom-replay-viewer ::-webkit-scrollbar-track { background: rgb(30, 41, 59); border-radius: 6px; }
    .dom-replay-viewer ::-webkit-scrollbar-thumb { background: rgb(71, 85, 105); border-radius: 6px; border: 2px solid rgb(30, 41, 59); }
    .dom-replay-viewer ::-webkit-scrollbar-thumb:hover { background: rgb(100, 116, 139); }
    .dom-replay-viewer ::-webkit-scrollbar-corner { background: rgb(30, 41, 59); }
    .dom-viewport { scrollbar-width: auto; scrollbar-color: rgb(71, 85, 105) rgb(30, 41, 59); }
</style>
