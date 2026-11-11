<script lang="ts">
    import { Layers, Globe, Zap, BarChart3, Loader2 } from '@lucide/svelte';
    import type { CaptureStats } from '$lib/types/extractionPipeline';
    import { getQualityColorDark } from '$lib/utils/qualityColors';
    import { formatDuration, getDomainShort } from './pipelineUtils';

    let {
        captureStats,
        statsLoading,
        onLoad
    }: {
        captureStats: CaptureStats | null;
        statsLoading: boolean;
        onLoad: () => void;
    } = $props();
</script>

<div class="p-6">
    {#if statsLoading}
        <div class="flex items-center justify-center h-64">
            <Loader2 class="w-8 h-8 animate-spin text-cyan-400" />
        </div>
    {:else if captureStats}
        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
            <div class="space-y-4">
                <h3 class="text-lg font-semibold text-cyan-100 flex items-center gap-2">
                    <Layers class="w-5 h-5" />
                    Pipeline Metrics
                </h3>
                <div class="grid grid-cols-2 gap-4">
                    <div class="bg-slate-800/30 rounded-lg p-4">
                        <p class="text-3xl font-bold text-cyan-100">{captureStats.totalCaptures}</p>
                        <p class="text-sm text-cyan-300/60">Total Captures</p>
                    </div>
                    <div class="bg-slate-800/30 rounded-lg p-4">
                        <p class="text-3xl font-bold text-green-400">{(captureStats.successRate ?? 0).toFixed(1)}%</p>
                        <p class="text-sm text-cyan-300/60">Success Rate</p>
                    </div>
                    <div class="bg-slate-800/30 rounded-lg p-4">
                        <p class="text-3xl font-bold text-cyan-100">{formatDuration(captureStats.averageDurationMs)}</p>
                        <p class="text-sm text-cyan-300/60">Avg Duration</p>
                    </div>
                    <div class="bg-slate-800/30 rounded-lg p-4">
                        <p class="text-3xl font-bold text-cyan-100">{(captureStats.averageQualityScore ?? 0).toFixed(0)}%</p>
                        <p class="text-sm text-cyan-300/60">Avg Quality</p>
                    </div>
                </div>

                <div class="bg-slate-800/30 rounded-lg p-4">
                    <h4 class="text-sm font-medium text-cyan-300/70 mb-3">Quality Distribution</h4>
                    <div class="space-y-2">
                        {#each Object.entries(captureStats.capturesByQualityLevel || {}) as [level, count]}
                            <div class="flex items-center gap-3">
                                <span class="w-24 text-sm {getQualityColorDark(level).split(' ')[1]}">{level}</span>
                                <div class="flex-1 h-2 bg-slate-700 rounded-full overflow-hidden">
                                    <div
                                        class="h-full rounded-full {getQualityColorDark(level).split(' ')[0]}"
                                        style="width: {captureStats.totalCaptures > 0 ? (count / captureStats.totalCaptures * 100) : 0}%"
                                    ></div>
                                </div>
                                <span class="text-sm text-cyan-300/60 w-10 text-right">{count}</span>
                            </div>
                        {/each}
                    </div>
                </div>
            </div>

            <div class="space-y-4">
                <h3 class="text-lg font-semibold text-cyan-100 flex items-center gap-2">
                    <Globe class="w-5 h-5" />
                    By Domain
                </h3>

                {#if captureStats.capturesByDomain && Object.keys(captureStats.capturesByDomain).length > 0}
                    <div class="bg-slate-800/30 rounded-lg p-4">
                        <div class="space-y-3 max-h-80 overflow-y-auto">
                            {#each Object.entries(captureStats.capturesByDomain).sort((a, b) => b[1] - a[1]) as [domain, count]}
                                <div class="flex items-center justify-between">
                                    <span class="text-cyan-100 truncate">{getDomainShort(domain)}</span>
                                    <span class="text-cyan-300/60 ml-2">{count}</span>
                                </div>
                            {/each}
                        </div>
                    </div>
                {:else}
                    <div class="bg-slate-800/30 rounded-lg p-8 text-center text-cyan-300/60">
                        <Globe class="w-12 h-12 mx-auto mb-3 opacity-30" />
                        <p>No domain data available</p>
                    </div>
                {/if}

                <div class="bg-slate-800/30 rounded-lg p-4">
                    <h4 class="text-sm font-medium text-cyan-300/70 mb-3">Recent Activity</h4>
                    <div class="grid grid-cols-2 gap-4">
                        <div>
                            <p class="text-2xl font-bold text-cyan-100">{captureStats.capturesLast24Hours || 0}</p>
                            <p class="text-sm text-cyan-300/60">Last 24 Hours</p>
                        </div>
                        <div>
                            <p class="text-2xl font-bold text-cyan-100">{captureStats.capturesLastWeek || 0}</p>
                            <p class="text-sm text-cyan-300/60">Last 7 Days</p>
                        </div>
                    </div>
                </div>

                {#if captureStats.repairMethodsUsed && Object.keys(captureStats.repairMethodsUsed).length > 0}
                    <div class="bg-slate-800/30 rounded-lg p-4">
                        <h4 class="text-sm font-medium text-cyan-300/70 mb-3 flex items-center gap-2">
                            <Zap class="w-4 h-4 text-yellow-400" />
                            Repair Methods Used
                        </h4>
                        <div class="space-y-2">
                            {#each Object.entries(captureStats.repairMethodsUsed).sort((a, b) => b[1] - a[1]) as [method, count]}
                                <div class="flex items-center justify-between">
                                    <span class="text-cyan-100 text-sm font-mono">{method}</span>
                                    <div class="flex items-center gap-2">
                                        <div class="w-24 h-2 bg-slate-700 rounded-full overflow-hidden">
                                            <div
                                                class="h-full rounded-full bg-yellow-500"
                                                style="width: {Math.min(100, (count / Math.max(...Object.values(captureStats.repairMethodsUsed))) * 100)}%"
                                            ></div>
                                        </div>
                                        <span class="text-cyan-300/60 text-sm w-10 text-right">{count}</span>
                                    </div>
                                </div>
                            {/each}
                        </div>
                        <p class="text-xs text-cyan-300/40 mt-3">
                            Total repairs: {Object.values(captureStats.repairMethodsUsed).reduce((a, b) => a + b, 0)}
                        </p>
                    </div>
                {/if}
            </div>
        </div>
    {:else}
        <div class="p-12 text-center text-cyan-300/60">
            <BarChart3 class="w-16 h-16 mx-auto mb-4 opacity-30" />
            <p>No statistics available</p>
            <button type="button"
                class="mt-4 px-4 py-2 bg-cyan-600 text-white rounded-lg hover:bg-cyan-700"
                onclick={onLoad}
            >
                Load Stats
            </button>
        </div>
    {/if}
</div>
