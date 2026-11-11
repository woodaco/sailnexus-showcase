<script lang="ts">
	import { TrendingUp, TrendingDown, Compass, Star, TrendingDown as PriceDown, Info, Heart, Eye, Trophy } from '@lucide/svelte';
	import type { BoatListing, DealAnalysisResult } from '$lib/types/boat';
	import Button from '$lib/components/ui/Button.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import { formatPriceCompact } from '$lib/utils/boat';

	type DealListing = BoatListing & {
		location?: string;
		dealAnalysis?: DealAnalysisResult | null;
	};

	interface Props {
		deal: DealListing;
		onView: (boatId: number) => void;
		onFavorite: (boatId: number) => void;
		onExplain: (deal: DealListing) => void;
	}

	let { deal, onView, onFavorite, onExplain }: Props = $props();

	function getDealScoreClass(score: number): string {
		if (score >= 90) return 'text-green-700 dark:text-green-300 bg-green-100 dark:bg-green-900/30';
		if (score >= 80) return 'text-blue-700 dark:text-blue-300 bg-blue-100 dark:bg-blue-900/30';
		if (score >= 70) return 'text-purple-700 dark:text-purple-300 bg-purple-100 dark:bg-purple-900/30';
		if (score >= 60) return 'text-yellow-700 dark:text-yellow-300 bg-yellow-100 dark:bg-yellow-900/30';
		return 'text-neutral-700 dark:text-neutral-300 bg-neutral-100 dark:bg-neutral-900/30';
	}

	function getDealBadgeText(score: number): string {
		if (score >= 90) return '🔥 AMAZING DEAL';
		if (score >= 80) return '⭐ EXCELLENT';
		if (score >= 70) return '✨ GREAT';
		if (score >= 60) return '👍 GOOD';
		return 'FAIR';
	}

	function formatPrice(price: number) {
		return formatPriceCompact(price, deal.currency);
	}

	function formatPercent(value: number): string {
		return `${value > 0 ? '+' : ''}${value.toFixed(1)}%`;
	}

	const analysis = $derived(deal.dealAnalysis);
</script>

<Card class="hover:-translate-y-1 hover:shadow-xl transition-all duration-300 cursor-pointer" data-testid="deal-card">
	<div class="p-6">
		<div class="flex flex-col md:flex-row gap-6">
			<!-- Image -->
			<div class="md:w-1/3">
				{#if deal.mainImageUrl}
					<img
						src={deal.mainImageUrl}
						alt="{deal.year} {deal.make} {deal.model}"
						class="w-full h-48 object-cover rounded-lg"
					/>
				{:else}
					<div class="w-full h-48 bg-neutral-200 dark:bg-neutral-700 rounded-lg flex items-center justify-center">
						<Compass class="w-16 h-16 text-neutral-400" />
					</div>
				{/if}

				{#if analysis}
					<div class="mt-3">
						<button type="button"
							onclick={(e) => { e.stopPropagation(); onExplain(deal); }}
							class="w-full flex items-center justify-center space-x-2 p-3 rounded-lg {getDealScoreClass(analysis.dealScore)} hover:scale-110 hover:shadow-lg transition-all duration-200 cursor-pointer"
							data-testid="deal-score-badge"
							title="Click for detailed deal breakdown"
						>
							<Trophy class="w-5 h-5" />
							<div class="text-center">
								<div class="font-bold text-lg">{analysis.dealScore}</div>
								<div class="text-xs font-medium">{getDealBadgeText(analysis.dealScore)}</div>
							</div>
						</button>
						<p class="text-xs text-center text-muted-foreground mt-1">Click for breakdown</p>
					</div>
				{/if}
			</div>

			<!-- Details -->
			<div class="md:w-2/3">
				<div class="flex items-start justify-between mb-4">
					<div>
						<h3 class="text-2xl font-bold text-neutral-900 dark:text-white mb-1" data-testid="deal-title">
							{deal.year} {deal.make} {deal.model}
						</h3>
						<p class="text-sm text-neutral-600 dark:text-neutral-400">
							{deal.lengthOverall ? `${deal.lengthOverall}ft` : ''}
							{deal.location ? ` • ${deal.location}` : ''}
						</p>
					</div>
					<div class="text-right">
						<div class="text-2xl font-bold text-ocean-600 dark:text-ocean-400" data-testid="deal-price">
							{formatPrice(deal.price)}
						</div>
						{#if analysis?.pricePerFoot}
							<div class="text-sm text-neutral-600 dark:text-neutral-400">
								{formatPrice(analysis.pricePerFoot)}/ft
							</div>
						{/if}
					</div>
				</div>

				{#if analysis}
					<div class="grid grid-cols-2 md:grid-cols-3 gap-4 mb-4">
						{#if analysis.priceVsMarket}
							<div class="bg-neutral-50 dark:bg-neutral-800 rounded-lg p-3">
								<div class="flex items-center space-x-2 mb-1">
									{#if analysis.priceVsMarket < 0}
										<TrendingDown class="w-4 h-4 text-green-600" />
									{:else}
										<TrendingUp class="w-4 h-4 text-red-600" />
									{/if}
									<span class="text-xs font-medium text-neutral-600 dark:text-neutral-400">vs Market</span>
								</div>
								<div class="font-bold {analysis.priceVsMarket < 0 ? 'text-green-600' : 'text-red-600'}">
									{formatPercent(analysis.priceVsMarket)}
								</div>
							</div>
						{/if}

						{#if analysis.priceChangePercent}
							<div class="bg-neutral-50 dark:bg-neutral-800 rounded-lg p-3">
								<div class="flex items-center space-x-2 mb-1">
									<PriceDown class="w-4 h-4 text-purple-600" />
									<span class="text-xs font-medium text-neutral-600 dark:text-neutral-400">Price Change</span>
								</div>
								<div class="font-bold {analysis.priceChangePercent < 0 ? 'text-green-600' : 'text-neutral-900 dark:text-neutral-100'}">
									{formatPercent(analysis.priceChangePercent)}
								</div>
							</div>
						{/if}

						{#if analysis.hasRecentPriceReduction}
							<div class="bg-gradient-to-r from-purple-50 to-purple-100 dark:from-purple-900/20 dark:to-purple-800/20 rounded-lg p-3">
								<div class="flex items-center space-x-2">
									<Star class="w-4 h-4 text-purple-600" />
									<span class="text-xs font-bold text-purple-800 dark:text-purple-300">RECENT DROP!</span>
								</div>
							</div>
						{/if}
					</div>

					{#if analysis.analysis}
						<div class="bg-blue-50 dark:bg-blue-900/20 rounded-lg p-4 mb-4" data-testid="deal-ai-insight">
							<div class="flex items-start space-x-2">
								<Info class="w-5 h-5 text-blue-600 flex-shrink-0 mt-0.5" />
								<div>
									<p class="text-sm font-medium text-blue-900 dark:text-blue-100 mb-1">AI Insight</p>
									<p class="text-sm text-blue-800 dark:text-blue-200">{analysis.analysis}</p>
								</div>
							</div>
						</div>
					{/if}
				{/if}

				<div class="flex items-center space-x-3">
					<Button onclick={() => onView(deal.id)} variant="primary" class="flex-1 active:scale-[0.97] transition-transform duration-150" data-testid="deal-view-details">
						<Eye class="w-4 h-4 mr-2" />
						View Details
					</Button>
					<Button onclick={() => onFavorite(deal.id)} variant="outline" class="active:scale-[0.9] transition-transform duration-150" data-testid="deal-add-favorite">
						<Heart class="w-4 h-4" />
					</Button>
				</div>
			</div>
		</div>
	</div>
</Card>
