<script lang="ts">
	import { apiService } from '$lib/services/apiService';
	import { formatPrice } from '$lib/utils/boat';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type { Boat, BoatListing } from '$lib/types/boat';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('ListingsDrawer');
	import * as Sheet from '$lib/components/ui/sheet';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Button from '$lib/components/ui/button';
	import {
		Heart, GitCompare, MapPin, ExternalLink, Ship,
		Clock, Loader2, ArrowRight
	} from '@lucide/svelte';
	import { goto } from '$app/navigation';
	import { cn } from '$lib/utils';

	const PAGE_SIZE = 20;
	const SKELETON_COUNT = 4;

	interface Props {
		open: boolean;
		boat: Boat | null;
		onClose: () => void;
	}

	let {
		open = $bindable(),
		boat,
		onClose
	}: Props = $props();

	// Internal state
	let listings = $state<BoatListing[]>([]);
	let totalCount = $state(0);
	let loading = $state(false);
	let loadingMore = $state(false);
	let currentPage = $state(1);
	let sortBy = $state<'price-low' | 'price-high' | 'newest' | 'condition'>('newest');

	// Computed stats from loaded listings
	let stats = $derived.by(() => {
		const priced = listings.filter(l => l.price > 0);
		if (priced.length === 0) return { min: 0, max: 0, avg: 0 };
		const prices = priced.map(l => l.price);
		return {
			min: Math.min(...prices),
			max: Math.max(...prices),
			avg: Math.round(prices.reduce((a, b) => a + b, 0) / prices.length)
		};
	});

	// Sorted listings based on selected sort
	let sortedListings = $derived.by(() => {
		return [...listings].sort((a, b) => {
			switch (sortBy) {
				case 'price-low':
					return (a.price || 0) - (b.price || 0);
				case 'price-high':
					return (b.price || 0) - (a.price || 0);
				case 'condition':
					return (a.condition || '').localeCompare(b.condition || '');
				case 'newest':
				default:
					return new Date(b.lastUpdatedDate || 0).getTime() - new Date(a.lastUpdatedDate || 0).getTime();
			}
		});
	});

	// Watch for open state changes to load data
	$effect(() => {
		if (open && boat) {
			loadListings(true);
		}
		if (!open) {
			// Reset state when closing
			listings = [];
			totalCount = 0;
			currentPage = 1;
			loading = false;
			loadingMore = false;
		}
	});

	// Generation counter: every load call captures its gen, and the
	// response handler discards results whose gen no longer matches —
	// prevents a slow request for boat A from overwriting the listings
	// of boat B when the drawer is closed and reopened quickly.
	let loadGen = 0;

	async function loadListings(reset = false) {
		if (!boat) return;

		const gen = ++loadGen;
		const boatSnapshot = boat;

		if (reset) {
			currentPage = 1;
			listings = [];
			loading = true;
		} else {
			loadingMore = true;
		}

		try {
			const response = await apiService.searchListingsByMakeModel(
				boatSnapshot.make,
				boatSnapshot.model,
				currentPage,
				PAGE_SIZE,
				true
			);

			if (gen !== loadGen) return; // stale: drawer reopened for a different boat

			if (response.success && response.data) {
				const items = response.data.items || [];
				totalCount = response.data.totalCount || 0;

				if (reset) {
					listings = items;
				} else {
					listings = [...listings, ...items];
				}
			}
		} catch (err) {
			if (gen !== loadGen) return;
			log.error('Failed to load listings', err, { boatId: boatSnapshot.id, page: currentPage });
		} finally {
			if (gen === loadGen) {
				loading = false;
				loadingMore = false;
			}
		}
	}

	function handleLoadMore() {
		if (loadingMore) return;
		currentPage++;
		loadListings(false);
	}

	function formatLocation(listing: BoatListing): string {
		const parts = [listing.city, listing.state].filter(Boolean);
		return parts.join(', ') || 'Location not specified';
	}

	function isFavorite(listingId: number): boolean {
		return boatStore.favoriteBoats.includes(listingId.toString());
	}

	function handleAddToComparison(listing: BoatListing) {
		const already = boatStore.comparisonBoats.some(b => b.id === listing.id);
		if (already) {
			goto('/app/comparison');
			return;
		}
		boatStore.addToComparison(listing);
		const total = boatStore.comparisonBoats.length;
		notifications.add({
			type: 'success',
			title: 'Added to comparison',
			message: `${total} of 3 selected.`,
			duration: 5000,
			action: {
				label: 'View comparison',
				handler: () => goto('/app/comparison')
			}
		});
	}
</script>

<Sheet.Root bind:open onOpenChange={(isOpen) => { if (!isOpen) onClose(); }}>
	<Sheet.Content side="right" class="w-full sm:max-w-xl lg:max-w-2xl flex flex-col p-0">
		<!-- Header -->
		<Sheet.Header class="border-b border-border bg-gradient-to-r from-ocean-50 to-aqua-50 dark:from-ocean-950 dark:to-aqua-950 px-6 py-5">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-ocean-100 dark:bg-ocean-900 rounded-lg ring-1 ring-ocean-200 dark:ring-ocean-800">
					<Ship class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
				</div>
				<div>
					<Sheet.Title class="text-lg font-semibold">
						{#if boat}
							{boat.make} {boat.model}
						{:else}
							Listings
						{/if}
					</Sheet.Title>
					<Sheet.Description>
						{#if loading}
							Searching for listings...
						{:else}
							{totalCount} listing{totalCount !== 1 ? 's' : ''} found
						{/if}
					</Sheet.Description>
				</div>
			</div>
		</Sheet.Header>

		<!-- Stats Bar -->
		{#if !loading && listings.length > 0}
			<div class="px-6 py-3 border-b border-border bg-muted/30">
				<div class="grid grid-cols-3 gap-4">
					<div class="text-center">
						<p class="text-xs text-muted-foreground font-medium uppercase tracking-wider">Min</p>
						<p class="text-sm font-semibold text-green-600 dark:text-green-400">{formatPrice(stats.min)}</p>
					</div>
					<div class="text-center">
						<p class="text-xs text-muted-foreground font-medium uppercase tracking-wider">Avg</p>
						<p class="text-sm font-semibold text-ocean-600 dark:text-ocean-400">{formatPrice(stats.avg)}</p>
					</div>
					<div class="text-center">
						<p class="text-xs text-muted-foreground font-medium uppercase tracking-wider">Max</p>
						<p class="text-sm font-semibold text-amber-600 dark:text-amber-400">{formatPrice(stats.max)}</p>
					</div>
				</div>
			</div>
		{/if}

		<!-- Sort Dropdown -->
		{#if !loading && listings.length > 1}
			<div class="px-6 py-2 border-b border-border flex items-center justify-between">
				<span class="text-xs text-muted-foreground">
					Showing {listings.length} of {totalCount}
				</span>
				<select
					bind:value={sortBy}
					class="text-xs bg-muted border border-border rounded-md px-2 py-1 focus:outline-none focus:ring-2 focus:ring-ocean-500 dark:bg-muted"
				>
					<option value="newest">Newest</option>
					<option value="price-low">Price: Low to High</option>
					<option value="price-high">Price: High to Low</option>
					<option value="condition">Condition</option>
				</select>
			</div>
		{/if}

		<!-- Scrollable Content -->
		<div class="flex-1 overflow-y-auto px-4 py-4 space-y-3">
			{#if loading}
				<!-- Loading Skeleton -->
				<div class="space-y-3">
					{#each Array(SKELETON_COUNT) as _}
						<div class="bg-card border border-border rounded-xl p-4 animate-pulse">
							<div class="flex gap-4">
								<div class="w-28 h-20 bg-muted rounded-lg shrink-0"></div>
								<div class="flex-1 space-y-2">
									<div class="h-4 bg-muted rounded w-3/4"></div>
									<div class="h-3 bg-muted rounded w-1/2"></div>
									<div class="h-3 bg-muted rounded w-1/3"></div>
								</div>
							</div>
						</div>
					{/each}
				</div>
			{:else if listings.length === 0}
				<!-- Empty State -->
				<div class="flex flex-col items-center justify-center py-16 text-center">
					<div class="w-16 h-16 bg-muted rounded-full flex items-center justify-center mb-4">
						<Ship class="w-8 h-8 text-muted-foreground" />
					</div>
					<h3 class="text-lg font-semibold text-foreground mb-2">No listings available</h3>
					<p class="text-sm text-muted-foreground max-w-xs">
						{#if boat}
							There are no active listings for the {boat.make} {boat.model} at this time.
						{:else}
							No listings found.
						{/if}
					</p>
				</div>
			{:else}
				<!-- Listing Cards -->
				{#each sortedListings as listing (listing.id)}
					<div
						class="bg-card border border-border rounded-xl overflow-hidden hover:shadow-md hover:border-ocean-300 dark:hover:border-ocean-700 transition-all duration-200 group"
					>
						<div class="flex gap-0">
							<!-- Image -->
							<div class="w-32 h-full shrink-0 relative">
								{#if listing.mainImageUrl || listing.images?.[0]?.url}
									<img
										src={listing.mainImageUrl || listing.images?.[0]?.url}
										alt={listing.title || `${listing.make} ${listing.model}`}
										class="w-full h-full object-cover min-h-[120px]"
										loading="lazy"
									/>
								{:else}
									<div class="w-full h-full min-h-[120px] bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 flex items-center justify-center">
										<Ship class="w-8 h-8 text-ocean-400" />
									</div>
								{/if}
								<!-- Price Badge -->
								<div class="absolute top-2 left-2">
									<Badge variant="secondary" class="bg-black/70 text-white border-0 text-xs font-semibold backdrop-blur-sm">
										{formatPrice(listing.price)}
									</Badge>
								</div>
							</div>

							<!-- Content -->
							<div class="flex-1 p-3 flex flex-col justify-between min-w-0">
								<!-- Top row: year, make, model -->
								<div>
									<p class="text-sm font-semibold text-foreground truncate">
										{listing.year || ''} {listing.make || ''} {listing.model || ''}
									</p>

									<!-- Condition badge -->
									{#if listing.condition}
										<Badge variant="outline" class="mt-1 text-[10px] py-0 px-1.5">
											{listing.condition}
										</Badge>
									{/if}

									<!-- Location -->
									<div class="flex items-center gap-1 mt-1.5 text-xs text-muted-foreground">
										<MapPin class="w-3 h-3 shrink-0" />
										<span class="truncate">{formatLocation(listing)}</span>
									</div>

									<!-- Days on market -->
									{#if listing.daysOnMarket != null && listing.daysOnMarket > 0}
										<div class="flex items-center gap-1 mt-1 text-xs text-muted-foreground">
											<Clock class="w-3 h-3 shrink-0" />
											<span>{listing.daysOnMarket} days on market</span>
										</div>
									{/if}
								</div>

								<!-- Bottom row: source + actions -->
								<div class="flex items-center justify-between mt-2 gap-2">
									<!-- Source badge with link -->
									<div class="flex items-center gap-1 min-w-0">
										{#if listing.sourceUrl}
											<a
												href={listing.sourceUrl}
												target="_blank"
												rel="noopener noreferrer"
												class="inline-flex items-center gap-1 text-[10px] bg-muted px-1.5 py-0.5 rounded text-muted-foreground hover:text-foreground transition-colors truncate max-w-[120px]"
											>
												{listing.source || 'Source'}
												<ExternalLink class="w-2.5 h-2.5 shrink-0" />
											</a>
										{:else}
											<span class="text-[10px] bg-muted px-1.5 py-0.5 rounded text-muted-foreground truncate max-w-[120px]">
												{listing.source || 'Unknown'}
											</span>
										{/if}
									</div>

									<!-- Action buttons -->
									<div class="flex items-center gap-1 shrink-0">
										<button type="button"
											onclick={() => boatStore.toggleFavorite(listing.id)}
											class={cn(
												'p-1.5 rounded-md transition-all duration-150 hover:scale-110 active:scale-90',
												isFavorite(listing.id)
													? 'text-red-500 bg-red-50 dark:bg-red-950'
													: 'text-muted-foreground hover:text-red-500 hover:bg-red-50 dark:hover:bg-red-950'
											)}
											aria-label={isFavorite(listing.id) ? 'Remove from favorites' : 'Add to favorites'}
											title={isFavorite(listing.id) ? 'Remove from favorites' : 'Add to favorites'}
										>
											<Heart class="w-3.5 h-3.5" fill={isFavorite(listing.id) ? 'currentColor' : 'none'} />
										</button>
										<button type="button"
											onclick={() => handleAddToComparison(listing)}
											class="p-1.5 rounded-md text-muted-foreground hover:text-ocean-600 dark:hover:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-950 transition-all duration-150 hover:scale-110 active:scale-90"
											aria-label="Add to comparison"
											title="Add to comparison"
										>
											<GitCompare class="w-3.5 h-3.5" />
										</button>
									</div>
								</div>
							</div>
						</div>
					</div>
				{/each}

				<!-- Load More Button -->
				{#if totalCount > listings.length}
					<div class="text-center pt-2 pb-1">
						<Button.Root
							variant="outline"
							size="sm"
							onclick={handleLoadMore}
							disabled={loadingMore}
							class="gap-2"
						>
							{#if loadingMore}
								<Loader2 class="w-3.5 h-3.5 animate-spin" />
								Loading...
							{:else}
								Load More ({totalCount - listings.length} remaining)
							{/if}
						</Button.Root>
					</div>
				{/if}
			{/if}
		</div>

		<!-- Footer -->
		{#if boat && !loading}
			<Sheet.Footer class="border-t border-border px-6 py-3">
				<Button.Root
					variant="outline"
					class="w-full gap-2 group/btn"
					onclick={() => {
						open = false;
						onClose();
						goto(`/app/boat-listings?make=${encodeURIComponent(boat?.make || '')}&model=${encodeURIComponent(boat?.model || '')}`);
					}}
				>
					View all on listings page
					<ArrowRight class="w-4 h-4 transition-transform group-hover/btn:translate-x-1" />
				</Button.Root>
			</Sheet.Footer>
		{/if}
	</Sheet.Content>
</Sheet.Root>
