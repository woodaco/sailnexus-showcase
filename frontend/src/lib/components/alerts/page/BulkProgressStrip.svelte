<script lang="ts">
    import { fly } from 'svelte/transition';

    let {
        bulkProgress
    }: {
        bulkProgress: {
            kind: 'delete' | 'toggle' | null;
            total: number;
            completed: number;
            succeeded: number;
            failed: number;
        };
    } = $props();
</script>

<div
    class="bg-ocean-50 dark:bg-ocean-950 border border-ocean-200 dark:border-ocean-800 rounded-lg p-4 mb-4"
    in:fly={{ y: -10, duration: 200 }}
    role="status"
    aria-live="polite"
    data-testid="bulk-progress-strip"
>
    <div class="flex items-center justify-between gap-4 mb-2">
        <span class="text-ocean-700 dark:text-ocean-300 font-medium text-sm">
            {bulkProgress.kind === 'delete' ? 'Deleting' : 'Updating'}
            {bulkProgress.completed} of {bulkProgress.total}
        </span>
        {#if bulkProgress.failed > 0}
            <span class="text-xs text-red-600 dark:text-red-400">
                {bulkProgress.failed} failed
            </span>
        {/if}
    </div>
    <div class="w-full bg-ocean-100 dark:bg-ocean-900 rounded-full h-2 overflow-hidden">
        <div
            class="bg-ocean-500 dark:bg-ocean-400 h-full transition-all duration-200"
            style="width: {bulkProgress.total > 0
                ? (bulkProgress.completed / bulkProgress.total) * 100
                : 0}%"
        ></div>
    </div>
</div>
