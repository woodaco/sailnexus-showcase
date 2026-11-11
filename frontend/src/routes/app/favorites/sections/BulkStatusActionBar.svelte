<script lang="ts">
	import { InterestStatus, type InterestStatusValue } from '$lib/types/journey';

	type Props = {
		selectedCount: number;
		isBulkStatusUpdating: boolean;
		onBulkUpdate: (status: InterestStatusValue) => void;
	};

	let { selectedCount, isBulkStatusUpdating, onBulkUpdate }: Props = $props();
</script>

<div
	class="mb-4 p-3 rounded-xl border border-ocean-200/60 dark:border-ocean-800/40 bg-ocean-50/60 dark:bg-ocean-950/30 flex items-center gap-3 flex-wrap"
>
	<span class="text-sm font-semibold text-ocean-800 dark:text-ocean-200">
		{selectedCount} selected
	</span>
	<span class="text-xs text-neutral-500 dark:text-neutral-400 mr-2">· Bulk set status:</span>
	<button
		type="button"
		disabled={isBulkStatusUpdating}
		onclick={() => onBulkUpdate(InterestStatus.Watching)}
		class="px-3 py-1 rounded-lg text-xs font-semibold bg-sky-500 text-white hover:bg-sky-600 disabled:opacity-50"
	>
		Watching
	</button>
	<button
		type="button"
		disabled={isBulkStatusUpdating}
		onclick={() => onBulkUpdate(InterestStatus.Pursuing)}
		class="px-3 py-1 rounded-lg text-xs font-semibold bg-rose-500 text-white hover:bg-rose-600 disabled:opacity-50"
	>
		Pursuing
	</button>
	<button
		type="button"
		disabled={isBulkStatusUpdating}
		onclick={() => onBulkUpdate(InterestStatus.Passed)}
		class="px-3 py-1 rounded-lg text-xs font-semibold bg-neutral-500 text-white hover:bg-neutral-600 disabled:opacity-50"
	>
		Passed
	</button>
	<button
		type="button"
		disabled={isBulkStatusUpdating}
		onclick={() => onBulkUpdate(InterestStatus.Dream)}
		class="px-3 py-1 rounded-lg text-xs font-semibold bg-amber-500 text-white hover:bg-amber-600 disabled:opacity-50"
	>
		Dream
	</button>
	{#if isBulkStatusUpdating}
		<span class="text-xs text-neutral-500 dark:text-neutral-400">Updating…</span>
	{/if}
</div>
