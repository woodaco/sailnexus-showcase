<script lang="ts">
	import type { MarketHotspotDto } from '$lib/types/locationIntelligence';
	import { Activity, RefreshCw } from '@lucide/svelte';
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import { cn } from '$lib/utils';
	import { formatPrice } from '$lib/types/boat';

	interface Props {
		marketHotspots: MarketHotspotDto[];
		isLoading: boolean;
		onReload: () => void;
	}

	let { marketHotspots, isLoading, onReload }: Props = $props();

	function formatLocationDistance(distance?: number): string {
		if (!distance) return 'Unknown';
		if (distance < 1) return `${Math.round(distance * 5280)} ft`;
		return `${Math.round(distance)} mi`;
	}
</script>

{#if isLoading}
	<div class="flex items-center justify-center py-8">
		<LoadingSpinner size="md" />
		<span class="ml-3">Loading market data...</span>
	</div>
{:else if marketHotspots.length > 0}
	<div class="space-y-4">
		<div class="flex items-center justify-between">
			<h4 class="font-semibold">Market Hotspots ({marketHotspots.length})</h4>
			<Button.Root variant="outline" size="sm" onclick={onReload}>
				<RefreshCw class="w-4 h-4" />
			</Button.Root>
		</div>

		<div class="space-y-3">
			{#each marketHotspots as hotspot}
				<Card.Root class="p-4">
					<div class="flex items-start justify-between">
						<div class="flex-1">
							<div class="flex items-center gap-2 mb-1">
								<h5 class="font-medium">{hotspot.location}</h5>
								<Badge
									variant="outline"
									class={cn(
										hotspot.marketType === 'Hot Market' && 'border-red-200 text-red-700 bg-red-50',
										hotspot.marketType === 'Balanced Market' &&
											'border-yellow-200 text-yellow-700 bg-yellow-50',
										hotspot.marketType === "Buyer's Market" &&
											'border-green-200 text-green-700 bg-green-50'
									)}
								>
									{hotspot.marketType}
								</Badge>
							</div>

							<div class="grid grid-cols-2 gap-4 text-sm">
								<div>
									<span class="text-muted-foreground">Avg Price:</span>
									<span class="font-medium ml-1">{formatPrice(hotspot.averagePrice)}</span>
								</div>
								<div>
									<span class="text-muted-foreground">Listings:</span>
									<span class="font-medium ml-1">{hotspot.activeListings}</span>
								</div>
								<div>
									<span class="text-muted-foreground">Demand:</span>
									<span class="font-medium ml-1">{Math.round(hotspot.demandScore)}/100</span>
								</div>
								{#if hotspot.distanceFromUser}
									<div>
										<span class="text-muted-foreground">Distance:</span>
										<span class="font-medium ml-1"
											>{formatLocationDistance(hotspot.distanceFromUser)}</span
										>
									</div>
								{/if}
							</div>

							{#if hotspot.insights && hotspot.insights.length > 0}
								<div class="mt-2">
									<div class="text-xs text-muted-foreground mb-1">Key Insight:</div>
									<div class="text-sm">{hotspot.insights[0]}</div>
								</div>
							{/if}
						</div>

						<div class="text-center">
							<div
								class="w-12 h-12 rounded-full bg-gradient-to-br from-blue-100 to-purple-100 flex items-center justify-center"
							>
								<Activity class="w-6 h-6 text-blue-600" />
							</div>
							<div class="text-xs text-muted-foreground mt-1">
								Score: {Math.round(hotspot.demandScore)}
							</div>
						</div>
					</div>
				</Card.Root>
			{/each}
		</div>
	</div>
{:else}
	<div class="text-center py-8 text-muted-foreground">
		<Activity class="w-12 h-12 mx-auto mb-4" />
		<p>No market hotspots available</p>
		<Button.Root onclick={onReload} class="mt-3">Load Market Data</Button.Root>
	</div>
{/if}
