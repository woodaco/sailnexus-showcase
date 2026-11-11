<script lang="ts">
	import { scale, fly } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import BoatCard from '$lib/components/common/BoatCard.svelte';
	import InteractiveMap from '$lib/components/map/InteractiveMap.svelte';
	import { Ship, RefreshCw } from '@lucide/svelte';
	import type { BoatListing } from '$lib/types/boat';
	import type { LocationScoreDto } from '$lib/types/locationIntelligence';
	import type { HybridSearchResponse } from '$lib/services/apiService';

	interface Props {
		boats: BoatListing[];
		viewMode: 'grid' | 'list' | 'map';
		selectedBoat: BoatListing | null;
		comparisonBoatIds: Set<number>;
		isFavorited: (boatId: number | string | undefined | null) => boolean;
		userLocation: { lat: number; lon: number } | null;
		locationScoresByBoatId: Record<number, LocationScoreDto>;
		aiSearchActive: boolean;
		hybridSearchResult: HybridSearchResponse | null;
		showRefreshBanner: boolean;
		newBoatsCount: number;
		onSelectBoat: (boat: BoatListing | null) => void;
		onViewDetails: (boat: BoatListing) => void;
		onFavorite: (boat: BoatListing) => void;
		onCompare: (boat: BoatListing) => void;
		onDiscover: (boat: BoatListing) => void;
		onRefreshNew: () => void;
	}

	const {
		boats,
		viewMode,
		selectedBoat,
		comparisonBoatIds,
		isFavorited,
		userLocation,
		locationScoresByBoatId,
		aiSearchActive,
		hybridSearchResult,
		showRefreshBanner,
		newBoatsCount,
		onSelectBoat,
		onViewDetails,
		onFavorite,
		onCompare,
		onDiscover,
		onRefreshNew,
	}: Props = $props();
</script>

{#if showRefreshBanner}
	<div
		class="flex items-center justify-between gap-4 px-5 py-3 mb-4 bg-gradient-to-r from-ocean-50 to-coral-50 dark:from-ocean-900/30 dark:to-coral-900/30 border border-ocean-200 dark:border-ocean-700 rounded-xl shadow-sm"
		in:fly={{ y: -20, duration: 300 }}
	>
		<div class="flex items-center gap-3">
			<Ship class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
			<span class="text-sm font-medium text-ocean-800 dark:text-ocean-200">
				{newBoatsCount} new boat{newBoatsCount === 1 ? '' : 's'} available since you last searched
			</span>
		</div>
		<button type="button"
			onclick={onRefreshNew}
			class="flex items-center gap-2 px-4 py-2 text-sm font-semibold text-white bg-ocean-600 hover:bg-ocean-700 dark:bg-ocean-500 dark:hover:bg-ocean-600 rounded-lg shadow-sm hover:shadow-md transition-all duration-200 active:scale-[0.97]"
		>
			<RefreshCw class="w-4 h-4" />
			Refresh
		</button>
	</div>
{/if}

{#if viewMode === 'map'}
	<div class="rounded-2xl overflow-hidden border border-ocean-200/50 dark:border-ocean-700/50 shadow-xl">
		<InteractiveMap
			{boats}
			{selectedBoat}
			onBoatSelect={onSelectBoat}
			onBoatHover={onSelectBoat}
			height="600px"
			showControls={true}
			clustered={true}
		/>
	</div>
{:else}
	<div class="{viewMode === 'grid' ? 'grid grid-cols-1 sm:grid-cols-[repeat(auto-fill,minmax(340px,1fr))] gap-6 lg:gap-8' : 'space-y-4'}">
		{#each boats as boat, index (boat.id ?? `boat-${index}`)}
			<div in:scale={{ duration: 300, delay: index * 50, easing: cubicOut }}>
				<BoatCard
					{boat}
					{viewMode}
					animationDelay={index}
					onDetail={() => onViewDetails(boat)}
					onFavorite={() => onFavorite(boat)}
					onCompare={() => onCompare(boat)}
					onDiscover={() => onDiscover(boat)}
					isFavorite={isFavorited(boat.id)}
					isSelected={comparisonBoatIds.has(boat.id)}
					showLocationIntelligence={true}
					userLatitude={userLocation?.lat}
					userLongitude={userLocation?.lon}
					locationScore={locationScoresByBoatId[boat.id]}
					semanticScore={aiSearchActive && hybridSearchResult ? hybridSearchResult.results.find(r => r.boatId === boat.id)?.semanticSimilarity : undefined}
					matchReasons={aiSearchActive && hybridSearchResult ? hybridSearchResult.results.find(r => r.boatId === boat.id)?.matchReasons : undefined}
				/>
			</div>
		{/each}
	</div>
{/if}
