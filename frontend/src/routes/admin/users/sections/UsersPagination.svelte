<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { ChevronLeft, ChevronRight } from '@lucide/svelte';

	type Props = {
		currentPage: number;
		pageSize: number;
		totalPages: number;
		totalItems: number;
		pageSizeOptions: number[];
		onPageChange: (page: number) => void;
		onPageSizeChange: (size: number) => void;
	};

	let {
		currentPage,
		pageSize,
		totalPages,
		totalItems,
		pageSizeOptions,
		onPageChange,
		onPageSizeChange
	}: Props = $props();
</script>

<div class="mt-4 flex flex-col sm:flex-row items-center justify-between gap-3" data-testid="user-pagination">
	<div class="text-sm text-gray-600 dark:text-gray-400" data-testid="pagination-summary">
		{#if totalItems === 0}
			No users match the current filters
		{:else}
			Showing
			<span class="font-medium">{(currentPage - 1) * pageSize + 1}</span>
			–
			<span class="font-medium">{Math.min(currentPage * pageSize, totalItems)}</span>
			of
			<span class="font-medium">{totalItems}</span> users
		{/if}
	</div>

	<div class="flex items-center gap-3">
		<div class="flex items-center gap-2">
			<label for="page-size" class="text-sm text-gray-600 dark:text-gray-400">Per page</label>
			<select
				id="page-size"
				class="h-8 border border-gray-300 dark:border-gray-600 rounded-md bg-white dark:bg-gray-800 px-2 text-sm"
				value={pageSize}
				onchange={(e) => onPageSizeChange(parseInt((e.currentTarget as HTMLSelectElement).value, 10))}
				data-testid="page-size-select"
			>
				{#each pageSizeOptions as opt}
					<option value={opt}>{opt}</option>
				{/each}
			</select>
		</div>

		<div class="flex items-center gap-1">
			<Button
				variant="outline"
				size="sm"
				disabled={currentPage <= 1}
				onclick={() => onPageChange(Math.max(1, currentPage - 1))}
				data-testid="pagination-prev"
			>
				<ChevronLeft class="h-4 w-4" />
			</Button>
			<span class="text-sm px-2" data-testid="pagination-current">
				Page <span class="font-medium" data-testid="pagination-current-number">{currentPage}</span> of {totalPages}
			</span>
			<Button
				variant="outline"
				size="sm"
				disabled={currentPage >= totalPages}
				onclick={() => onPageChange(Math.min(totalPages, currentPage + 1))}
				data-testid="pagination-next"
			>
				<ChevronRight class="h-4 w-4" />
			</Button>
		</div>
	</div>
</div>
