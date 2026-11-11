<script lang="ts">
	import { fly, scale } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import BoatModelCard from '$lib/components/boats/BoatModelCard.svelte';
	import type { Boat } from '$lib/types/boat';

	type Props = {
		boats: Boat[];
		viewMode: 'grid' | 'list';
		selectedBoats: Set<number>;
		favoriteBoatModels: string[];
		onView: (boat: Boat) => void;
		onCompare: (boatId: number) => void;
		onFindListings: (boat: Boat) => void;
		onFavorite: (boatId: number) => void;
	};

	let {
		boats,
		viewMode,
		selectedBoats,
		favoriteBoatModels,
		onView,
		onCompare,
		onFindListings,
		onFavorite
	}: Props = $props();
</script>

{#if viewMode === 'grid'}
	<div
		class="grid grid-cols-1 sm:grid-cols-[repeat(auto-fill,minmax(340px,1fr))] gap-6 lg:gap-8"
		style="--stagger-delay: 50ms;"
	>
		{#each boats as boat, index}
			<div
				style="animation-delay: {index * 50}ms;"
				in:scale={{ duration: 300, delay: index * 50, easing: cubicOut }}
			>
				<BoatModelCard
					{boat}
					isSelected={selectedBoats.has(boat.id)}
					isFavorite={favoriteBoatModels.includes(boat.id.toString())}
					onView={() => onView(boat)}
					onCompare={() => onCompare(boat.id)}
					onFindListings={() => onFindListings(boat)}
					onFavorite={() => onFavorite(boat.id)}
					viewMode="grid"
					animationDelay={index}
					interactive={true}
					showMarketAnalysis={true}
					showComfortRating={true}
					showConditionAnalysis={true}
				/>
			</div>
		{/each}
	</div>
{:else}
	<div class="space-y-4">
		{#each boats as boat, index}
			<div in:fly={{ y: 20, duration: 300, delay: index * 50, easing: cubicOut }}>
				<BoatModelCard
					{boat}
					isSelected={selectedBoats.has(boat.id)}
					isFavorite={favoriteBoatModels.includes(boat.id.toString())}
					onView={() => onView(boat)}
					onCompare={() => onCompare(boat.id)}
					onFindListings={() => onFindListings(boat)}
					onFavorite={() => onFavorite(boat.id)}
					viewMode="list"
					animationDelay={index}
					interactive={true}
					showMarketAnalysis={true}
					showComfortRating={true}
					showConditionAnalysis={true}
				/>
			</div>
		{/each}
	</div>
{/if}
