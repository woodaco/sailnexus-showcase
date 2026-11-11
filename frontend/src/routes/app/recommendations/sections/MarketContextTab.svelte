<script lang="ts">
	import { formatPrice } from '$lib/types/boat';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Activity, DollarSign, Gauge, MapPin } from '@lucide/svelte';
	import type { RecommendationResult } from '$lib/types/recommendations';

	interface Props {
		recommendationResult: RecommendationResult | null;
	}

	const { recommendationResult }: Props = $props();
</script>

<div class="space-y-6">
	{#if recommendationResult?.marketContext}
		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
			<Card.Root>
				<Card.Header>
					<Card.Title class="flex items-center gap-2">
						<Activity class="w-5 h-5" />
						Market Overview
					</Card.Title>
				</Card.Header>
				<Card.Content class="space-y-3">
					{#if recommendationResult.marketContext.totalListings !== undefined}
						<div>
							<div class="text-2xl font-bold">{recommendationResult.marketContext.totalListings.toLocaleString()}</div>
							<div class="text-sm text-muted-foreground">Total Listings</div>
						</div>
					{/if}
					{#if recommendationResult.marketContext.averagePrice !== undefined}
						<div>
							<div class="text-2xl font-bold">{formatPrice(recommendationResult.marketContext.averagePrice)}</div>
							<div class="text-sm text-muted-foreground">Average Price</div>
						</div>
					{/if}
					{#if recommendationResult.marketContext.marketTrend}
						<div class="pt-2">
							<Badge variant="outline">{recommendationResult.marketContext.marketTrend}</Badge>
						</div>
					{/if}
				</Card.Content>
			</Card.Root>

			<Card.Root>
				<Card.Header>
					<Card.Title class="flex items-center gap-2">
						<DollarSign class="w-5 h-5" />
						Price Range
					</Card.Title>
				</Card.Header>
				<Card.Content class="space-y-3">
					{#if recommendationResult.marketContext.priceRange?.min !== undefined}
						<div>
							<div class="text-lg font-semibold">{formatPrice(recommendationResult.marketContext.priceRange.min)}</div>
							<div class="text-sm text-muted-foreground">Minimum</div>
						</div>
					{/if}
					{#if recommendationResult.marketContext.priceRange?.max !== undefined}
						<div>
							<div class="text-lg font-semibold">{formatPrice(recommendationResult.marketContext.priceRange.max)}</div>
							<div class="text-sm text-muted-foreground">Maximum</div>
						</div>
					{/if}
				</Card.Content>
			</Card.Root>

			<Card.Root>
				<Card.Header>
					<Card.Title class="flex items-center gap-2">
						<Gauge class="w-5 h-5" />
						Market Conditions
					</Card.Title>
				</Card.Header>
				<Card.Content class="space-y-3">
					{#if recommendationResult.marketContext.seasonalInsights}
						<div>
							<div class="font-medium">{recommendationResult.marketContext.seasonalInsights}</div>
							<div class="text-sm text-muted-foreground">Seasonal</div>
						</div>
					{/if}
					{#if recommendationResult.marketContext.inventoryLevel}
						<div>
							<div class="font-medium">{recommendationResult.marketContext.inventoryLevel}</div>
							<div class="text-sm text-muted-foreground">Inventory</div>
						</div>
					{/if}
					{#if recommendationResult.marketContext.demandIndicators}
						<div>
							<div class="font-medium">{recommendationResult.marketContext.demandIndicators}</div>
							<div class="text-sm text-muted-foreground">Demand</div>
						</div>
					{/if}
				</Card.Content>
			</Card.Root>

			{#if recommendationResult.marketContext.topLocations && recommendationResult.marketContext.topLocations.length > 0}
				<Card.Root class="md:col-span-2 lg:col-span-3">
					<Card.Header>
						<Card.Title class="flex items-center gap-2">
							<MapPin class="w-5 h-5" />
							Top Markets
						</Card.Title>
					</Card.Header>
					<Card.Content>
						<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
							{#each recommendationResult.marketContext.topLocations as location}
								<div class="p-4 bg-muted/50 rounded-lg">
									<div class="font-semibold">{location.location}</div>
									<div class="text-sm text-muted-foreground mt-1">
										{location.count} listings • {formatPrice(location.averagePrice)} avg
									</div>
								</div>
							{/each}
						</div>
					</Card.Content>
				</Card.Root>
			{/if}
		</div>
	{:else}
		<Card.Root class="border-dashed">
			<Card.Content class="p-12 text-center">
				<Activity class="w-16 h-16 text-muted-foreground mx-auto mb-4" />
				<h3 class="text-xl font-semibold mb-2">No Market Context Available</h3>
				<p class="text-muted-foreground">
					Market context will appear here when recommendations are loaded.
				</p>
			</Card.Content>
		</Card.Root>
	{/if}
</div>
