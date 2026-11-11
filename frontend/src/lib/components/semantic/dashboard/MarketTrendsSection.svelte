<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Button } from '$lib/components/ui/button';
	import {
		Activity, DollarSign, Gauge, Lightbulb, CheckCircle, ArrowUpRight,
		Eye, AlertTriangle, ChevronUp, ChevronDown, Target
	} from '@lucide/svelte';
	import { getTrendIcon, getTrendColor, getDemandBadgeVariant } from './marketHelpers';

	interface MarketInsightsLike {
		marketTrend?: string;
		priceMovement?: string;
		demandIndicator?: string;
		topInsights?: string[];
		keyOpportunities?: string[];
		watchItems?: string[];
	}

	interface Props {
		insights: MarketInsightsLike;
	}

	let { insights }: Props = $props();

	let showAllInsights = $state(false);
	let showAllOpportunities = $state(false);
</script>

<div class="grid grid-cols-1 lg:grid-cols-3 gap-6">
	<!-- Market Trends Card -->
	<Card class="lg:col-span-2">
		<CardHeader>
			<CardTitle class="flex items-center gap-2">
				<Activity class="h-5 w-5 text-blue-600" />
				Market Trends
			</CardTitle>
		</CardHeader>
		<CardContent class="space-y-4">
			{@const TrendIcon = getTrendIcon(insights.marketTrend)}
			<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
				<div class="p-4 bg-muted rounded-lg hover:shadow-md transition-shadow duration-300">
					<div class="flex items-center gap-2 mb-2">
						<TrendIcon class="h-5 w-5 {getTrendColor(insights.marketTrend)}" />
						<span class="text-sm text-muted-foreground">Market Trend</span>
					</div>
					<p class="font-semibold {getTrendColor(insights.marketTrend)}">{insights.marketTrend || 'Stable'}</p>
				</div>

				<div class="p-4 bg-muted rounded-lg hover:shadow-md transition-shadow duration-300">
					<div class="flex items-center gap-2 mb-2">
						<DollarSign class="h-5 w-5 text-green-600" />
						<span class="text-sm text-muted-foreground">Price Movement</span>
					</div>
					<p class="font-semibold {getTrendColor(insights.priceMovement)}">{insights.priceMovement || 'Stable'}</p>
				</div>

				<div class="p-4 bg-muted rounded-lg hover:shadow-md transition-shadow duration-300">
					<div class="flex items-center gap-2 mb-2">
						<Gauge class="h-5 w-5 text-purple-600" />
						<span class="text-sm text-muted-foreground">Demand Level</span>
					</div>
					<Badge variant={getDemandBadgeVariant(insights.demandIndicator)}>
						{insights.demandIndicator || 'Unknown'}
					</Badge>
				</div>
			</div>

			{#if insights.topInsights && insights.topInsights.length > 0}
				<div class="space-y-2">
					<p class="font-medium flex items-center gap-2">
						<Lightbulb class="h-4 w-4 text-yellow-600" />
						Key Insights
					</p>
					<div class="space-y-2">
						{#each (showAllInsights ? insights.topInsights : insights.topInsights.slice(0, 3)) as insight}
							<div class="flex items-start gap-2 p-2 bg-yellow-50 rounded-lg border border-yellow-200 hover:bg-yellow-100/70 transition-colors duration-200">
								<CheckCircle class="h-4 w-4 text-yellow-600 mt-0.5 flex-shrink-0" />
								<p class="text-sm">{insight}</p>
							</div>
						{/each}
					</div>
					{#if insights.topInsights.length > 3}
						<Button variant="ghost" size="sm" onclick={() => showAllInsights = !showAllInsights}>
							{#if showAllInsights}
								<ChevronUp class="h-4 w-4 mr-1" />
								Show Less
							{:else}
								<ChevronDown class="h-4 w-4 mr-1" />
								Show All ({insights.topInsights.length})
							{/if}
						</Button>
					{/if}
				</div>
			{/if}
		</CardContent>
	</Card>

	<!-- Opportunities & Watchlist -->
	<Card>
		<CardHeader>
			<CardTitle class="flex items-center gap-2">
				<Target class="h-5 w-5 text-green-600" />
				Opportunities
			</CardTitle>
		</CardHeader>
		<CardContent class="space-y-4">
			{#if insights.keyOpportunities && insights.keyOpportunities.length > 0}
				<div class="space-y-2">
					{#each (showAllOpportunities ? insights.keyOpportunities : insights.keyOpportunities.slice(0, 3)) as opportunity}
						<div class="flex items-start gap-2 p-2 bg-green-50 rounded-lg border border-green-200 hover:bg-green-100/70 transition-colors duration-200">
							<ArrowUpRight class="h-4 w-4 text-green-600 mt-0.5 flex-shrink-0" />
							<p class="text-sm">{opportunity}</p>
						</div>
					{/each}
					{#if insights.keyOpportunities.length > 3}
						<Button variant="ghost" size="sm" onclick={() => showAllOpportunities = !showAllOpportunities}>
							{#if showAllOpportunities}
								Show Less
							{:else}
								+{insights.keyOpportunities.length - 3} more
							{/if}
						</Button>
					{/if}
				</div>
			{:else}
				<p class="text-sm text-muted-foreground">No opportunities identified yet. As more listings are collected and analyzed, investment opportunities will appear here.</p>
			{/if}

			{#if insights.watchItems && insights.watchItems.length > 0}
				<div class="space-y-2 pt-4 border-t">
					<p class="font-medium flex items-center gap-2 text-orange-600">
						<Eye class="h-4 w-4" />
						Watch List
					</p>
					{#each insights.watchItems.slice(0, 3) as item}
						<div class="flex items-start gap-2 p-2 bg-orange-50 rounded-lg border border-orange-200 hover:bg-orange-100/70 transition-colors duration-200">
							<AlertTriangle class="h-4 w-4 text-orange-600 mt-0.5 flex-shrink-0" />
							<p class="text-sm">{item}</p>
						</div>
					{/each}
				</div>
			{/if}
		</CardContent>
	</Card>
</div>
