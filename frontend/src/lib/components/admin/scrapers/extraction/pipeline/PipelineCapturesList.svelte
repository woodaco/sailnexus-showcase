<script lang="ts">
    import { fly, slide } from 'svelte/transition';
    import {
        Filter, ChevronLeft, ChevronRight, CheckCircle, XCircle,
        AlertCircle, Loader2, Database, Eye
    } from '@lucide/svelte';
    import type { PipelineCaptureListItem } from '$lib/types/extractionPipeline';
    import { getQualityColorDark } from '$lib/utils/qualityColors';
    import { formatRelativeTime } from '$lib/utils/dateUtils';
    import * as captureStore from '$lib/stores/extractionCaptureStore.svelte';
    import { formatDuration, getDomainShort, truncateUrl } from './pipelineUtils';

    let {
        captures,
        capturesLoading,
        capturesError,
        capturesTotalCount,
        capturesCurrentPage,
        capturesTotalPages,
        selectedCaptureId,
        onSelect
    }: {
        captures: PipelineCaptureListItem[];
        capturesLoading: boolean;
        capturesError: string | null;
        capturesTotalCount: number;
        capturesCurrentPage: number;
        capturesTotalPages: number;
        selectedCaptureId: number | null;
        onSelect: (id: number) => void;
    } = $props();

    let pipelineFilterDomain = $state('');
    let pipelineFilterSuccess = $state<boolean | undefined>(undefined);
    let pipelineFilterQuality = $state('');
    let showPipelineFilters = $state(false);

    function applyPipelineFilters() {
        captureStore.loadCaptures({
            domain: pipelineFilterDomain || undefined,
            extractionSuccess: pipelineFilterSuccess,
            qualityLevel: pipelineFilterQuality || undefined,
            sortDescending: true
        });
    }

    function clearPipelineFilters() {
        pipelineFilterDomain = '';
        pipelineFilterSuccess = undefined;
        pipelineFilterQuality = '';
        captureStore.loadCaptures({ sortDescending: true });
    }

    const formatDate = (dateStr: string) => formatRelativeTime(dateStr);
</script>

<div class="border-r border-cyan-400/10 flex flex-col min-w-0 overflow-hidden">
    <div class="p-4 border-b border-cyan-400/10 bg-slate-800/20">
        <div class="flex items-center justify-between gap-4">
            <button type="button"
                class="flex items-center gap-2 px-3 py-1.5 text-sm rounded-lg border transition-colors
                    {showPipelineFilters ? 'border-cyan-400 text-cyan-400 bg-cyan-400/10' : 'border-cyan-400/30 text-cyan-300/70 hover:text-cyan-300'}"
                onclick={() => showPipelineFilters = !showPipelineFilters}
            >
                <Filter class="w-4 h-4" />
                Filters
                {#if pipelineFilterDomain || pipelineFilterSuccess !== undefined || pipelineFilterQuality}
                    <span class="w-2 h-2 bg-cyan-400 rounded-full"></span>
                {/if}
            </button>
            <span class="text-sm text-cyan-300/60">
                {capturesTotalCount} capture{capturesTotalCount !== 1 ? 's' : ''}
            </span>
        </div>

        {#if showPipelineFilters}
            <div class="mt-4 grid grid-cols-3 gap-3" transition:slide={{ duration: 150 }}>
                <input
                    type="text"
                    bind:value={pipelineFilterDomain}
                    placeholder="Domain..."
                    class="px-3 py-2 bg-slate-800/50 border border-cyan-400/20 rounded-lg text-cyan-100 text-sm placeholder:text-cyan-400/40 focus:outline-none focus:border-cyan-400/50"
                />
                <select
                    bind:value={pipelineFilterSuccess}
                    class="px-3 py-2 bg-slate-800/50 border border-cyan-400/20 rounded-lg text-cyan-100 text-sm focus:outline-none focus:border-cyan-400/50"
                >
                    <option value={undefined}>All Status</option>
                    <option value={true}>Success</option>
                    <option value={false}>Failed</option>
                </select>
                <select
                    bind:value={pipelineFilterQuality}
                    class="px-3 py-2 bg-slate-800/50 border border-cyan-400/20 rounded-lg text-cyan-100 text-sm focus:outline-none focus:border-cyan-400/50"
                >
                    <option value="">All Quality</option>
                    <option value="EXCELLENT">Excellent</option>
                    <option value="GOOD">Good</option>
                    <option value="ACCEPTABLE">Acceptable</option>
                    <option value="POOR">Poor</option>
                    <option value="FAILED">Failed</option>
                </select>
                <div class="col-span-3 flex gap-2">
                    <button type="button"
                        class="flex-1 px-3 py-2 bg-cyan-600 text-white rounded-lg text-sm hover:bg-cyan-700 transition-colors"
                        onclick={applyPipelineFilters}
                    >
                        Apply
                    </button>
                    <button type="button"
                        class="px-3 py-2 text-cyan-300/70 hover:text-cyan-300 text-sm"
                        onclick={clearPipelineFilters}
                    >
                        Clear
                    </button>
                </div>
            </div>
        {/if}
    </div>

    <div class="flex-1 min-h-0 overflow-y-auto">
        {#if capturesLoading && captures.length === 0}
            <div class="flex items-center justify-center h-64">
                <Loader2 class="w-8 h-8 animate-spin text-cyan-400" />
            </div>
        {:else if capturesError}
            <div class="p-6 text-center">
                <AlertCircle class="w-12 h-12 text-red-400 mx-auto mb-3" />
                <p class="text-red-300">{capturesError}</p>
            </div>
        {:else if captures.length === 0}
            <div class="p-6 text-center text-cyan-300/60">
                <Database class="w-12 h-12 mx-auto mb-3 opacity-50" />
                <p>No captures found</p>
            </div>
        {:else}
            {#each captures as capture, i (capture.id)}
                <button type="button"
                    class="w-full text-left px-4 py-3 border-b border-cyan-400/5 hover:bg-cyan-400/5 transition-colors
                        {selectedCaptureId === capture.id ? 'bg-cyan-400/10 border-l-2 border-l-cyan-400' : ''}"
                    onclick={() => onSelect(capture.id)}
                    in:fly={{ y: 10, duration: 150, delay: i * 20 }}
                >
                    <div class="flex items-start justify-between gap-3">
                        <div class="flex-1 min-w-0">
                            <div class="flex items-center gap-2">
                                <span class={capture.extractionSuccess ? 'text-green-400' : 'text-red-400'}>
                                    {#if capture.extractionSuccess}
                                        <CheckCircle class="w-4 h-4" />
                                    {:else}
                                        <XCircle class="w-4 h-4" />
                                    {/if}
                                </span>
                                <span class="text-cyan-100 font-medium truncate">
                                    {getDomainShort(capture.domain)}
                                </span>
                            </div>
                            <p class="text-xs text-slate-400 mt-1 truncate font-mono">
                                {truncateUrl(capture.sourceUrl, 50)}
                            </p>
                        </div>
                        <div class="flex flex-col items-end gap-1">
                            <span class="text-xs px-2 py-0.5 rounded {getQualityColorDark(capture.qualityLevel)}">
                                {capture.qualityLevel}
                            </span>
                            <span class="text-xs text-slate-400">
                                {formatDate(capture.capturedAt)}
                            </span>
                        </div>
                    </div>
                    <div class="flex items-center gap-4 mt-2 text-xs text-cyan-300/40">
                        <span>{capture.stepCount} steps</span>
                        {#if capture.failedStepCount > 0}
                            <span class="text-red-400">{capture.failedStepCount} failed</span>
                        {/if}
                        <span>{formatDuration(capture.totalDurationMs)}</span>
                        {#if capture.hasVisualCapture}
                            <span class="text-green-400 flex items-center gap-1">
                                <Eye class="w-3 h-3" /> DOM
                            </span>
                        {/if}
                    </div>
                </button>
            {/each}
        {/if}
    </div>

    {#if capturesTotalPages > 1}
        <div class="p-3 border-t border-cyan-400/10 flex items-center justify-between bg-slate-800/20">
            <button type="button"
                class="px-3 py-1.5 text-sm rounded border border-cyan-400/30 text-cyan-300/70 hover:text-cyan-300 disabled:opacity-40"
                disabled={capturesCurrentPage <= 1}
                onclick={() => captureStore.setPage(capturesCurrentPage - 1)}
            >
                <ChevronLeft class="w-4 h-4" />
            </button>
            <span class="text-sm text-cyan-300/60">
                Page {capturesCurrentPage} of {capturesTotalPages}
            </span>
            <button type="button"
                class="px-3 py-1.5 text-sm rounded border border-cyan-400/30 text-cyan-300/70 hover:text-cyan-300 disabled:opacity-40"
                disabled={capturesCurrentPage >= capturesTotalPages}
                onclick={() => captureStore.setPage(capturesCurrentPage + 1)}
            >
                <ChevronRight class="w-4 h-4" />
            </button>
        </div>
    {/if}
</div>
