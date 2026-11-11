<script lang="ts">
	import {
		Heart, Search, RefreshCw, AlertCircle, X, Sailboat, Anchor
	} from '@lucide/svelte';
	import * as Button from '$lib/components/ui/button';
	import { scale } from 'svelte/transition';
	import type { FavoriteBoatDto } from '$lib/types/boat';
	import type { WatchScrapeStatus } from '$lib/services/apiService';
	import FavoritesControlsBar from './FavoritesControlsBar.svelte';
	import FavoriteBoatCard from './FavoriteBoatCard.svelte';

	let {
		loading,
		error,
		favoriteBoats,
		displayedBoats,
		viewMode = $bindable(),
		searchQuery = $bindable(),
		filterType = $bindable(),
		sortBy,
		sortDirection,
		selectAll,
		selectedIds,
		totalCount,
		favoriteAlerts,
		alertLoadingIds,
		scrapeStatuses = new Map(),
		rescrapingIds = new Set(),
		formatPrice,
		formatDate,
		getStaggerDelay,
		onToggleSort,
		onToggleSelectAll,
		onToggleSelection,
		onViewDetails,
		onAddToComparison,
		onToggleAlert,
		onRemove,
		onRefresh,
		onForceRescrape
	}: {
		loading: boolean;
		error: string | null;
		favoriteBoats: FavoriteBoatDto[];
		displayedBoats: FavoriteBoatDto[];
		viewMode: 'grid' | 'list';
		searchQuery: string;
		filterType: 'all' | 'priceDropped' | 'recent';
		sortBy: 'dateAdded' | 'price' | 'name' | 'location';
		sortDirection: 'asc' | 'desc';
		selectAll: boolean;
		selectedIds: Set<number>;
		totalCount: number;
		favoriteAlerts: Map<number, number>;
		alertLoadingIds: Set<number>;
		scrapeStatuses?: Map<number, WatchScrapeStatus>;
		rescrapingIds?: Set<number>;
		formatPrice: (price: number | undefined) => string;
		formatDate: (date: string) => string;
		getStaggerDelay: (index: number) => number;
		onToggleSort: (field: 'dateAdded' | 'price' | 'name' | 'location') => void;
		onToggleSelectAll: () => void;
		onToggleSelection: (id: number) => void;
		onViewDetails: (boat: FavoriteBoatDto) => void;
		onAddToComparison: (boat: FavoriteBoatDto) => void;
		onToggleAlert: (favoriteId: number, boatId: number) => void;
		onRemove: (boat: FavoriteBoatDto) => void;
		onRefresh: () => void;
		onForceRescrape?: (boatId: number) => void;
	} = $props();
</script>

<!-- Controls Bar -->
{#if loading}
	<!-- Controls Bar Skeleton -->
	<div class="bg-card dark:bg-neutral-800 rounded-2xl p-4 mb-6 shadow-depth-2 border border-border dark:border-neutral-700">
		<div class="flex flex-col lg:flex-row lg:items-center gap-4">
			<div class="relative flex-1 max-w-md h-10 bg-neutral-200 dark:bg-neutral-700 rounded-lg animate-pulse"></div>
			<div class="h-10 w-32 bg-neutral-200 dark:bg-neutral-700 rounded-lg animate-pulse"></div>
			<div class="flex items-center gap-2">
				<div class="h-8 w-16 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse"></div>
				<div class="h-8 w-16 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse"></div>
				<div class="h-8 w-16 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse"></div>
				<div class="h-8 w-20 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse"></div>
			</div>
			<div class="h-10 w-20 bg-neutral-200 dark:bg-neutral-700 rounded-lg animate-pulse ml-auto"></div>
		</div>
	</div>
{:else if favoriteBoats.length > 0}
	<FavoritesControlsBar
		bind:searchQuery
		bind:filterType
		bind:viewMode
		{sortBy}
		{sortDirection}
		{selectAll}
		{selectedIds}
		displayedCount={displayedBoats.length}
		{totalCount}
		{onToggleSort}
		{onToggleSelectAll}
	/>
{/if}

<!-- Loading State -->
{#if loading}
	<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 3xl:grid-cols-5 4xl:grid-cols-6 gap-6 min-h-[400px]">
	{#each Array(8) as _}
		<div class="bg-card dark:bg-neutral-800 rounded-2xl overflow-hidden shadow-depth-1 border border-border dark:border-neutral-700">
			<div class="aspect-[4/3] bg-neutral-200 dark:bg-neutral-700 animate-pulse"></div>
			<div class="p-4 space-y-3">
				<div class="h-5 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse w-3/4"></div>
				<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse w-1/2"></div>
				<div class="h-6 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse w-1/3"></div>
			</div>
		</div>
	{/each}
</div>
<!-- Error State -->
{:else if error}
	<div
		class="flex flex-col items-center justify-center py-16 text-center"
		in:scale={{ duration: 400 }}
	>
		<div class="w-20 h-20 bg-red-100 dark:bg-red-900/30 rounded-full flex items-center justify-center mb-6">
			<AlertCircle class="w-10 h-10 text-red-500" />
		</div>
		<h3 class="text-2xl font-bold text-neutral-700 dark:text-neutral-300 mb-2">Unable to Load Favorites</h3>
		<p class="text-neutral-500 dark:text-neutral-500 mb-6 max-w-md">{error}</p>
		<Button.Root onclick={onRefresh} variant="default">
			<RefreshCw class="w-4 h-4 mr-2" />
			Try Again
		</Button.Root>
	</div>
<!-- Favorites Grid -->
{:else if displayedBoats.length > 0}
	<div class="{viewMode === 'grid' ? 'grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 3xl:grid-cols-5 4xl:grid-cols-6 gap-6' : 'space-y-4'} min-h-[400px]">
		{#each displayedBoats as boat, i (boat.id ?? `boat-${i}`)}
			<FavoriteBoatCard
				{boat}
				index={i}
				isSelected={selectedIds.has(boat.id)}
				hasAlert={favoriteAlerts.has(boat.id)}
				isAlertLoading={alertLoadingIds.has(boat.id)}
				scrapeStatus={scrapeStatuses.get(boat.boatId) ?? null}
				isRescraping={rescrapingIds.has(boat.boatId)}
				{formatPrice}
				{formatDate}
				{getStaggerDelay}
				{onToggleSelection}
				onViewDetails={onViewDetails}
				onAddToComparison={onAddToComparison}
				onToggleAlert={onToggleAlert}
				onRemove={onRemove}
				{onForceRescrape}
			/>
		{/each}
	</div>

	<!-- Results Count -->
	{#if searchQuery || filterType !== 'all'}
		<div class="mt-6 text-center text-neutral-500 dark:text-neutral-400">
			Found {displayedBoats.length} {displayedBoats.length === 1 ? 'favorite' : 'favorites'} matching your criteria
		</div>
	{/if}
<!-- Empty State -->
{:else if favoriteBoats.length === 0}
	<div
		data-testid="favorites-empty-state"
		class="flex flex-col items-center justify-center py-20 text-center"
		in:scale={{ duration: 400, delay: 200 }}
	>
		<div class="relative mb-8">
			<div class="w-32 h-32 bg-rose-100 dark:bg-rose-900/30 rounded-full flex items-center justify-center">
				<Heart class="w-16 h-16 text-rose-300 dark:text-rose-700 animate-pulse" />
			</div>
			<div class="absolute -bottom-2 -right-2 w-12 h-12 bg-card dark:bg-neutral-800 rounded-full flex items-center justify-center shadow-lg border-4 border-rose-100 dark:border-rose-900">
				<Sailboat class="w-6 h-6 text-rose-400" />
			</div>
		</div>

		<h3 class="text-2xl font-bold text-neutral-700 dark:text-neutral-300 mb-2">No favorite boats yet</h3>
		<p class="text-neutral-500 dark:text-neutral-500 mb-8 max-w-md">
			Start exploring boats and save your favorites by clicking the heart icon on any boat you're interested in.
		</p>

		<div class="flex flex-wrap justify-center gap-4">
			<Button.Root data-testid="browse-boats-link" href="/app/boat-listings" variant="default" size="lg" class="bg-rose-500 hover:bg-rose-600">
				<Search class="w-5 h-5 mr-2" />
				Browse Boat Listings
			</Button.Root>
			<Button.Root href="/app/boats" variant="outline" size="lg">
				<Anchor class="w-5 h-5 mr-2" />
				Explore Boat Models
			</Button.Root>
		</div>
	</div>
<!-- No Results from Search/Filter -->
{:else}
	<div
		class="flex flex-col items-center justify-center py-16 text-center"
		in:scale={{ duration: 400 }}
	>
		<div class="w-20 h-20 bg-amber-100 dark:bg-amber-900/30 rounded-full flex items-center justify-center mb-6">
			<Search class="w-10 h-10 text-amber-500" />
		</div>
		<h3 class="text-xl font-bold text-neutral-700 dark:text-neutral-300 mb-2">No matches found</h3>
		<p class="text-neutral-500 dark:text-neutral-500 mb-6">
			Try adjusting your search or filter criteria
		</p>
		<Button.Root onclick={() => { searchQuery = ''; filterType = 'all'; }} variant="outline">
			<X class="w-4 h-4 mr-2" />
			Clear Filters
		</Button.Root>
	</div>
	{/if}
