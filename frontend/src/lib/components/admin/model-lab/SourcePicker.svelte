<script lang="ts">
    import { onMount, onDestroy } from 'svelte';
    import * as store from '$lib/stores/modelLabStore.svelte';
    import type { ModelLabSourceRef } from '$lib/types/modelLab';
    import { Card } from '$lib/components/ui/card';
    import { Button } from '$lib/components/ui/button';
    import { Input } from '$lib/components/ui/input';

    let { value = $bindable<ModelLabSourceRef | null>(null), templateKey = $bindable('boat_listing') } = $props();

    let tab = $state<'capture' | 'fixture'>('capture');
    let filter = $state('');
    let searching = $state(false);

    const captures = $derived(store.getCaptureSources());
    const fixtures = $derived(store.getFixtureSources());

    onMount(async () => {
        await Promise.all([
            store.loadCaptureSources({ page: 1, pageSize: 50 }),
            store.loadFixtureSources(),
        ]);
    });

    function selectCapture(id: number) {
        value = { sourceType: 'capture', captureId: id, templateKey };
    }

    function selectFixture(key: string) {
        value = { sourceType: 'fixture', fixtureKey: key, templateKey };
    }

    // Captures stay client-filtered (already capped at 50 rows via the
    // paged capture source loader). Fixtures hit the backend because the
    // full set has ~258 rows and will grow.
    const filteredCaptures = $derived(
        filter
            ? captures.filter(c =>
                (c.pageTitle ?? '').toLowerCase().includes(filter.toLowerCase()) ||
                (c.url ?? '').toLowerCase().includes(filter.toLowerCase())
            )
            : captures
    );

    // Debounced server-side fixture search. 250 ms feels responsive
    // without firing a request on every keystroke. The store loader is
    // guarded against overlapping calls implicitly because it replaces
    // the whole list on completion.
    let debounceTimer: ReturnType<typeof setTimeout> | null = null;
    let lastSearchedTerm: string | null = null;

    $effect(() => {
        if (tab !== 'fixture') return;
        const term = filter;
        if (term === lastSearchedTerm) return;

        if (debounceTimer) clearTimeout(debounceTimer);
        searching = true;
        debounceTimer = setTimeout(async () => {
            lastSearchedTerm = term;
            try {
                await store.loadFixtureSources(term || undefined);
            } finally {
                searching = false;
            }
        }, 250);
    });

    onDestroy(() => {
        if (debounceTimer) clearTimeout(debounceTimer);
    });
</script>

<Card class="p-4">
    <div class="flex items-center justify-between mb-3">
        <h3 class="text-sm font-semibold text-slate-200">Source</h3>
        <div class="flex gap-2">
            <select
                bind:value={templateKey}
                class="text-xs bg-slate-800 border border-slate-700 rounded px-2 py-1 text-slate-200"
            >
                <option value="boat_listing">boat_listing</option>
                <option value="sailboat_specs">sailboat_specs</option>
            </select>
        </div>
    </div>

    <div class="flex gap-2 mb-3">
        <Button
            size="sm"
            variant={tab === 'capture' ? 'default' : 'outline'}
            onclick={() => (tab = 'capture')}
        >
            Live Captures ({captures.length})
        </Button>
        <Button
            size="sm"
            variant={tab === 'fixture' ? 'default' : 'outline'}
            onclick={() => (tab = 'fixture')}
        >
            Fixtures ({fixtures.length})
        </Button>
    </div>

    <div class="relative mb-3">
        <Input bind:value={filter} placeholder={tab === 'fixture' ? 'Search fixtures (server-side)...' : 'Filter captures...'} />
        {#if tab === 'fixture' && searching}
            <div class="absolute right-2 top-1/2 -translate-y-1/2 text-[10px] text-slate-400">
                <span class="inline-block h-3 w-3 rounded-full border-2 border-slate-600 border-t-emerald-400 animate-spin"></span>
            </div>
        {/if}
    </div>

    <div class="max-h-80 overflow-y-auto space-y-1">
        {#if tab === 'capture'}
            {#each filteredCaptures as c (c.captureId)}
                <button type="button"
                    class="w-full text-left p-2 rounded border text-xs transition
                           {value?.captureId === c.captureId
                             ? 'bg-emerald-500/20 border-emerald-500 text-emerald-100'
                             : 'bg-slate-800/50 border-slate-700 text-slate-300 hover:bg-slate-800'}"
                    onclick={() => selectCapture(c.captureId)}
                >
                    <div class="font-mono truncate">#{c.captureId} — {c.pageTitle ?? c.url ?? '(no title)'}</div>
                    <div class="text-slate-500">{new Date(c.capturedAt).toLocaleString()}</div>
                </button>
            {:else}
                <div class="text-slate-500 text-xs p-2">No captures found.</div>
            {/each}
        {:else}
            {#each fixtures as f (f.key)}
                <button type="button"
                    class="w-full text-left p-2 rounded border text-xs transition
                           {value?.fixtureKey === f.key
                             ? 'bg-emerald-500/20 border-emerald-500 text-emerald-100'
                             : 'bg-slate-800/50 border-slate-700 text-slate-300 hover:bg-slate-800'}"
                    onclick={() => selectFixture(f.key)}
                >
                    <div class="font-mono">{f.key}</div>
                    {#if f.hasGroundTruth}
                        <div class="text-emerald-400 text-[10px]">✓ ground truth</div>
                    {/if}
                </button>
            {:else}
                <div class="text-slate-500 text-xs p-2">No fixtures found.</div>
            {/each}
        {/if}
    </div>
</Card>
