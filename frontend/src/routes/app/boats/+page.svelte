<script lang="ts">
	import { pageEntrance } from '$lib/actions/pageEntrance';
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { page } from '$app/stores';
	import { fade, fly } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import { X } from '@lucide/svelte';
	import SaveSearchModal from '$lib/components/common/SaveSearchModal.svelte';
	import SavedSearchesSidebar from '$lib/components/common/SavedSearchesSidebar.svelte';
	import { goto } from '$app/navigation';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { getBoatSpecificationFilterOptions } from '$lib/services/filterOptionsService';

	// UI Components
	import * as Card from '$lib/components/ui/card';
	import * as Dialog from '$lib/components/ui/dialog';
	import * as Tooltip from '$lib/components/ui/tooltip';
	import * as Button from '$lib/components/ui/button';

	// Custom Components
	import FilterPanel from '$lib/components/common/FilterPanel.svelte';
	import BoatDetails from '$lib/components/BoatDetails.svelte';
	import ListingsDrawer from '$lib/components/boats/ListingsDrawer.svelte';
	import ComparisonMatrix from '$lib/components/boats/ComparisonMatrix.svelte';

	// Page sections
	import HeroHeader from './sections/HeroHeader.svelte';
	import SearchControls from './sections/SearchControls.svelte';
	import ResultsHeader from './sections/ResultsHeader.svelte';
	import LoadingSkeleton from './sections/LoadingSkeleton.svelte';
	import EmptyState from './sections/EmptyState.svelte';
	import BoatGrid from './sections/BoatGrid.svelte';
	import BoatPagination from './sections/BoatPagination.svelte';

	// Types and Stores
	import type { Boat, BoatListing, BoatFilters, BoatModelSearchCriteria, BoatSearchRequest } from '$lib/types/boat';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';

	// Reactive state using Svelte 5 runes - for boat models/specifications
	// `boats` holds the current server page — already filtered, sorted, and
	// paginated by the backend. The UI renders it directly; there is no
	// client-side re-filter/re-sort over a single page.
	let boats = $state<Boat[]>([]);
	let loading = $state(true);
	let error = $state<string | null>(null);
	let searchQuery = $state('');
	let currentPage = $state(1);
	let pageSize = $state(24);
	let totalBoats = $state(0);
	let totalPages = $state(0);
	
	// View and UI state
	let viewMode = $state<'grid' | 'list'>('grid');
	let showFilters = $state(false);
	let showComparison = $state(false);
	let showSaveSearchModal = $state(false);
	let selectedBoats = $state<Set<number>>(new Set());
	let selectedBoat = $state<Boat | null>(null);
	let showBoatDetails = $state(false);
	
	// Sorting state - different default for boat models
	let sortBy = $state('name');
	
	// Advanced filters for boat models/specifications
	let filters = $state<BoatFilters>({
		search: '',
		make: [],
		model: '',
		lengthRange: [20, 200],
		yearRange: [1970, 2024],
		hullType: [],
		rigType: [],
		designer: [],
		builder: [],
		category: [],
		comfort: [1, 10],
		blueWater: false,
		sortBy: 'name'
	});
	
	let filterOptions = $state<{
		makes: string[];
		categories: string[];
		hullTypes: string[];
		rigTypes: string[];
		designers: string[];
		builders: string[];
	}>({
		makes: [],
		categories: [],
		hullTypes: [],
		rigTypes: [],
		designers: [],
		builders: []
	});
	
	// Listings drawer state
	let showListingsModal = $state(false);
	let listingsModalBoat = $state<Boat | null>(null);

	// Performance optimizations
	let searchTimeout: NodeJS.Timeout;
	let lastSearchQuery = '';

	// URL persistence state
	let isUpdatingUrl = false;
	let urlUpdateTimeout: NodeJS.Timeout;
	let hasReadUrlParams = false;
	
	// Computed values using $derived - for boat models
	let hasActiveFilters: boolean = $derived(!!(
		(filters.make && filters.make.length > 0) ||
		filters.model ||
		(filters.yearRange && filters.yearRange[0] > 1960) ||
		(filters.yearRange && filters.yearRange[1] < new Date().getFullYear()) ||
		(filters.lengthRange && filters.lengthRange[0] > 20) ||
		(filters.lengthRange && filters.lengthRange[1] < 80) ||
		(filters.hullType && filters.hullType.length > 0) ||
		(filters.rigType && filters.rigType.length > 0) ||
		(filters.designer && filters.designer.length > 0) ||
		(filters.builder && filters.builder.length > 0) ||
		(filters.category && filters.category.length > 0) ||
		(filters.comfort && filters.comfort[0] > 1) ||
		(filters.comfort && filters.comfort[1] < 10) ||
		filters.blueWater
	));
	
	// The server returns exactly the current page already filtered + sorted,
	// so the display list is just whatever the last loadBoats() fetched.
	let displayBoats = $derived(boats);

	let showingCount = $derived(Math.min(currentPage * pageSize, totalBoats));
	
	onMount(async () => {
		await Promise.all([
			loadBoats(),
			loadFilterOptions(),
			boatStore.loadFavoriteBoatModels()
		]);
	});
	
	// Search with debouncing — a query change is a new server search from
	// page 1, not a client-side re-filter of the current page.
	$effect(() => {
		if (searchQuery !== lastSearchQuery) {
			lastSearchQuery = searchQuery;
			clearTimeout(searchTimeout);
			searchTimeout = setTimeout(() => {
				currentPage = 1;
				loadBoats();
			}, 300);
		}
	});

	// Mirror filterStore changes (from FilterPanel) into the local `filters`
	// snapshot that drives hasActiveFilters + the chip/URL UI. The actual
	// server re-query is driven by FilterPanel's onFilterChange -> applyFilters,
	// so this effect only keeps the local mirror in sync (no fetch here, to
	// avoid double-loading on a single panel change).
	let previousStoreJson = '';
	$effect(() => {
		const storeState = filterStore.state;
		const storeJson = JSON.stringify({
			make: storeState.make, model: storeState.model,
			lengthRange: storeState.lengthRange, yearRange: storeState.yearRange,
			hullType: storeState.hullType, rigType: storeState.rigType,
			designer: storeState.designer, builder: storeState.builder,
			category: storeState.category, blueWater: storeState.blueWater
		});
		if (storeJson !== previousStoreJson) {
			previousStoreJson = storeJson;
			syncLocalFiltersFromStore();
		}
	});

	async function loadBoats() {
		loading = true;
		error = null;

		try {
			// Build a real BoatSearchRequest from the canonical filter state so
			// the SERVER filters/sorts/paginates. filterStore.toSpecsSearchRequest
			// maps make->makes, lengthRange->minLength/maxLength,
			// yearRange->minYear/maxYear, category->categories, hullType->hullTypes,
			// rigType->rigTypes, designer->designers, builder->builders, etc.
			// We override page/pageSize and the text-search + sort from the page's
			// own controls (search box + sort dropdown).
			const request: BoatSearchRequest = {
				...filterStore.toSpecsSearchRequest,
				page: currentPage,
				pageSize: pageSize,
				sortBy
			};
			if (searchQuery.trim()) {
				request.query = searchQuery.trim();
			} else {
				delete request.query;
			}

			const result = await boatStore.searchBoatModels(request);

			if (result && result.boats) {
				boats = result.boats || [];
				totalBoats = result.totalCount || 0;
				totalPages = result.totalPages || Math.ceil(totalBoats / pageSize);
			} else {
				boats = [];
				totalBoats = 0;
				totalPages = 0;
				error = 'Failed to load boats';
			}
		} catch (err: unknown) {
			error = err instanceof Error ? err.message : 'Failed to load boats';
			logger.error('Error loading boats', err instanceof Error ? err : new Error(String(err)));
		} finally {
			loading = false;
		}
	}
	
	async function loadFilterOptions() {
		try {
			// Use the boats filter options endpoint for boat models/specifications
			const data = await getBoatSpecificationFilterOptions();
			filterOptions = {
				makes: data.makes ?? [],
				categories: data.categories ?? [],
				hullTypes: data.hullTypes ?? [],
				rigTypes: data.rigTypes ?? [],
				designers: data.designers ?? [],
				builders: data.builders ?? []
			};
		} catch (err) {
			logger.error('Error loading filter options', err instanceof Error ? err : new Error(String(err)));
			// Fallback to empty arrays
			filterOptions = {
				makes: [],
				categories: [],
				hullTypes: [],
				rigTypes: [],
				designers: [],
				builders: []
			};
		}
	}
	
	// Filter changes (FilterPanel onFilterChange) re-query the server from
	// page 1. The actual filter values live in filterStore and are mapped to
	// a BoatSearchRequest inside loadBoats() — no client-side row filtering.
	function applyFilters() {
		currentPage = 1;
		loadBoats();
	}

	function clearFilters() {
		filterStore.resetFilters();
		searchQuery = '';
		currentPage = 1;
		loadBoats();
	}
	
	function toggleBoatSelection(boatId: number) {
		// Create a new Set to ensure Svelte 5 reactivity triggers
		const newSet = new Set(selectedBoats);

		if (newSet.has(boatId)) {
			newSet.delete(boatId);
		} else {
			// Limit to 4 boats for comparison
			if (newSet.size >= 4) {
				// Remove the oldest selection
				const firstId = newSet.values().next().value;
				if (firstId !== undefined) {
					newSet.delete(firstId);
				}
			}
			newSet.add(boatId);
		}

		selectedBoats = newSet; // Assign new Set to trigger reactivity
	}
	
	function openBoatDetails(boat: Boat) {
		selectedBoat = boat;
		showBoatDetails = true;
	}
	
	// Handler to open listings drawer for a boat model
	function openListingsForBoat(boat: Boat) {
		listingsModalBoat = boat;
		showListingsModal = true;
	}

	// Sort is a server concern: changing it re-queries from page 1 so the
	// ordering spans the whole result set, not just the visible 24 rows.
	function handleSortChange(value: string) {
		if (value === sortBy) return;
		sortBy = value;
		currentPage = 1;
		loadBoats();
	}

	function goToPage(page: number) {
		currentPage = page;
		loadBoats();
		window.scrollTo({ top: 0, behavior: 'smooth' });
	}

	function handleSavedSearchSuccess(savedSearch: { name: string }) {
		notifications.add({
			type: 'success',
			title: 'Search Saved',
			message: `Your search "${savedSearch.name}" has been saved. View it in your dashboard.`,
			duration: 10000,
			action: {
				label: 'Go to Dashboard',
				handler: () => goto('/app/dashboard')
			}
		});
	}

	type SavedSearchFilters = BoatModelSearchCriteria & {
		searchTerm?: string;
		bluewaterOnly?: boolean;
		designer?: string;
		builder?: string;
	};

	function handleApplySavedSearch(savedFilters: SavedSearchFilters) {
		// Reset everything first
		searchQuery = '';
		filters = {
			make: [],
			model: '',
			lengthRange: [20, 200],
			yearRange: [1970, new Date().getFullYear()],
			hullType: [],
			hullMaterial: [],
			rigType: [],
			keelType: [],
			designer: [],
			builder: [],
			blueWater: false,
			comfort: [0, 100]
		};

		// Apply search term (query or searchTerm)
		if (savedFilters.query) {
			searchQuery = savedFilters.query;
		} else if (savedFilters.searchTerm) {
			searchQuery = savedFilters.searchTerm;
		}

		if (savedFilters.makes && savedFilters.makes.length > 0) {
			filters.make = savedFilters.makes;
		}

		if (savedFilters.minLength !== undefined || savedFilters.maxLength !== undefined) {
			filters.lengthRange = [
				savedFilters.minLength ?? 20,
				savedFilters.maxLength ?? 200
			];
		}

		if (savedFilters.minYear !== undefined || savedFilters.maxYear !== undefined) {
			filters.yearRange = [
				savedFilters.minYear ?? 1970,
				savedFilters.maxYear ?? new Date().getFullYear()
			];
		}

		if (savedFilters.hullTypes && savedFilters.hullTypes.length > 0) {
			filters.hullType = savedFilters.hullTypes;
		}

		if (savedFilters.rigTypes && savedFilters.rigTypes.length > 0) {
			filters.rigType = savedFilters.rigTypes;
		}

		if (savedFilters.keelTypes && savedFilters.keelTypes.length > 0) {
			filters.keelType = savedFilters.keelTypes;
		}

		if (savedFilters.designer) {
			filters.designer = [savedFilters.designer];
		}

		if (savedFilters.builder) {
			filters.builder = [savedFilters.builder];
		}

		if (savedFilters.blueWaterCapable || savedFilters.bluewaterOnly) {
			filters.blueWater = true;
		}

		// Push the saved filters into the canonical filterStore first so the
		// next loadBoats() builds its BoatSearchRequest from them, then re-query
		// the server from page 1.
		syncStoreFromLocal();
		currentPage = 1;
		loadBoats();

		notifications.add({
			type: 'info',
			title: 'Search Applied',
			message: 'Saved search filters have been applied.'
		});
	}

	// URL persistence functions
	function readUrlParams() {
		const params = $page.url.searchParams;

		// Initialize filterStore from URL (handles standard keys like make, model, q, etc.)
		filterStore.initFromUrl($page.url, 'specifications');

		if (params.get('makes') && !filterStore.state.make.length) {
			const makes = params.get('makes')?.split(',').filter(Boolean) || [];
			if (makes.length > 0) filterStore.setFilter('make', makes);
		}
		if ((params.get('minLength') || params.get('maxLength')) && !filterStore.state.lengthRange.some((v, i) => v !== [20, 80][i])) {
			const minLen = Number.parseInt(params.get('minLength') || '20', 10);
			const maxLen = Number.parseInt(params.get('maxLength') || '80', 10);
			filterStore.setFilter('lengthRange', [isNaN(minLen) ? 20 : minLen, isNaN(maxLen) ? 80 : maxLen]);
		}
		if ((params.get('minYear') || params.get('maxYear')) && !filterStore.state.yearRange.some((v, i) => v !== [1960, new Date().getFullYear()][i])) {
			const minYear = Number.parseInt(params.get('minYear') || '1960', 10);
			const maxYear = Number.parseInt(params.get('maxYear') || String(new Date().getFullYear()), 10);
			filterStore.setFilter('yearRange', [isNaN(minYear) ? 1960 : minYear, isNaN(maxYear) ? new Date().getFullYear() : maxYear]);
		}
		if (params.get('hullTypes') && !filterStore.state.hullType.length) {
			const hullTypes = params.get('hullTypes')?.split(',').filter(Boolean) || [];
			if (hullTypes.length > 0) filterStore.setFilter('hullType', hullTypes);
		}
		if (params.get('rigTypes') && !filterStore.state.rigType.length) {
			const rigTypes = params.get('rigTypes')?.split(',').filter(Boolean) || [];
			if (rigTypes.length > 0) filterStore.setFilter('rigType', rigTypes);
		}
		if (params.get('designers') && !filterStore.state.designer.length) {
			const designers = params.get('designers')?.split(',').filter(Boolean) || [];
			if (designers.length > 0) filterStore.setFilter('designer', designers);
		}
		if (params.get('blueWater') === 'true' && !filterStore.state.blueWater) {
			filterStore.setFilter('blueWater', true);
		}

		if (filterStore.state.search) {
			searchQuery = filterStore.state.search;
		}

		// Sync sort from filterStore
		if (filterStore.state.sortBy && filterStore.state.sortBy !== 'name') {
			sortBy = filterStore.state.sortBy;
		} else if (params.get('sort')) {
			sortBy = params.get('sort') || 'name';
		}

		// Sync local filters from filterStore for hasActiveFilters and UI
		syncLocalFiltersFromStore();

		hasReadUrlParams = true;
	}

	function syncLocalFiltersFromStore() {
		const state = filterStore.state;
		filters.make = [...state.make];
		filters.model = state.model;
		filters.lengthRange = [...state.lengthRange];
		filters.yearRange = [...state.yearRange];
		filters.hullType = [...state.hullType];
		filters.rigType = [...state.rigType];
		filters.designer = [...state.designer];
		filters.builder = [...state.builder];
		filters.category = [...state.category];
		filters.blueWater = state.blueWater;
	}

	function updateUrlParams() {
		if (isUpdatingUrl || !hasReadUrlParams) return;
		isUpdatingUrl = true;

		clearTimeout(urlUpdateTimeout);
		urlUpdateTimeout = setTimeout(() => {
			// Sync local filters and search to filterStore before URL update
			syncStoreFromLocal();

			// Use filterStore's standardized URL serialization
			filterStore.syncToUrl();

			isUpdatingUrl = false;
		}, 300);
	}

	function syncStoreFromLocal() {
		const updates: Record<string, unknown> = {};
		if (searchQuery !== filterStore.state.search) updates.search = searchQuery;
		if (JSON.stringify(filters.make) !== JSON.stringify(filterStore.state.make)) updates.make = filters.make ?? [];
		if ((filters.model ?? '') !== filterStore.state.model) updates.model = filters.model ?? '';
		if (filters.lengthRange && JSON.stringify(filters.lengthRange) !== JSON.stringify(filterStore.state.lengthRange)) updates.lengthRange = [filters.lengthRange[0], filters.lengthRange[1]] as [number, number];
		if (filters.yearRange && JSON.stringify(filters.yearRange) !== JSON.stringify(filterStore.state.yearRange)) updates.yearRange = [filters.yearRange[0], filters.yearRange[1]] as [number, number];
		if (JSON.stringify(filters.hullType) !== JSON.stringify(filterStore.state.hullType)) updates.hullType = filters.hullType ?? [];
		if (JSON.stringify(filters.rigType) !== JSON.stringify(filterStore.state.rigType)) updates.rigType = filters.rigType ?? [];
		if (JSON.stringify(filters.designer) !== JSON.stringify(filterStore.state.designer)) updates.designer = filters.designer ?? [];
		if (JSON.stringify(filters.builder) !== JSON.stringify(filterStore.state.builder)) updates.builder = filters.builder ?? [];
		if (JSON.stringify(filters.category) !== JSON.stringify(filterStore.state.category)) updates.category = filters.category ?? [];
		if ((filters.blueWater ?? false) !== filterStore.state.blueWater) updates.blueWater = filters.blueWater ?? false;

		if (Object.keys(updates).length > 0) {
			filterStore.setFilters(updates);
		}
	}

	// Effect to read URL params on mount
	$effect(() => {
		if (!hasReadUrlParams) {
			readUrlParams();
		}
	});

	// Effect to update URL when filters change (debounced)
	$effect(() => {
		// Dependencies: searchQuery, filters, sortBy
		const _ = searchQuery;
		const __ = JSON.stringify(filters);
		const ___ = sortBy;

		if (hasReadUrlParams) {
			updateUrlParams();
		}
	});
</script>

<svelte:head>
	<title>Boat Models — SailNexus</title>
	<meta name="description" content="Browse the boat model catalog and compare specifications. Each model shows canonical specs, performance ratios, and links to active listings." />
</svelte:head>

<Tooltip.Provider>
<div class="w-full min-h-screen bg-gradient-to-br from-slate-50 via-blue-50 to-cyan-50 dark:from-slate-900 dark:via-slate-800 dark:to-ocean-900" use:pageEntrance>
	<HeroHeader
		{totalBoats}
		selectedBoatsCount={selectedBoats.size}
		{hasActiveFilters}
		{filters}
		{searchQuery}
		onToggleComparison={() => (showComparison = !showComparison)}
		onToggleFilters={() => (showFilters = !showFilters)}
		onShowSaveSearch={() => (showSaveSearchModal = true)}
		onSubmitModel={() => goto('/app/submit-model')}
	/>
	
	<!-- Main Content Area -->
	<div class="container-wide py-8 lg:py-12 -mt-8 relative z-10">
		<div class="flex gap-6 lg:gap-8">
			<!-- Desktop Sidebar - Always visible on large screens -->
			<div class="hidden lg:block w-[340px] flex-shrink-0 space-y-4">
				<!-- Saved Searches -->
				<div class="bg-white/80 dark:bg-slate-800/80 backdrop-blur-md rounded-2xl border border-ocean-200/50 dark:border-ocean-700/50 shadow-lg overflow-hidden">
					<SavedSearchesSidebar
						searchType="boats"
						onApplySearch={handleApplySavedSearch}
					/>
				</div>

				<!-- Filter Panel (always visible on desktop) -->
				<div class="sticky top-24 max-h-[calc(100vh-120px)] overflow-y-auto scrollbar-thin scrollbar-thumb-border scrollbar-track-transparent">
					<FilterPanel
						mode="specifications"
						open={true}
						onFilterChange={applyFilters}
					/>
				</div>
			</div>

			<!-- Mobile Sidebar Filters -->
			{#if showFilters}
				<div
					class="lg:hidden fixed inset-0 z-50 bg-black/50"
					transition:fade={{ duration: 200 }}
				>
					<div
						class="absolute left-0 top-0 h-full w-[340px] bg-background shadow-xl overflow-y-auto"
						transition:fly={{ x: -300, duration: 300, easing: cubicOut }}
					>
						<div class="p-4 space-y-4">
							<div class="flex items-center justify-between">
								<h3 class="font-semibold">Filters</h3>
								<button type="button" onclick={() => showFilters = false} class="p-2 hover:bg-accent rounded-lg" aria-label="Close filters">
									<X class="w-5 h-5" />
								</button>
							</div>
							<SavedSearchesSidebar
								searchType="boats"
								onApplySearch={(filters) => { handleApplySavedSearch(filters); showFilters = false; }}
							/>
							<FilterPanel
								mode="specifications"
								open={showFilters}
								onFilterChange={applyFilters}
								onclose={() => showFilters = false}
							/>
						</div>
					</div>
				</div>
			{/if}

			<!-- Main Content -->
			<div class="flex-1 min-w-0 lg:pl-0 {showFilters ? 'lg:pl-6' : ''}">
				<SearchControls bind:searchQuery bind:viewMode />

				<ResultsHeader
					{loading}
					count={displayBoats.length}
					{hasActiveFilters}
					{searchQuery}
					{sortBy}
					onClearFilters={clearFilters}
					onSortChange={handleSortChange}
				/>

				{#if loading}
					<LoadingSkeleton />
				{:else if error}
					<Card.Root class="p-8 text-center">
						<div class="text-destructive mb-4">Error loading boats</div>
						<p class="text-muted-foreground mb-4">{error}</p>
						<Button.Root onclick={loadBoats}>Try Again</Button.Root>
					</Card.Root>
				{:else if displayBoats.length === 0}
					<EmptyState
						{hasActiveFilters}
						{searchQuery}
						onClearFilters={clearFilters}
						onShowFilters={() => (showFilters = true)}
					/>
				{:else}
					<BoatGrid
						boats={displayBoats}
						{viewMode}
						{selectedBoats}
						favoriteBoatModels={boatStore.favoriteBoatModels}
						onView={openBoatDetails}
						onCompare={toggleBoatSelection}
						onFindListings={openListingsForBoat}
						onFavorite={(id) => boatStore.toggleBoatModelFavorite(id)}
					/>

					<BoatPagination
						{currentPage}
						{totalPages}
						{pageSize}
						{showingCount}
						displayCount={displayBoats.length}
						onPageChange={goToPage}
					/>
				{/if}
			</div>
		</div>
	</div>
</div>
</Tooltip.Provider>

<!-- Listings Drawer -->
<ListingsDrawer
	bind:open={showListingsModal}
	boat={listingsModalBoat}
	onClose={() => showListingsModal = false}
/>

<!-- Boat Details Modal -->
{#if showBoatDetails && selectedBoat}
	<BoatDetails 
		boat={selectedBoat}
		showAsModal={true}
		onClose={() => showBoatDetails = false}
		onCompare={(boat) => toggleBoatSelection(boat.id)}
		isSelected={selectedBoats.has(selectedBoat.id)}
	/>
{/if}

<!-- Comparison Matrix Modal -->
{#if showComparison && selectedBoats.size > 0}
	<Dialog.Root open={showComparison} onOpenChange={(open) => showComparison = open}>
		<Dialog.Content class="max-w-7xl max-h-[90vh] overflow-y-auto">
			<ComparisonMatrix
				boats={boats.filter(boat => selectedBoats.has(boat.id)).map(boat => ({
					...boat,
					price: 0,
					imageCount: 0,
					dealScore: 0,
					hasPriceReduction: false,
					priceReductionAmount: null,
					daysOnMarket: 0,
					location: '',
					imageUrls: [],
					createdAt: new Date().toISOString(),
					updatedAt: new Date().toISOString()
				} as BoatListing))}
				onRemove={(boatId) => toggleBoatSelection(boatId)}
				onClose={() => showComparison = false}
				onViewDetails={(boat) => openBoatDetails(boat as unknown as Boat)}
			/>
		</Dialog.Content>
	</Dialog.Root>
{/if}

<!-- Save Search Modal - reads filterStore directly (single source of truth) -->
<SaveSearchModal
	bind:open={showSaveSearchModal}
	mode="models"
	onsave={handleSavedSearchSuccess}
/>

<style>
	:global(.stagger-animation) {
		opacity: 0;
		animation: slideInUp 0.6s ease-out forwards;
	}
	
	:global(.stagger-animation:nth-child(1)) { animation-delay: 0ms; }
	:global(.stagger-animation:nth-child(2)) { animation-delay: 50ms; }
	:global(.stagger-animation:nth-child(3)) { animation-delay: 100ms; }
	:global(.stagger-animation:nth-child(4)) { animation-delay: 150ms; }
	
	@keyframes slideInUp {
		from {
			opacity: 0;
			transform: translateY(20px);
		}
		to {
			opacity: 1;
			transform: translateY(0);
		}
	}
	
	@keyframes shimmer {
		0% {
			transform: translateX(-100%);
		}
		100% {
			transform: translateX(100%);
		}
	}
	
	/* Enhanced glass-morphism and visual effects */
	:global(.glass-card) {
		background: rgba(255, 255, 255, 0.1);
		backdrop-filter: blur(20px);
		border: 1px solid rgba(255, 255, 255, 0.2);
		box-shadow: 0 8px 32px rgba(0, 0, 0, 0.1);
	}
	
	:global(.dark .glass-card) {
		background: rgba(0, 0, 0, 0.2);
		border: 1px solid rgba(255, 255, 255, 0.1);
		box-shadow: 0 8px 32px rgba(0, 0, 0, 0.3);
	}
	
	:global(.ocean-glow) {
		box-shadow: 0 0 20px rgba(59, 130, 246, 0.3), 0 0 40px rgba(59, 130, 246, 0.1);
	}
	
	:global(.dark .ocean-glow) {
		box-shadow: 0 0 20px rgba(96, 165, 250, 0.4), 0 0 40px rgba(96, 165, 250, 0.2);
	}
	
	:global(.maritime-glow) {
		box-shadow: 0 0 20px rgba(16, 185, 129, 0.3), 0 0 40px rgba(16, 185, 129, 0.1);
	}
	
	:global(.coral-glow) {
		box-shadow: 0 0 20px rgba(251, 146, 60, 0.3), 0 0 40px rgba(251, 146, 60, 0.1);
	}
	
	/* Smooth scroll behavior */
	:global(html) {
		scroll-behavior: smooth;
	}
	
	/* Enhanced focus styles */
	:global(*:focus-visible) {
		outline: 2px solid hsl(var(--ring));
		outline-offset: 2px;
		border-radius: 0.5rem;
	}
	
	/* Custom scrollbar styling */
	:global(::-webkit-scrollbar) {
		width: 8px;
		height: 8px;
	}
	
	:global(::-webkit-scrollbar-track) {
		background: transparent;
	}
	
	:global(::-webkit-scrollbar-thumb) {
		background: linear-gradient(to bottom, hsl(var(--primary)), hsl(var(--primary) / 0.7));
		border-radius: 9999px;
		border: 2px solid transparent;
		background-clip: padding-box;
	}
	
	:global(::-webkit-scrollbar-thumb:hover) {
		background: linear-gradient(to bottom, hsl(var(--primary) / 0.9), hsl(var(--primary) / 0.8));
	}
	
	/* Enhanced typography */
	:global(.text-gradient) {
		background: linear-gradient(135deg, hsl(var(--primary)), hsl(var(--primary) / 0.8));
		-webkit-background-clip: text;
		background-clip: text;
		-webkit-text-fill-color: transparent;
		font-weight: 700;
	}
	
	:global(.text-shimmer) {
		background: linear-gradient(110deg, hsl(var(--primary)) 45%, transparent 55%, hsl(var(--primary)) 65%);
		background-size: 200% 100%;
		-webkit-background-clip: text;
		background-clip: text;
		-webkit-text-fill-color: transparent;
		animation: shimmer-text 2s ease-in-out infinite;
	}
	
	@keyframes shimmer-text {
		0% { background-position: -200% 0; }
		100% { background-position: 200% 0; }
	}
	
	/* Loading animations */
	:global(.animate-float) {
		animation: float 3s ease-in-out infinite;
	}
	
	@keyframes float {
		0%, 100% { transform: translateY(0px); }
		50% { transform: translateY(-10px); }
	}
	
	/* Improved button hover effects */
	:global(.btn-glow:hover) {
		transform: translateY(-2px);
		box-shadow: 0 8px 25px rgba(59, 130, 246, 0.3);
	}
	
	/* Card hover animations */
	:global(.card-hover) {
		transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
	}
	
	:global(.card-hover:hover) {
		transform: translateY(-4px) scale(1.02);
		box-shadow: 0 20px 40px rgba(0, 0, 0, 0.1);
	}
	
	:global(.dark .card-hover:hover) {
		box-shadow: 0 20px 40px rgba(0, 0, 0, 0.3);
	}
</style>