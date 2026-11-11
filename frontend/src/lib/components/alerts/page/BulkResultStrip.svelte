<script lang="ts">
    import Button from '$lib/components/ui/Button.svelte';
    import { fly } from 'svelte/transition';

    let {
        result,
        canRetry,
        bulkOperationInProgress,
        onRetry,
        onDismiss
    }: {
        result: {
            kind: 'delete' | 'toggle';
            total: number;
            succeeded: number;
            failed: number;
        };
        canRetry: boolean;
        bulkOperationInProgress: boolean;
        onRetry: () => void;
        onDismiss: () => void;
    } = $props();
</script>

<div
    class="rounded-lg p-4 mb-4 flex items-center justify-between gap-4 border {result.failed === 0
        ? 'bg-green-50 dark:bg-green-950 border-green-200 dark:border-green-800'
        : 'bg-yellow-50 dark:bg-yellow-950 border-yellow-200 dark:border-yellow-800'}"
    in:fly={{ y: -10, duration: 200 }}
    role="status"
    aria-live="polite"
    data-testid="bulk-result-strip"
>
    <div class="text-sm">
        <span class="font-medium">
            {result.kind === 'delete' ? 'Delete' : 'Update'} complete:
        </span>
        <span class="text-green-700 dark:text-green-400 ml-2">
            {result.succeeded} succeeded
        </span>
        {#if result.failed > 0}
            <span class="text-red-700 dark:text-red-400 ml-2">
                {result.failed} failed
            </span>
        {/if}
        <span class="text-neutral-500 dark:text-neutral-400 ml-2">
            (of {result.total})
        </span>
    </div>
    <div class="flex items-center gap-2">
        {#if result.failed > 0 && canRetry}
            <Button
                onclick={onRetry}
                variant="outline"
                size="sm"
                disabled={bulkOperationInProgress}
                data-testid="bulk-retry-failed"
            >
                Retry failed
            </Button>
        {/if}
        <Button onclick={onDismiss} variant="ghost" size="sm">Dismiss</Button>
    </div>
</div>
