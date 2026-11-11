<script lang="ts">
    import type { ExtractedElement } from '$lib/types/extractionReview';
    import type { MatchInfo, MatchQuality } from '$lib/utils/extraction/highlightManager';
    import { matchQuality } from '$lib/utils/extraction/highlightManager';

    interface Props {
        elements: ExtractedElement[];
        selectedElement: ExtractedElement | null;
        hoveredElement: ExtractedElement | null;
        highlightResults: Map<string, MatchInfo>;
        onElementClick: (element: ExtractedElement) => void;
        onElementHover: (element: ExtractedElement | null) => void;
        onClearSelection: () => void;
        onReLocateAll?: () => void;
    }

    let {
        elements,
        selectedElement,
        hoveredElement,
        highlightResults,
        onElementClick,
        onElementHover,
        onClearSelection,
        onReLocateAll
    }: Props = $props();

    type QualityCount = Record<MatchQuality, number>;

    let qualityCounts = $derived.by<QualityCount>(() => {
        const counts: QualityCount = { strong: 0, fuzzy: 0, unmatched: 0 };
        for (const el of elements) {
            counts[matchQuality(highlightResults.get(el.fieldName))]++;
        }
        return counts;
    });

    // Sort: unmatched first (needs reviewer attention), then fuzzy, then strong.
    let sortedElements = $derived.by(() => {
        const rank: Record<MatchQuality, number> = { unmatched: 0, fuzzy: 1, strong: 2 };
        return [...elements].sort((a, b) => {
            const qa = rank[matchQuality(highlightResults.get(a.fieldName))];
            const qb = rank[matchQuality(highlightResults.get(b.fieldName))];
            if (qa !== qb) return qa - qb;
            return a.fieldName.localeCompare(b.fieldName);
        });
    });

    let expandedSnippets = $state<Set<string>>(new Set());

    function toggleSnippet(fieldName: string) {
        const next = new Set(expandedSnippets);
        if (next.has(fieldName)) next.delete(fieldName);
        else next.add(fieldName);
        expandedSnippets = next;
    }

    function strategyLabel(strategy: string | null | undefined): string {
        switch (strategy) {
            case 'data-attr': return 'data-attribute';
            case 'css': return 'CSS selector';
            case 'xpath': return 'XPath';
            case 'text-exact': return 'exact text';
            case 'text-direct': return 'direct text';
            case 'text-normalized': return 'normalised text';
            case 'text-numeric': return 'numeric variant';
            case 'text-contains': return 'fuzzy contains';
            case 'composite-ancestor': return 'composite ancestor';
            default: return 'not located';
        }
    }
</script>

<!-- RIGHT: Extracted Elements Panel -->
<div class="w-80 flex-shrink-0 bg-slate-800/80 border-l border-slate-700 flex flex-col overflow-hidden">
    <!-- Panel Header -->
    <div class="p-4 border-b border-slate-700 flex-shrink-0">
        <div class="flex items-center justify-between">
            <h3 class="font-semibold text-cyan-100 text-lg">
                Extracted Elements ({elements.length})
            </h3>
            <div class="flex items-center gap-1">
                {#if onReLocateAll}
                    <button type="button"
                        class="text-xs text-slate-400 hover:text-cyan-300 px-2 py-1 rounded hover:bg-slate-700/50 transition-colors flex items-center gap-1"
                        onclick={onReLocateAll}
                        title="Re-run element location against the live iframe DOM"
                    >
                        <svg class="w-3 h-3" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.582m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15" />
                        </svg>
                        Re-locate
                    </button>
                {/if}
                {#if selectedElement}
                    <button type="button"
                        class="text-xs text-slate-400 hover:text-slate-200 px-2 py-1 rounded hover:bg-slate-700/50 transition-colors"
                        onclick={onClearSelection}
                        title="Clear selection"
                    >
                        Clear
                    </button>
                {/if}
            </div>
        </div>
        <!-- Live match summary (derived from highlightResults, not stale flagReason) -->
        <div class="mt-2 flex items-center gap-3 text-xs">
            <span class="flex items-center gap-1 text-green-400" title="Located by data-attribute, selector, XPath, or exact text">
                <span class="w-1.5 h-1.5 rounded-full bg-green-500"></span>
                {qualityCounts.strong} located
            </span>
            {#if qualityCounts.fuzzy > 0}
                <span class="flex items-center gap-1 text-amber-300" title="Located by numeric variant or fuzzy text — verify the match">
                    <span class="w-1.5 h-1.5 rounded-full bg-amber-400"></span>
                    {qualityCounts.fuzzy} fuzzy
                </span>
            {/if}
            {#if qualityCounts.unmatched > 0}
                <span class="flex items-center gap-1 text-red-400" title="Could not find this value anywhere in the static HTML">
                    <span class="w-1.5 h-1.5 rounded-full bg-red-500"></span>
                    {qualityCounts.unmatched} unmatched
                </span>
            {/if}
        </div>
        {#if selectedElement}
            <div class="text-xs text-pink-400 mt-1">
                Selected: {selectedElement.fieldName}
            </div>
        {/if}
    </div>

    <!-- Scrollable Elements List -->
    <div class="flex-1 overflow-y-auto p-4 space-y-2">
        {#each sortedElements as element (element.fieldName)}
            {@const match = highlightResults.get(element.fieldName)}
            {@const quality = matchQuality(match)}
            {@const isExpanded = expandedSnippets.has(element.fieldName)}
            <div
                class="w-full rounded-lg transition-all duration-150 border
                    {selectedElement?.fieldName === element.fieldName
                        ? 'bg-pink-600/30 border-pink-500 ring-2 ring-pink-500/50'
                        : hoveredElement?.fieldName === element.fieldName
                        ? 'bg-orange-600/20 border-orange-500/50'
                        : 'bg-slate-700/50 border-slate-600/50 hover:bg-slate-600/50'}"
            >
                <button type="button"
                    class="w-full text-left p-3 group"
                    onclick={() => onElementClick(element)}
                    onmouseenter={() => onElementHover(element)}
                    onmouseleave={() => onElementHover(null)}
                    onfocus={() => onElementHover(element)}
                    onblur={() => onElementHover(null)}
                    title="{element.extractedValue || '(empty)'}\n\nMatched via: {strategyLabel(match?.strategy)}\nXPath: {element.xpath || 'N/A'}\nCSS: {element.cssSelector || 'N/A'}"
                >
                    <div class="flex justify-between items-start gap-2">
                        <!-- Field Name with live match indicator -->
                        <span class="font-medium text-sm text-cyan-200 flex items-center gap-1.5">
                            {#if quality === 'strong'}
                                <span class="w-2 h-2 rounded-full bg-green-500" title="Located: {strategyLabel(match?.strategy)}"></span>
                            {:else if quality === 'fuzzy'}
                                <span class="w-2 h-2 rounded-full bg-amber-400" title="Fuzzy match: {strategyLabel(match?.strategy)}"></span>
                            {:else}
                                <span class="w-2 h-2 rounded-full bg-red-500" title="Not located in static HTML"></span>
                            {/if}
                            {element.fieldName}
                        </span>
                        <!-- Confidence Badge -->
                        <span class="text-xs px-2 py-0.5 rounded-full font-medium flex-shrink-0
                            {element.confidence >= 0.9
                                ? 'bg-green-500/20 text-green-300 border border-green-500/30'
                                : element.confidence >= 0.5
                                ? 'bg-cyan-500/20 text-cyan-300 border border-cyan-500/30'
                                : 'bg-amber-500/20 text-amber-300 border border-amber-500/30'}">
                            {(element.confidence * 100).toFixed(0)}%
                        </span>
                    </div>
                    <!-- Extracted Value -->
                    <div class="text-sm text-slate-300 mt-1 line-clamp-2">
                        {element.extractedValue || '(empty)'}
                    </div>
                    <!-- Strategy + correction badges -->
                    <div class="flex items-center gap-2 mt-1.5 text-xs">
                        <span class="px-1.5 py-0.5 rounded bg-slate-900/60 text-slate-400 border border-slate-600/50">
                            {strategyLabel(match?.strategy)}
                        </span>
                        {#if element.wasCorrected}
                            <span class="px-1.5 py-0.5 rounded bg-purple-500/20 text-purple-300 border border-purple-500/30">
                                corrected
                            </span>
                        {/if}
                    </div>
                </button>

                <!-- Provenance snippet toggle — reviewers can inspect the source HTML inline. -->
                {#if element.outerHtml || element.textContent}
                    <button type="button"
                        class="w-full px-3 pb-2 text-left text-xs text-slate-500 hover:text-slate-300 transition-colors flex items-center gap-1"
                        onclick={() => toggleSnippet(element.fieldName)}
                    >
                        <svg class="w-3 h-3 transition-transform {isExpanded ? 'rotate-90' : ''}" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 5l7 7-7 7" />
                        </svg>
                        {isExpanded ? 'Hide' : 'Show'} source snippet
                    </button>
                    {#if isExpanded}
                        <div class="mx-3 mb-3 p-2 bg-slate-900/80 border border-slate-700 rounded text-xs font-mono text-slate-300 break-all whitespace-pre-wrap max-h-40 overflow-y-auto">
                            {element.outerHtml || element.textContent}
                        </div>
                    {/if}
                {/if}
            </div>
        {/each}

        {#if elements.length === 0}
            <div class="text-center py-8">
                <svg class="w-12 h-12 text-slate-600 mx-auto mb-3" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 11H5m14 0a2 2 0 012 2v6a2 2 0 01-2 2H5a2 2 0 01-2-2v-6a2 2 0 012-2m14 0V9a2 2 0 00-2-2M5 11V9a2 2 0 012-2m0 0V5a2 2 0 012-2h6a2 2 0 012 2v2M7 7h10" />
                </svg>
                <p class="text-slate-400 font-medium">No Extracted Elements</p>
                <p class="text-slate-500 text-xs mt-1">
                    The DOM was captured but no elements were extracted.
                </p>
            </div>
        {/if}
    </div>
</div>
