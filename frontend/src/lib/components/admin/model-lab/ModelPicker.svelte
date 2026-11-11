<script lang="ts">
    import { onMount } from 'svelte';
    import * as store from '$lib/stores/modelLabStore.svelte';
    import type { ModelLabModelRef, ModelLabModelOption } from '$lib/types/modelLab';
    import { Card } from '$lib/components/ui/card';
    import { Button } from '$lib/components/ui/button';
    import { Badge } from '$lib/components/ui/badge';

    let { value = $bindable<ModelLabModelRef[]>([]) } = $props();

    const options = $derived(store.getModelOptions());
    let pickerOpen = $state(false);

    onMount(() => { void store.loadModelOptions('text'); });

    function optKey(opt: ModelLabModelOption): string {
        return `${opt.providerId}:${opt.serverId ?? 0}:${opt.modelId}`;
    }

    function isSelected(opt: ModelLabModelOption): boolean {
        return value.some(m =>
            m.providerId === opt.providerId &&
            (m.serverId ?? null) === (opt.serverId ?? null) &&
            m.modelId === opt.modelId
        );
    }

    function toggleModel(opt: ModelLabModelOption) {
        if (isSelected(opt)) {
            value = value.filter(m =>
                !(m.providerId === opt.providerId &&
                  (m.serverId ?? null) === (opt.serverId ?? null) &&
                  m.modelId === opt.modelId)
            );
        } else {
            value = [...value, {
                providerId: opt.providerId,
                modelId: opt.modelId,
                serverId: opt.serverId ?? undefined,
                label: opt.displayName ?? opt.modelId,
            }];
        }
    }

    function removeModel(idx: number) {
        value = value.filter((_, i) => i !== idx);
    }

    // Group options into sections: one per local server, one per cloud
    // provider. Each section lists the specific models available on that
    // target so an operator can pick (server, model) or (provider, model)
    // pairs — not just "a server".
    type Group = {
        key: string;
        label: string;
        kind: 'local' | 'cloud';
        subtitle: string;
        options: ModelLabModelOption[];
    };

    const groups = $derived.by<Group[]>(() => {
        const map = new Map<string, Group>();
        for (const opt of options) {
            const isLocal = opt.serverId != null;
            const key = isLocal
                ? `local:${opt.serverId}`
                : `cloud:${opt.providerId}`;
            if (!map.has(key)) {
                map.set(key, {
                    key,
                    kind: isLocal ? 'local' : 'cloud',
                    label: isLocal
                        ? (opt.serverName ?? `Server #${opt.serverId}`)
                        : opt.providerName,
                    subtitle: isLocal
                        ? `Local · server #${opt.serverId} · ${opt.providerType}`
                        : `Cloud · ${opt.providerType}`,
                    options: [],
                });
            }
            map.get(key)!.options.push(opt);
        }
        // Locals first, then clouds; alphabetic within each.
        return [...map.values()].sort((a, b) => {
            if (a.kind !== b.kind) return a.kind === 'local' ? -1 : 1;
            return a.label.localeCompare(b.label);
        });
    });

    // Warn when two chips point at the same (server, model) pair — that's
    // duplicate work — OR when two chips share a local server (they'll run
    // sequentially because the balancer serializes per-server).
    const duplicatePairs = $derived.by(() => {
        const seen = new Set<string>();
        const dupes: string[] = [];
        for (const m of value) {
            const k = `${m.providerId}:${m.serverId ?? 0}:${m.modelId}`;
            if (seen.has(k)) dupes.push(m.label ?? m.modelId);
            seen.add(k);
        }
        return dupes;
    });
    const serverCollisions = $derived.by(() => {
        const bySid = new Map<number, ModelLabModelRef[]>();
        for (const m of value) {
            if (m.serverId == null) continue;
            const arr = bySid.get(m.serverId) ?? [];
            arr.push(m);
            bySid.set(m.serverId, arr);
        }
        return [...bySid.entries()].filter(([_, ms]) => ms.length > 1);
    });
</script>

<Card class="p-4">
    <div class="flex items-center justify-between mb-3">
        <h3 class="text-sm font-semibold text-slate-200">Models ({value.length})</h3>
        <Button size="sm" variant="outline" onclick={() => (pickerOpen = !pickerOpen)}>
            {pickerOpen ? 'Close' : '+ Add'}
        </Button>
    </div>

    <div class="flex flex-wrap gap-2 mb-3 min-h-8">
        {#each value as m, i (i)}
            <Badge variant="secondary" class="gap-2">
                <span class="font-mono text-[11px]">{m.label ?? m.modelId}</span>
                <button type="button"
                    class="hover:text-red-400 text-slate-400"
                    aria-label="remove"
                    onclick={() => removeModel(i)}
                >×</button>
            </Badge>
        {/each}
        {#if value.length === 0}
            <span class="text-xs text-slate-500">No models selected (min 2 to run)</span>
        {/if}
    </div>

    {#if duplicatePairs.length > 0}
        <div class="text-[11px] text-red-300 bg-red-500/10 border border-red-500/30 rounded p-2 mb-2">
            ⚠ Duplicate selection: {duplicatePairs.join(', ')} — remove one.
        </div>
    {/if}
    {#if serverCollisions.length > 0}
        <div class="text-[11px] text-amber-300 bg-amber-500/10 border border-amber-500/30 rounded p-2 mb-3">
            ⚠ Multiple models sharing local server{serverCollisions.length > 1 ? 's' : ''}
            {serverCollisions.map(([sid]) => `#${sid}`).join(', ')} will run sequentially.
        </div>
    {/if}

    {#if pickerOpen}
        <div class="max-h-96 overflow-y-auto space-y-4 border-t border-slate-700 pt-3">
            {#each groups as group (group.key)}
                <div>
                    <div class="flex items-baseline justify-between mb-1.5 px-1">
                        <div class="text-xs font-semibold text-slate-200">
                            {group.label}
                        </div>
                        <div class="text-[10px] text-slate-500">{group.subtitle}</div>
                    </div>
                    <div class="space-y-1">
                        {#each group.options as opt (optKey(opt))}
                            {@const selected = isSelected(opt)}
                            <button type="button"
                                class="w-full text-left p-2 rounded border text-xs transition
                                       {selected
                                         ? 'bg-emerald-500/20 border-emerald-500'
                                         : 'bg-slate-800/50 border-slate-700 hover:bg-slate-800'}"
                                onclick={() => toggleModel(opt)}
                            >
                                <div class="flex items-center justify-between">
                                    <span class="font-mono text-slate-200">
                                        {opt.displayName ?? opt.modelId}
                                    </span>
                                    <span class="text-[10px] text-slate-500">
                                        {#if opt.modelTag && opt.modelTag !== opt.modelId}
                                            tag:{opt.modelTag}
                                        {:else}
                                            {opt.modelId}
                                        {/if}
                                    </span>
                                </div>
                                <div class="text-[10px] text-slate-500 mt-1 flex gap-3 flex-wrap">
                                    {#if opt.contextWindow}<span>ctx: {opt.contextWindow.toLocaleString()}</span>{/if}
                                    {#if opt.inputCostPer1k != null && opt.inputCostPer1k > 0}<span>in: ${opt.inputCostPer1k}/1k</span>{/if}
                                    {#if opt.outputCostPer1k != null && opt.outputCostPer1k > 0}<span>out: ${opt.outputCostPer1k}/1k</span>{/if}
                                    {#each opt.capabilities as cap}
                                        <span class="text-slate-600">[{cap}]</span>
                                    {/each}
                                </div>
                            </button>
                        {/each}
                    </div>
                </div>
            {:else}
                <div class="text-slate-500 text-xs p-2">No model options loaded.</div>
            {/each}
        </div>
    {/if}
</Card>
