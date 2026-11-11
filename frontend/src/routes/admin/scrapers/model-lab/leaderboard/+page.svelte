<script lang="ts">
    import { onMount } from 'svelte';
    import { goto } from '$app/navigation';
    import * as store from '$lib/stores/modelLabStore.svelte';
    import { Card } from '$lib/components/ui/card';
    import { Button } from '$lib/components/ui/button';
    import { AdminPage } from '$lib/components/admin/shell';

    const rows = $derived(store.getLeaderboard());
    const loading = $derived(store.getLoading());

    let templateKey = $state('boat_listing');
    let minRuns = $state(1);

    onMount(() => { void store.loadLeaderboard({ templateKey, minRuns }); });

    async function refresh() {
        await store.loadLeaderboard({ templateKey, minRuns });
    }

    function fmtMs(ms: number): string {
        return ms < 1000 ? `${Math.round(ms)}ms` : `${(ms / 1000).toFixed(2)}s`;
    }
</script>

<svelte:head>
	<title>Model lab · Leaderboard — SailNexus</title>
</svelte:head>

<AdminPage
    title="Model lab"
    description="Aggregate accuracy, latency and cost per model"
    breadcrumbs={[{ label: 'Scrapers', href: '/admin/scrapers' }, { label: 'Model lab' }]}
    tabs={[
        { id: 'new', label: 'New run', href: '/admin/scrapers/model-lab/new' },
        { id: 'history', label: 'History', href: '/admin/scrapers/model-lab/history' },
        { id: 'leaderboard', label: 'Leaderboard', href: '/admin/scrapers/model-lab/leaderboard' }
    ]}
    activeTab="leaderboard"
>
    {#snippet actions()}
        <Button variant="outline" size="sm" onclick={() => goto('/admin/scrapers/model-lab/new')}>
            + New run
        </Button>
    {/snippet}

<div class="space-y-4 max-w-7xl">
    <Card class="p-4">
        <div class="flex gap-3 items-end">
            <div>
                <label for="lb-template" class="text-xs text-slate-400 block mb-1">Template</label>
                <select id="lb-template" bind:value={templateKey}
                    class="bg-slate-800 border border-slate-700 rounded px-2 py-1 text-sm text-slate-200">
                    <option value="boat_listing">boat_listing</option>
                    <option value="sailboat_specs">sailboat_specs</option>
                </select>
            </div>
            <div>
                <label for="lb-minruns" class="text-xs text-slate-400 block mb-1">Min Runs</label>
                <input id="lb-minruns" type="number" min="1" max="100" bind:value={minRuns}
                    class="w-20 bg-slate-800 border border-slate-700 rounded px-2 py-1 text-sm text-slate-200" />
            </div>
            <Button size="sm" onclick={refresh}>Refresh</Button>
        </div>
    </Card>

    <Card class="p-0">
        <table class="w-full text-sm">
            <thead class="bg-slate-800/80">
                <tr>
                    <th class="text-left px-3 py-2 font-semibold text-slate-300">#</th>
                    <th class="text-left px-3 py-2 font-semibold text-slate-300">Model</th>
                    <th class="text-left px-3 py-2 font-semibold text-slate-300">Provider</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Runs</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Avg Accuracy</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Avg Critical</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Avg Complete</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Avg Latency</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Avg Cost</th>
                </tr>
            </thead>
            <tbody>
                {#each rows as row, i}
                    <tr class="border-t border-slate-800 hover:bg-slate-800/30">
                        <td class="px-3 py-2 font-mono text-slate-500">{i + 1}</td>
                        <td class="px-3 py-2 font-mono text-slate-200">{row.modelId}</td>
                        <td class="px-3 py-2 text-xs text-slate-400">{row.providerName ?? '—'}</td>
                        <td class="px-3 py-2 text-right">{row.runCount}</td>
                        <td class="px-3 py-2 text-right font-mono text-emerald-300">{row.avgAccuracyPct.toFixed(1)}%</td>
                        <td class="px-3 py-2 text-right font-mono text-amber-300">{row.avgCriticalAccuracyPct.toFixed(1)}%</td>
                        <td class="px-3 py-2 text-right font-mono text-violet-300">{row.avgCompletenessPct.toFixed(1)}%</td>
                        <td class="px-3 py-2 text-right font-mono text-sky-300">{fmtMs(row.avgLatencyMs)}</td>
                        <td class="px-3 py-2 text-right font-mono text-slate-300">${row.avgCostUsd.toFixed(6)}</td>
                    </tr>
                {:else}
                    <tr>
                        <td colspan="9" class="px-3 py-6 text-center text-sm text-slate-500">
                            {loading ? 'Loading...' : 'No completed runs yet.'}
                        </td>
                    </tr>
                {/each}
            </tbody>
        </table>
    </Card>
</div>
</AdminPage>
