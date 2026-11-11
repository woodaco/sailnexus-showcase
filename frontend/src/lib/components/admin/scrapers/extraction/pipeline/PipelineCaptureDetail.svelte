<script lang="ts">
    import {
        Eye, X, Loader2, AlertCircle, CheckCircle, XCircle, Clock,
        Zap, Layers, Database
    } from '@lucide/svelte';
    import type { PipelineCapture } from '$lib/types/extractionPipeline';
    import { getStageInfo } from '$lib/types/extractionPipeline';
    import { getQualityColorDark } from '$lib/utils/qualityColors';
    import { formatDuration } from './pipelineUtils';
    import PipelineStepCard from './PipelineStepCard.svelte';

    let {
        selectedCapture,
        selectedCaptureId,
        captureDetailLoading,
        expandedStepId = $bindable(),
        onClose,
        onOpenReplay,
        onRetry
    }: {
        selectedCapture: PipelineCapture | null;
        selectedCaptureId: number | null;
        captureDetailLoading: boolean;
        expandedStepId: number | null;
        onClose: () => void;
        onOpenReplay: (id: number, sourceUrl?: string) => void;
        onRetry: (id: number) => void;
    } = $props();

    function toggleStep(stepId: number) {
        expandedStepId = expandedStepId === stepId ? null : stepId;
    }
</script>

<div class="flex flex-col min-w-0 min-h-0 overflow-hidden">
    {#if captureDetailLoading}
        <div class="flex-1 flex items-center justify-center">
            <div class="text-center">
                <Loader2 class="w-12 h-12 mx-auto mb-4 text-cyan-400 animate-spin" />
                <p class="text-cyan-300/60">Loading pipeline details...</p>
            </div>
        </div>
    {:else if selectedCapture}
        <div class="p-4 border-b border-cyan-400/10 bg-slate-800/20">
            <div class="flex items-center justify-between">
                <div class="min-w-0 flex-1">
                    <div class="flex items-center gap-3">
                        <h3 class="text-lg font-semibold text-cyan-100">Pipeline Detail</h3>
                        <span class="flex items-center gap-1.5 px-2 py-1 rounded-full text-xs font-medium
                            {selectedCapture.extractionSuccess ? 'bg-green-500/20 text-green-400' : 'bg-red-500/20 text-red-400'}">
                            {#if selectedCapture.extractionSuccess}
                                <CheckCircle class="w-3.5 h-3.5" />
                                Success
                            {:else}
                                <XCircle class="w-3.5 h-3.5" />
                                Failed
                            {/if}
                        </span>
                    </div>
                    <p class="text-sm text-slate-400 truncate mt-1">{selectedCapture.sourceUrl}</p>
                </div>
                <div class="flex items-center gap-2 ml-4">
                    {#if selectedCapture.hasVisualCapture}
                        <button type="button"
                            class="px-3 py-1.5 bg-cyan-600 text-white rounded-lg text-sm hover:bg-cyan-700 flex items-center gap-2"
                            onclick={() => onOpenReplay(selectedCapture.id, selectedCapture.sourceUrl)}
                        >
                            <Eye class="w-4 h-4" />
                            View DOM
                        </button>
                    {/if}
                    <button type="button"
                        class="p-2 text-cyan-300/60 hover:text-cyan-300"
                        onclick={onClose}
                    >
                        <X class="w-5 h-5" />
                    </button>
                </div>
            </div>
        </div>

        <div class="flex-1 min-h-0 overflow-y-auto p-4">
            <div class="grid grid-cols-2 lg:grid-cols-4 gap-3 mb-6">
                <div class="bg-slate-800/30 rounded-lg p-3 border-l-2 {selectedCapture.extractionSuccess ? 'border-l-green-500' : 'border-l-red-500'}">
                    <p class="text-xs text-slate-400 mb-1">Status</p>
                    <div class="flex items-center gap-2">
                        {#if selectedCapture.extractionSuccess}
                            <CheckCircle class="w-4 h-4 text-green-400" />
                        {:else}
                            <XCircle class="w-4 h-4 text-red-400" />
                        {/if}
                        <p class="font-semibold {selectedCapture.extractionSuccess ? 'text-green-400' : 'text-red-400'}">
                            {selectedCapture.extractionSuccess ? 'Success' : 'Failed'}
                        </p>
                    </div>
                </div>
                <div class="bg-slate-800/30 rounded-lg p-3">
                    <p class="text-xs text-slate-400 mb-1">Quality</p>
                    <p class="font-semibold {getQualityColorDark(selectedCapture.qualityLevel).split(' ')[1]}">
                        {selectedCapture.qualityLevel} ({((selectedCapture.qualityScore ?? 0) * 100).toFixed(0)}%)
                    </p>
                </div>
                <div class="bg-slate-800/30 rounded-lg p-3">
                    <p class="text-xs text-slate-400 mb-1">Duration</p>
                    <div class="flex items-center gap-2">
                        <Clock class="w-4 h-4 text-cyan-400/60" />
                        <p class="font-semibold text-cyan-100">{formatDuration(selectedCapture.totalDurationMs)}</p>
                    </div>
                </div>
                <div class="bg-slate-800/30 rounded-lg p-3">
                    <p class="text-xs text-slate-400 mb-1">Final Stage</p>
                    <p class="font-semibold text-cyan-100">{getStageInfo(selectedCapture.finalStage).label}</p>
                </div>
            </div>

            {#if selectedCapture.steps && selectedCapture.steps.length > 0}
                {@const successCount = selectedCapture.steps.filter(s => s.success).length}
                {@const failedCount = selectedCapture.steps.filter(s => !s.success).length}
                {@const repairedCount = selectedCapture.steps.filter(s => s.repairMethodUsed).length}
                {@const warningCount = selectedCapture.steps.filter(s => (s.warningCount && s.warningCount > 0) || (s.validationWarnings && s.validationWarnings.length > 0)).length}
                <div class="mb-6 p-3 bg-slate-800/30 rounded-lg">
                    <div class="flex items-center justify-between text-sm mb-2">
                        <span class="text-cyan-300/70">Step Summary</span>
                        <span class="text-cyan-300/50">{selectedCapture.steps.length} total steps</span>
                    </div>
                    <div class="flex gap-4 text-xs">
                        <span class="flex items-center gap-1.5 text-green-400">
                            <CheckCircle class="w-3.5 h-3.5" />
                            {successCount} passed
                        </span>
                        {#if failedCount > 0}
                            <span class="flex items-center gap-1.5 text-red-400">
                                <XCircle class="w-3.5 h-3.5" />
                                {failedCount} failed
                            </span>
                        {/if}
                        {#if repairedCount > 0}
                            <span class="flex items-center gap-1.5 text-yellow-400">
                                <Zap class="w-3.5 h-3.5" />
                                {repairedCount} repaired
                            </span>
                        {/if}
                        {#if warningCount > 0}
                            <span class="flex items-center gap-1.5 text-orange-400">
                                <AlertCircle class="w-3.5 h-3.5" />
                                {warningCount} with warnings
                            </span>
                        {/if}
                    </div>
                    <div class="mt-2 flex h-2 rounded-full overflow-hidden bg-slate-700/50">
                        {#if successCount > 0}
                            <div class="bg-green-500 h-full" style="width: {(successCount / selectedCapture.steps.length) * 100}%"></div>
                        {/if}
                        {#if repairedCount > 0}
                            <div class="bg-yellow-500 h-full" style="width: {(repairedCount / selectedCapture.steps.length) * 100}%"></div>
                        {/if}
                        {#if failedCount > 0}
                            <div class="bg-red-500 h-full" style="width: {(failedCount / selectedCapture.steps.length) * 100}%"></div>
                        {/if}
                    </div>
                </div>
            {/if}

            {#if selectedCapture.steps?.some(s => s.repairMethodUsed)}
                {@const repairSteps = selectedCapture.steps.filter(s => s.repairMethodUsed)}
                <div class="mb-6 p-3 bg-yellow-500/10 border border-yellow-500/30 rounded-lg">
                    <div class="flex items-center gap-2 mb-2">
                        <Zap class="w-4 h-4 text-yellow-400" />
                        <span class="text-sm font-medium text-yellow-300">Repair Methods Used ({repairSteps.length})</span>
                    </div>
                    <div class="flex flex-wrap gap-2">
                        {#each repairSteps as step}
                            <button type="button"
                                class="px-2 py-1 text-xs bg-yellow-500/20 text-yellow-200 rounded font-mono hover:bg-yellow-500/30 transition-colors cursor-pointer"
                                onclick={() => toggleStep(step.id)}
                            >
                                {step.repairMethodUsed}
                                <span class="text-yellow-400/60 ml-1">@ {getStageInfo(step.stageName).label}</span>
                            </button>
                        {/each}
                    </div>
                    {#if repairSteps.some(s => s.repairNotes && s.repairNotes.length > 0)}
                        <div class="mt-2 pt-2 border-t border-yellow-500/20">
                            <p class="text-xs text-yellow-300/70 mb-1">Repair Notes:</p>
                            <ul class="text-xs text-yellow-200/80 list-disc list-inside space-y-0.5">
                                {#each repairSteps.flatMap(s => s.repairNotes || []) as note}
                                    <li>{note}</li>
                                {/each}
                            </ul>
                        </div>
                    {/if}
                </div>
            {/if}

            {#if selectedCapture.overallError}
                <div class="mb-6 p-3 bg-red-500/10 border border-red-500/30 rounded-lg">
                    <div class="flex items-start gap-2">
                        <XCircle class="w-5 h-5 text-red-400 flex-shrink-0 mt-0.5" />
                        <div>
                            <p class="text-sm font-medium text-red-300">Pipeline Error</p>
                            <p class="text-sm text-red-300/80 mt-1">{selectedCapture.overallError}</p>
                        </div>
                    </div>
                </div>
            {/if}

            <div class="flex items-center justify-between mb-3">
                <h4 class="text-sm font-medium text-cyan-300/70">Pipeline Stages</h4>
                <span class="text-xs text-cyan-300/40">Click to expand/collapse</span>
            </div>
            <div class="space-y-2">
                {#each (selectedCapture.steps ?? []) as step, i (step.id)}
                    <PipelineStepCard
                        {step}
                        index={i}
                        isExpanded={expandedStepId === step.id}
                        onToggle={toggleStep}
                    />
                {:else}
                    <div class="text-center py-8 text-cyan-300/40">
                        <AlertCircle class="w-12 h-12 mx-auto mb-3 opacity-30" />
                        <p>No pipeline steps recorded for this capture</p>
                    </div>
                {/each}
            </div>

            {#if selectedCapture.extractedData && Object.keys(selectedCapture.extractedData).length > 0}
                <div class="mt-6 pt-4 border-t border-cyan-400/10">
                    <h4 class="text-sm font-medium text-cyan-300/70 mb-3 flex items-center gap-2">
                        <Database class="w-4 h-4" />
                        Final Extracted Data
                    </h4>
                    <div class="relative">
                        <pre class="p-3 text-xs overflow-x-auto max-h-96 bg-slate-900 text-green-400 rounded-lg border border-cyan-400/10 font-mono">{JSON.stringify(selectedCapture.extractedData, null, 2)}</pre>
                        <div class="absolute top-2 right-2">
                            <span class="text-xs text-cyan-300/40 bg-slate-900/80 px-1.5 py-0.5 rounded">
                                {Object.keys(selectedCapture.extractedData).length} fields
                            </span>
                        </div>
                    </div>
                </div>
            {/if}
        </div>
    {:else if selectedCaptureId}
        <div class="flex-1 flex items-center justify-center">
            <div class="text-center">
                <AlertCircle class="w-12 h-12 mx-auto mb-4 text-red-400" />
                <p class="text-red-300 mb-4">Failed to load capture details</p>
                <button type="button"
                    class="px-4 py-2 bg-cyan-600 text-white rounded-lg hover:bg-cyan-700 text-sm"
                    onclick={() => onRetry(selectedCaptureId!)}
                >
                    Retry
                </button>
            </div>
        </div>
    {:else}
        <div class="flex-1 flex items-center justify-center text-cyan-300/40">
            <div class="text-center">
                <Layers class="w-16 h-16 mx-auto mb-4 opacity-30" />
                <p>Select a capture to view pipeline details</p>
            </div>
        </div>
    {/if}
</div>
