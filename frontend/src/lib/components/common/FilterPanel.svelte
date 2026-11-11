<script lang="ts">
	/**
	 * FilterPanel - Composed Filter Panel Component
	 *
	 * This component composes all the extracted filter section components
	 * and uses filterStore as the single source of truth.
	 */
	import { browser } from '$app/environment';
	import { Filter, RefreshCw, X } from '@lucide/svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import { FilterChips, FilterPresets } from '$lib/components/filters';
	import {
		BasicSearchFilters,
		PriceFilters,
		SpecsFilters,
		LocationFilters,
		RatingsFilters,
		EngineFilters,
		AccommodationsFilters,
		SellerFilters,
		AdvancedSpecsFilters,
		CapacitiesFilters,
		PerformanceFilters
	} from '$lib/components/filters/sections';
	import { BlueWaterFilters, TechnicalFilters } from '$lib/components/filters';

	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import * as Accordion from '$lib/components/ui/accordion';
	import Badge from '$lib/components/ui/badge/badge.svelte';

	type FilterMode = 'listings' | 'specifications';

	interface Props {
		open?: boolean;
		mode?: FilterMode;
		onclose?: () => void;
		onFilterChange?: () => void;
		compact?: boolean;
	}

	let {
		open = $bindable(true),
		mode = 'listings',
		onclose,
		onFilterChange,
		compact = false
	}: Props = $props();

	// Set mode in filterStore when it changes
	$effect(() => {
		if (filterStore.state.mode !== mode) {
			filterStore.setFilter('mode', mode);
		}
	});

	// Persist accordion state in localStorage
	const ACCORDION_KEY = 'filterAccordionState';
	let expandedSections = $state<string[]>(
		browser ? (() => {
			try {
				const saved = localStorage.getItem(ACCORDION_KEY);
				return saved ? JSON.parse(saved) : ['basic', 'specs'];
			} catch { return ['basic', 'specs']; }
		})() : ['basic', 'specs']
	);

	$effect(() => {
		if (browser) {
			localStorage.setItem(ACCORDION_KEY, JSON.stringify(expandedSections));
		}
	});

	function handleFilterChange() {
		onFilterChange?.();
	}

	function handleReset() {
		filterStore.resetFilters();
		onFilterChange?.();
	}

	let activeFilterCount = $derived(filterStore.filterCount);
</script>

<Card.Root
	class="w-full shadow-lg border border-border/50 bg-gradient-to-br from-card to-card/95"
	data-testid="filter-panel"
>
	<Card.Header class="border-b border-border/30 bg-gradient-to-r from-primary/5 to-transparent p-4">
		<div class="flex items-center justify-between">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-primary/10 rounded-xl">
					<Filter class="w-5 h-5 text-primary" />
				</div>
				<div>
					<Card.Title class="text-lg font-bold">
						{mode === 'listings' ? 'Listing Filters' : 'Boat Filters'}
					</Card.Title>
					<Card.Description class="text-xs text-muted-foreground">
						Refine your search
					</Card.Description>
				</div>
			</div>
			<div class="flex items-center gap-2">
				{#if activeFilterCount > 0}
					<Badge variant="secondary" class="text-xs bg-primary/10 text-primary border-primary/20">
						{activeFilterCount} active
					</Badge>
				{/if}
				{#if onclose}
					<button type="button"
						onclick={() => { onclose?.(); open = false; }}
						class="p-1.5 rounded-lg hover:bg-muted transition-colors text-muted-foreground hover:text-foreground"
						aria-label="Close filters"
					>
						<X class="w-5 h-5" />
					</button>
				{/if}
			</div>
		</div>

		<!-- Reset Button -->
		{#if activeFilterCount > 0}
			<Button.Root
				variant="ghost"
				size="sm"
				onclick={handleReset}
				class="mt-2 w-full text-muted-foreground hover:text-foreground active:scale-[0.97] transition-all duration-150"
				data-testid="reset-filters"
			>
				<RefreshCw class="w-4 h-4 mr-2" />
				Clear All Filters
			</Button.Root>
		{/if}
	</Card.Header>

	<Card.Content class="p-4 overflow-y-auto custom-scrollbar" style="max-height: calc(100vh - 12rem);">
		<!-- Active Filter Chips -->
		<div class="mb-3">
			<FilterChips {mode} {compact} />
		</div>

		<!-- Filter Presets -->
		{#if !compact}
			<div class="mb-4">
				<FilterPresets {mode} onFilterChange={handleFilterChange} />
			</div>
		{/if}

		<!-- Filter Sections -->
		<Accordion.Root type="multiple" bind:value={expandedSections} class="space-y-2">
			<!-- Group 1: Search & Identity -->
			<div class="space-y-1">
				<BasicSearchFilters {mode} {compact} onFilterChange={handleFilterChange} />
			</div>

			<!-- Group 2: Price & Market (Listings only) -->
			{#if mode === 'listings'}
				<div class="pt-2 border-t border-border/30">
					<div class="space-y-1">
						<PriceFilters {compact} onFilterChange={handleFilterChange} />
						<SellerFilters {compact} onFilterChange={handleFilterChange} />
					</div>
				</div>
			{/if}

			<!-- Group 3: Specifications (dimensions, construction, accommodations, capacities) -->
			<div class="pt-2 border-t border-border/30">
				<div class="space-y-1">
					<SpecsFilters {mode} {compact} onFilterChange={handleFilterChange} />
					<AdvancedSpecsFilters {mode} {compact} onFilterChange={handleFilterChange} />
					<AccommodationsFilters {mode} {compact} onFilterChange={handleFilterChange} />
					<CapacitiesFilters {mode} {compact} onFilterChange={handleFilterChange} />
				</div>
			</div>

			<!-- Group 4: Performance & Ratings -->
			<div class="pt-2 border-t border-border/30">
				<div class="space-y-1">
					<RatingsFilters {mode} {compact} onFilterChange={handleFilterChange} />
					<BlueWaterFilters {mode} {compact} onFilterChange={handleFilterChange} />
					{#if mode === 'specifications'}
						<PerformanceFilters {compact} onFilterChange={handleFilterChange} />
					{/if}
					<TechnicalFilters {mode} {compact} onFilterChange={handleFilterChange} />
				</div>
			</div>

			<!-- Group 5: Engine (Listings only) -->
			{#if mode === 'listings'}
				<div class="pt-2 border-t border-border/30">
					<div class="space-y-1">
						<EngineFilters {compact} onFilterChange={handleFilterChange} />
					</div>
				</div>
			{/if}

			<!-- Group 6: Location (Listings only) -->
			{#if mode === 'listings'}
				<div class="pt-2 border-t border-border/30">
					<div class="space-y-1">
						<LocationFilters {compact} onFilterChange={handleFilterChange} />
					</div>
				</div>
			{/if}
		</Accordion.Root>
	</Card.Content>
</Card.Root>

<style>
	:global(.custom-scrollbar) {
		scrollbar-width: thin;
		scrollbar-color: hsl(var(--primary) / 0.3) transparent;
	}

	:global(.custom-scrollbar)::-webkit-scrollbar {
		width: 6px;
	}

	:global(.custom-scrollbar)::-webkit-scrollbar-track {
		background: transparent;
	}

	:global(.custom-scrollbar)::-webkit-scrollbar-thumb {
		background-color: hsl(var(--primary) / 0.3);
		border-radius: 3px;
	}

	:global(.custom-scrollbar)::-webkit-scrollbar-thumb:hover {
		background-color: hsl(var(--primary) / 0.5);
	}
</style>
