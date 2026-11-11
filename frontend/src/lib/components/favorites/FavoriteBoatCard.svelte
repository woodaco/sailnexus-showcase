<script lang="ts">
	import {
		Sailboat, MapPin, TrendingDown, TrendingUp, Star, Eye, GitCompare,
		Bell, Trash2, Check, Clock, FileText, Loader2, RefreshCw
	} from '@lucide/svelte';
	import * as Button from '$lib/components/ui/button';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { fly, scale } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import type { FavoriteBoatDto } from '$lib/types/boat';
	import type { WatchScrapeStatus } from '$lib/services/apiService';
	import InterestStatusControl from '$lib/components/listings/InterestStatusControl.svelte';
	import { toInterestStatus } from '$lib/types/journey';

	let {
		boat,
		index,
		isSelected,
		hasAlert,
		isAlertLoading,
		scrapeStatus = null,
		isRescraping = false,
		formatPrice,
		formatDate,
		getStaggerDelay,
		onToggleSelection,
		onViewDetails,
		onAddToComparison,
		onToggleAlert,
		onRemove,
		onForceRescrape
	}: {
		boat: FavoriteBoatDto;
		index: number;
		isSelected: boolean;
		hasAlert: boolean;
		isAlertLoading: boolean;
		scrapeStatus?: WatchScrapeStatus | null;
		isRescraping?: boolean;
		formatPrice: (price: number | undefined) => string;
		formatDate: (date: string) => string;
		getStaggerDelay: (index: number) => number;
		onToggleSelection: (id: number) => void;
		onViewDetails: (boat: FavoriteBoatDto) => void;
		onAddToComparison: (boat: FavoriteBoatDto) => void;
		onToggleAlert: (favoriteId: number, boatId: number) => void;
		onRemove: (boat: FavoriteBoatDto) => void;
		onForceRescrape?: (boatId: number) => void;
	} = $props();

	function getScrapeIndicator(status: WatchScrapeStatus | null): { color: string; label: string } {
		if (!status || !status.lastScrapedAt) {
			return { color: 'bg-neutral-400', label: 'Pending first check' };
		}
		const lastScraped = new Date(status.lastScrapedAt);
		const now = new Date();
		const hoursAgo = (now.getTime() - lastScraped.getTime()) / (1000 * 60 * 60);
		// Green if within expected interval, yellow if overdue
		const tierHours: Record<string, number> = { Hot: 4, Standard: 12, Cold: 24 };
		const expectedHours = tierHours[status.priorityTier] ?? 12;
		if (hoursAgo <= expectedHours) {
			return { color: 'bg-green-500', label: `Checked ${formatHoursAgo(hoursAgo)}` };
		}
		return { color: 'bg-yellow-500', label: `Overdue (${formatHoursAgo(hoursAgo)})` };
	}

	function formatHoursAgo(hours: number): string {
		if (hours < 1) return `${Math.floor(hours * 60)}m ago`;
		if (hours < 24) return `${Math.floor(hours)}h ago`;
		return `${Math.floor(hours / 24)}d ago`;
	}
</script>

<div
	data-testid="favorite-card"
	class="group relative"
	in:fly={{ y: 15, duration: 250, delay: getStaggerDelay(index), easing: cubicOut }}
	out:scale={{ duration: 150 }}
>
	<!-- Selection Checkbox -->
	<div class="absolute top-3 left-3 z-20">
		<label class="flex items-center justify-center w-6 h-6 bg-card dark:bg-neutral-800 rounded-md border-2 border-neutral-300 dark:border-neutral-600 cursor-pointer hover:border-rose-500 transition-colors shadow-sm {isSelected ? 'border-rose-500 bg-rose-500' : ''}">
			<input
				type="checkbox"
				checked={isSelected}
				onchange={() => onToggleSelection(boat.id)}
				class="sr-only"
			/>
			{#if isSelected}
				<Check class="w-4 h-4 text-white" />
			{/if}
		</label>
	</div>

	<!-- Card -->
	<Card.Root class="overflow-hidden bg-card dark:bg-neutral-800 border-border dark:border-neutral-700 transition-all duration-300 hover:shadow-depth-3 hover:-translate-y-1 group-hover:border-rose-300 dark:group-hover:border-rose-700">
		<!-- Image -->
		<div class="relative aspect-[4/3] overflow-hidden bg-neutral-100 dark:bg-neutral-900">
			{#if boat.mainImageUrl}
				<img
					data-testid="favorite-card-image"
					src={boat.mainImageUrl}
					alt={boat.title || 'Boat'}
					class="w-full h-full object-cover transition-transform duration-500 group-hover:scale-110"
				/>
			{:else}
				<div class="w-full h-full flex items-center justify-center">
					<Sailboat class="w-16 h-16 text-neutral-300 dark:text-neutral-600" />
				</div>
			{/if}

			<!-- Overlay Badges -->
			<div class="absolute top-3 right-3 flex flex-col gap-2">
				{#if hasAlert}
					<Badge data-testid="watching-badge" class="bg-primary text-white border-0 shadow-lg">
						<Eye class="w-3 h-3 mr-1" />
						Watching
					</Badge>
				{/if}
				{#if boat.hasRecentPriceChange}
					<Badge class="bg-green-500 text-white border-0 shadow-lg">
						<TrendingDown class="w-3 h-3 mr-1" />
						Price Drop
					</Badge>
				{/if}
				{#if boat.blueWaterRating && boat.blueWaterRating >= 7}
					<Badge class="bg-ocean-500 text-white border-0 shadow-lg">
						<Star class="w-3 h-3 mr-1" />
						Blue Water
					</Badge>
				{/if}
			</div>

			<!-- Action Overlay -->
			<div class="absolute inset-0 bg-gradient-to-t from-black/60 via-transparent to-transparent opacity-0 group-hover:opacity-100 transition-opacity duration-300">
				<div class="absolute bottom-3 right-3 flex gap-2">
					<Button.Root
						data-testid="view-details-btn"
						variant="secondary"
						size="icon"
						onclick={() => onViewDetails(boat)}
						class="bg-white/90 hover:bg-white text-neutral-800 w-9 h-9"
						title="View Details"
						aria-label="View Details"
					>
						<Eye class="w-4 h-4" />
					</Button.Root>

					<Button.Root
						data-testid="add-to-comparison-btn"
						variant="secondary"
						size="icon"
						onclick={() => onAddToComparison(boat)}
						class="bg-white/90 hover:bg-white text-neutral-800 w-9 h-9"
						title="Add to Comparison"
						aria-label="Add to Comparison"
					>
						<GitCompare class="w-4 h-4" />
					</Button.Root>

					<!-- Alert Toggle Button -->
					<Button.Root
						data-testid="toggle-alert-btn"
						variant="secondary"
						size="icon"
						onclick={(e: Event) => { e.stopPropagation(); onToggleAlert(boat.id, boat.boatId); }}
						class="w-9 h-9 {hasAlert ? 'bg-primary text-white hover:bg-primary/90' : 'bg-white/90 hover:bg-white text-neutral-800'}"
						title={hasAlert ? 'Remove price alert' : 'Alert on price drop'}
						aria-label={hasAlert ? 'Remove price alert' : 'Alert on price drop'}
						disabled={isAlertLoading}
					>
						{#if isAlertLoading}
							<Loader2 class="w-4 h-4 animate-spin" />
						{:else}
							<Bell class="w-4 h-4 {hasAlert ? 'fill-current' : ''}" />
						{/if}
					</Button.Root>

					<Button.Root
						data-testid="remove-favorite-btn"
						variant="secondary"
						size="icon"
						onclick={() => onRemove(boat)}
						class="bg-red-500/90 hover:bg-red-600 text-white w-9 h-9"
						title="Remove from Favorites"
						aria-label="Remove from Favorites"
					>
						<Trash2 class="w-4 h-4" />
					</Button.Root>
				</div>
			</div>
		</div>

		<!-- Content -->
		<Card.Content class="p-4">
			<h3 data-testid="favorite-card-title" class="font-semibold text-neutral-900 dark:text-white line-clamp-2 mb-2 group-hover:text-rose-600 dark:group-hover:text-rose-400 transition-colors">
				{boat.title || `${boat.year || ''} ${boat.make || ''} ${boat.model || ''}`.trim() || 'Unnamed Boat'}
			</h3>

			<div class="flex items-center gap-2 text-sm text-neutral-500 dark:text-neutral-400 mb-3">
				{#if boat.year}
					<span>{boat.year}</span>
					<span class="text-neutral-300 dark:text-neutral-600">•</span>
				{/if}
				{#if boat.lengthOverall}
					<span>{boat.lengthOverall}ft</span>
				{/if}
			</div>

			{#if boat.location}
				<div class="flex items-center gap-1.5 text-sm text-neutral-500 dark:text-neutral-400 mb-3">
					<MapPin class="w-4 h-4 flex-shrink-0" />
					<span class="truncate">{boat.location}</span>
				</div>
			{/if}

			<!-- Interest status control — lets the user flip the buying intent
			     (Watching / Pursuing / Passed / Dream) directly from the card.
			     Iteration 2 addition; source of truth for the voyage cockpit. -->
			<div class="mb-3" onclick={(e) => e.stopPropagation()} role="presentation">
				<InterestStatusControl
					boatListingId={boat.boatId}
					currentStatus={toInterestStatus(boat.status ?? 0)}
					compact={true}
					onchange={(s) => { boat.status = s; }}
				/>
			</div>

			<div class="flex items-center justify-between">
				<span data-testid="favorite-card-price" class="text-xl font-bold text-rose-600 dark:text-rose-400">
					{formatPrice(boat.price)}
				</span>
				{#if boat.source}
					<Badge variant="outline" class="text-xs">
						{boat.source}
					</Badge>
				{/if}
			</div>

			<!-- Price change since favorited: shows the Casual Shopper whether
				 their watched favorite has actually moved. Computed server-side
				 in BoatListingsManager.GetFavoritesWithAlertsAsync against the
				 PriceHistory baseline at CreatedDate. -->
			{#if boat.priceChangeSinceFavorited != null && boat.priceChangeSinceFavorited !== 0}
				{@const dropped = boat.priceChangeSinceFavorited < 0}
				<div
					class="mt-2 inline-flex items-center gap-1.5 px-2 py-0.5 rounded-full text-xs font-medium
						{dropped
							? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-900/40 dark:text-emerald-300'
							: 'bg-amber-100 text-amber-700 dark:bg-amber-900/40 dark:text-amber-300'}"
					data-testid="favorite-price-change"
				>
					{#if dropped}
						<TrendingDown class="w-3 h-3" />
						{formatPrice(Math.abs(boat.priceChangeSinceFavorited))} dropped
					{:else}
						<TrendingUp class="w-3 h-3" />
						{formatPrice(boat.priceChangeSinceFavorited)} up
					{/if}
					{#if boat.priceChangePercent != null}
						<span class="opacity-75">({dropped ? '' : '+'}{boat.priceChangePercent.toFixed(1)}%)</span>
					{/if}
					<span class="opacity-75">since favorited</span>
				</div>
			{/if}

			<!-- Notes Section -->
			{#if boat.notes}
				<div class="mt-3 pt-3 border-t border-border dark:border-neutral-700">
					<div class="flex items-start gap-2 text-sm text-neutral-600 dark:text-neutral-400">
						<FileText class="w-4 h-4 flex-shrink-0 mt-0.5" />
						<p class="line-clamp-2">{boat.notes}</p>
					</div>
				</div>
			{/if}

			<!-- Scrape Freshness Indicator -->
			{#if scrapeStatus}
				{@const indicator = getScrapeIndicator(scrapeStatus)}
				<div class="mt-3 pt-3 border-t border-border dark:border-neutral-700 flex items-center justify-between">
					<div class="flex items-center gap-1.5 text-xs text-neutral-500 dark:text-neutral-400" data-testid="scrape-freshness">
						<span class="w-2 h-2 rounded-full {indicator.color} flex-shrink-0"></span>
						<span>{indicator.label}</span>
					</div>
					{#if onForceRescrape}
						<button
							type="button"
							onclick={() => onForceRescrape?.(boat.boatId)}
							disabled={isRescraping}
							class="flex items-center gap-1 text-xs text-ocean-600 dark:text-ocean-400 hover:text-ocean-800 dark:hover:text-ocean-300 transition-colors disabled:opacity-50"
							data-testid="force-rescrape-btn"
							title="Refresh price data now"
						>
							<RefreshCw class="w-3 h-3 {isRescraping ? 'animate-spin' : ''}" />
							<span>{isRescraping ? 'Refreshing...' : 'Refresh now'}</span>
						</button>
					{/if}
				</div>
			{/if}

			<!-- Date Added -->
			<div data-testid="favorite-card-date" class="mt-3 flex items-center gap-1.5 text-xs text-neutral-400">
				<Clock class="w-3 h-3" />
				Added {formatDate(boat.dateAdded || boat.createdAt)}
			</div>
		</Card.Content>
	</Card.Root>
</div>
