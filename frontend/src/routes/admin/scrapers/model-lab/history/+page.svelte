<script lang="ts">
    import { onMount } from 'svelte';
    import { goto } from '$app/navigation';
    import * as store from '$lib/stores/modelLabStore.svelte';
    import { Card } from '$lib/components/ui/card';
    import { Button } from '$lib/components/ui/button';
    import { Badge } from '$lib/components/ui/badge';
    import { AdminPage } from '$lib/components/admin/shell';

    const history = $derived(store.getHistory());
    const total = $derived(store.getHistoryTotal());
    const loading = $derived(store.getLoading());

    let page = $state(1);
    const pageSize = 25;

    onMount(() => { void store.loadHistory({ page, pageSize }); });

    function fmtMs(ms: number | null): string {
        if (ms == null) return '—';
        return ms < 1000 ? `${ms}ms` : `${(ms / 1000).toFixed(1)}s`;
    }

    function statusBadge(status: string) {
        switch (status) {
            case 'complete': return 'default';
            case 'running': return 'secondary';
            case 'failed':
            case 'error': return 'destructive';
            default: return 'outline';
        }
    }
</script>

<svelte:head>
	<title>Model lab · History — SailNexus</title>
</svelte:head>

<AdminPage
    title="Model lab"
    description="Past runs across LLM model comparisons"
    breadcrumbs={[{ label: 'Scrapers', href: '/admin/scrapers' }, { label: 'Model lab' }]}
    tabs={[
        { id: 'new', label: 'New run', href: '/admin/scrapers/model-lab/new' },
        { id: 'history', label: 'History', href: '/admin/scrapers/model-lab/history' },
        { id: 'leaderboard', label: 'Leaderboard', href: '/admin/scrapers/model-lab/leaderboard' }
    ]}
    activeTab="history"
>
    {#snippet actions()}
        <Button variant="outline" size="sm" onclick={() => goto('/admin/scrapers/model-lab/new')}>
            + New run
        </Button>
    {/snippet}

<div class="space-y-4 max-w-7xl">
    <Card class="p-0 overflow-x-auto">
        <table class="w-full text-sm">
            <thead class="bg-slate-800/80">
                <tr>
                    <th class="text-left px-3 py-2 font-semibold text-slate-300">ID</th>
                    <th class="text-left px-3 py-2 font-semibold text-slate-300">Source</th>
                    <th class="text-left px-3 py-2 font-semibold text-slate-300">Template</th>
                    <th class="text-left px-3 py-2 font-semibold text-slate-300">Status</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Models</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Best Acc.</th>
                    <th class="text-right px-3 py-2 font-semibold text-slate-300">Duration</th>
                    <th class="text-left px-3 py-2 font-semibold text-slate-300">Created</th>
                </tr>
            </thead>
            <tbody>
                {#each history as row}
                    <tr class="border-t border-slate-800 hover:bg-slate-800/30 cursor-pointer"
                        onclick={() => goto(`/admin/scrapers/model-lab/run/${row.id}`)}
                    >
                        <td class="px-3 py-2 font-mono text-slate-300">#{row.id}</td>
                        <td class="px-3 py-2 text-xs text-slate-300 truncate max-w-xs">
                            {row.sourceType}: {row.sourceLabel ?? '—'}
                        </td>
                        <td class="px-3 py-2 font-mono text-xs text-slate-400">{row.templateKey}</td>
                        <td class="px-3 py-2"><Badge variant={statusBadge(row.status)}>{row.status}</Badge></td>
                        <td class="px-3 py-2 text-right">{row.modelCount}</td>
                        <td class="px-3 py-2 text-right font-mono text-xs text-emerald-300">
                            {row.bestAccuracyPct != null ? `${row.bestAccuracyPct.toFixed(1)}%` : '—'}
                        </td>
                        <td class="px-3 py-2 text-right font-mono text-xs text-slate-400">{fmtMs(row.durationMs)}</td>
                        <td class="px-3 py-2 text-xs text-slate-500">{new Date(row.createdAt).toLocaleString()}</td>
                    </tr>
                {:else}
                    <tr>
                        <td colspan="8" class="px-3 py-6 text-center text-sm text-slate-500">
                            {loading ? 'Loading...' : 'No runs yet.'}
                        </td>
                    </tr>
                {/each}
            </tbody>
        </table>
    </Card>

    {#if total > pageSize}
        <div class="flex justify-between items-center text-xs text-slate-400">
            <span>Page {page} of {Math.ceil(total / pageSize)} · {total} total</span>
            <div class="flex gap-2">
                <Button size="sm" variant="outline" disabled={page <= 1}
                    onclick={async () => { page--; await store.loadHistory({ page, pageSize }); }}>
                    ←
                </Button>
                <Button size="sm" variant="outline" disabled={page >= Math.ceil(total / pageSize)}
                    onclick={async () => { page++; await store.loadHistory({ page, pageSize }); }}>
                    →
                </Button>
            </div>
        </div>
    {/if}
</div>
</AdminPage>
