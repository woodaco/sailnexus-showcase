<script lang="ts">
    import { onMount, onDestroy } from 'svelte';
    import { page } from '$app/stores';
    import { goto } from '$app/navigation';
    import { AdminPage } from '$lib/components/admin/shell';
    import * as store from '$lib/stores/modelLabStore.svelte';
    import ModelLabResultsView from '$lib/components/admin/model-lab/ModelLabResultsView.svelte';
    import { Button } from '$lib/components/ui/button';
    import { showConfirm } from '$lib/stores/confirmDialog.svelte';

    const runId = $derived(parseInt($page.params.id ?? '0', 10));
    const run = $derived(store.getCurrentRun());
    const loading = $derived(store.getLoading());
    const errorMsg = $derived(store.getError());
    const progress = $derived(store.getRunProgress());

    let poller: ReturnType<typeof setInterval> | null = null;
    let runStartedAt = $state<number>(0);

    // Track elapsed time per model. Populated from progress events +
    // the run.results array so we can show per-row stopwatches even
    // when the SignalR progress stream is idle.
    let modelTimers = $state<Record<string, { startedAt: number; finishedAt?: number }>>({});

    onMount(async () => {
        runStartedAt = Date.now();
        await store.loadRun(runId);
        poller = setInterval(async () => {
            if (run?.status === 'running') {
                await store.loadRun(runId);
            }
        }, 2500);
    });

    onDestroy(() => {
        if (poller) clearInterval(poller);
        store.clearCurrentRun();
    });

    async function cancel() {
        const ok = await showConfirm({
            title: 'Cancel this run?',
            message: 'The model lab run will be terminated and partial results may be discarded.',
            confirmLabel: 'Cancel run',
            cancelLabel: 'Keep running',
            variant: 'destructive'
        });
        if (ok) {
            await store.cancelCurrentRun();
        }
    }

    // When a result completes, mark its finish time. First-seen models
    // get a synthetic start at page-mount so the stopwatch is non-zero.
    $effect(() => {
        if (!run) return;
        const now = Date.now();
        for (const r of run.results) {
            const key = r.modelId;
            if (!modelTimers[key]) {
                modelTimers = { ...modelTimers, [key]: { startedAt: runStartedAt || now } };
            }
            if (r.completedAt && !modelTimers[key]?.finishedAt) {
                modelTimers = {
                    ...modelTimers,
                    [key]: {
                        ...modelTimers[key],
                        finishedAt: new Date(r.completedAt).getTime(),
                    },
                };
            }
        }
    });

    function elapsedMs(modelId: string): number {
        const t = modelTimers[modelId];
        if (!t) return 0;
        const end = t.finishedAt ?? Date.now();
        return Math.max(0, end - t.startedAt);
    }

    function formatElapsed(ms: number): string {
        if (ms < 1000) return `${Math.round(ms)}ms`;
        if (ms < 60_000) return `${(ms / 1000).toFixed(1)}s`;
        const min = Math.floor(ms / 60_000);
        const sec = Math.round((ms % 60_000) / 1000);
        return `${min}m ${sec}s`;
    }

    function iconFor(status: string | undefined): string {
        switch ((status || '').toLowerCase()) {
            case 'complete':
            case 'success': return '✓';
            case 'failed':
            case 'error':
            case 'cancelled': return '✗';
            default: return '';
        }
    }

    // Progress-panel derived state
    // Merge data from two sources into one displayable list so the
    // panel still works when SignalR is silent (pre-wire-up or
    // backend-didn't-emit) and hydrates correctly when events fire.
    type ProgressRow = {
        modelId: string;
        status: string;
        completed: number;
        total: number;
        isComplete: boolean;
        isFailed: boolean;
        elapsed: number;
    };

    const progressRows = $derived.by<ProgressRow[]>(() => {
        const rows: ProgressRow[] = [];
        if (!run) return rows;

        // Seed from Ⓐ the run's configured model list (stable order)
        // and Ⓑ the progress event stream (live updates).
        const seen = new Set<string>();
        for (const r of run.results) {
            const p = progress[r.modelId];
            const status = r.error ? 'failed' : (r.completedAt ? 'complete' : (p?.status ?? 'running'));
            rows.push({
                modelId: r.modelId,
                status,
                completed: p?.completed ?? (r.completedAt ? 1 : 0),
                total: p?.total ?? 1,
                isComplete: !!r.completedAt && !r.error,
                isFailed: !!r.error,
                elapsed: elapsedMs(r.modelId),
            });
            seen.add(r.modelId);
        }
        // Progress events for models that haven't yet created a result row
        for (const [modelId, p] of Object.entries(progress)) {
            if (seen.has(modelId)) continue;
            rows.push({
                modelId,
                status: p.status,
                completed: p.completed,
                total: p.total,
                isComplete: false,
                isFailed: false,
                elapsed: elapsedMs(modelId),
            });
        }
        return rows;
    });

    const completedCount = $derived(progressRows.filter(r => r.isComplete || r.isFailed).length);
    const totalCount = $derived(progressRows.length);
</script>

<svelte:head>
	<title>Model lab · Run — SailNexus</title>
</svelte:head>

<AdminPage
    title={`Run #${runId}`}
    description={run ? `${run.status} · ${run.templateKey} · ${run.results.length} models` : undefined}
    breadcrumbs={[
        { label: 'Scrapers', href: '/admin/scrapers' },
        { label: 'Model lab', href: '/admin/scrapers/model-lab/new' },
        { label: `Run #${runId}` }
    ]}
>
    {#snippet actions()}
        <Button variant="outline" size="sm" onclick={() => goto('/admin/scrapers/model-lab/new')}>
            + New
        </Button>
        <Button variant="outline" size="sm" onclick={() => goto('/admin/scrapers/model-lab/history')}>
            History
        </Button>
        {#if run?.status === 'running'}
            <Button variant="destructive" size="sm" onclick={cancel}>Cancel</Button>
        {/if}
    {/snippet}

<div class="space-y-4 max-w-7xl">
    {#if run}
        <p class="text-xs text-slate-500">
            Source: <span class="font-mono">{run.sourceType}:{run.domReplayCaptureId ?? run.fixtureKey}</span>
            · {new Date(run.createdAt).toLocaleString()}
        </p>
    {/if}

    {#if errorMsg}
        <div class="text-sm text-red-300 bg-red-500/10 border border-red-500/30 rounded p-3">
            {errorMsg}
        </div>
    {/if}

    {#if loading && !run}
        <!-- Skeleton loading state: matches the final layout so there's
             no content shift when the real data arrives. -->
        <div class="space-y-3" aria-busy="true" aria-label="Loading run">
            <div class="h-20 bg-slate-800/50 border border-slate-700 rounded animate-pulse"></div>
            <div class="grid grid-cols-4 gap-3">
                {#each Array(4) as _}
                    <div class="h-20 bg-slate-800/50 border border-slate-700 rounded animate-pulse"></div>
                {/each}
            </div>
            <div class="h-64 bg-slate-800/50 border border-slate-700 rounded animate-pulse"></div>
        </div>
    {:else if !run}
        <div class="text-sm text-slate-400">Run not found.</div>
    {:else if run.status === 'running'}
        <div class="bg-slate-800/50 border border-slate-700 rounded p-4">
            <div class="flex items-center justify-between mb-3">
                <div class="text-sm text-slate-200 flex items-center gap-2">
                    <span class="inline-block h-2 w-2 rounded-full bg-emerald-500 animate-pulse"></span>
                    Running — {completedCount}/{totalCount} models complete
                </div>
                <div class="text-xs text-slate-400">Updates in real-time via SignalR + 2.5s poll</div>
            </div>
            <div class="space-y-2">
                {#each progressRows as row (row.modelId)}
                    <div class="text-xs">
                        <div class="flex items-center justify-between gap-3">
                            <div class="flex items-center gap-2 min-w-0">
                                {#if row.isComplete}
                                    <span class="text-emerald-400 shrink-0" aria-label="complete">✓</span>
                                {:else if row.isFailed}
                                    <span class="text-red-400 shrink-0" aria-label="failed">✗</span>
                                {:else}
                                    <span class="inline-block h-3 w-3 rounded-full border-2 border-slate-600 border-t-emerald-400 animate-spin shrink-0"></span>
                                {/if}
                                <span class="font-mono text-slate-300 truncate" title={row.modelId}>{row.modelId}</span>
                            </div>
                            <div class="flex items-center gap-3 text-slate-500 shrink-0">
                                <span class="tabular-nums">{formatElapsed(row.elapsed)}</span>
                                <span>{row.status}</span>
                                {#if row.total > 1}
                                    <span>({row.completed}/{row.total})</span>
                                {/if}
                            </div>
                        </div>
                        <div class="h-1 bg-slate-700 rounded mt-1.5 overflow-hidden">
                            <div
                                class="h-full transition-all duration-300
                                       {row.isFailed ? 'bg-red-500' : 'bg-emerald-500'}"
                                style="width: {row.isComplete || row.isFailed ? 100 : (row.total > 0 ? (row.completed / row.total) * 100 : 10)}%">
                            </div>
                        </div>
                    </div>
                {:else}
                    <div class="text-xs text-slate-500 italic">Waiting for first model response…</div>
                {/each}
            </div>
        </div>
    {:else}
        <ModelLabResultsView {run} />
    {/if}
</div>
</AdminPage>
