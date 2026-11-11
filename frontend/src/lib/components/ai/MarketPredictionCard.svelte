<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { formatDate as formatDateUtil } from '$lib/utils/dateUtils';
	import { TrendingUp, TrendingDown, Minus, DollarSign, Target } from '@lucide/svelte';
	import { formatDealScore } from '$lib/utils/scoring/dealScore';

	interface MarketPrediction {
		boatId: number;
		estimatedMarketValue: number;
		currentListingPrice: number;
		priceDifference: number;
		priceDifferencePercent: number;
		dealScore: number;
		dealRating: string;
		marketPosition: string;
		comparableBoatsCount: number;
		marketTrend: string;
		confidenceScore: number;
		factors: string[];
		analysisDate: string;
	}

	interface Props {
		prediction: MarketPrediction | null;
		loading?: boolean;
	}

	let { prediction, loading = false }: Props = $props();

	const FACTOR_MAX_LENGTH = 200;

	const getDealColor = (score: number) => {
		if (score >= 80) return 'text-green-600 dark:text-green-400';
		if (score >= 60) return 'text-blue-600 dark:text-blue-400';
		if (score >= 40) return 'text-yellow-600 dark:text-yellow-400';
		return 'text-red-600 dark:text-red-400';
	};

	const getDealBadgeVariant = (rating: string): 'default' | 'secondary' | 'destructive' | 'outline' => {
		switch (rating) {
			case 'A':
				return 'default';
			case 'B':
				return 'secondary';
			case 'C':
				return 'outline';
			default:
				return 'destructive';
		}
	};

	const formatCurrency = (value: number | null | undefined) => {
		if (!value || value === 0) return 'N/A';
		return new Intl.NumberFormat('en-US', {
			style: 'currency',
			currency: 'USD',
			maximumFractionDigits: 0
		}).format(value);
	};

	const formatCurrencyDiff = (value: number) => {
		const sign = value >= 0 ? '+' : '';
		return `${sign}${new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 0 }).format(value)}`;
	};

	const formatPercent = (value: number) => {
		const sign = value >= 0 ? '+' : '';
		return `${sign}${value.toFixed(1)}%`;
	};

	function capitalize(text: string): string {
		if (!text) return '';
		return text.charAt(0).toUpperCase() + text.slice(1);
	}

	function truncateFactor(text: string): string {
		if (text.length <= FACTOR_MAX_LENGTH) return text;
		return text.slice(0, FACTOR_MAX_LENGTH).trimEnd() + '...';
	}

	function parseFactor(text: string): { label: string; value: string } | null {
		const colonIdx = text.indexOf(':');
		if (colonIdx > 0 && colonIdx < 40) {
			return { label: text.slice(0, colonIdx).trim(), value: text.slice(colonIdx + 1).trim() };
		}
		return null;
	}

	const formatDate = (dateStr: string | null | undefined) => {
		const result = formatDateUtil(dateStr);
		return result === 'N/A' || result === 'Invalid date' ? 'Recent' : result;
	};

	function getTrendLower(trend: string): string {
		return trend?.toLowerCase() ?? '';
	}

	const getScoreBarColor = (score: number) => {
		if (score >= 80) return 'bg-green-500';
		if (score >= 60) return 'bg-blue-500';
		if (score >= 40) return 'bg-yellow-500';
		return 'bg-red-500';
	};
</script>

{#if loading}
	<!-- Skeleton loader -->
	<div class="space-y-4 animate-pulse">
		<div class="text-center p-4">
			<div class="h-7 bg-muted rounded w-40 mx-auto"></div>
			<div class="h-3 bg-muted rounded w-28 mx-auto mt-2"></div>
		</div>
		<div class="grid grid-cols-2 gap-4">
			<div class="p-3 border rounded-lg">
				<div class="h-3 bg-muted rounded w-20 mb-2"></div>
				<div class="h-6 bg-muted rounded w-28"></div>
			</div>
			<div class="p-3 border rounded-lg">
				<div class="h-3 bg-muted rounded w-20 mb-2"></div>
				<div class="h-6 bg-muted rounded w-28"></div>
			</div>
		</div>
		<div class="h-16 bg-muted rounded"></div>
	</div>
{:else if prediction}
	<div class="space-y-4">
		<!-- Market Position + Rating -->
		<div class="flex items-center justify-between">
			<div>
				<p class="text-2xl font-bold {getDealColor(prediction.dealScore)}">
					{capitalize(prediction.marketPosition)}
				</p>
				<p class="text-sm text-muted-foreground mt-0.5">
					Deal Score: {formatDealScore(prediction.dealScore) ?? '—'}
				</p>
			</div>
			<Badge variant={getDealBadgeVariant(prediction.dealRating)}>
				{prediction.dealRating} Rating
			</Badge>
		</div>

		<!-- Confidence Bar -->
		<div class="space-y-1">
			<div class="flex justify-between text-xs">
				<span class="text-muted-foreground">Confidence</span>
				<span class="font-medium">{prediction.confidenceScore}%</span>
			</div>
			<div class="h-1.5 bg-muted rounded-full overflow-hidden">
				<div class="h-full rounded-full transition-all duration-500 {getScoreBarColor(prediction.confidenceScore)}" style="width: {prediction.confidenceScore}%"></div>
			</div>
		</div>

		<!-- Price Comparison -->
		{#if prediction.currentListingPrice > 0 || prediction.estimatedMarketValue > 0}
			<div class="grid grid-cols-2 gap-3">
				<div class="p-3 border rounded-lg bg-muted/20 dark:bg-muted/10">
					<div class="flex items-center gap-1 text-xs text-muted-foreground mb-1">
						<DollarSign class="h-3.5 w-3.5" />
						Listed Price
					</div>
					<p class="text-lg font-bold">{formatCurrency(prediction.currentListingPrice)}</p>
				</div>
				<div class="p-3 border rounded-lg bg-muted/20 dark:bg-muted/10">
					<div class="flex items-center gap-1 text-xs text-muted-foreground mb-1">
						<Target class="h-3.5 w-3.5" />
						Market Value
					</div>
					<p class="text-lg font-bold">{formatCurrency(prediction.estimatedMarketValue)}</p>
				</div>
			</div>
		{/if}

		<!-- Price Difference + Market Trend -->
		<div class="flex items-center justify-between p-3 bg-muted/30 dark:bg-muted/20 rounded-lg">
			<div>
				<p class="text-xs text-muted-foreground">Price vs Market</p>
				<p class="text-lg font-bold {prediction.priceDifferencePercent > 0 ? 'text-red-600 dark:text-red-400' : 'text-green-600 dark:text-green-400'}">
					{formatPercent(prediction.priceDifferencePercent)}
				</p>
				{#if prediction.priceDifference && prediction.priceDifference !== 0}
					<p class="text-xs {prediction.priceDifference > 0 ? 'text-red-500 dark:text-red-400' : 'text-green-500 dark:text-green-400'}">
						{formatCurrencyDiff(prediction.priceDifference)}
					</p>
				{/if}
			</div>
			<div class="text-right">
				<p class="text-xs text-muted-foreground">Market Trend</p>
				<div class="flex items-center gap-1">
					{#if getTrendLower(prediction.marketTrend) === 'rising' || getTrendLower(prediction.marketTrend) === 'increasing'}
						<TrendingUp class="h-4 w-4 text-green-600 dark:text-green-400" />
					{:else if getTrendLower(prediction.marketTrend) === 'declining' || getTrendLower(prediction.marketTrend) === 'decreasing'}
						<TrendingDown class="h-4 w-4 text-red-600 dark:text-red-400" />
					{:else}
						<Minus class="h-4 w-4 text-muted-foreground" />
					{/if}
					<span class="font-medium text-sm">{capitalize(prediction.marketTrend)}</span>
				</div>
			</div>
		</div>

		<!-- Key Factors -->
		{#if prediction.factors && prediction.factors.length > 0}
			<div class="space-y-2">
				<p class="font-medium text-sm">Key Factors</p>
				<ul class="space-y-1.5">
					{#each prediction.factors as factor}
						{@const parsed = parseFactor(factor)}
						{#if parsed}
							<li class="flex items-start gap-2 text-sm p-1.5 bg-muted/30 rounded">
								<span class="text-blue-600 dark:text-blue-400 font-medium whitespace-nowrap">{parsed.label}:</span>
								<span class="text-muted-foreground">{truncateFactor(parsed.value)}</span>
							</li>
						{:else}
							<li class="flex items-start gap-2 text-sm">
								<span class="text-blue-600 dark:text-blue-400">•</span>
								<span>{truncateFactor(factor)}</span>
							</li>
						{/if}
					{/each}
				</ul>
			</div>
		{/if}

		<!-- Footer Info -->
		<div class="flex items-center justify-between text-xs text-muted-foreground pt-2 border-t">
			<span>
				{#if prediction.comparableBoatsCount > 0}
					Based on {prediction.comparableBoatsCount} comparable boats
				{:else}
					Market analysis
				{/if}
			</span>
			<span>{formatDate(prediction.analysisDate)}</span>
		</div>
	</div>
{:else}
	<div class="flex flex-col items-center justify-center py-8 text-muted-foreground">
		<TrendingUp class="h-8 w-8 mb-2 opacity-40" />
		<p class="text-sm">No market prediction available</p>
	</div>
{/if}
