<script lang="ts">
	import Button from '$lib/components/ui/Button.svelte';

	interface Props {
		currentPage: number;
		totalPages: number;
		totalCount: number;
		pageSize: number;
		onGoToPage: (page: number) => void;
	}

	const { currentPage, totalPages, totalCount, pageSize, onGoToPage }: Props = $props();

	const startPage = $derived(Math.max(1, Math.min(totalPages - 6, currentPage - 3)));
</script>

<div class="mt-10 flex flex-col items-center gap-4">
	<nav class="flex items-center gap-2 bg-white/80 dark:bg-slate-800/80 backdrop-blur-md px-4 py-3 rounded-2xl border border-ocean-200/50 dark:border-ocean-700/50 shadow-lg" data-testid="pagination">
		<Button
			onclick={() => onGoToPage(currentPage - 1)}
			disabled={currentPage <= 1}
			variant="outline"
			class="rounded-xl hover:bg-ocean-50 dark:hover:bg-ocean-900/30 hover:scale-105 active:scale-95 transition-transform duration-200 disabled:opacity-50"
			data-testid="prev-page"
		>
			Previous
		</Button>

		{#each Array(Math.min(7, totalPages)) as _, i}
			{@const pageNum = startPage + i}
			{#if pageNum <= totalPages}
				<Button
					onclick={() => onGoToPage(pageNum)}
					variant={currentPage === pageNum ? 'primary' : 'outline'}
					class="w-10 h-10 rounded-xl hover:scale-105 active:scale-95 transition-transform duration-200 {currentPage === pageNum ? 'bg-gradient-to-r from-ocean-600 to-aqua-600 text-white shadow-lg' : 'hover:bg-ocean-50 dark:hover:bg-ocean-900/30'}"
				>
					{pageNum}
				</Button>
			{/if}
		{/each}

		<Button
			onclick={() => onGoToPage(currentPage + 1)}
			disabled={currentPage >= totalPages}
			variant="outline"
			class="rounded-xl hover:bg-ocean-50 dark:hover:bg-ocean-900/30 hover:scale-105 active:scale-95 transition-transform duration-200 disabled:opacity-50"
			data-testid="next-page"
		>
			Next
		</Button>
	</nav>

	<p class="text-sm text-muted-foreground">
		Showing {((currentPage - 1) * pageSize) + 1} to {Math.min(currentPage * pageSize, totalCount)} of {totalCount.toLocaleString()} listings
	</p>
</div>
