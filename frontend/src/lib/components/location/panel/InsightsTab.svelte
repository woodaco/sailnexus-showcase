<script lang="ts">
	import type {
		SeasonalLocationInsightsDto,
		UserLocationPreferencesDto
	} from '$lib/types/locationIntelligence';
	import { Star, Zap, Info } from '@lucide/svelte';
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import { formatPrice } from '$lib/types/boat';

	interface Props {
		seasonalInsights: SeasonalLocationInsightsDto | null;
		userPreferences: UserLocationPreferencesDto | null;
		isLoading: boolean;
		onReload: () => void;
	}

	let { seasonalInsights, userPreferences, isLoading, onReload }: Props = $props();
</script>

{#if isLoading}
	<div class="flex items-center justify-center py-8">
		<LoadingSpinner size="md" />
		<span class="ml-3">Loading insights...</span>
	</div>
{:else if seasonalInsights}
	<div class="space-y-4">
		<Card.Root
			class="p-4 bg-gradient-to-br from-blue-50 to-indigo-50 dark:from-blue-950/30 dark:to-indigo-950/30"
		>
			<div class="flex items-center gap-3 mb-3">
				<div class="p-2 bg-blue-100 dark:bg-blue-900 rounded-lg">
					<Star class="w-5 h-5 text-blue-600" />
				</div>
				<div>
					<h4 class="font-semibold">Current Season: {seasonalInsights.currentSeason}</h4>
					<p class="text-sm text-muted-foreground">
						Season {seasonalInsights.seasonalDemandMultiplier}x demand multiplier
					</p>
				</div>
			</div>

			{#if seasonalInsights.currentSeasonAdvice}
				<p class="text-sm">{seasonalInsights.currentSeasonAdvice}</p>
			{/if}
		</Card.Root>

		{#if seasonalInsights.bestBuyingSeason}
			<div>
				<h4 class="font-semibold mb-3">Optimal Buying Timeline</h4>
				<div class="p-4 border rounded-lg bg-green-50 border-green-200">
					<div class="flex items-center gap-2 mb-2">
						<Zap class="w-4 h-4 text-green-600" />
						<span class="font-medium text-green-800"
							>Best Season: {seasonalInsights.bestBuyingSeason}</span
						>
					</div>
					{#if seasonalInsights.worstBuyingSeason}
						<div class="text-sm text-green-700">
							Avoid: {seasonalInsights.worstBuyingSeason}
						</div>
					{/if}
				</div>
			</div>
		{/if}

		{#if userPreferences}
			<div>
				<h4 class="font-semibold mb-3">Your Location Preferences</h4>
				<div class="grid grid-cols-1 md:grid-cols-2 gap-4 text-sm">
					<div>
						<div class="text-muted-foreground">Max Travel Distance</div>
						<div class="font-medium">{userPreferences.maxTravelDistance || 500} miles</div>
					</div>
					<div>
						<div class="text-muted-foreground">Travel Budget</div>
						<div class="font-medium">{formatPrice(userPreferences.travelBudget || 2000)}</div>
					</div>
					{#if userPreferences.preferredStates && userPreferences.preferredStates.length > 0}
						<div class="md:col-span-2">
							<div class="text-muted-foreground mb-1">Preferred States</div>
							<div class="flex flex-wrap gap-1">
								{#each userPreferences.preferredStates as state}
									<Badge variant="outline" class="text-xs">{state}</Badge>
								{/each}
							</div>
						</div>
					{/if}
				</div>
			</div>
		{/if}
	</div>
{:else}
	<div class="text-center py-8 text-muted-foreground">
		<Info class="w-12 h-12 mx-auto mb-4" />
		<p>No insights available</p>
		<Button.Root onclick={onReload} class="mt-3">Load Insights</Button.Root>
	</div>
{/if}
