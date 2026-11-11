<script lang="ts">
    import type { ExtractedElement } from '$lib/types/extractionReview';
    import * as reviewService from '$lib/services/extractionReviewService';
    import * as enrichmentService from '$lib/services/boatSubmissionDomService';
    import { safeCssAttrValue, getConfidenceBarColor, getConfidenceTextColor, injectHighlightStyles, highlightElements, matchQuality, type MatchInfo } from '$lib/utils/extraction/highlightManager';
    import { processHtml as processRawHtml } from '$lib/utils/extraction/htmlProcessor';

    interface Props {
        captureId?: number;
        boatId?: number;
        sourceUrl?: string;
        extractedData: Record<string, unknown>;
        elements: ExtractedElement[];
        onFieldSelect?: (fieldName: string) => void;
        selectedField?: string | null;
    }

    let {
        captureId,
        boatId,
        sourceUrl,
        extractedData,
        elements,
        onFieldSelect,
        selectedField = null
    }: Props = $props();

    // State
    let loading = $state(true);
    let error = $state<string | null>(null);
    let html = $state<string | null>(null);
    let iframeRef = $state<HTMLIFrameElement | null>(null);
    let scale = $state(0.5);
    let showOnlyMatched = $state(false);
    let sortBy = $state<'confidence' | 'name' | 'status'>('confidence');

    // Track which elements were found in DOM (live match info with strategy).
    let foundElements = $state<Map<string, MatchInfo>>(new Map());

    // Load HTML content
    $effect(() => {
        loadHtml();
    });

    async function loadHtml() {
        loading = true;
        error = null;

        try {
            let htmlResult: string;

            if (boatId) {
                htmlResult = await enrichmentService.getBoatDecompressedHtml(boatId);
            } else if (captureId) {
                htmlResult = await reviewService.getDecompressedHtml(captureId);
            } else {
                throw new Error('Either captureId or boatId must be provided');
            }

            html = processHtml(htmlResult);
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to load HTML';
        } finally {
            loading = false;
        }
    }

    // Process HTML to add base URL, highlight styles, and element highlights
    function processHtml(rawHtml: string): string {
        // Use shared HTML processor for base URL injection and relative URL rewriting
        const processedHtml = processRawHtml(rawHtml, sourceUrl);

        // Re-parse to inject highlights and styles
        const parser = new DOMParser();
        const doc = parser.parseFromString(processedHtml, 'text/html');

        // Inject shared highlight styles (includes comparison-view variants)
        injectHighlightStyles(doc);

        // Use shared bulk highlighting with comparison prefix
        const foundMap = highlightElements(doc, elements, { prefix: 'sdfi-comparison-highlight' });

        foundElements = foundMap;
        return doc.documentElement.outerHTML;
    }

    // Highlight selected field in iframe
    $effect(() => {
        if (!iframeRef?.contentDocument || !selectedField) return;

        const doc = iframeRef.contentDocument;

        // Remove previous selection
        doc.querySelectorAll('.sdfi-comparison-highlight-selected').forEach(el => {
            el.classList.remove('sdfi-comparison-highlight-selected');
        });

        // Add selection to new element
        const targetEl = doc.querySelector(`[data-sdfi-field="${safeCssAttrValue(selectedField)}"]`);
        if (targetEl) {
            targetEl.classList.add('sdfi-comparison-highlight-selected');
            targetEl.scrollIntoView({ behavior: 'smooth', block: 'center' });
        }
    });

    function handleIframeLoad() {
        if (!iframeRef?.contentDocument) return;

        const doc = iframeRef.contentDocument;

        // Use event delegation instead of per-element listeners
        doc.addEventListener('click', (e: Event) => {
            const target = (e.target as HTMLElement)?.closest('.sdfi-comparison-highlight');
            if (target) {
                e.preventDefault();
                e.stopPropagation();
                const fieldName = target.getAttribute('data-sdfi-field');
                if (fieldName && onFieldSelect) {
                    onFieldSelect(fieldName);
                }
            }
        });
    }

    function getElement(fieldName: string): ExtractedElement | undefined {
        return elements.find(e => e.fieldName === fieldName);
    }

    function getMatchStatus(fieldName: string): 'matched' | 'mismatch' | 'not-found' | 'low-confidence' {
        const element = getElement(fieldName);
        if (!element) return 'not-found';

        const quality = matchQuality(foundElements.get(fieldName));
        if (quality === 'unmatched') return 'not-found';

        if (element.isFlagged) return 'mismatch';
        if (element.confidence < 0.5) return 'low-confidence';
        if (element.confidence >= 0.7) return 'matched';
        return 'low-confidence';
    }

    function getStatusColors(status: 'matched' | 'mismatch' | 'not-found' | 'low-confidence'): {
        bg: string;
        border: string;
        text: string;
        icon: string;
    } {
        switch (status) {
            case 'matched':
                return {
                    bg: 'bg-green-50',
                    border: 'border-green-300',
                    text: 'text-green-700',
                    icon: 'text-green-500'
                };
            case 'mismatch':
                return {
                    bg: 'bg-red-50',
                    border: 'border-red-300',
                    text: 'text-red-700',
                    icon: 'text-red-500'
                };
            case 'not-found':
                return {
                    bg: 'bg-gray-50',
                    border: 'border-gray-300',
                    text: 'text-foreground',
                    icon: 'text-gray-400'
                };
            case 'low-confidence':
                return {
                    bg: 'bg-amber-50',
                    border: 'border-amber-300',
                    text: 'text-amber-700',
                    icon: 'text-amber-500'
                };
        }
    }

    function formatValue(value: unknown): string {
        if (value === null || value === undefined) return '(empty)';
        if (typeof value === 'object') return JSON.stringify(value);
        return String(value);
    }

    // Field display labels
    const fieldLabels: Record<string, string> = {
        make: 'Make',
        model: 'Model',
        year: 'Year',
        price: 'Price',
        length: 'Length',
        location: 'Location',
        condition: 'Condition',
        hullMaterial: 'Hull Material',
        engineType: 'Engine Type',
        fuelType: 'Fuel Type',
        description: 'Description',
        sellerName: 'Seller',
        sellerPhone: 'Phone',
        sellerEmail: 'Email'
    };

    let sortedFields = $derived.by(() => {
        const fields = Object.keys(extractedData);

        if (showOnlyMatched) {
            return fields.filter(f => matchQuality(foundElements.get(f)) !== 'unmatched');
        }

        return fields.sort((a, b) => {
            if (sortBy === 'confidence') {
                const confA = getElement(a)?.confidence ?? 0;
                const confB = getElement(b)?.confidence ?? 0;
                return confB - confA;
            }
            if (sortBy === 'status') {
                const statusOrder = { 'mismatch': 0, 'low-confidence': 1, 'not-found': 2, 'matched': 3 };
                const statusA = statusOrder[getMatchStatus(a)];
                const statusB = statusOrder[getMatchStatus(b)];
                return statusA - statusB;
            }
            // Default: name
            return a.localeCompare(b);
        });
    });

    // Summary stats
    let stats = $derived.by(() => {
        let matched = 0;
        let mismatch = 0;
        let notFound = 0;
        let lowConf = 0;

        for (const fieldName of Object.keys(extractedData)) {
            const status = getMatchStatus(fieldName);
            switch (status) {
                case 'matched': matched++; break;
                case 'mismatch': mismatch++; break;
                case 'not-found': notFound++; break;
                case 'low-confidence': lowConf++; break;
            }
        }

        return { matched, mismatch, notFound, lowConf, total: Object.keys(extractedData).length };
    });

    // Average confidence
    let avgConfidence = $derived.by(() => {
        const elementsWithConfidence = elements.filter(e => extractedData[e.fieldName] !== undefined);
        if (elementsWithConfidence.length === 0) return 0;
        const sum = elementsWithConfidence.reduce((acc, e) => acc + e.confidence, 0);
        return sum / elementsWithConfidence.length;
    });

    function zoomIn() {
        scale = Math.min(scale + 0.1, 1.5);
    }

    function zoomOut() {
        scale = Math.max(scale - 0.1, 0.2);
    }

    function resetZoom() {
        scale = 0.5;
    }
</script>

<div class="extraction-comparison-view h-full flex flex-col bg-gray-50">
    <!-- Stats Header -->
    <div class="bg-card border-b px-4 py-3">
        <div class="flex items-center justify-between flex-wrap gap-4">
            <!-- Summary Stats -->
            <div class="flex items-center gap-6">
                <div class="flex items-center gap-2">
                    <span class="w-3 h-3 rounded-full bg-green-500"></span>
                    <span class="text-sm text-muted-foreground">
                        <span class="font-semibold text-green-700">{stats.matched}</span> Matched
                    </span>
                </div>
                <div class="flex items-center gap-2">
                    <span class="w-3 h-3 rounded-full bg-amber-500"></span>
                    <span class="text-sm text-muted-foreground">
                        <span class="font-semibold text-amber-700">{stats.lowConf}</span> Low Conf
                    </span>
                </div>
                <div class="flex items-center gap-2">
                    <span class="w-3 h-3 rounded-full bg-red-500"></span>
                    <span class="text-sm text-muted-foreground">
                        <span class="font-semibold text-red-700">{stats.mismatch}</span> Flagged
                    </span>
                </div>
                <div class="flex items-center gap-2">
                    <span class="w-3 h-3 rounded-full bg-gray-400"></span>
                    <span class="text-sm text-muted-foreground">
                        <span class="font-semibold text-foreground">{stats.notFound}</span> Not Found
                    </span>
                </div>
                <div class="pl-4 border-l border-gray-200">
                    <span class="text-sm text-muted-foreground">
                        Avg Confidence:
                        <span class="font-semibold {getConfidenceTextColor(avgConfidence)}">
                            {(avgConfidence * 100).toFixed(0)}%
                        </span>
                    </span>
                </div>
            </div>

            <!-- Controls -->
            <div class="flex items-center gap-3">
                <label class="flex items-center gap-2 text-sm text-muted-foreground cursor-pointer">
                    <input
                        type="checkbox"
                        bind:checked={showOnlyMatched}
                        class="w-4 h-4 rounded border-gray-300 text-blue-600 focus:ring-blue-500"
                    />
                    Show only matched
                </label>
                <select
                    bind:value={sortBy}
                    class="px-3 py-1.5 text-sm border border-gray-300 rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500"
                >
                    <option value="confidence">Sort by Confidence</option>
                    <option value="status">Sort by Status</option>
                    <option value="name">Sort by Name</option>
                </select>
            </div>
        </div>
    </div>

    <!-- Main Content: Side-by-Side -->
    <div class="flex-1 flex overflow-hidden">
        <!-- Left: HTML Preview -->
        <div class="w-1/2 flex flex-col border-r border-gray-200">
            <!-- HTML Toolbar -->
            <div class="bg-slate-700 px-4 py-2 flex items-center justify-between">
                <span class="text-sm font-medium text-slate-200">Original HTML</span>
                <div class="flex items-center gap-2">
                    <button type="button"
                        class="px-2 py-1 bg-slate-600 rounded text-sm text-slate-200 hover:bg-slate-500"
                        onclick={zoomOut}
                    >
                        -
                    </button>
                    <button type="button"
                        class="px-3 py-1 bg-slate-600 rounded text-sm text-slate-200 hover:bg-slate-500 min-w-[60px]"
                        onclick={resetZoom}
                    >
                        {Math.round(scale * 100)}%
                    </button>
                    <button type="button"
                        class="px-2 py-1 bg-slate-600 rounded text-sm text-slate-200 hover:bg-slate-500"
                        onclick={zoomIn}
                    >
                        +
                    </button>
                </div>
            </div>

            <!-- HTML Content -->
            <div class="flex-1 overflow-auto bg-slate-800 p-4">
                {#if loading}
                    <div class="flex items-center justify-center h-full">
                        <div class="text-slate-400">Loading HTML...</div>
                    </div>
                {:else if error}
                    <div class="flex flex-col items-center justify-center h-full text-red-400">
                        <svg class="w-12 h-12 mb-3" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" />
                        </svg>
                        <p class="text-sm">{error}</p>
                        <button type="button"
                            class="mt-3 px-4 py-2 bg-slate-600 rounded text-sm text-slate-200 hover:bg-slate-500"
                            onclick={loadHtml}
                        >
                            Retry
                        </button>
                    </div>
                {:else if html}
                    <div class="flex justify-center">
                        <div
                            class="bg-card shadow-xl rounded overflow-hidden"
                            style="
                                width: 1200px;
                                transform: scale({scale});
                                transform-origin: top center;
                            "
                        >
                            <iframe
                                bind:this={iframeRef}
                                srcdoc={html}
                                class="w-full border-0"
                                style="height: 2000px; pointer-events: auto;"
                                sandbox="allow-same-origin"
                                title="HTML Preview"
                                onload={handleIframeLoad}
                            ></iframe>
                        </div>
                    </div>
                {:else}
                    <div class="flex items-center justify-center h-full text-slate-500">
                        No HTML content available
                    </div>
                {/if}
            </div>
        </div>

        <!-- Right: Extracted Fields -->
        <div class="w-1/2 flex flex-col bg-card">
            <!-- Fields Header -->
            <div class="bg-gray-100 px-4 py-2 border-b">
                <span class="text-sm font-medium text-foreground">
                    Extracted Data ({stats.total} fields)
                </span>
            </div>

            <!-- Fields List -->
            <div class="flex-1 overflow-auto p-4">
                <div class="space-y-3">
                    {#each sortedFields as fieldName (fieldName)}
                        {@const element = getElement(fieldName)}
                        {@const status = getMatchStatus(fieldName)}
                        {@const colors = getStatusColors(status)}
                        {@const confidence = element?.confidence ?? 0}
                        {@const isSelected = selectedField === fieldName}

                        <button type="button"
                            class="w-full text-left p-4 rounded-lg border-2 transition-all {colors.bg} {colors.border}
                                {isSelected ? 'ring-2 ring-blue-500 ring-offset-2' : 'hover:shadow-md'}"
                            onclick={() => onFieldSelect?.(fieldName)}
                        >
                            <!-- Field Header -->
                            <div class="flex items-center justify-between mb-2">
                                <div class="flex items-center gap-2">
                                    <!-- Status Icon -->
                                    <span class={colors.icon}>
                                        {#if status === 'matched'}
                                            <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 20 20">
                                                <path fill-rule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zm3.707-9.293a1 1 0 00-1.414-1.414L9 10.586 7.707 9.293a1 1 0 00-1.414 1.414l2 2a1 1 0 001.414 0l4-4z" clip-rule="evenodd" />
                                            </svg>
                                        {:else if status === 'mismatch'}
                                            <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 20 20">
                                                <path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7 4a1 1 0 11-2 0 1 1 0 012 0zm-1-9a1 1 0 00-1 1v4a1 1 0 102 0V6a1 1 0 00-1-1z" clip-rule="evenodd" />
                                            </svg>
                                        {:else if status === 'low-confidence'}
                                            <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 20 20">
                                                <path fill-rule="evenodd" d="M8.257 3.099c.765-1.36 2.722-1.36 3.486 0l5.58 9.92c.75 1.334-.213 2.98-1.742 2.98H4.42c-1.53 0-2.493-1.646-1.743-2.98l5.58-9.92zM11 13a1 1 0 11-2 0 1 1 0 012 0zm-1-8a1 1 0 00-1 1v3a1 1 0 002 0V6a1 1 0 00-1-1z" clip-rule="evenodd" />
                                            </svg>
                                        {:else}
                                            <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 20 20">
                                                <path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-8-3a1 1 0 00-.867.5 1 1 0 11-1.731-1A3 3 0 0113 8a3.001 3.001 0 01-2 2.83V11a1 1 0 11-2 0v-1a1 1 0 011-1 1 1 0 100-2zm0 8a1 1 0 100-2 1 1 0 000 2z" clip-rule="evenodd" />
                                            </svg>
                                        {/if}
                                    </span>

                                    <!-- Field Name -->
                                    <span class="font-semibold {colors.text}">
                                        {fieldLabels[fieldName] || fieldName}
                                    </span>

                                    <!-- Status Badge -->
                                    <span class="px-2 py-0.5 text-xs font-medium rounded-full {colors.bg} {colors.text} border {colors.border}">
                                        {status === 'matched' ? 'Matched' :
                                         status === 'mismatch' ? 'Flagged' :
                                         status === 'low-confidence' ? 'Low Conf' : 'Not Found'}
                                    </span>
                                </div>

                                <!-- Confidence Score -->
                                {#if element}
                                    <div class="flex items-center gap-2">
                                        <div class="w-24 h-2 bg-gray-200 rounded-full overflow-hidden">
                                            <div
                                                class="h-full rounded-full transition-all {getConfidenceBarColor(confidence)}"
                                                style="width: {confidence * 100}%"
                                            ></div>
                                        </div>
                                        <span class="text-sm font-medium {getConfidenceTextColor(confidence)} min-w-[40px] text-right">
                                            {(confidence * 100).toFixed(0)}%
                                        </span>
                                    </div>
                                {/if}
                            </div>

                            <!-- Field Value -->
                            <div class="bg-white/80 rounded px-3 py-2 border border-gray-200">
                                <p class="text-sm text-foreground break-words">
                                    {formatValue(extractedData[fieldName])}
                                </p>
                            </div>

                            <!-- Element Details -->
                            {#if element}
                                <div class="mt-2 flex flex-wrap gap-3 text-xs text-muted-foreground">
                                    <span>Stage: {element.extractedAtStage}</span>
                                    {#if element.cssSelector}
                                        <span class="font-mono truncate max-w-[200px]" title={element.cssSelector}>
                                            {element.cssSelector}
                                        </span>
                                    {/if}
                                    {#if element.isFlagged && element.flagReason}
                                        <span class="text-red-600 font-medium">
                                            Flag: {element.flagReason}
                                        </span>
                                    {/if}
                                </div>

                                <!-- Original HTML snippet if available -->
                                {#if element.outerHtml && isSelected}
                                    <div class="mt-3">
                                        <div class="text-xs font-medium text-muted-foreground mb-1">Source HTML:</div>
                                        <pre class="p-2 bg-gray-100 rounded text-xs overflow-x-auto max-h-24 text-foreground font-mono">{element.outerHtml.substring(0, 500)}{element.outerHtml.length > 500 ? '...' : ''}</pre>
                                    </div>
                                {/if}
                            {:else}
                                <div class="mt-2 text-xs text-gray-400">
                                    No extraction metadata available
                                </div>
                            {/if}
                        </button>
                    {/each}

                    {#if sortedFields.length === 0}
                        <div class="text-center text-muted-foreground py-8">
                            {showOnlyMatched ? 'No matched fields found' : 'No extracted data available'}
                        </div>
                    {/if}
                </div>
            </div>
        </div>
    </div>
</div>

<style>
    .extraction-comparison-view {
        min-height: 500px;
    }
</style>
