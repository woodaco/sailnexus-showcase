<script lang="ts">
	import {
		Heart,
		ArrowRight,
		DollarSign,
		Anchor
	} from '@lucide/svelte';
	import BoatCard from '$lib/components/common/BoatCard.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import DashboardFavoriteModelCard from './DashboardFavoriteModelCard.svelte';
	import type { BoatListing, FavoriteBoatDto, FavoriteBoatModelDto } from '$lib/types/boat';
	import { apiService } from '$lib/services/apiService';
	import type { LocationScoreDto } from '$lib/types/locationIntelligence';
	import { LocalStorageKeys } from '$lib/constants/localStorage';
	import { browser } from '$app/environment';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('DashboardFavoritesTab');

	let {
		favoriteBoats,
		favoriteBoatModels,
		getBoatId,
		onViewBoatListing,
		onFavoriteBoat,
		onCompareBoat,
		onDiscoverBoat,
		onViewBoatModel,
		onRemoveBoatModel,
		isFavorited,
		comparisonBoatIds
	}: {
		favoriteBoats: (BoatListing | FavoriteBoatDto)[];
		favoriteBoatModels: FavoriteBoatModelDto[];
		getBoatId: (boat: BoatListing | FavoriteBoatDto) => number;
		onViewBoatListing: (boat: BoatListing | FavoriteBoatDto) => void;
		onFavoriteBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onCompareBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onDiscoverBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onViewBoatModel: (model: FavoriteBoatModelDto) => void;
		onRemoveBoatModel: (model: FavoriteBoatModelDto) => void;
		isFavorited: (boat: BoatListing | FavoriteBoatDto) => boolean;
		comparisonBoatIds: Set<number>;
	} = $props();

	// Internal sub-tab — mirrors the tab pattern on /app/favorites so users see
	// the same "Listings vs Boat Models" split everywhere they manage favorites.
	// Defaults to listings; empty-states on each side guide users to the other.
	let subTab = $state<'listings' | 'models'>('listings');

	let listingsCount = $derived(favoriteBoats.length);
	let modelsCount = $derived(favoriteBoatModels.length);

	// Hoisted location-score batch — one `getLocationScores` call across all
	// favorited listings instead of one per row. Forwarded to each `BoatCard`
	// so its `MarketInsightsTooltip` skips the per-row fetch.
	let locationScoresByBoatId = $state<Record<number, LocationScoreDto>>({});
	let lastFetchedScoreKey = $state<string>('');

	$effect(() => {
		if (subTab !== 'listings') return;
		const ids = favoriteBoats
			.map((b) => getBoatId(b))
			.filter((id): id is number => typeof id === 'number');
		if (ids.length === 0) return;
		const key = ids.slice().sort((a, b) => a - b).join(',');
		if (key === lastFetchedScoreKey) return;
		const hasAuth = browser && !!localStorage.getItem(LocalStorageKeys.AuthToken);
		if (!hasAuth) return;
		lastFetchedScoreKey = key;
		apiService
			.getLocationScores(ids)
			.then((res) => {
				if (res.success && res.data) {
					locationScoresByBoatId = res.data;
				}
			})
			.catch((err) => {
				log.warn('Failed to fetch location scores for favorites', { error: err });
			});
	});
</script>

<!-- Favorites Tab Container -->
<div
	class="group relative bg-card dark:bg-neutral-900/50
		rounded-2xl border border-border/60 dark:border-neutral-700/50
		shadow-depth-1 hover:shadow-depth-2 transition-all duration-500 overflow-hidden"
>
	<!-- Top accent gradient bar -->
	<div
		class="absolute top-0 left-0 right-0 h-1
			bg-gradient-to-r from-ocean-400 via-aqua-400 to-ocean-400"
	></div>

	<!-- Header -->
	<div
		class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 px-6 py-5 border-b border-neutral-100 dark:border-neutral-800"
	>
		<div class="flex items-center gap-4 min-w-0">
			<h3 class="text-xl font-bold text-neutral-900 dark:text-white flex items-center gap-3 flex-shrink-0">
				<div
					class="w-8 h-8 rounded-lg bg-gradient-to-br from-ocean-100 to-ocean-200
					dark:from-ocean-900 dark:to-ocean-800 flex items-center justify-center"
				>
					<Heart class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
				</div>
				Your Favorites
			</h3>

			<!-- Sub-tab switcher — matches FavoritesHeader vocabulary -->
			<div class="dash-fav-subtabs">
				<button
					type="button"
					class="dash-fav-subtab dash-fav-subtab-listings {subTab === 'listings' ? 'dash-fav-subtab-active' : ''}"
					onclick={() => (subTab = 'listings')}
					data-testid="dashboard-favorites-subtab-listings"
				>
					<DollarSign class="w-3.5 h-3.5" />
					<span>Listings</span>
					<span class="dash-fav-subtab-count">{listingsCount}</span>
				</button>
				<button
					type="button"
					class="dash-fav-subtab dash-fav-subtab-models {subTab === 'models' ? 'dash-fav-subtab-active' : ''}"
					onclick={() => (subTab = 'models')}
					data-testid="dashboard-favorites-subtab-models"
				>
					<Anchor class="w-3.5 h-3.5" />
					<span>Boat Models</span>
					<span class="dash-fav-subtab-count">{modelsCount}</span>
				</button>
			</div>
		</div>

		<a
			href="/app/favorites"
			class="text-sm font-medium text-ocean-600 hover:text-ocean-700
				flex items-center gap-1 group/link flex-shrink-0"
		>
			View All
			<ArrowRight class="w-4 h-4 group-hover/link:translate-x-1 transition-transform" />
		</a>
	</div>

	<!-- Body -->
	<div class="p-6">
		{#if subTab === 'listings'}
			{#if favoriteBoats.length > 0}
				<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-6">
					{#each favoriteBoats as boat}
						<BoatCard
							boat={boat as import('$lib/types/boat').BoatListing}
							viewMode="grid"
							onDetail={() => onViewBoatListing(boat)}
							onFavorite={() => onFavoriteBoat(boat)}
							onCompare={() => onCompareBoat(boat)}
							onDiscover={() => onDiscoverBoat(boat)}
							isFavorite={isFavorited(boat)}
							isSelected={comparisonBoatIds.has(getBoatId(boat))}
							locationScore={locationScoresByBoatId[getBoatId(boat)]}
						/>
					{/each}
				</div>
			{:else}
				<!-- Empty state: listings -->
				<div
					class="group/empty relative flex flex-col items-center justify-center min-h-[300px] p-12
						bg-gradient-to-br from-ocean-100 via-ocean-50 to-aqua-100
						dark:from-neutral-900 dark:via-neutral-900/90 dark:to-neutral-900/80
						rounded-2xl overflow-hidden cursor-default"
				>
					<div
						class="absolute -top-24 -right-24 w-64 h-64
							bg-gradient-to-br from-ocean-200/30 to-transparent dark:from-ocean-800/10 rounded-full blur-3xl pointer-events-none"
					></div>
					<div
						class="absolute -bottom-24 -left-24 w-64 h-64
							bg-gradient-to-br from-aqua-200/30 to-transparent dark:from-aqua-800/10 rounded-full blur-3xl pointer-events-none"
					></div>

					<div class="relative mb-8">
						<div
							class="w-24 h-24 rounded-3xl bg-gradient-to-br from-rose-400 to-coral-500
								flex items-center justify-center shadow-ocean-lg
								group-hover/empty:scale-110 group-hover/empty:rotate-3 transition-all duration-300 group-hover/empty:shadow-2xl"
						>
							<DollarSign class="w-12 h-12 text-white" />
						</div>
					</div>

					<h4 class="text-2xl font-bold text-neutral-800 dark:text-neutral-100 mb-3 relative z-10">
						No favorite listings yet
					</h4>
					<p class="text-base text-neutral-600 dark:text-neutral-400 mb-8 max-w-sm text-center leading-relaxed relative z-10">
						Save real-world listings to track prices and availability
					</p>
					<Button
						href="/app/boat-listings"
						data-testid="search-boats-btn"
						class="bg-gradient-to-r from-rose-500 to-coral-500 hover:from-rose-400 hover:to-coral-400
							text-white px-8 py-3 text-base font-semibold rounded-xl
							shadow-ocean hover:shadow-ocean-lg hover:scale-105 transition-all duration-300 relative z-10"
					>
						Browse Listings
					</Button>
				</div>
			{/if}
		{:else if subTab === 'models'}
			{#if favoriteBoatModels.length > 0}
				<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-6">
					{#each favoriteBoatModels as model (model.id)}
							<DashboardFavoriteModelCard
								{model}
								onView={onViewBoatModel}
								onRemove={onRemoveBoatModel}
							/>
						{/each}
				</div>
			{:else}
				<!-- Empty state: models -->
				<div
					class="group/empty relative flex flex-col items-center justify-center min-h-[300px] p-12
						bg-gradient-to-br from-sky-50 via-cyan-50 to-aqua-100
						dark:from-neutral-900 dark:via-neutral-900/90 dark:to-neutral-900/80
						rounded-2xl overflow-hidden cursor-default"
				>
					<div
						class="absolute -top-24 -right-24 w-64 h-64
							bg-gradient-to-br from-sky-200/30 to-transparent dark:from-sky-800/10 rounded-full blur-3xl pointer-events-none"
					></div>
					<div
						class="absolute -bottom-24 -left-24 w-64 h-64
							bg-gradient-to-br from-cyan-200/30 to-transparent dark:from-cyan-800/10 rounded-full blur-3xl pointer-events-none"
					></div>

					<div class="relative mb-8">
						<div
							class="w-24 h-24 rounded-3xl bg-gradient-to-br from-sky-400 to-cyan-500
								flex items-center justify-center shadow-ocean-lg
								group-hover/empty:scale-110 group-hover/empty:rotate-3 transition-all duration-300 group-hover/empty:shadow-2xl"
						>
							<Anchor class="w-12 h-12 text-white" />
						</div>
					</div>

					<h4 class="text-2xl font-bold text-neutral-800 dark:text-neutral-100 mb-3 relative z-10">
						No favorite boat models yet
					</h4>
					<p class="text-base text-neutral-600 dark:text-neutral-400 mb-8 max-w-sm text-center leading-relaxed relative z-10">
						Save entire boat models to track every listing for a design you love
					</p>
					<Button
						href="/app/boats"
						data-testid="browse-boat-models-btn"
						class="bg-gradient-to-r from-sky-500 to-cyan-500 hover:from-sky-400 hover:to-cyan-400
							text-white px-8 py-3 text-base font-semibold rounded-xl
							shadow-ocean hover:shadow-ocean-lg hover:scale-105 transition-all duration-300 relative z-10"
					>
						Explore Boat Models
					</Button>
				</div>
			{/if}
		{/if}
	</div>
</div>

<style>
	/* Sub-tab switcher — inline segment control that matches the FavoritesHeader — listings/models tabs. Coral for listings, ocean for models. */
	.dash-fav-subtabs {
		display: inline-flex;
		align-items: center;
		gap: 0.375rem;
		padding: 0.25rem;
		border-radius: 9999px;
		background: rgba(15, 23, 42, 0.05);
		border: 1px solid rgba(15, 23, 42, 0.08);
	}

	:global(.dark) .dash-fav-subtabs {
		background: rgba(255, 255, 255, 0.05);
		border-color: rgba(255, 255, 255, 0.1);
	}

	.dash-fav-subtab {
		display: inline-flex;
		align-items: center;
		gap: 0.375rem;
		padding: 0.375rem 0.75rem;
		border-radius: 9999px;
		font-size: 0.75rem;
		font-weight: 600;
		color: rgba(15, 23, 42, 0.6);
		background: transparent;
		border: 0;
		cursor: pointer;
		transition: all 0.2s ease;
		white-space: nowrap;
	}

	:global(.dark) .dash-fav-subtab {
		color: rgba(226, 232, 240, 0.65);
	}

	.dash-fav-subtab:hover {
		color: rgba(15, 23, 42, 0.85);
		background: rgba(15, 23, 42, 0.05);
	}

	:global(.dark) .dash-fav-subtab:hover {
		color: rgba(226, 232, 240, 0.95);
		background: rgba(255, 255, 255, 0.06);
	}

	.dash-fav-subtab-count {
		display: inline-flex;
		align-items: center;
		justify-content: center;
		min-width: 1.125rem;
		height: 1.125rem;
		padding: 0 0.3rem;
		border-radius: 9999px;
		background: rgba(15, 23, 42, 0.08);
		font-size: 0.6875rem;
		font-weight: 700;
		font-variant-numeric: tabular-nums;
	}

	:global(.dark) .dash-fav-subtab-count {
		background: rgba(255, 255, 255, 0.1);
	}

	/* Active listings tab — coral */
	.dash-fav-subtab-listings.dash-fav-subtab-active {
		background: linear-gradient(135deg, #fb7185 0%, #f43f5e 100%);
		color: #fff;
		box-shadow: 0 2px 8px rgba(244, 63, 94, 0.35);
	}

	.dash-fav-subtab-listings.dash-fav-subtab-active .dash-fav-subtab-count {
		background: rgba(255, 255, 255, 0.25);
		color: #fff;
	}

	/* Active models tab — ocean */
	.dash-fav-subtab-models.dash-fav-subtab-active {
		background: linear-gradient(135deg, #38bdf8 0%, #0ea5e9 100%);
		color: #fff;
		box-shadow: 0 2px 8px rgba(14, 165, 233, 0.35);
	}

	.dash-fav-subtab-models.dash-fav-subtab-active .dash-fav-subtab-count {
		background: rgba(255, 255, 255, 0.25);
		color: #fff;
	}


</style>
