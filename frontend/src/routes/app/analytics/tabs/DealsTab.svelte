<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { Sparkles, Tag, Anchor, Clock, Heart } from '@lucide/svelte';
	import { dealsStore } from '$lib/stores/analytics/dealsStore.svelte';
	import { formatPriceCompact } from '$lib/utils/boat';
	import ChartShell from '$lib/components/analytics/ChartShell.svelte';
	import DealInsightDrawer from '$lib/components/analytics/DealInsightDrawer.svelte';
	import TrustBadge from '$lib/components/analytics/TrustBadge.svelte';
	import type { TopDealDto } from '$lib/stores/analytics/types';
	import {
		DEAL_SCORE_EXCELLENT,
		DEAL_SCORE_GREAT,
		DEAL_SCORE_GOOD
	} from '$lib/constants/scoring';

	let selectedDeal = $state<TopDealDto | null>(null);

	function openDealDrawer(deal: TopDealDto) {
		selectedDeal = deal;
	}

	function closeDealDrawer() {
		selectedDeal = null;
	}

	const leaderboard = $derived(dealsStore.leaderboard);
	const recommendations = $derived(dealsStore.recommendations);
	const leaderboardState = $derived(dealsStore.leaderboardState);
	const recommendationState = $derived(dealsStore.recommendationState);

	onMount(() => {
		void dealsStore.loadAll();
	});

	function scoreClasses(score: number): string {
		// Bucketing matches backend Constants/DealScoreThresholds.cs so the
		// leaderboard badges agree with the deal-filter dropdown and the
		// per-listing BoatCard badge.
		if (score >= DEAL_SCORE_EXCELLENT) return 'bg-green-600 text-white';
		if (score >= DEAL_SCORE_GREAT) return 'bg-green-500 text-white';
		if (score >= DEAL_SCORE_GOOD) return 'bg-amber-500 text-white';
		return 'bg-neutral-400 text-white';
	}

	function fmtDays(n: number): string {
		if (n < 30) return `${n}d listed`;
		if (n < 365) return `${Math.round(n / 30)}mo listed`;
		return `${(n / 365).toFixed(1)}y listed`;
	}
</script>

<div class="space-y-6">
	<!-- Deal Leaderboard -->
	<ChartShell
		title="Deal Leaderboard"
		subtitle="Top-scored active listings, ranked by persisted DealScore"
		height={400}
		loading={leaderboardState.loading}
		error={leaderboardState.error}
		empty={!leaderboardState.loading && !leaderboardState.error && leaderboard.length === 0}
		emptyTitle="No deals in the leaderboard yet"
		emptyBody="The leaderboard only includes active listings with a persisted deal score. If a listing detail page shows a score but it's missing here, the listing may be inactive or its score hasn't been re-aggregated yet — admins can hit ‘Warm up analytics’ above to recompute."
		emptyIcon={Tag}
		onRetry={() => dealsStore.loadLeaderboard()}
		attribution={{
			source: 'BoatListings.DealScore (active, top-N)',
			sampleSize: leaderboard.length,
			methodology: 'Sorted by persisted DealScore desc; price-reduction flag derived from PriceHistories ≤30d',
			computedAt: new Date()
		}}
	>
		<div class="grid grid-cols-1 md:grid-cols-2 gap-3">
			{#each leaderboard as deal (deal.boatListingId)}
				<button
					type="button"
					onclick={() => openDealDrawer(deal)}
					class="text-left flex gap-3 p-3 rounded-lg border border-neutral-200 dark:border-neutral-700 hover:border-ocean-400 dark:hover:border-ocean-500 hover:shadow-md transition-all bg-white dark:bg-neutral-800"
				>
					{#if deal.primaryImageUrl}
						<img
							src={deal.primaryImageUrl}
							alt=""
							class="w-24 h-20 rounded object-cover bg-neutral-100 dark:bg-neutral-700 flex-shrink-0"
							loading="lazy"
						/>
					{:else}
						<div class="w-24 h-20 rounded bg-neutral-100 dark:bg-neutral-700 flex items-center justify-center flex-shrink-0">
							<Anchor class="w-6 h-6 text-neutral-400" />
						</div>
					{/if}
					<div class="flex-1 min-w-0 flex flex-col">
						<div class="flex items-start justify-between gap-2">
							<h3 class="text-sm font-semibold text-neutral-900 dark:text-white truncate flex items-center gap-1.5">
								{[deal.year, deal.make, deal.model].filter(Boolean).join(' ') || deal.title}
								<TrustBadge score={deal.authenticityScore} />
							</h3>
							<span
								class="flex-shrink-0 inline-flex items-center justify-center min-w-[2.5rem] px-2 py-0.5 rounded text-xs font-bold tabular-nums {scoreClasses(deal.dealScore)}"
								title="Deal score"
							>
								{Math.round(deal.dealScore)}
							</span>
						</div>
						<div class="text-xs text-neutral-500 dark:text-neutral-400 mt-0.5 inline-flex items-center gap-1">
							<Clock class="w-3 h-3" /> {fmtDays(deal.daysOnMarket)}
							{#if deal.lengthOverall}
								<span>• {deal.lengthOverall}ft</span>
							{/if}
						</div>
						<div class="mt-auto pt-1.5 flex items-end justify-between">
							<div class="text-base font-bold text-neutral-900 dark:text-white tabular-nums">
								{formatPriceCompact(deal.price)}
							</div>
							{#if deal.pricePerFoot}
								<div class="text-xs text-neutral-500 dark:text-neutral-400 tabular-nums">
									${Math.round(deal.pricePerFoot).toLocaleString()}/ft
								</div>
							{/if}
						</div>
						{#if deal.hasRecentPriceReduction}
							<div class="text-xs text-green-600 dark:text-green-400 mt-1">
								↓ Recent price reduction
							</div>
						{/if}
					</div>
				</button>
			{/each}
		</div>
	</ChartShell>

	<!-- Personal Recommendations -->
	<ChartShell
		title="Picks for You"
		subtitle="Personalized recommendations from your browsing and saved searches, ranked by relevance"
		height={320}
		loading={recommendationState.loading}
		error={recommendationState.error}
		empty={!recommendationState.loading && !recommendationState.error && recommendations.length === 0}
		emptyTitle="No personalized picks yet"
		emptyBody="Favorite a few boats or save a search and the recommender will surface listings matching your taste. Picks refresh as you interact — there's no waiting period."
		emptyIcon={Heart}
		onRetry={() => dealsStore.loadRecommendations()}
		attribution={{
			source: 'SemanticIntelligenceManager.GetPersonalizedRecommendationsAsync',
			sampleSize: recommendations.length,
			methodology: 'Collaborative-filter + taste vector blend; ranked by relevanceScore',
			computedAt: new Date()
		}}
	>
		<div class="flex gap-3 overflow-x-auto pb-2 -mx-1 px-1">
			{#each recommendations as rec (rec.itemId)}
				<button
					type="button"
					onclick={() => goto(`/app/boat-listings/${rec.itemId}`)}
					class="flex-shrink-0 w-56 text-left rounded-lg border border-neutral-200 dark:border-neutral-700 hover:border-ocean-400 dark:hover:border-ocean-500 hover:shadow-md transition-all bg-white dark:bg-neutral-800 overflow-hidden"
				>
					{#if rec.boatListing?.mainImageUrl}
						<img
							src={rec.boatListing.mainImageUrl}
							alt=""
							class="w-full h-32 object-cover bg-neutral-100 dark:bg-neutral-700"
							loading="lazy"
						/>
					{:else}
						<div class="w-full h-32 bg-neutral-100 dark:bg-neutral-700 flex items-center justify-center">
							<Anchor class="w-8 h-8 text-neutral-400" />
						</div>
					{/if}
					<div class="p-3">
						<div class="flex items-start justify-between gap-2">
							<h4 class="text-sm font-semibold text-neutral-900 dark:text-white truncate">
								{[rec.boatData?.make, rec.boatData?.model].filter(Boolean).join(' ') ||
									`Listing #${rec.itemId}`}
							</h4>
							<span
								class="flex-shrink-0 inline-flex items-center px-1.5 py-0.5 rounded text-[10px] font-bold tabular-nums bg-ocean-100 text-ocean-800 dark:bg-ocean-900/30 dark:text-ocean-300"
							>
								{Math.round((rec.relevanceScore ?? 0) * 100)}%
							</span>
						</div>
						{#if rec.boatData?.price}
							<div class="text-sm font-bold text-neutral-900 dark:text-white tabular-nums mt-1">
								{formatPriceCompact(rec.boatData.price)}
							</div>
						{/if}
						{#if rec.recommendationReasons?.[0]?.reasonType}
							<div class="text-[11px] text-neutral-500 dark:text-neutral-400 mt-1.5 inline-flex items-center gap-1">
								<Sparkles class="w-3 h-3" />
								{rec.recommendationReasons[0].reasonType}
							</div>
						{/if}
					</div>
				</button>
			{/each}
		</div>
	</ChartShell>
</div>

<!-- Deal Insight Drawer (opens when a leaderboard card is clicked) -->
<DealInsightDrawer deal={selectedDeal} onClose={closeDealDrawer} />
