<script lang="ts">
	import Card from '$lib/components/ui/Card.svelte';
	import { Anchor } from '@lucide/svelte';
	import type { BoatListing } from '$lib/types/boat';

	interface Props {
		boats: BoatListing[] | undefined;
		loading: boolean;
	}

	let { boats, loading }: Props = $props();

	const visibleBoats = $derived((boats ?? []).slice(0, 6));
</script>

<Card data-testid="similar-boats" class="hover:shadow-md transition-shadow duration-300">
	<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-4">Similar Boats</h2>
	{#if loading}
		<div class="flex gap-4 overflow-x-auto pb-2 -mx-2 px-2 snap-x snap-mandatory">
			{#each Array(3) as _}
				<div class="rounded-xl border border-border overflow-hidden flex-none w-64 snap-start">
					<div class="aspect-boat bg-accent animate-pulse"></div>
					<div class="p-4 space-y-2">
						<div class="h-4 bg-accent animate-pulse rounded w-3/4"></div>
						<div class="h-3 bg-accent animate-pulse rounded w-1/2"></div>
						<div class="flex justify-between mt-2">
							<div class="h-5 bg-accent animate-pulse rounded w-1/3"></div>
							<div class="h-4 bg-accent animate-pulse rounded w-1/6"></div>
						</div>
					</div>
				</div>
			{/each}
		</div>
	{:else if visibleBoats.length > 0}
		<div class="flex gap-4 overflow-x-auto pb-2 -mx-2 px-2 snap-x snap-mandatory">
			{#each visibleBoats as similarBoat (similarBoat.id)}
				<a
					href="/app/boat-listings/{similarBoat.id}"
					class="block group flex-none w-64 snap-start"
				>
					<Card class="h-full hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
						<div class="aspect-boat overflow-hidden rounded-t-xl">
							{#if similarBoat.mainImageUrl}
								<img
									src={similarBoat.mainImageUrl}
									alt="{similarBoat.make} {similarBoat.model}"
									class="w-full h-full object-cover transition-transform duration-300 group-hover:scale-105"
									loading="lazy"
									decoding="async"
								/>
							{:else}
								<div
									class="w-full h-full bg-neutral-200 dark:bg-neutral-700 flex items-center justify-center"
								>
									<Anchor class="w-12 h-12 text-neutral-400" />
								</div>
							{/if}
						</div>
						<div class="p-4">
							<h3
								class="font-medium text-neutral-900 dark:text-white group-hover:text-ocean-600 dark:group-hover:text-ocean-400 transition-colors line-clamp-1"
							>
								{similarBoat.year} {similarBoat.make} {similarBoat.model}
							</h3>
							<p class="text-sm text-neutral-600 dark:text-neutral-400 line-clamp-1">
								{similarBoat.city}, {similarBoat.state}
							</p>
							<div class="mt-2 flex items-center justify-between">
								<span class="text-lg font-bold text-neutral-900 dark:text-white">
									${similarBoat.price?.toLocaleString() || 'Price on request'}
								</span>
								<span class="text-sm text-neutral-600 dark:text-neutral-400">
									{similarBoat.lengthOverall}'
								</span>
							</div>
						</div>
					</Card>
				</a>
			{/each}
		</div>
	{:else}
		<p class="text-neutral-500 dark:text-neutral-400 italic text-sm">
			No similar boats found for this listing.
		</p>
	{/if}
</Card>
