<script lang="ts">
    import { goto } from '$app/navigation';
    import SourcePicker from './SourcePicker.svelte';
    import ModelPicker from './ModelPicker.svelte';
    import * as store from '$lib/stores/modelLabStore.svelte';
    import type { ModelLabSourceRef, ModelLabModelRef } from '$lib/types/modelLab';
    import { Card } from '$lib/components/ui/card';
    import { Button } from '$lib/components/ui/button';

    let source = $state<ModelLabSourceRef | null>(null);
    let templateKey = $state('boat_listing');
    let models = $state<ModelLabModelRef[]>([]);
    let notes = $state('');
    let submitting = $state(false);
    let errorMsg = $state<string | null>(null);

    const canRun = $derived(source != null && models.length >= 2 && !submitting);

    async function onRun() {
        if (!source) return;
        submitting = true;
        errorMsg = null;
        try {
            const runId = await store.startRun({
                source: { ...source, templateKey },
                models,
                notes: notes || undefined,
            });
            await goto(`/admin/scrapers/model-lab/run/${runId}`);
        } catch (e) {
            errorMsg = e instanceof Error ? e.message : String(e);
        } finally {
            submitting = false;
        }
    }
</script>

<div class="grid grid-cols-1 lg:grid-cols-2 gap-4">
    <SourcePicker bind:value={source} bind:templateKey />
    <ModelPicker bind:value={models} />
</div>

<Card class="p-4 mt-4">
    <div class="flex items-end justify-between gap-4">
        <div class="flex-1">
            <label for="modellab-notes" class="text-xs text-slate-400">Notes (optional)</label>
            <input
                id="modellab-notes"
                type="text"
                bind:value={notes}
                placeholder="e.g., 'Comparing Qwen3-30B vs Haiku on pricing extraction'"
                class="w-full mt-1 bg-slate-800 border border-slate-700 rounded px-3 py-2 text-sm text-slate-200"
            />
        </div>
        <Button size="default" disabled={!canRun} onclick={onRun}>
            {submitting ? 'Starting...' : `Run (${models.length} models)`}
        </Button>
    </div>

    {#if errorMsg}
        <div class="mt-3 text-sm text-red-300 bg-red-500/10 border border-red-500/30 rounded p-2">
            {errorMsg}
        </div>
    {/if}

    {#if !source}
        <p class="text-xs text-slate-500 mt-3">Select a source capture or fixture above.</p>
    {:else if models.length < 2}
        <p class="text-xs text-slate-500 mt-3">Pick at least 2 models to compare.</p>
    {/if}
</Card>
