<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import LocationIntelligencePanel from '$lib/components/location/LocationIntelligencePanel.svelte';
	import InteractiveMap from '$lib/components/map/InteractiveMap.svelte';
	import { Route, Navigation, MapPin } from '@lucide/svelte';
	import type { BoatRecommendationDto } from '$lib/types/recommendations';

	interface Props {
		userLocation: { lat: number; lon: number } | null;
		recommendations: BoatRecommendationDto[];
		onPlanTrip: () => void;
		onSelectBoat: (rec: BoatRecommendationDto) => void;
	}

	const { userLocation, recommendations, onPlanTrip, onSelectBoat }: Props = $props();
</script>

<div class="space-y-6">
	<div class="grid grid-cols-1 lg:grid-cols-3 gap-6">
		<div class="lg:col-span-2">
			<LocationIntelligencePanel
				{userLocation}
				compact={false}
				defaultTab="overview"
			/>
		</div>

		<div class="space-y-6">
			<Card.Root>
				<Card.Header>
					<Card.Title class="flex items-center gap-2">
						<Route class="w-5 h-5" />
						Trip Planning
					</Card.Title>
					<Card.Description>
						Plan visits to multiple recommended boats efficiently
					</Card.Description>
				</Card.Header>
				<Card.Content class="space-y-4">
					<Button.Root onclick={onPlanTrip} class="w-full">
						<Navigation class="w-4 h-4 mr-2" />
						Plan Multi-Boat Trip
					</Button.Root>

					<div class="text-sm text-muted-foreground">
						Optimize your route to visit {recommendations.length} recommended boats
					</div>
				</Card.Content>
			</Card.Root>

			{#if recommendations.length > 0}
				<Card.Root>
					<Card.Header>
						<Card.Title class="flex items-center gap-2">
							<MapPin class="w-5 h-5" />
							Recommendation Locations
						</Card.Title>
					</Card.Header>
					<Card.Content>
						{@const locationCounts = recommendations.reduce((acc, rec) => {
							const location = `${rec.city || 'Unknown'}, ${rec.state || 'Unknown'}`;
							acc[location] = (acc[location] || 0) + 1;
							return acc;
						}, {} as Record<string, number>)}

						<div class="space-y-2">
							{#each Object.entries(locationCounts).slice(0, 5) as [location, count]}
								<div class="flex justify-between items-center">
									<span class="text-sm">{location}</span>
									<Badge variant="secondary">{count}</Badge>
								</div>
							{/each}
						</div>
					</Card.Content>
				</Card.Root>
			{/if}

			{#if userLocation && recommendations.length > 0}
				<Card.Root>
					<Card.Header>
						<Card.Title class="flex items-center gap-2">
							<Navigation class="w-5 h-5" />
							Travel Analysis
						</Card.Title>
					</Card.Header>
					<Card.Content>
						{@const avgDistance = recommendations.reduce((sum, rec) => {
							const distance = rec.latitude && rec.longitude && userLocation ?
								Math.sqrt(Math.pow(rec.latitude - userLocation.lat, 2) + Math.pow(rec.longitude - userLocation.lon, 2)) * 69 : 0;
							return sum + distance;
						}, 0) / recommendations.length}

						<div class="space-y-3">
							<div class="flex justify-between">
								<span class="text-sm text-muted-foreground">Avg Distance:</span>
								<span class="font-medium">{avgDistance.toFixed(0)} mi</span>
							</div>
							<div class="flex justify-between">
								<span class="text-sm text-muted-foreground">Est. Travel Cost:</span>
								<span class="font-medium">${(avgDistance * 0.65).toFixed(0)}</span>
							</div>
						</div>
					</Card.Content>
				</Card.Root>
			{/if}
		</div>
	</div>

	{#if recommendations.length > 0}
		<Card.Root>
			<Card.Header>
				<Card.Title class="flex items-center gap-2">
					<MapPin class="w-5 h-5" />
					Recommendation Map
				</Card.Title>
				<Card.Description>
					Explore recommended boats on an interactive map with location intelligence
				</Card.Description>
			</Card.Header>
			<Card.Content class="p-0">
				<InteractiveMap
					boats={recommendations.map(rec => ({
						id: rec.boatId,
						year: rec.year || 0,
						make: rec.make || '',
						model: rec.model || '',
						price: rec.price,
						city: rec.city || '',
						state: rec.state || '',
						country: rec.country || 'USA',
						latitude: rec.latitude,
						longitude: rec.longitude,
						lengthOverall: rec.lengthOverall,
						mainImageUrl: rec.mainImageUrl,
						imageCount: 0,
						dealScore: rec.recommendationScore || 0,
						lastUpdatedDate: new Date().toISOString(),
						hasPriceReduction: false,
						imageUrls: [],
						createdAt: new Date().toISOString(),
						updatedAt: new Date().toISOString()
					}))}
					height="500px"
					showLocationIntelligence={true}
					{userLocation}
					onBoatSelect={(boat) => {
						const recommendation = recommendations.find(r => r.boatId === boat?.id);
						if (recommendation) onSelectBoat(recommendation);
					}}
				/>
			</Card.Content>
		</Card.Root>
	{/if}
</div>
