<script lang="ts">
    import { fly, slide } from 'svelte/transition';
    import {
        CheckCircle, XCircle, AlertCircle, Zap, Cpu, Activity, Clock,
        ChevronDown, ArrowUpRight, BarChart3, Info
    } from '@lucide/svelte';
    import type { PipelineStep } from '$lib/types/extractionPipeline';
    import { getStageInfo } from '$lib/types/extractionPipeline';
    import { formatDuration, getStepStatusInfo, stepHasData } from './pipelineUtils';

    let {
        step,
        index,
        isExpanded,
        onToggle
    }: {
        step: PipelineStep;
        index: number;
        isExpanded: boolean;
        onToggle: (id: number) => void;
    } = $props();

    const statusInfo = $derived(getStepStatusInfo(step));
    const hasData = $derived(stepHasData(step));
</script>

<div
    class="rounded-lg border-l-4 transition-all
        {statusInfo.borderColor} {statusInfo.bgColor}
        {isExpanded ? 'ring-1 ring-cyan-400/50' : ''}
        {hasData ? 'cursor-pointer hover:bg-slate-700/30' : ''}"
    in:fly={{ x: -10, duration: 150, delay: index * 30 }}
>
    <button type="button"
        class="w-full p-3 text-left"
        onclick={() => hasData && onToggle(step.id)}
        disabled={!hasData}
    >
        <div class="flex items-center justify-between">
            <div class="flex items-center gap-3">
                <span class="flex items-center justify-center w-6 h-6 text-xs font-mono rounded-full bg-slate-800/50 text-cyan-300/60">
                    {step.stepNumber}
                </span>
                <span class="font-medium text-cyan-100">{getStageInfo(step.stageName).label}</span>
                {#if step.success}
                    {#if step.repairMethodUsed}
                        <Zap class="w-4 h-4 text-yellow-400" />
                    {:else if statusInfo.hasWarnings}
                        <AlertCircle class="w-4 h-4 text-orange-400" />
                    {:else}
                        <CheckCircle class="w-4 h-4 text-green-400" />
                    {/if}
                {:else}
                    <XCircle class="w-4 h-4 text-red-400" />
                {/if}
                {#if step.llmModel}
                    <span class="text-xs px-2 py-0.5 bg-purple-500/20 text-purple-300 rounded flex items-center gap-1">
                        <Cpu class="w-3 h-3" />
                        {step.llmModel}
                    </span>
                {/if}
                {#if step.fieldCount && step.fieldCount > 0}
                    <span class="text-xs text-cyan-300/50">{step.fieldCount} fields</span>
                {/if}
            </div>
            <div class="flex items-center gap-3">
                {#if step.tokenCount}
                    <span class="text-xs text-purple-300/60">{step.tokenCount} tokens</span>
                {/if}
                <span class="text-xs text-slate-400 font-mono">{formatDuration(step.durationMs)}</span>
                {#if hasData}
                    <span class="text-cyan-300/40 transition-transform {isExpanded ? 'rotate-180' : ''}">
                        <ChevronDown class="w-4 h-4" />
                    </span>
                {:else}
                    <span class="w-4 h-4"></span>
                {/if}
            </div>
        </div>

        {#if step.error || step.repairMethodUsed || (step.warningCount && step.warningCount > 0)}
            <div class="flex flex-wrap items-center gap-3 mt-2 text-xs">
                {#if step.error}
                    <span class="text-red-300 flex items-center gap-1">
                        <XCircle class="w-3 h-3" />
                        {step.error.length > 60 ? step.error.substring(0, 60) + '...' : step.error}
                    </span>
                {/if}
                {#if step.repairMethodUsed}
                    <span class="text-yellow-300 flex items-center gap-1">
                        <Zap class="w-3 h-3" />
                        Repair: {step.repairMethodUsed}
                    </span>
                {/if}
                {#if step.warningCount && step.warningCount > 0}
                    <span class="text-orange-300 flex items-center gap-1">
                        <AlertCircle class="w-3 h-3" />
                        {step.warningCount} warning{step.warningCount > 1 ? 's' : ''}
                    </span>
                {/if}
            </div>
        {/if}
    </button>

    {#if isExpanded && hasData}
        <div class="border-t border-cyan-400/10 p-4 bg-slate-900/50" transition:slide={{ duration: 150 }}>
            {#if step.llmModel || step.tokenCount}
                <div class="grid grid-cols-2 md:grid-cols-4 gap-2 mb-4 text-xs">
                    {#if step.llmModel}
                        <div class="bg-slate-800/50 p-2 rounded flex items-center gap-2">
                            <Cpu class="w-4 h-4 text-purple-400" />
                            <div>
                                <span class="text-cyan-300/70 block">Model</span>
                                <span class="font-mono text-cyan-100">{step.llmModel}</span>
                            </div>
                        </div>
                    {/if}
                    {#if step.tokenCount}
                        <div class="bg-slate-800/50 p-2 rounded flex items-center gap-2">
                            <Activity class="w-4 h-4 text-purple-400" />
                            <div>
                                <span class="text-cyan-300/70 block">Tokens</span>
                                <span class="font-mono text-cyan-100">{step.tokenCount.toLocaleString()}</span>
                            </div>
                        </div>
                    {/if}
                    {#if step.durationMs}
                        <div class="bg-slate-800/50 p-2 rounded flex items-center gap-2">
                            <Clock class="w-4 h-4 text-cyan-400" />
                            <div>
                                <span class="text-cyan-300/70 block">Duration</span>
                                <span class="font-mono text-cyan-100">{formatDuration(step.durationMs)}</span>
                            </div>
                        </div>
                    {/if}
                </div>
            {/if}

            {#if step.completenessScore !== null || step.semanticRelevanceScore !== null || step.schemaComplianceScore !== null || step.contentAccuracyScore !== null || step.extractionConfidenceScore !== null}
                <div class="mb-4">
                    <h5 class="text-xs font-medium text-cyan-300/70 mb-2 flex items-center gap-2">
                        <BarChart3 class="w-3 h-3" /> Quality Scores
                    </h5>
                    <div class="grid grid-cols-2 md:grid-cols-5 gap-2 text-xs">
                        {#if step.completenessScore !== null && step.completenessScore !== undefined}
                            <div class="bg-slate-800/50 p-2 rounded">
                                <span class="text-cyan-300/70 block">Completeness</span>
                                <div class="flex items-center gap-2 mt-1">
                                    <div class="flex-1 h-1.5 bg-slate-700 rounded-full overflow-hidden">
                                        <div class="h-full bg-cyan-500 rounded-full" style="width: {step.completenessScore * 100}%"></div>
                                    </div>
                                    <span class="font-semibold text-cyan-100">{(step.completenessScore * 100).toFixed(0)}%</span>
                                </div>
                            </div>
                        {/if}
                        {#if step.semanticRelevanceScore !== null && step.semanticRelevanceScore !== undefined}
                            <div class="bg-slate-800/50 p-2 rounded">
                                <span class="text-cyan-300/70 block">Relevance</span>
                                <div class="flex items-center gap-2 mt-1">
                                    <div class="flex-1 h-1.5 bg-slate-700 rounded-full overflow-hidden">
                                        <div class="h-full bg-cyan-500 rounded-full" style="width: {step.semanticRelevanceScore * 100}%"></div>
                                    </div>
                                    <span class="font-semibold text-cyan-100">{(step.semanticRelevanceScore * 100).toFixed(0)}%</span>
                                </div>
                            </div>
                        {/if}
                        {#if step.schemaComplianceScore !== null && step.schemaComplianceScore !== undefined}
                            <div class="bg-slate-800/50 p-2 rounded">
                                <span class="text-cyan-300/70 block">Schema</span>
                                <div class="flex items-center gap-2 mt-1">
                                    <div class="flex-1 h-1.5 bg-slate-700 rounded-full overflow-hidden">
                                        <div class="h-full bg-cyan-500 rounded-full" style="width: {step.schemaComplianceScore * 100}%"></div>
                                    </div>
                                    <span class="font-semibold text-cyan-100">{(step.schemaComplianceScore * 100).toFixed(0)}%</span>
                                </div>
                            </div>
                        {/if}
                        {#if step.contentAccuracyScore !== null && step.contentAccuracyScore !== undefined}
                            <div class="bg-slate-800/50 p-2 rounded">
                                <span class="text-cyan-300/70 block">Accuracy</span>
                                <div class="flex items-center gap-2 mt-1">
                                    <div class="flex-1 h-1.5 bg-slate-700 rounded-full overflow-hidden">
                                        <div class="h-full bg-cyan-500 rounded-full" style="width: {step.contentAccuracyScore * 100}%"></div>
                                    </div>
                                    <span class="font-semibold text-cyan-100">{(step.contentAccuracyScore * 100).toFixed(0)}%</span>
                                </div>
                            </div>
                        {/if}
                        {#if step.extractionConfidenceScore !== null && step.extractionConfidenceScore !== undefined}
                            <div class="bg-slate-800/50 p-2 rounded">
                                <span class="text-cyan-300/70 block">Confidence</span>
                                <div class="flex items-center gap-2 mt-1">
                                    <div class="flex-1 h-1.5 bg-slate-700 rounded-full overflow-hidden">
                                        <div class="h-full bg-cyan-500 rounded-full" style="width: {step.extractionConfidenceScore * 100}%"></div>
                                    </div>
                                    <span class="font-semibold text-cyan-100">{(step.extractionConfidenceScore * 100).toFixed(0)}%</span>
                                </div>
                            </div>
                        {/if}
                    </div>
                </div>
            {/if}

            {#if step.error}
                <div class="mb-4 p-3 bg-red-500/10 border border-red-500/30 rounded-lg">
                    <div class="flex items-start gap-2">
                        <XCircle class="w-4 h-4 text-red-400 flex-shrink-0 mt-0.5" />
                        <div>
                            <span class="font-medium text-red-300 text-sm">Error</span>
                            <p class="text-red-300/80 text-xs mt-1 font-mono whitespace-pre-wrap">{step.error}</p>
                        </div>
                    </div>
                </div>
            {/if}

            {#if step.validationErrors && step.validationErrors.length > 0}
                <div class="mb-4 p-3 bg-red-500/10 border border-red-500/30 rounded-lg">
                    <div class="flex items-center gap-2 mb-2">
                        <XCircle class="w-4 h-4 text-red-400" />
                        <span class="font-medium text-red-300 text-sm">Validation Errors ({step.validationErrors.length})</span>
                    </div>
                    <ul class="list-disc list-inside text-red-300/80 text-xs space-y-1 ml-1">
                        {#each step.validationErrors as error}
                            <li>{error}</li>
                        {/each}
                    </ul>
                </div>
            {/if}

            {#if step.validationWarnings && step.validationWarnings.length > 0}
                <div class="mb-4 p-3 bg-orange-500/10 border border-orange-500/30 rounded-lg">
                    <div class="flex items-center gap-2 mb-2">
                        <AlertCircle class="w-4 h-4 text-orange-400" />
                        <span class="font-medium text-orange-300 text-sm">Warnings ({step.validationWarnings.length})</span>
                    </div>
                    <ul class="list-disc list-inside text-orange-300/80 text-xs space-y-1 ml-1">
                        {#each step.validationWarnings as warning}
                            <li>{warning}</li>
                        {/each}
                    </ul>
                </div>
            {/if}

            {#if step.repairNotes && step.repairNotes.length > 0}
                <div class="mb-4 p-3 bg-yellow-500/10 border border-yellow-500/30 rounded-lg">
                    <div class="flex items-center gap-2 mb-2">
                        <Zap class="w-4 h-4 text-yellow-400" />
                        <span class="font-medium text-yellow-300 text-sm">Repair Notes</span>
                    </div>
                    <ul class="list-disc list-inside text-yellow-300/80 text-xs space-y-1 ml-1">
                        {#each step.repairNotes as note}
                            <li>{note}</li>
                        {/each}
                    </ul>
                </div>
            {/if}

            {#if step.decision}
                <div class="mb-4 p-3 bg-slate-800/50 rounded-lg">
                    <div class="flex items-center gap-2 mb-1">
                        <Info class="w-4 h-4 text-cyan-400" />
                        <span class="font-medium text-cyan-300 text-sm">Decision</span>
                    </div>
                    <p class="text-cyan-100 text-xs">{step.decision}</p>
                </div>
            {/if}

            {#if step.inputData && Object.keys(step.inputData).length > 0}
                <div class="mb-4">
                    <h5 class="text-xs font-medium text-cyan-300/70 mb-2 flex items-center gap-2">
                        <ArrowUpRight class="w-3 h-3" /> Input Data
                    </h5>
                    <div class="relative">
                        <pre class="p-3 text-xs overflow-x-auto max-h-64 bg-slate-900 text-green-400 rounded-lg border border-cyan-400/10 font-mono">{JSON.stringify(step.inputData, null, 2)}</pre>
                        <div class="absolute top-2 right-2">
                            <span class="text-xs text-cyan-300/40 bg-slate-900/80 px-1.5 py-0.5 rounded">
                                {Object.keys(step.inputData).length} keys
                            </span>
                        </div>
                    </div>
                </div>
            {/if}

            {#if step.outputData && Object.keys(step.outputData).length > 0}
                <div class="mb-4">
                    <h5 class="text-xs font-medium text-cyan-300/70 mb-2 flex items-center gap-2">
                        <ArrowUpRight class="w-3 h-3 rotate-90" /> Output Data
                    </h5>
                    <div class="relative">
                        <pre class="p-3 text-xs overflow-x-auto max-h-64 bg-slate-900 text-green-400 rounded-lg border border-cyan-400/10 font-mono">{JSON.stringify(step.outputData, null, 2)}</pre>
                        <div class="absolute top-2 right-2">
                            <span class="text-xs text-cyan-300/40 bg-slate-900/80 px-1.5 py-0.5 rounded">
                                {Object.keys(step.outputData).length} keys
                            </span>
                        </div>
                    </div>
                </div>
            {/if}

            {#if step.metadata && Object.keys(step.metadata).length > 0}
                <div>
                    <h5 class="text-xs font-medium text-cyan-300/70 mb-2 flex items-center gap-2">
                        <Info class="w-3 h-3" /> Metadata
                    </h5>
                    <div class="relative">
                        <pre class="p-3 text-xs overflow-x-auto max-h-48 bg-slate-900 text-cyan-300 rounded-lg border border-cyan-400/10 font-mono">{JSON.stringify(step.metadata, null, 2)}</pre>
                        <div class="absolute top-2 right-2">
                            <span class="text-xs text-cyan-300/40 bg-slate-900/80 px-1.5 py-0.5 rounded">
                                {Object.keys(step.metadata).length} keys
                            </span>
                        </div>
                    </div>
                </div>
            {/if}

            {#if !step.inputData && !step.outputData && !step.metadata && !step.error && !step.validationErrors?.length && !step.validationWarnings?.length && !step.repairNotes?.length}
                <div class="text-center py-6 text-cyan-300/40">
                    <Info class="w-8 h-8 mx-auto mb-2 opacity-50" />
                    <p class="text-sm">No additional data available for this step</p>
                </div>
            {/if}
        </div>
    {/if}
</div>
