<script lang="ts">
    import Button from '$lib/components/ui/Button.svelte';
    import { Trash2 } from '@lucide/svelte';

    let {
        count,
        bulkOperationInProgress,
        onCancel,
        onConfirm
    }: {
        count: number;
        bulkOperationInProgress: boolean;
        onCancel: () => void;
        onConfirm: () => void;
    } = $props();
</script>

<div
    class="fixed inset-0 z-50 flex items-center justify-center bg-black/50"
    onclick={onCancel}
    onkeydown={(e) => {
        if (e.key === 'Escape') onCancel();
    }}
    role="dialog"
    aria-modal="true"
    aria-label="Bulk delete confirmation"
    tabindex="-1"
>
    <div
        class="bg-white dark:bg-neutral-900 rounded-xl p-6 max-w-sm w-full mx-4 shadow-2xl"
        onclick={(e) => e.stopPropagation()}
        role="presentation"
    >
        <div class="text-center">
            <div class="mx-auto w-16 h-16 bg-red-100 dark:bg-red-900/30 rounded-full flex items-center justify-center mb-4">
                <Trash2 class="w-8 h-8 text-red-500" />
            </div>
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-2">
                Delete {count} alerts?
            </h3>
            <p class="text-neutral-600 dark:text-neutral-400 mb-6">
                This action cannot be undone.
            </p>
            <div class="flex justify-center gap-3">
                <Button onclick={onCancel} variant="outline" disabled={bulkOperationInProgress}>
                    Cancel
                </Button>
                <Button
                    onclick={onConfirm}
                    variant="primary"
                    class="bg-red-500 hover:bg-red-600"
                    loading={bulkOperationInProgress}
                    loadingText="Deleting..."
                >
                    Delete {count} Alerts
                </Button>
            </div>
        </div>
    </div>
</div>
