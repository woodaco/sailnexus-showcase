<script lang="ts">
	import * as Button from '$lib/components/ui/button';
	import * as Select from '$lib/components/ui/select';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Filter, RefreshCw, X } from '@lucide/svelte';

	type Props = {
		loading: boolean;
		count: number;
		hasActiveFilters: boolean;
		searchQuery: string;
		sortBy: string;
		onClearFilters: () => void;
		onSortChange: (value: string) => void;
	};

	let { loading, count, hasActiveFilters, searchQuery, sortBy, onClearFilters, onSortChange }: Props = $props();
</script>

<div class="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4 mb-6">
	<div class="flex items-center gap-4">
		<div class="flex items-center gap-3">
			{#if loading}
				<span class="flex items-center gap-2 text-muted-foreground">
					<RefreshCw class="w-5 h-5 animate-spin" />
					<span class="text-lg font-semibold">Loading boat models...</span>
				</span>
			{:else}
				<h2
					class="text-lg lg:text-xl font-bold text-foreground"
					data-testid="results-count"
					aria-live="polite"
					aria-atomic="true"
				>
					<span
						class="bg-gradient-to-r from-ocean-600 to-aqua-600 dark:from-ocean-400 dark:to-aqua-400 bg-clip-text text-transparent"
					>
						{count.toLocaleString()}
					</span>
					<span class="text-muted-foreground font-medium ml-2">boat models found</span>
				</h2>
				{#if hasActiveFilters || searchQuery}
					<Badge variant="secondary" class="bg-primary/10 text-primary border-primary/20 font-semibold">
						<Filter class="w-3 h-3 mr-1" />
						Filtered
					</Badge>
				{/if}
			{/if}
		</div>

		{#if hasActiveFilters}
			<Button.Root variant="ghost" size="sm" onclick={onClearFilters}>
				<X class="w-3.5 h-3.5 mr-1.5" />
				Clear filters
			</Button.Root>
		{/if}
	</div>

	<Select.Root type="single" value={sortBy} onValueChange={onSortChange}>
		<Select.Trigger class="w-48" data-testid="sort-dropdown">
			<Select.Value placeholder="Sort by..." />
		</Select.Trigger>
		<Select.Content>
			<Select.Item value="name">Name (A-Z)</Select.Item>
			<Select.Item value="newest">Recently Added</Select.Item>
			<Select.Item value="year">Newest Models</Select.Item>
			<Select.Item value="length">Length</Select.Item>
			<Select.Item value="comfort">Comfort Rating</Select.Item>
			<Select.Item value="designer">Designer</Select.Item>
			<Select.Item value="listings">Most Listings</Select.Item>
		</Select.Content>
	</Select.Root>
</div>
