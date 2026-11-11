<script lang="ts">
    import { onMount, onDestroy } from 'svelte';
    import { page } from '$app/stores';
    import { goto } from '$app/navigation';
    import { AdminPage } from '$lib/components/admin/shell';
    import * as svc from '$lib/services/modelLabService';
    import type { ModelLabBatch, ModelLabBatchCell } from '$lib/types/modelLab';
    import { Card } from '$lib/components/ui/card';
    import { Button } from '$lib/components/ui/button';
    import { getAccuracyColor, getPercentileColor, colorToTailwindBg } from '$lib/utils/scoring/colors';

    const batchId = $derived(parseInt($page.params.id ?? '0', 10));

    let batch = $state<ModelLabBatch | null>(null);
    let loading = $state(false);
    let errorMsg = $state<string | null>(null);
    let metric = $state<'weightedAccuracyPct' | 'criticalAccuracyPct' | 'completenessPct' | 'latencyMs' | 'costUsd'>('weightedAccuracyPct');
    let poller: ReturnType<typeof setInterval> | null = null;

    async function load() {
        loading = true;
        errorMsg = null;
        try {
            batch = await svc.getBatch(batchId);
        } catch (e) {
            errorMsg = e instanceof Error ? e.message : String(e);
        } finally {
            loading = false;
        }
    }

    onMount(async () => {
        await load();
        poller = setInterval(async () => {
            if (batch && batch.completedRuns < batch.totalRuns) {
                await load();
            }
        }, 3000);
    });

    onDestroy(() => { if (poller) clearInterval(poller); });

    function cellFor(fixture: string, model: string): ModelLabBatchCell | undefined {
        return batch?.cells.find(c => c.fixtureKey === fixture && c.modelId === model);
    }

    function cellValue(c: ModelLabBatchCell | undefined): number | null {
        if (!c) return null;
        const v = c[metric] as number | null | undefined;
        return v ?? null;
    }

    function cellLabel(c: ModelLabBatchCell | undefined): string {
        const v = cellValue(c);
        if (v == null) return '—';
        if (metric === 'latencyMs') return v < 1000 ? `${Math.round(v)}ms` : `${(v / 1000).toFixed(1)}s`;
        if (metric === 'costUsd') return v === 0 ? '$0' : `$${v.toFixed(4)}`;
        return `${v.toFixed(1)}%`;
    }

    function cellColor(c: ModelLabBatchCell | undefined): string {
        const v = cellValue(c);
        if (v == null) return 'bg-slate-800';

        // Route every case through the shared util so Model Lab, compare
        // page, and heatmap stay in lock-step.
        let col: ReturnType<typeof getAccuracyColor>;
        if (metric === 'latencyMs' || metric === 'costUsd') {
            const allValues = (batch?.cells ?? [])
                .map(x => x[metric] as number | null)
                .filter((x): x is number => x != null);
            col = getPercentileColor(v, allValues, /* lowerIsBetter */ true);
        } else {
            col = getAccuracyColor(v);
        }
        return colorToTailwindBg(col);
    }
</script>

<svelte:head>
	<title>Model lab · Batch — SailNexus</title>
</svelte:head>

<AdminPage
    title={`Batch #${batchId}`}
    description={batch ? `${batch.completedRuns}/${batch.totalRuns} runs · ${batch.fixtureKeys.length} fixtures × ${batch.modelIds.length} models` : undefined}
    breadcrumbs={[
        { label: 'Scrapers', href: '/admin/scrapers' },
        { label: 'Model lab', href: '/admin/scrapers/model-lab/new' },
        { label: `Batch #${batchId}` }
    ]}
>
    {#snippet actions()}
        <Button variant="outline" size="sm" onclick={() => goto('/admin/scrapers/model-lab/history')}>
            History
        </Button>
    {/snippet}

<div class="space-y-4 max-w-7xl">

    {#if errorMsg}
        <div class="text-sm text-red-300 bg-red-500/10 border border-red-500/30 rounded p-3">{errorMsg}</div>
    {/if}

    {#if !batch}
        <div class="text-sm text-slate-400">{loading ? 'Loading batch...' : 'Batch not found.'}</div>
    {:else}
        <Card class="p-3">
            <div class="flex items-center gap-3 text-xs text-slate-300">
                <span>Metric:</span>
                <select bind:value={metric} class="bg-slate-800 border border-slate-700 rounded px-2 py-1 text-slate-200">
                    <option value="weightedAccuracyPct">Weighted Accuracy</option>
                    <option value="criticalAccuracyPct">Critical Accuracy</option>
                    <option value="completenessPct">Completeness</option>
                    <option value="latencyMs">Latency</option>
                    <option value="costUsd">Cost</option>
                </select>
            </div>
        </Card>

        <Card class="p-0 overflow-auto">
            <table class="w-full text-xs">
                <thead class="bg-slate-800/80 sticky top-0">
                    <tr>
                        <th class="text-left px-3 py-2 font-semibold text-slate-300 border-b border-slate-700 sticky left-0 bg-slate-800">Fixture</th>
                        {#each batch.modelIds as m}
                            <th class="text-left px-3 py-2 font-mono text-[11px] text-slate-300 border-b border-slate-700 truncate max-w-[180px]"
                                title={m}>{m}</th>
                        {/each}
                    </tr>
                </thead>
                <tbody>
                    {#each batch.fixtureKeys as f}
                        <tr class="border-b border-slate-800/50">
                            <td class="px-3 py-1.5 font-mono text-slate-300 sticky left-0 bg-slate-900/90">{f}</td>
                            {#each batch.modelIds as m}
                                {@const c = cellFor(f, m)}
                                <td class="px-2 py-1 border-l border-slate-800">
                                    {#if c?.runId}
                                        <a href="/admin/scrapers/model-lab/run/{c.runId}"
                                           class="block px-2 py-1 rounded text-center font-mono text-[11px] hover:opacity-80 {cellColor(c)}"
                                           title="Run #{c.runId}">
                                            {cellLabel(c)}
                                        </a>
                                    {:else}
                                        <div class="px-2 py-1 rounded text-center text-slate-600 bg-slate-900 font-mono text-[11px]">
                                            —
                                        </div>
                                    {/if}
                                </td>
                            {/each}
                        </tr>
                    {/each}
                </tbody>
            </table>
        </Card>
    {/if}
</div>
</AdminPage>
