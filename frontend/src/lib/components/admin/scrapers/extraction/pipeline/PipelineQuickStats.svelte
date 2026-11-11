<script lang="ts">
    import { fade } from 'svelte/transition';
    import { Database, CheckCircle, Clock, BarChart3, Zap } from '@lucide/svelte';
    import type { CaptureStats } from '$lib/types/extractionPipeline';
    import { formatDuration } from './pipelineUtils';

    let { stats, loading }: { stats: CaptureStats | null; loading: boolean } = $props();
</script>

<div class="grid grid-cols-2 md:grid-cols-5 gap-4" transition:fade={{ duration: 200 }}>
    {#if loading}
        {#each Array(5) as _}
            <div class="cyber-card p-4 flex items-center gap-3 animate-pulse">
                <div class="p-2 bg-cyan-400/10 rounded-lg">
                    <div class="w-5 h-5 bg-cyan-400/20 rounded"></div>
                </div>
                <div class="flex-1">
                    <div class="h-7 w-12 bg-cyan-400/10 rounded mb-1"></div>
                    <div class="h-3 w-20 bg-cyan-400/10 rounded"></div>
                </div>
            </div>
        {/each}
    {:else}
        <div class="cyber-card p-4 flex items-center gap-3">
            <div class="p-2 bg-cyan-500/20 rounded-lg">
                <Database class="w-5 h-5 text-cyan-400" />
            </div>
            <div>
                <p class="text-2xl font-bold text-cyan-100">{stats?.totalCaptures ?? 0}</p>
                <p class="text-xs text-cyan-300/60">Total Captures</p>
            </div>
        </div>
        <div class="cyber-card p-4 flex items-center gap-3">
            <div class="p-2 bg-green-500/20 rounded-lg">
                <CheckCircle class="w-5 h-5 text-green-400" />
            </div>
            <div>
                <p class="text-2xl font-bold text-cyan-100">{(stats?.successRate ?? 0).toFixed(1)}%</p>
                <p class="text-xs text-cyan-300/60">Success Rate</p>
            </div>
        </div>
        <div class="cyber-card p-4 flex items-center gap-3">
            <div class="p-2 bg-purple-500/20 rounded-lg">
                <Clock class="w-5 h-5 text-purple-400" />
            </div>
            <div>
                <p class="text-2xl font-bold text-cyan-100">{formatDuration(stats?.averageDurationMs ?? 0)}</p>
                <p class="text-xs text-cyan-300/60">Avg Duration</p>
            </div>
        </div>
        <div class="cyber-card p-4 flex items-center gap-3">
            <div class="p-2 bg-yellow-500/20 rounded-lg">
                <BarChart3 class="w-5 h-5 text-yellow-400" />
            </div>
            <div>
                <p class="text-2xl font-bold text-cyan-100">{((stats?.averageQualityScore ?? 0) * 100).toFixed(0)}%</p>
                <p class="text-xs text-cyan-300/60">Avg Quality</p>
            </div>
        </div>
        <div class="cyber-card p-4 flex items-center gap-3">
            <div class="p-2 bg-orange-500/20 rounded-lg">
                <Zap class="w-5 h-5 text-orange-400" />
            </div>
            <div>
                <p class="text-2xl font-bold text-cyan-100">
                    {stats?.repairMethodsUsed ? Object.values(stats.repairMethodsUsed).reduce((a, b) => a + b, 0) : 0}
                </p>
                <p class="text-xs text-cyan-300/60">Repairs Used</p>
            </div>
        </div>
    {/if}
</div>
