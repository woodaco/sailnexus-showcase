<script lang="ts">
	/**
	 * MobileFilterSheet - Mobile-friendly Filter Drawer
	 *
	 * A drawer-based filter UI for mobile devices that uses the same
	 * extracted filter section components as FilterPanel.
	 */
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

	import * as Drawer from '$lib/components/ui/drawer';
	import * as Button from '$lib/components/ui/button';
	import * as Accordion from '$lib/components/ui/accordion';
	import Badge from '$lib/components/ui/badge/badge.svelte';

	type FilterMode = 'listings' | 'specifications';

	interface Props {
		open?: boolean;
		mode?: FilterMode;
		resultCount?: number;
		onApply?: () => void;
	}

	let { open = $bindable(false), mode = 'listings', resultCount, onApply }: Props = $props();

	// Set mode in filterStore when it changes
	$effect(() => {
		if (filterStore.state.mode !== mode) {
			filterStore.setFilter('mode', mode);
		}
	});

	// Track which accordion sections are expanded
	let expandedSections = $state<string[]>(['basic']);

	function handleFilterChange() {
		// Auto-trigger search on filter change for mobile
		onApply?.();
	}

	function handleReset() {
		filterStore.resetFilters();
		onApply?.();
	}

	function handleApply() {
		onApply?.();
		open = false;
	}

	let activeFilterCount = $derived(filterStore.filterCount);
</script>

<Drawer.Root bind:open direction="bottom">
	<Drawer.Portal>
		<Drawer.Overlay class="fixed inset-0 bg-black/50 z-50" />
		<Drawer.Content
			class="fixed bottom-0 left-0 right-0 z-50 flex max-h-[85vh] flex-col rounded-t-2xl bg-background"
		>
			<!-- Drag Handle -->
			<div class="mx-auto my-3 h-1.5 w-12 rounded-full bg-muted"></div>

			<!-- Sticky Header -->
			<Drawer.Header class="sticky top-0 bg-background z-10 border-b px-4 pb-3">
				<div class="flex items-center justify-between">
					<div class="flex items-center gap-3">
						<div class="p-2 bg-primary/10 rounded-xl">
							<Filter class="w-5 h-5 text-primary" />
						</div>
						<div>
							<Drawer.Title class="text-lg font-bold">Filters</Drawer.Title>
							{#if activeFilterCount > 0}
								<p class="text-xs text-muted-foreground">{activeFilterCount} filters active</p>
							{/if}
						</div>
					</div>
					<div class="flex items-center gap-2">
						{#if activeFilterCount > 0}
							<Button.Root
								variant="ghost"
								size="sm"
								onclick={handleReset}
								class="text-muted-foreground"
							>
								<RefreshCw class="w-4 h-4" />
							</Button.Root>
						{/if}
						<Drawer.Close>
							<Button.Root variant="ghost" size="icon" class="h-8 w-8">
								<X class="w-4 h-4" />
							</Button.Root>
						</Drawer.Close>
					</div>
				</div>

				<!-- Active Filter Chips (Compact) -->
				{#if activeFilterCount > 0}
					<div class="mt-3 -mx-1">
						<FilterChips {mode} compact={true} />
					</div>
				{/if}
			</Drawer.Header>

			<!-- Scrollable Content -->
			<div class="flex-1 overflow-y-auto px-4 pb-4">
				<!-- Filter Presets (Compact) -->
				<div class="py-3">
					<FilterPresets {mode} onFilterChange={handleFilterChange} compact={true} />
				</div>

				<!-- Filter Sections -->
				<Accordion.Root type="multiple" bind:value={expandedSections} class="space-y-2">
					<!-- Group 1: Search & Make -->
					<div class="space-y-1">
						<BasicSearchFilters {mode} compact={true} onFilterChange={handleFilterChange} />
					</div>

					<!-- Group 2: Price & Location (Listings only) -->
					{#if mode === 'listings'}
						<div class="pt-2 border-t border-border/30">
							<div class="space-y-1">
								<PriceFilters compact={true} onFilterChange={handleFilterChange} />
								<LocationFilters compact={true} onFilterChange={handleFilterChange} />
							</div>
						</div>
					{/if}

					<!-- Group 3: Specifications -->
					<div class="pt-2 border-t border-border/30">
						<div class="space-y-1">
							<SpecsFilters {mode} compact={true} onFilterChange={handleFilterChange} />
							<AdvancedSpecsFilters {mode} compact={true} onFilterChange={handleFilterChange} />
							{#if mode === 'specifications'}
								<PerformanceFilters compact={true} onFilterChange={handleFilterChange} />
							{/if}
						</div>
					</div>

					<!-- Group 4: Ratings & Features -->
					<div class="pt-2 border-t border-border/30">
						<div class="space-y-1">
							<RatingsFilters {mode} compact={true} onFilterChange={handleFilterChange} />
							<BlueWaterFilters {mode} compact={true} onFilterChange={handleFilterChange} />
							<TechnicalFilters {mode} compact={true} onFilterChange={handleFilterChange} />
						</div>
					</div>

					<!-- Group 5: Details -->
					<div class="pt-2 border-t border-border/30">
						<div class="space-y-1">
							<AccommodationsFilters {mode} compact={true} onFilterChange={handleFilterChange} />
							{#if mode === 'listings'}
								<EngineFilters compact={true} onFilterChange={handleFilterChange} />
							{/if}
							<CapacitiesFilters {mode} compact={true} onFilterChange={handleFilterChange} />
							{#if mode === 'listings'}
								<SellerFilters compact={true} onFilterChange={handleFilterChange} />
							{/if}
						</div>
					</div>
				</Accordion.Root>
			</div>

			<!-- Sticky Footer -->
			<Drawer.Footer class="sticky bottom-0 bg-background border-t px-4 py-4 safe-area-bottom">
				<Button.Root
					class="w-full h-12 bg-gradient-to-r from-primary to-primary/90 hover:from-primary/90 hover:to-primary shadow-lg text-base font-semibold"
					onclick={handleApply}
				>
					{#if resultCount !== undefined}
						Show {resultCount.toLocaleString()} Results
					{:else}
						Apply Filters
					{/if}
					{#if activeFilterCount > 0}
						<Badge variant="secondary" class="ml-2 bg-white/20 text-white border-white/30">
							{activeFilterCount}
						</Badge>
					{/if}
				</Button.Root>
			</Drawer.Footer>
		</Drawer.Content>
	</Drawer.Portal>
</Drawer.Root>

<style>
	/* Safe area for iOS bottom bar */
	:global(.safe-area-bottom) {
		padding-bottom: max(env(safe-area-inset-bottom), 1rem);
	}
</style>
