<script lang="ts">
    import type { ModelLabRun, ModelLabResult, FieldScore } from '$lib/types/modelLab';
    import { Card } from '$lib/components/ui/card';
    import { Badge } from '$lib/components/ui/badge';
    import {
        getPercentileColor,
        colorToTailwindBg,
        colorToTailwindBar,
    } from '$lib/utils/scoring/colors';

    let { run }: { run: ModelLabRun } = $props();

    let activeTab = $state<'summary' | 'matrix' | 'metrics' | 'json' | 'raw'>('summary');

    const tabs = [
        { id: 'summary' as const, label: 'Side-by-side' },
        { id: 'matrix' as const, label: 'Field Matrix' },
        { id: 'metrics' as const, label: 'Metrics' },
        { id: 'json' as const, label: 'Raw JSON' },
        { id: 'raw' as const, label: 'LLM Response' },
    ];

    const successful = $derived(run.results.filter(r => r.success));

    const allFields = $derived.by(() => {
        const s = new Set<string>();
        for (const r of run.results) {
            if (r.extractedData) {
                for (const k of Object.keys(r.extractedData)) s.add(k);
            }
            for (const fs of r.fieldScores) s.add(fs.fieldName);
        }
        if (run.groundTruth) {
            for (const k of Object.keys(run.groundTruth)) s.add(k);
        }
        return [...s].sort();
    });

    function fmtCost(v: number | null | undefined): string {
        if (v == null) return '—';
        return v === 0 ? '$0' : `$${v.toFixed(4)}`;
    }
    function fmtMs(v: number | null | undefined): string {
        if (v == null) return '—';
        if (v < 1000) return `${v}ms`;
        return `${(v / 1000).toFixed(2)}s`;
    }
    function fmtPct(v: number | null | undefined): string {
        if (v == null) return '—';
        return `${v.toFixed(1)}%`;
    }

    function fieldScoreFor(r: ModelLabResult, field: string): FieldScore | undefined {
        return r.fieldScores.find(fs => fs.fieldName === field);
    }

    function cellValue(r: ModelLabResult, field: string): unknown {
        const fs = fieldScoreFor(r, field);
        if (fs) return fs.extractedValue;
        return r.extractedData?.[field];
    }

    function cellStatus(r: ModelLabResult, field: string): 'matched' | 'mismatch' | 'missing' | 'unknown' {
        const fs = fieldScoreFor(r, field);
        if (!fs) {
            const v = r.extractedData?.[field];
            return v == null ? 'missing' : 'unknown';
        }
        if (fs.matched) return 'matched';
        if (fs.extractedValue == null) return 'missing';
        return 'mismatch';
    }

    function cellBg(status: 'matched' | 'mismatch' | 'missing' | 'unknown'): string {
        switch (status) {
            case 'matched': return 'bg-emerald-500/10 border-emerald-500/40';
            case 'mismatch': return 'bg-red-500/10 border-red-500/40';
            case 'missing': return 'bg-slate-800/50 border-slate-700';
            case 'unknown': return 'bg-slate-800/50 border-slate-600';
        }
    }

    function displayValue(v: unknown): string {
        if (v == null) return '—';
        if (typeof v === 'object') return JSON.stringify(v);
        return String(v);
    }

    // Winner lookup
    const winnerOfMetric = $derived.by(() => {
        if (successful.length === 0) return {} as Record<string, string>;
        return {
            accuracy: successful.reduce((a, b) =>
                (b.aggregateScore?.weightedAccuracyPct ?? 0) > (a.aggregateScore?.weightedAccuracyPct ?? 0) ? b : a
            ).modelId,
            latency: successful.reduce((a, b) =>
                (b.telemetry?.latencyMs ?? 1e12) < (a.telemetry?.latencyMs ?? 1e12) ? b : a
            ).modelId,
            cost: successful.reduce((a, b) =>
                (b.telemetry?.estimatedCostUsd ?? 0) < (a.telemetry?.estimatedCostUsd ?? 0) ? b : a
            ).modelId,
            completeness: successful.reduce((a, b) =>
                (b.aggregateScore?.completenessPct ?? 0) > (a.aggregateScore?.completenessPct ?? 0) ? b : a
            ).modelId,
        } as Record<string, string>;
    });
</script>

<!-- Summary cards -->
<div class="grid grid-cols-2 lg:grid-cols-4 gap-3 mb-4">
    <Card class="p-3">
        <div class="text-xs text-slate-500 uppercase">Best Accuracy</div>
        <div class="text-sm font-mono mt-1 text-emerald-300 truncate" title={winnerOfMetric.accuracy}>
            {winnerOfMetric.accuracy ?? '—'}
        </div>
    </Card>
    <Card class="p-3">
        <div class="text-xs text-slate-500 uppercase">Fastest</div>
        <div class="text-sm font-mono mt-1 text-sky-300 truncate" title={winnerOfMetric.latency}>
            {winnerOfMetric.latency ?? '—'}
        </div>
    </Card>
    <Card class="p-3">
        <div class="text-xs text-slate-500 uppercase">Cheapest</div>
        <div class="text-sm font-mono mt-1 text-amber-300 truncate" title={winnerOfMetric.cost}>
            {winnerOfMetric.cost ?? '—'}
        </div>
    </Card>
    <Card class="p-3">
        <div class="text-xs text-slate-500 uppercase">Most Complete</div>
        <div class="text-sm font-mono mt-1 text-violet-300 truncate" title={winnerOfMetric.completeness}>
            {winnerOfMetric.completeness ?? '—'}
        </div>
    </Card>
</div>

{#if run.warnings.length > 0}
    <Card class="p-3 mb-4 bg-amber-500/5 border-amber-500/30">
        <div class="text-xs text-amber-300 font-semibold mb-1">Warnings</div>
        <ul class="text-xs text-amber-200 list-disc list-inside">
            {#each run.warnings as w}<li>{w}</li>{/each}
        </ul>
    </Card>
{/if}

<!-- Tabs -->
<div class="flex gap-1 mb-3 border-b border-slate-700">
    {#each tabs as t}
        <button type="button"
            class="px-3 py-2 text-xs font-medium border-b-2 transition
                   {activeTab === t.id
                     ? 'border-emerald-500 text-emerald-300'
                     : 'border-transparent text-slate-400 hover:text-slate-200'}"
            onclick={() => (activeTab = t.id)}
        >
            {t.label}
        </button>
    {/each}
</div>

{#if activeTab === 'summary'}
    <!-- Side-by-side per-model cards -->
    <div class="grid gap-3 overflow-x-auto"
         style="grid-template-columns: repeat({run.results.length}, minmax(280px, 1fr));">
        {#each run.results as r}
            {@const isWinner = Object.values(winnerOfMetric).includes(r.modelId)}
            <Card class="p-3 {isWinner ? 'border-emerald-500/60' : ''}">
                <div class="flex items-center justify-between mb-2">
                    <div class="font-mono text-sm text-slate-200 truncate" title={r.modelId}>
                        {r.label ?? r.modelId}
                    </div>
                    {#if r.success}
                        <Badge variant="default" class="text-[10px]">✓</Badge>
                    {:else}
                        <Badge variant="destructive" class="text-[10px]">{r.errorKind ?? 'fail'}</Badge>
                    {/if}
                </div>

                {#if r.error}
                    <div class="text-[11px] text-red-300 bg-red-500/10 border border-red-500/30 rounded p-2 mb-2">
                        {r.error}
                    </div>
                {/if}

                <dl class="text-xs space-y-1">
                    <div class="flex justify-between">
                        <dt class="text-slate-500">Accuracy</dt>
                        <dd class="font-mono">{fmtPct(r.aggregateScore?.weightedAccuracyPct)}</dd>
                    </div>
                    <div class="flex justify-between">
                        <dt class="text-slate-500">Critical</dt>
                        <dd class="font-mono">{fmtPct(r.aggregateScore?.criticalMatchPct)}</dd>
                    </div>
                    <div class="flex justify-between">
                        <dt class="text-slate-500">Completeness</dt>
                        <dd class="font-mono">{fmtPct(r.aggregateScore?.completenessPct)}</dd>
                    </div>
                    <div class="flex justify-between">
                        <dt class="text-slate-500">Latency</dt>
                        <dd class="font-mono">{fmtMs(r.telemetry?.latencyMs)}</dd>
                    </div>
                    <div class="flex justify-between">
                        <dt class="text-slate-500">Cost</dt>
                        <dd class="font-mono">{fmtCost(r.telemetry?.estimatedCostUsd)}</dd>
                    </div>
                    <div class="flex justify-between">
                        <dt class="text-slate-500">Tokens</dt>
                        <dd class="font-mono">
                            {r.telemetry?.promptTokens ?? '—'} / {r.telemetry?.completionTokens ?? '—'}
                        </dd>
                    </div>
                </dl>
            </Card>
        {/each}
    </div>
{:else if activeTab === 'matrix'}
    <!-- Field matrix: rows = fields, cols = models -->
    <Card class="p-0 overflow-hidden">
        <div class="overflow-x-auto">
            <table class="w-full text-xs">
                <thead class="bg-slate-800/80 sticky top-0">
                    <tr>
                        <th class="text-left px-3 py-2 font-semibold text-slate-300 border-b border-slate-700">Field</th>
                        {#if run.groundTruth}
                            <th class="text-left px-3 py-2 font-semibold text-emerald-300 border-b border-slate-700">Ground Truth</th>
                        {/if}
                        {#each run.results as r}
                            <th class="text-left px-3 py-2 font-mono text-[11px] text-slate-300 border-b border-slate-700 truncate max-w-[200px]"
                                title={r.modelId}>
                                {r.label ?? r.modelId}
                            </th>
                        {/each}
                    </tr>
                </thead>
                <tbody>
                    {#each allFields as field}
                        {@const fsRef = run.results[0] && fieldScoreFor(run.results[0], field)}
                        {@const isCritical = fsRef?.isCritical ?? false}
                        <tr class="border-b border-slate-800/50">
                            <td class="px-3 py-1.5 font-mono text-slate-300 {isCritical ? 'font-bold text-amber-300' : ''}">
                                {field}{isCritical ? ' *' : ''}
                            </td>
                            {#if run.groundTruth}
                                <td class="px-3 py-1.5 font-mono text-emerald-200">
                                    {displayValue(run.groundTruth[field])}
                                </td>
                            {/if}
                            {#each run.results as r}
                                {@const status = cellStatus(r, field)}
                                <td class="px-3 py-1.5 border-l border-slate-800 {cellBg(status)}">
                                    <div class="font-mono truncate max-w-[200px]" title={displayValue(cellValue(r, field))}>
                                        {displayValue(cellValue(r, field))}
                                    </div>
                                </td>
                            {/each}
                        </tr>
                    {/each}
                </tbody>
            </table>
        </div>
    </Card>
{:else if activeTab === 'metrics'}
    <!-- Bar charts: accuracy, latency, cost, tokens -->
    {@const latencies = run.results.map(r => r.telemetry?.latencyMs ?? 0)}
    {@const costs = run.results.map(r => r.telemetry?.estimatedCostUsd ?? 0)}
    {@const accuracies = run.results.map(r => r.aggregateScore?.weightedAccuracyPct ?? 0)}
    {@const tokens = run.results.map(r =>
        (r.telemetry?.promptTokens ?? 0) + (r.telemetry?.completionTokens ?? 0)
    )}

    <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
        {#each [
            { label: 'Weighted Accuracy (%)', values: accuracies, lowerIsBetter: false, fmt: fmtPct, max: 100 },
            { label: 'Latency (ms)', values: latencies, lowerIsBetter: true, fmt: fmtMs, max: Math.max(...latencies, 1) },
            { label: 'Cost (USD)', values: costs, lowerIsBetter: true, fmt: fmtCost, max: Math.max(...costs, 0.001) },
            { label: 'Tokens (prompt + completion)', values: tokens, lowerIsBetter: false, fmt: (v: number) => v.toLocaleString(), max: Math.max(...tokens, 1) },
        ] as metric}
            <Card class="p-4">
                <h4 class="text-xs font-semibold text-slate-300 mb-3">{metric.label}</h4>
                <div class="space-y-2">
                    {#each run.results as r, i}
                        {@const color = getPercentileColor(metric.values[i], metric.values, metric.lowerIsBetter)}
                        {@const pct = metric.max > 0 ? (metric.values[i] / metric.max) * 100 : 0}
                        <div>
                            <div class="flex justify-between text-[11px] mb-0.5">
                                <span class="font-mono text-slate-300 truncate max-w-[70%]" title={r.modelId}>{r.label ?? r.modelId}</span>
                                <span class="font-mono {colorToTailwindBg(color).split(' ')[1]}">{metric.fmt(metric.values[i])}</span>
                            </div>
                            <div class="h-2 bg-slate-800 rounded overflow-hidden">
                                <div
                                    class="h-full transition-all {colorToTailwindBar(color)}"
                                    style="width: {Math.max(2, Math.min(100, pct))}%"
                                ></div>
                            </div>
                        </div>
                    {/each}
                </div>
            </Card>
        {/each}
    </div>
{:else if activeTab === 'json'}
    <div class="grid gap-3 overflow-x-auto"
         style="grid-template-columns: repeat({run.results.length + (run.groundTruth ? 1 : 0)}, minmax(320px, 1fr));">
        {#if run.groundTruth}
            <Card class="p-3 border-emerald-500/40">
                <div class="text-[11px] text-emerald-300 mb-2 font-semibold">Ground Truth</div>
                <pre class="text-[10px] font-mono text-emerald-100 overflow-auto max-h-96">{JSON.stringify(run.groundTruth, null, 2)}</pre>
            </Card>
        {/if}
        {#each run.results as r}
            <Card class="p-3">
                <div class="text-[11px] font-mono text-slate-300 mb-2 truncate" title={r.modelId}>
                    {r.label ?? r.modelId}
                </div>
                <pre class="text-[10px] font-mono text-slate-200 overflow-auto max-h-96">
{r.extractedData ? JSON.stringify(r.extractedData, null, 2) : '(no extraction)'}
                </pre>
            </Card>
        {/each}
    </div>
{:else if activeTab === 'raw'}
    <div class="space-y-3">
        {#each run.results as r}
            <Card class="p-3">
                <div class="text-[11px] font-mono text-slate-300 mb-2">{r.label ?? r.modelId}</div>
                <details>
                    <summary class="cursor-pointer text-xs text-slate-400 hover:text-slate-200">Show raw LLM response</summary>
                    <pre class="text-[10px] font-mono text-slate-400 overflow-auto max-h-72 mt-2">
(Raw LLM responses are persisted per result. Fetch /api/model-lab/runs/{run.id}/results/{r.id}/raw for full payload.)
                    </pre>
                </details>
            </Card>
        {/each}
    </div>
{/if}
