<script lang="ts">
	import Button from '$lib/components/ui/Button.svelte';
	import Select from '$lib/components/ui/Select.svelte';
	import { Sparkles } from '@lucide/svelte';
	import type { HybridSearchResponse } from '$lib/services/apiService';

	interface Props {
		searchResult: { totalCount: number; currentPage: number; totalPages: number } | null;
		aiSearchActive: boolean;
		hybridSearchResult: HybridSearchResponse | null;
		sortKey: string;
		sortOptions: { value: string; label: string }[];
		sortDirection: 'asc' | 'desc';
		onSortChange: (value: string) => void;
		onSortDirectionToggle: () => void;
	}

	let {
		searchResult,
		aiSearchActive,
		hybridSearchResult,
		sortKey = $bindable(),
		sortOptions,
		sortDirection,
		onSortChange,
		onSortDirectionToggle,
	}: Props = $props();
</script>

<div class="bg-white/80 dark:bg-slate-800/80 backdrop-blur-md rounded-2xl border border-ocean-200/50 dark:border-ocean-700/50 p-6 mb-6 shadow-lg">
	<div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
		<div>
			<h2 class="text-2xl font-bold bg-gradient-to-r from-ocean-600 to-aqua-600 bg-clip-text text-transparent" data-testid="results-count" aria-live="polite" aria-atomic="true">
				{#if searchResult}
					{searchResult.totalCount.toLocaleString()} Listings Found
				{:else}
					Search Results
				{/if}
			</h2>
			<div class="flex items-center gap-2 mt-1">
				{#if searchResult}
					<p class="text-muted-foreground">
						Showing page {searchResult.currentPage} of {searchResult.totalPages}
					</p>
				{/if}
				{#if aiSearchActive && hybridSearchResult}
					<span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full bg-purple-100 dark:bg-purple-900/40 text-purple-700 dark:text-purple-300 text-xs font-medium" data-testid="hybrid-search-info">
						<Sparkles class="w-3 h-3" />
						AI: {hybridSearchResult.semanticResultCount} semantic + {hybridSearchResult.sqlResultCount} text results
						({hybridSearchResult.searchTimeMs || hybridSearchResult.processingTimeMs}ms)
					</span>
				{/if}
			</div>
		</div>

		<div class="flex items-center gap-3">
			<span class="text-sm text-muted-foreground whitespace-nowrap">Sort by:</span>
			<Select
				bind:value={sortKey}
				onchange={(value) => onSortChange(String(value || 'updated-desc'))}
				options={sortOptions}
				size="sm"
				data-testid="sort-dropdown"
			/>
			<Button
				onclick={onSortDirectionToggle}
				variant="outline"
				size="icon"
				class="rounded-xl hover:bg-ocean-50 dark:hover:bg-ocean-900/30 active:scale-[0.97] transition-transform duration-150"
				data-testid="sort-direction"
			>
				{sortDirection === 'asc' ? '↑' : '↓'}
			</Button>
		</div>
	</div>
</div>
