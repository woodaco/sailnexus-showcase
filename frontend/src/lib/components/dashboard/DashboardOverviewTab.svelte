<script lang="ts">
	import {
		Heart,
		MapPin,
		Anchor,
		ChevronRight,
		ArrowRight,
		DollarSign,
		Ruler,
		BarChart2
	} from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import CollapsibleWidget from './CollapsibleWidget.svelte';
	import RecentlyViewedWidget from './RecentlyViewedWidget.svelte';
	import VoyagePreviewCard from './journey/VoyagePreviewCard.svelte';
	import DashboardPriceAlertsWidget from './DashboardPriceAlertsWidget.svelte';
	import DashboardRecommendationsWidget from './DashboardRecommendationsWidget.svelte';
	import { fly } from 'svelte/transition';
	import type { BoatListing, FavoriteBoatDto, FavoriteBoatModelDto } from '$lib/types/boat';
	import type { AlertSubscription } from '$lib/services/apiService';
	import type { RecentlyViewedBoatDto, RecommendationDto } from '$lib/types/dashboard';

	// Parent dashboard passes favoriteBoatModels + onViewBoatModel for future
	// boat-model surfaces; declared optional here so TS stops flagging the
	// pass-through and the tab can consume them when we surface models in
	// the overview later.
	let {
		favoriteBoats,
		favoriteBoatModels = [],
		priceAlerts,
		recommendations,
		recentViews = [],
		recentViewsLoading = false,
		formatPrice,
		getBoatId,
		onDeletePriceAlert,
		onCreateAlert,
		onToggleAlertActive,
		onViewBoatListing,
		onFavoriteBoat,
		onCompareBoat,
		onDiscoverBoat,
		onViewBoatModel,
		isFavorited,
		comparisonBoatIds
	}: {
		favoriteBoats: (BoatListing | FavoriteBoatDto)[];
		favoriteBoatModels?: FavoriteBoatModelDto[];
		priceAlerts: AlertSubscription[];
		recommendations: RecommendationDto[];
		recentViews?: RecentlyViewedBoatDto[];
		recentViewsLoading?: boolean;
		formatPrice: (price: number) => string;
		getBoatId: (boat: BoatListing | FavoriteBoatDto) => number;
		onDeletePriceAlert: (alertId: number) => void;
		onCreateAlert: () => void;
		onToggleAlertActive: (alertId: number, isActive: boolean) => void;
		onViewBoatListing: (boat: BoatListing | FavoriteBoatDto) => void;
		onFavoriteBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onCompareBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onDiscoverBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onViewBoatModel?: (boatModel: FavoriteBoatModelDto) => void;
		isFavorited: (boat: BoatListing | FavoriteBoatDto) => boolean;
		comparisonBoatIds: Set<number>;
	} = $props();

	// Merged "Recent Favorites" feed — interleaves listings and boat models
	// sorted by dateAdded descending so the widget surfaces what the user
	// *actually* saved most recently, not just the most recent listing.
	// Each entry carries a `kind` discriminator so the template can render
	// a listing row or a model row.
	type RecentFavoriteEntry =
		| { kind: 'listing'; item: BoatListing | FavoriteBoatDto; dateAdded: string }
		| { kind: 'model'; item: FavoriteBoatModelDto; dateAdded: string };

	let recentFavorites = $derived.by<RecentFavoriteEntry[]>(() => {
		const entries: RecentFavoriteEntry[] = [];

		for (const boat of favoriteBoats || []) {
			// FavoriteBoatDto has dateAdded; BoatListing falls back to createdAt.
			const dateAdded =
				(boat as FavoriteBoatDto).dateAdded
				|| (boat as BoatListing).createdAt
				|| '';
			entries.push({ kind: 'listing', item: boat, dateAdded });
		}

		for (const model of favoriteBoatModels || []) {
			entries.push({ kind: 'model', item: model, dateAdded: model.dateAdded || '' });
		}

		// Sort by dateAdded desc. Entries without a date sink to the bottom.
		entries.sort((a, b) => {
			if (!a.dateAdded && !b.dateAdded) return 0;
			if (!a.dateAdded) return 1;
			if (!b.dateAdded) return -1;
			return b.dateAdded.localeCompare(a.dateAdded);
		});

		return entries.slice(0, 3);
	});

	function formatLengthFt(lengthOverall: number | undefined): string {
		if (!lengthOverall || lengthOverall <= 0) return '—';
		return `${Math.round(lengthOverall)}′`;
	}

	function handleViewModel(model: FavoriteBoatModelDto) {
		if (onViewBoatModel) onViewBoatModel(model);
	}
</script>

<div class="grid grid-cols-1 lg:grid-cols-2 gap-8 mt-8" in:fly={{ y: 20, duration: 500, delay: 100 }}>
	<!-- Recent Favorites -->
	<CollapsibleWidget
		widgetId="favorites"
		testId="favorites-widget"
		accentGradient="from-ocean-400 via-aqua-400 to-ocean-400"
		minHeight=""
	>
		{#snippet headerContent()}
			<div class="flex items-center justify-between w-full">
				<h3 class="text-xl font-bold text-neutral-900 dark:text-white flex items-center gap-3">
					<div class="w-8 h-8 rounded-lg bg-gradient-to-br from-ocean-100 to-ocean-200
						dark:from-ocean-900 dark:to-ocean-800 flex items-center justify-center">
						<Heart class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
					</div>
					Recent Favorites
				</h3>
				<a href="/app/favorites" class="text-sm font-medium text-ocean-600 hover:text-ocean-700
					flex items-center gap-1 group/link mr-2 hover:translate-x-1 transition-transform duration-200">
					View All
					<ArrowRight class="w-4 h-4 group-hover/link:translate-x-1 transition-transform duration-200" />
				</a>
			</div>
		{/snippet}

		{#snippet children()}
			<div class="p-6">
			{#if recentFavorites.length > 0}
				<!-- Merged recent-favorites feed: shows most recent across BOTH
				     listings and boat models, sorted by dateAdded. Each row has
				     a type chip (coral $ for listings, ocean ⚓ for models) so
				     the dual-type behavior is visible without duplicating the
				     dashboard stats card's detailed breakdown. -->
				<div class="space-y-3">
					{#each recentFavorites as entry, index (entry.kind + '-' + (entry.kind === 'listing' ? getBoatId(entry.item) : entry.item.id))}
						{#if entry.kind === 'listing'}
							{@const boat = entry.item}
							{@const favLocation = (boat as FavoriteBoatDto).location
								|| [(boat as BoatListing).city, (boat as BoatListing).state, (boat as BoatListing).country]
									.filter(Boolean)
									.join(', ')}
							<a
								href="/app/boat-listings/{getBoatId(boat)}"
								class="group/item relative flex flex-col sm:flex-row items-start sm:items-center gap-4 p-4
									bg-card dark:bg-neutral-800/50
									rounded-2xl border border-border/60 dark:border-neutral-700/50
									shadow-depth-1 hover:shadow-ocean-lg
									hover:border-rose-300 dark:hover:border-rose-600
									hover:scale-[1.02] hover:-translate-y-1
									active:translate-y-0 active:shadow-md
									transition-all duration-500 ease-out overflow-hidden"
								in:fly={{ y: 20, duration: 400, delay: index * 80 }}
							>
								<!-- Hover gradient overlay -->
								<div class="absolute inset-0 bg-gradient-to-r from-rose-50/0 via-rose-50/50 to-rose-50/0
									dark:from-rose-900/0 dark:via-rose-900/20 dark:to-rose-900/0
									opacity-0 group-hover/item:opacity-100 transition-opacity duration-500 pointer-events-none"></div>

								<!-- Image with zoom -->
								<div class="relative w-full h-40 sm:w-28 sm:h-28 rounded-xl overflow-hidden flex-shrink-0 shadow-md">
									{#if boat.mainImageUrl}
										<img
											src={boat.mainImageUrl}
											alt="{boat.make} {boat.model}"
											class="w-full h-full object-cover group-hover/item:scale-110 transition-transform duration-700"
										/>
									{:else}
										<div class="w-full h-full bg-gradient-to-br from-rose-100 to-coral-100
											dark:from-rose-900 dark:to-coral-900 flex items-center justify-center">
											<DollarSign class="w-10 h-10 text-rose-400" />
										</div>
									{/if}
								</div>

								<!-- Content -->
								<div class="flex-1 min-w-0 relative z-10">
									<div class="flex items-center gap-2 flex-wrap">
										<span class="recent-fav-type-chip recent-fav-type-chip-listing">
											<DollarSign class="w-3 h-3" />
											LISTING
										</span>
									</div>
									<h4 class="font-semibold text-lg text-neutral-900 dark:text-white
										group-hover/item:text-rose-600 dark:group-hover/item:text-rose-400
										transition-colors duration-300 line-clamp-1 mt-1">
										{boat.year} {boat.make} {boat.model}
									</h4>
									{#if favLocation}
										<p class="text-sm text-neutral-500 mt-1 flex items-center gap-2">
											<MapPin class="w-4 h-4 flex-shrink-0" />
											<span class="line-clamp-1">{favLocation}</span>
										</p>
									{/if}
									<p class="text-lg font-bold text-rose-600 mt-2">{formatPrice(boat.price)}</p>
								</div>

								<!-- Slide-in arrow -->
								<div class="flex items-center justify-center w-10 h-10 rounded-full
									bg-rose-100 dark:bg-rose-900/50
									opacity-0 group-hover/item:opacity-100 translate-x-4 group-hover/item:translate-x-0
									transition-all duration-300 flex-shrink-0">
									<ChevronRight class="w-5 h-5 text-rose-600" />
								</div>
							</a>
						{:else}
							{@const model = entry.item}
							<a
								href={`/app/boats/${model.boatId}`}
								onclick={(e) => { e.preventDefault(); handleViewModel(model); }}
								class="group/item relative flex flex-col sm:flex-row items-start sm:items-center gap-4 p-4
									bg-card dark:bg-neutral-800/50
									rounded-2xl border border-border/60 dark:border-neutral-700/50
									shadow-depth-1 hover:shadow-ocean-lg
									hover:border-ocean-300 dark:hover:border-ocean-600
									hover:scale-[1.02] hover:-translate-y-1
									active:translate-y-0 active:shadow-md
									transition-all duration-500 ease-out overflow-hidden"
								in:fly={{ y: 20, duration: 400, delay: index * 80 }}
							>
								<!-- Hover gradient overlay -->
								<div class="absolute inset-0 bg-gradient-to-r from-ocean-50/0 via-ocean-50/50 to-ocean-50/0
									dark:from-ocean-900/0 dark:via-ocean-900/30 dark:to-ocean-900/0
									opacity-0 group-hover/item:opacity-100 transition-opacity duration-500 pointer-events-none"></div>

								<!-- Image with zoom -->
								<div class="relative w-full h-40 sm:w-28 sm:h-28 rounded-xl overflow-hidden flex-shrink-0 shadow-md">
									{#if model.primaryImageUrl}
										<img
											src={model.primaryImageUrl}
											alt="{model.make ?? ''} {model.model ?? ''}"
											class="w-full h-full object-cover group-hover/item:scale-110 transition-transform duration-700"
										/>
									{:else}
										<div class="w-full h-full bg-gradient-to-br from-sky-100 to-cyan-100
											dark:from-sky-900 dark:to-cyan-900 flex items-center justify-center">
											<Anchor class="w-10 h-10 text-ocean-400" />
										</div>
									{/if}
								</div>

								<!-- Content -->
								<div class="flex-1 min-w-0 relative z-10">
									<div class="flex items-center gap-2 flex-wrap">
										<span class="recent-fav-type-chip recent-fav-type-chip-model">
											<Anchor class="w-3 h-3" />
											MODEL
										</span>
									</div>
									<h4 class="font-semibold text-lg text-neutral-900 dark:text-white
										group-hover/item:text-ocean-600 dark:group-hover/item:text-ocean-400
										transition-colors duration-300 line-clamp-1 mt-1">
										{model.make ?? ''} {model.model ?? ''}
									</h4>
									<div class="flex items-center gap-3 mt-1 text-sm text-neutral-500">
										<span class="flex items-center gap-1">
											<Ruler class="w-4 h-4 flex-shrink-0" />
											{formatLengthFt(model.lengthOverall)}
										</span>
										{#if model.rigType}
											<span class="line-clamp-1">{model.rigType}</span>
										{/if}
									</div>
									<div class="flex items-center gap-2 mt-2 text-sm">
										<BarChart2 class="w-4 h-4 text-ocean-500" />
										<span class="text-neutral-700 dark:text-neutral-300">
											<b class="text-ocean-600">{model.listingCount}</b>
											active listing{model.listingCount === 1 ? '' : 's'}
										</span>
										{#if model.averageListingPrice}
											<span class="text-neutral-500">·</span>
											<span class="text-neutral-500">avg {formatPrice(model.averageListingPrice)}</span>
										{/if}
									</div>
								</div>

								<!-- Slide-in arrow -->
								<div class="flex items-center justify-center w-10 h-10 rounded-full
									bg-ocean-100 dark:bg-ocean-900/50
									opacity-0 group-hover/item:opacity-100 translate-x-4 group-hover/item:translate-x-0
									transition-all duration-300 flex-shrink-0">
									<ChevronRight class="w-5 h-5 text-ocean-600" />
								</div>
							</a>
						{/if}
					{/each}
				</div>
			{:else}
				<div class="group/empty relative flex flex-col items-center justify-center min-h-[280px] p-10
					bg-gradient-to-br from-ocean-100 via-ocean-50 to-aqua-100
					dark:from-neutral-900 dark:via-neutral-900/90 dark:to-neutral-900/80
					rounded-2xl overflow-hidden">
					<!-- Decorative blobs -->
					<div class="absolute -top-20 -right-20 w-48 h-48
						bg-gradient-to-br from-ocean-200/30 to-transparent dark:from-ocean-800/10 rounded-full blur-3xl pointer-events-none"></div>
					<div class="absolute -bottom-20 -left-20 w-48 h-48
						bg-gradient-to-br from-aqua-200/30 to-transparent dark:from-aqua-800/10 rounded-full blur-3xl pointer-events-none"></div>

					<!-- Icon -->
					<div class="relative mb-6">
						<div class="w-20 h-20 rounded-2xl bg-gradient-to-br from-ocean-400 to-aqua-500
							flex items-center justify-center shadow-ocean-lg
							group-hover/empty:scale-110 group-hover/empty:rotate-3 group-hover/empty:shadow-2xl transition-all duration-300">
							<Heart class="w-10 h-10 text-white group-hover/empty:drop-shadow-lg transition-all duration-300" />
						</div>
					</div>

					<h4 class="text-xl font-bold text-neutral-800 dark:text-neutral-100 mb-2 relative z-10">
						No favorite boats yet
					</h4>
					<p class="text-sm text-neutral-600 dark:text-neutral-400 mb-6 max-w-xs text-center leading-relaxed relative z-10">
						Start exploring boats and save your favorites to track them here
					</p>
					<Button href="/app/boat-listings" data-testid="browse-boats"
						class="bg-gradient-to-r from-ocean-600 to-aqua-600 hover:from-ocean-500 hover:to-aqua-500
							text-white px-6 py-2.5 font-semibold rounded-xl
							shadow-ocean hover:shadow-ocean-lg hover:scale-105 transition-all duration-300 relative z-10">
						Browse Boats
					</Button>
				</div>
			{/if}
			</div>
		{/snippet}
	</CollapsibleWidget>

	<DashboardPriceAlertsWidget
		{priceAlerts}
		{formatPrice}
		{onCreateAlert}
		{onDeletePriceAlert}
		{onToggleAlertActive}
	/>

	<!-- Recently Viewed Widget -->
	<RecentlyViewedWidget
		{recentViews}
		loading={recentViewsLoading}
		{formatPrice}
	/>

	<!-- Voyage Preview (replaces the old activity timeline — same slot, richer story) -->
	<VoyagePreviewCard />

	<div class="lg:col-span-2">
		<DashboardRecommendationsWidget {recommendations} {formatPrice} />
	</div>
</div>

<style>
	/* Type chip for the merged Recent Favorites feed — identifies whether a
	   row is a listing or a boat model at a glance, using the same coral/ocean
	   palette established by the Favorites page tabs and dashboard stats card. */
	.recent-fav-type-chip {
		display: inline-flex;
		align-items: center;
		gap: 0.3rem;
		padding: 0.15rem 0.45rem;
		border-radius: 9999px;
		font-size: 0.5625rem;
		font-weight: 800;
		letter-spacing: 0.08em;
		color: #fff;
		text-shadow: 0 1px 2px rgba(0, 0, 0, 0.18);
		line-height: 1;
		white-space: nowrap;
	}

	.recent-fav-type-chip-listing {
		background: linear-gradient(135deg, #fb7185 0%, #f43f5e 100%);
		box-shadow: 0 2px 6px rgba(244, 63, 94, 0.35);
	}

	.recent-fav-type-chip-model {
		background: linear-gradient(135deg, #38bdf8 0%, #0ea5e9 100%);
		box-shadow: 0 2px 6px rgba(14, 165, 233, 0.35);
	}
</style>
