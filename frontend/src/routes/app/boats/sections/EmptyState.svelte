<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import { Anchor, RefreshCw, SlidersHorizontal } from '@lucide/svelte';

	type Props = {
		hasActiveFilters: boolean;
		searchQuery: string;
		onClearFilters: () => void;
		onShowFilters: () => void;
	};

	let { hasActiveFilters, searchQuery, onClearFilters, onShowFilters }: Props = $props();
</script>

<div class="relative">
	<div
		class="absolute inset-0 bg-gradient-to-br from-ocean-50 via-aqua-50 to-coral-50 dark:from-ocean-950 dark:via-aqua-950 dark:to-coral-950 rounded-3xl opacity-50"
	></div>
	<div class="absolute inset-0 bg-wave-pattern opacity-10 rounded-3xl"></div>

	<Card.Root
		class="relative p-16 text-center bg-white/80 dark:bg-slate-800/80 backdrop-blur-md border-2 border-ocean-200 dark:border-ocean-800 shadow-2xl"
	>
		<div
			class="w-24 h-24 mx-auto mb-8 bg-gradient-to-br from-ocean-500 to-aqua-500 rounded-full flex items-center justify-center shadow-2xl"
		>
			<Anchor class="w-12 h-12 text-white" />
		</div>
		<h3
			class="text-3xl font-bold bg-gradient-to-r from-ocean-600 to-aqua-600 bg-clip-text text-transparent mb-4"
			data-testid="no-results"
		>
			No boats found
		</h3>
		<p class="text-lg text-muted-foreground mb-8 max-w-md mx-auto leading-relaxed">
			We couldn't find any boats matching your criteria. Try adjusting your search or filters to discover more boats.
		</p>
		{#if hasActiveFilters || searchQuery}
			<Button.Root
				onclick={onClearFilters}
				class="bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600 text-white px-8 py-4 text-lg font-semibold shadow-xl hover:shadow-2xl hover:scale-105 transition-all duration-300"
			>
				<RefreshCw class="w-5 h-5 mr-3" />
				Clear all filters
			</Button.Root>
		{:else}
			<Button.Root
				variant="outline"
				onclick={onShowFilters}
				class="border-2 border-ocean-300 dark:border-ocean-700 text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-950 px-8 py-4 text-lg font-semibold shadow-lg hover:shadow-xl hover:scale-105 transition-all duration-300"
			>
				<SlidersHorizontal class="w-5 h-5 mr-3" />
				Open Filters
			</Button.Root>
		{/if}
	</Card.Root>
</div>
