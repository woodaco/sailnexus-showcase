<script lang="ts">
    import { logger } from '$lib/utils/logger';
    import { onMount, onDestroy } from 'svelte';
    import { page } from '$app/stores';
    import { goto } from '$app/navigation';
    import { fade } from 'svelte/transition';
    import {
        Eye, Layers, BarChart3, RefreshCw, X
    } from '@lucide/svelte';

    import * as captureStore from '$lib/stores/extractionCaptureStore.svelte';
    import type { CaptureStats } from '$lib/types/extractionPipeline';

    import DomReplayViewer from './DomReplayViewer.svelte';
    import PipelineQuickStats from './pipeline/PipelineQuickStats.svelte';
    import PipelineCapturesList from './pipeline/PipelineCapturesList.svelte';
    import PipelineCaptureDetail from './pipeline/PipelineCaptureDetail.svelte';
    import DomReplayTab from './pipeline/DomReplayTab.svelte';
    import PipelineStatsTab from './pipeline/PipelineStatsTab.svelte';

    type TabId = 'pipeline' | 'replay' | 'stats';

    let activeTab = $state<TabId>('pipeline');
    let realtimeEnabled = $state(false);

    let selectedCaptureId = $state<number | null>(null);
    let replayCaptureId = $state<number | null>(null);
    let replaySourceUrl = $state<string | null>(null);
    let expandedStepId = $state<number | null>(null);
    let captureDetailLoading = $state(false);

    let captureStats = $state<CaptureStats | null>(null);
    let statsLoading = $state(false);

    let captures = $derived(captureStore.getCaptures() ?? []);
    let selectedCapture = $derived(captureStore.getSelectedCapture());
    let capturesLoading = $derived(captureStore.isLoading());
    let capturesError = $derived(captureStore.getError());
    let capturesTotalCount = $derived(captureStore.getTotalCount());
    let capturesCurrentPage = $derived(captureStore.getCurrentPage());
    let capturesTotalPages = $derived(captureStore.getTotalPages());

    onMount(() => {
        const urlTab = $page.url.searchParams.get('tab') as TabId | null;
        if (urlTab && ['pipeline', 'replay', 'stats'].includes(urlTab)) {
            activeTab = urlTab;
        }

        loadStats();
        loadTabData(activeTab);

        captureStore.enableRealtime();
        realtimeEnabled = captureStore.isRealtimeEnabled();
    });

    onDestroy(() => {
        captureStore.disableRealtime();
    });

    function switchTab(tab: TabId) {
        activeTab = tab;
        const url = new URL(window.location.href);
        url.searchParams.set('tab', tab);
        goto(url.pathname + url.search, { replaceState: true, noScroll: true });
        loadTabData(tab);
    }

    async function loadTabData(tab: TabId) {
        switch (tab) {
            case 'pipeline':
            case 'replay':
                await captureStore.loadCaptures({ pageSize: 25, sortDescending: true });
                break;
            case 'stats':
                await loadStats();
                break;
        }
    }

    function toggleRealtime() {
        if (realtimeEnabled) {
            captureStore.disableRealtime();
        } else {
            captureStore.enableRealtime();
        }
        realtimeEnabled = captureStore.isRealtimeEnabled();
    }

    async function selectCapture(id: number) {
        selectedCaptureId = id;
        expandedStepId = null;
        captureDetailLoading = true;
        try {
            await captureStore.loadCaptureById(id);
        } finally {
            captureDetailLoading = false;
        }
    }

    function closeCaptureDetail() {
        selectedCaptureId = null;
    }

    function openReplay(id: number, sourceUrl?: string) {
        replayCaptureId = id;
        replaySourceUrl = sourceUrl ?? null;
    }

    function closeReplay() {
        replayCaptureId = null;
        replaySourceUrl = null;
    }

    async function loadStats() {
        statsLoading = true;
        try {
            await captureStore.loadStats();
            captureStats = captureStore.getStats();
        } catch (e) {
            logger.error('Failed to load stats:', e);
        } finally {
            statsLoading = false;
        }
    }

    function getTabClasses(tab: TabId): string {
        const base = 'flex items-center gap-2 px-5 py-3 font-medium transition-all border-b-2 whitespace-nowrap';
        if (activeTab === tab) {
            return `${base} text-cyan-400 border-cyan-400 bg-cyan-400/10`;
        }
        return `${base} text-cyan-300/60 border-transparent hover:text-cyan-300 hover:bg-cyan-400/5`;
    }
</script>

<svelte:head>
    <title>Extraction Pipeline | Admin</title>
</svelte:head>

{#if replayCaptureId}
    <div class="fixed inset-0 z-50 bg-slate-900" transition:fade={{ duration: 150 }}>
        <div class="h-full flex flex-col">
            <div class="flex items-center justify-between p-4 border-b border-cyan-400/20">
                <h2 class="text-lg font-semibold text-cyan-100">DOM Replay Viewer</h2>
                <button type="button"
                    class="p-2 text-cyan-300/60 hover:text-cyan-300"
                    onclick={closeReplay}
                >
                    <X class="w-5 h-5" />
                </button>
            </div>
            <div class="flex-1 overflow-hidden">
                <DomReplayViewer captureId={replayCaptureId} sourceUrl={replaySourceUrl ?? undefined} />
            </div>
        </div>
    </div>
{:else}
    <div class="space-y-6">
        <div class="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
            <div>
                <h1 class="holographic-text text-2xl font-bold flex items-center gap-3">
                    <Layers class="w-8 h-8" />
                    Extraction Pipeline
                </h1>
                <p class="text-cyan-300/70 mt-1">
                    Monitor extraction captures, debug pipeline issues, and view analytics
                </p>
            </div>

            <div class="flex items-center gap-3">
                <button type="button"
                    class="flex items-center gap-2 px-4 py-2 rounded-lg transition-all {realtimeEnabled
                        ? 'bg-green-500/20 text-green-400 border border-green-500/50'
                        : 'bg-slate-700/50 text-cyan-300/60 border border-cyan-400/20'}"
                    onclick={toggleRealtime}
                >
                    <span class="relative flex h-2 w-2">
                        {#if realtimeEnabled}
                            <span class="animate-ping absolute inline-flex h-full w-full rounded-full bg-green-400 opacity-75"></span>
                        {/if}
                        <span class="relative inline-flex rounded-full h-2 w-2 {realtimeEnabled ? 'bg-green-400' : 'bg-gray-500'}"></span>
                    </span>
                    {realtimeEnabled ? 'Live' : 'Paused'}
                </button>

                <button type="button"
                    onclick={() => loadTabData(activeTab)}
                    class="flex items-center gap-2 px-4 py-2 border border-cyan-400/30 text-cyan-300 rounded-lg hover:bg-cyan-400/10 transition-colors"
                >
                    <RefreshCw class="w-4 h-4" />
                    Refresh
                </button>
            </div>
        </div>

        <PipelineQuickStats stats={captureStats} loading={statsLoading} />

        <div class="cyber-card overflow-hidden">
            <div class="flex border-b border-cyan-400/20 overflow-x-auto bg-slate-800/30">
                <button type="button" class={getTabClasses('pipeline')} onclick={() => switchTab('pipeline')}>
                    <Layers class="w-4 h-4" />
                    Pipeline Captures
                    {#if capturesTotalCount > 0}
                        <span class="ml-1 px-2 py-0.5 text-xs bg-cyan-500/20 text-cyan-300 rounded-full">
                            {capturesTotalCount}
                        </span>
                    {/if}
                </button>
                <button type="button" class={getTabClasses('replay')} onclick={() => switchTab('replay')}>
                    <Eye class="w-4 h-4" />
                    DOM Replay
                </button>
                <button type="button" class={getTabClasses('stats')} onclick={() => switchTab('stats')}>
                    <BarChart3 class="w-4 h-4" />
                    Analytics
                </button>
            </div>

            <div class="min-h-[600px] lg:h-[calc(100vh-24rem)]">
                {#if activeTab === 'pipeline'}
                    <div class="flex flex-col lg:grid lg:grid-cols-2 xl:grid-cols-[2fr_3fr] h-full overflow-hidden">
                        <PipelineCapturesList
                            {captures}
                            {capturesLoading}
                            {capturesError}
                            {capturesTotalCount}
                            {capturesCurrentPage}
                            {capturesTotalPages}
                            {selectedCaptureId}
                            onSelect={selectCapture}
                        />
                        <PipelineCaptureDetail
                            {selectedCapture}
                            {selectedCaptureId}
                            {captureDetailLoading}
                            bind:expandedStepId
                            onClose={closeCaptureDetail}
                            onOpenReplay={openReplay}
                            onRetry={selectCapture}
                        />
                    </div>
                {/if}

                {#if activeTab === 'replay'}
                    <DomReplayTab {captures} {capturesLoading} onOpenReplay={openReplay} />
                {/if}

                {#if activeTab === 'stats'}
                    <PipelineStatsTab {captureStats} {statsLoading} onLoad={loadStats} />
                {/if}
            </div>
        </div>
    </div>
{/if}
