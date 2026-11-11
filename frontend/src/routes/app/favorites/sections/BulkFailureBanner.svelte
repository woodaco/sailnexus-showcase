<script lang="ts">
	import { AlertTriangle } from '@lucide/svelte';

	type FailedItem = { boatId: number };

	type Props = {
		failed: FailedItem[];
		isBulkStatusUpdating: boolean;
		bulkRunning: boolean;
		onRetry: () => void;
		onDismiss: () => void;
	};

	let { failed, isBulkStatusUpdating, bulkRunning, onRetry, onDismiss }: Props = $props();
</script>

<div
	class="mb-4 p-3 rounded-xl border border-rose-300/70 dark:border-rose-700/50 bg-rose-50/70 dark:bg-rose-950/30 flex items-center gap-3 flex-wrap"
	role="alert"
>
	<AlertTriangle class="w-4 h-4 text-rose-600 dark:text-rose-300" aria-hidden="true" />
	<span class="text-sm font-semibold text-rose-800 dark:text-rose-200">
		{failed.length} item{failed.length === 1 ? '' : 's'} failed
	</span>
	<span class="text-xs text-rose-700/80 dark:text-rose-300/80">
		Bulk status update couldn't reach
		{#each failed.slice(0, 3) as f, idx (f.boatId)}
			#{f.boatId}{idx < Math.min(2, failed.length - 1) ? ', ' : ''}
		{/each}
		{#if failed.length > 3}
			and {failed.length - 3} more
		{/if}.
	</span>
	<button
		type="button"
		disabled={isBulkStatusUpdating || bulkRunning}
		onclick={onRetry}
		class="ml-auto px-3 py-1 rounded-lg text-xs font-semibold bg-rose-600 text-white hover:bg-rose-700 disabled:opacity-50"
	>
		Retry failed
	</button>
	<button
		type="button"
		onclick={onDismiss}
		class="px-3 py-1 rounded-lg text-xs font-semibold border border-rose-300 dark:border-rose-700 text-rose-800 dark:text-rose-200 hover:bg-rose-100 dark:hover:bg-rose-900/40"
	>
		Dismiss
	</button>
</div>
