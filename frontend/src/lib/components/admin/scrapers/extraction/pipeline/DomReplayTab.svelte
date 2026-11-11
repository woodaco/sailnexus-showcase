<script lang="ts">
    import { Eye, Loader2 } from '@lucide/svelte';
    import type { PipelineCaptureListItem } from '$lib/types/extractionPipeline';
    import { getQualityColorDark } from '$lib/utils/qualityColors';
    import { formatRelativeTime } from '$lib/utils/dateUtils';
    import { getDomainShort } from './pipelineUtils';

    let {
        captures,
        capturesLoading,
        onOpenReplay
    }: {
        captures: PipelineCaptureListItem[];
        capturesLoading: boolean;
        onOpenReplay: (id: number, sourceUrl?: string) => void;
    } = $props();

    const formatDate = (dateStr: string) => formatRelativeTime(dateStr);
</script>

<div class="p-6">
    <div class="text-center mb-6">
        <h3 class="text-lg font-semibold text-cyan-100 mb-2">DOM Replay Viewer</h3>
        <p class="text-cyan-300/60">Select a capture with DOM data to view the visual replay</p>
    </div>

    {#if capturesLoading && captures.length === 0}
        <div class="flex items-center justify-center h-64">
            <Loader2 class="w-8 h-8 animate-spin text-cyan-400" />
        </div>
    {:else}
        <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
            {#each captures.filter(c => c.hasVisualCapture) as capture (capture.id)}
                <button type="button"
                    class="cyber-card p-4 text-left hover:bg-cyan-400/5 transition-colors"
                    onclick={() => onOpenReplay(capture.id, capture.sourceUrl)}
                >
                    <div class="flex items-center justify-between mb-2">
                        <span class="text-cyan-100 font-medium">{getDomainShort(capture.domain)}</span>
                        <span class="text-xs px-2 py-0.5 rounded {getQualityColorDark(capture.qualityLevel)}">
                            {capture.qualityLevel}
                        </span>
                    </div>
                    <p class="text-xs text-slate-400 truncate mb-2">{capture.sourceUrl}</p>
                    <div class="flex items-center justify-between text-xs text-cyan-300/40">
                        <span>{formatDate(capture.capturedAt)}</span>
                        <span class="flex items-center gap-1 text-green-400">
                            <Eye class="w-3 h-3" /> View DOM
                        </span>
                    </div>
                </button>
            {:else}
                <div class="col-span-full p-12 text-center text-cyan-300/60">
                    <Eye class="w-16 h-16 mx-auto mb-4 opacity-30" />
                    <p>No captures with DOM replay data found</p>
                </div>
            {/each}
        </div>
    {/if}
</div>
