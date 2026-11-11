<script lang="ts">
    import Button from '$lib/components/ui/Button.svelte';
    import { ToggleLeft, ToggleRight, Trash2 } from '@lucide/svelte';
    import { fly } from 'svelte/transition';

    let {
        selectedCount,
        bulkOperationInProgress,
        onClearSelection,
        onEnableAll,
        onDisableAll,
        onDeleteSelected
    }: {
        selectedCount: number;
        bulkOperationInProgress: boolean;
        onClearSelection: () => void;
        onEnableAll: () => void;
        onDisableAll: () => void;
        onDeleteSelected: () => void;
    } = $props();
</script>

<div
    class="bg-ocean-50 dark:bg-ocean-950 border border-ocean-200 dark:border-ocean-800 rounded-lg p-4 mb-6 flex flex-wrap items-center justify-between gap-4"
    in:fly={{ y: -10, duration: 300 }}
>
    <div class="flex items-center gap-3">
        <span class="text-ocean-700 dark:text-ocean-300 font-medium">
            {selectedCount} alert{selectedCount > 1 ? 's' : ''} selected
        </span>
        <Button
            onclick={onClearSelection}
            variant="ghost"
            size="sm"
            class="text-ocean-600 dark:text-ocean-400 hover:text-ocean-800 dark:hover:text-ocean-300"
        >
            Clear selection
        </Button>
    </div>
    <div class="flex items-center gap-2">
        <Button
            onclick={onEnableAll}
            variant="outline"
            size="sm"
            icon={ToggleRight}
            disabled={bulkOperationInProgress}
            class="border-green-300 text-green-600 hover:bg-green-50"
            data-testid="bulk-enable"
        >
            Enable All
        </Button>
        <Button
            onclick={onDisableAll}
            variant="outline"
            size="sm"
            icon={ToggleLeft}
            disabled={bulkOperationInProgress}
            class="border-yellow-300 text-yellow-600 hover:bg-yellow-50"
            data-testid="bulk-disable"
        >
            Disable All
        </Button>
        <Button
            onclick={onDeleteSelected}
            variant="outline"
            size="sm"
            icon={Trash2}
            disabled={bulkOperationInProgress}
            class="border-red-300 text-red-600 hover:bg-red-50"
            data-testid="bulk-delete"
        >
            Delete Selected
        </Button>
    </div>
</div>
