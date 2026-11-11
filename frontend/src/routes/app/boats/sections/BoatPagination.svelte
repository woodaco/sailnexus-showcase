<script lang="ts">
	import * as Button from '$lib/components/ui/button';

	type Props = {
		currentPage: number;
		totalPages: number;
		pageSize: number;
		showingCount: number;
		displayCount: number;
		onPageChange: (page: number) => void;
	};

	let { currentPage, totalPages, pageSize, showingCount, displayCount, onPageChange }: Props = $props();
</script>

{#if totalPages > 1}
	<nav data-testid="pagination" class="mt-8 flex justify-center" aria-label="Pagination">
		<div class="flex items-center space-x-2">
			<Button.Root variant="outline" onclick={() => onPageChange(currentPage - 1)} disabled={currentPage <= 1}>
				Previous
			</Button.Root>

			{#each Array(Math.min(7, totalPages)) as _, i}
				{@const pageNum = Math.max(1, Math.min(totalPages - 6, currentPage - 3)) + i}
				{#if pageNum <= totalPages}
					<Button.Root
						variant={currentPage === pageNum ? undefined : 'outline'}
						onclick={() => onPageChange(pageNum)}
						class="w-10"
					>
						{pageNum}
					</Button.Root>
				{/if}
			{/each}

			<Button.Root
				variant="outline"
				onclick={() => onPageChange(currentPage + 1)}
				disabled={currentPage >= totalPages}
			>
				Next
			</Button.Root>
		</div>
	</nav>

	<div class="text-center text-sm text-muted-foreground mt-4">
		Showing {(currentPage - 1) * pageSize + 1} to {showingCount} of {displayCount} listings
	</div>
{/if}
