<script lang="ts">
	import { Calendar } from '@lucide/svelte';
	import { marketStore } from '$lib/stores/analytics/marketStore.svelte';
	import ChartShell from '$lib/components/analytics/ChartShell.svelte';

	const seasonal = $derived(marketStore.seasonal);
	const seasonalState = $derived(marketStore.seasonalState);

	// T-0450: backend returns an empty PeakDemandPeriod + bestSellingMonths when
	// it has fewer than 6 distinct months of listing data (degenerate single-
	// month "peak"). Treat that as an empty state on the client too, otherwise
	// we render an empty grid with no signal.
	const hasUsableSeasonalData = $derived(
		!!seasonal &&
			((seasonal.peakDemandPeriod && seasonal.peakDemandPeriod.length > 0) ||
				(seasonal.bestSellingMonths?.length ?? 0) > 0 ||
				(seasonal.priceMultiplier ?? 0) !== 0)
	);
</script>

<ChartShell
	title="Seasonal Patterns"
	subtitle="When buyers and sellers move — and when prices cool off"
	height={240}
	loading={seasonalState.loading}
	error={seasonalState.error}
	empty={!seasonalState.loading && !seasonalState.error && !hasUsableSeasonalData}
	emptyTitle="Not enough seasonal data"
	emptyBody="We need at least 6 distinct months of listing history to surface a reliable seasonal pattern. Once enough historical data accumulates, peak-demand windows and price multipliers will appear here."
	emptyIcon={Calendar}
	onRetry={() => marketStore.loadSeasonalPatterns()}
	attribution={{
		source: 'MarketAnalysisManager.GetSeasonalPatternsAsync (3yr)',
		computedAt: new Date()
	}}
>
	{#if seasonal}
		<div class="grid grid-cols-1 md:grid-cols-3 gap-3">
			{#if seasonal.peakDemandPeriod}
				<div class="p-3 rounded-lg bg-green-50 dark:bg-green-900/20 border border-green-200 dark:border-green-800/40">
					<div class="text-[10px] uppercase tracking-wide text-green-700 dark:text-green-300 mb-1 font-semibold">Peak demand</div>
					<div class="text-sm font-semibold text-green-900 dark:text-green-100 capitalize">{seasonal.peakDemandPeriod}</div>
					{#if seasonal.demandIndex}
						<div class="text-xs text-green-700 dark:text-green-300 mt-0.5 tabular-nums">Demand index {seasonal.demandIndex.toFixed(2)}</div>
					{/if}
				</div>
			{/if}
			{#if seasonal.bestSellingMonths?.length}
				<div class="p-3 rounded-lg bg-ocean-50 dark:bg-ocean-900/20 border border-ocean-200 dark:border-ocean-800/40">
					<div class="text-[10px] uppercase tracking-wide text-ocean-700 dark:text-ocean-300 mb-1 font-semibold">Best-selling months</div>
					<div class="text-sm font-semibold text-ocean-900 dark:text-ocean-100">{seasonal.bestSellingMonths.join(', ')}</div>
				</div>
			{/if}
			{#if seasonal.priceMultiplier}
				<div class="p-3 rounded-lg bg-amber-50 dark:bg-amber-900/20 border border-amber-200 dark:border-amber-800/40">
					<div class="text-[10px] uppercase tracking-wide text-amber-700 dark:text-amber-300 mb-1 font-semibold">Seasonal price pressure</div>
					<div class="text-sm font-semibold text-amber-900 dark:text-amber-100 tabular-nums">×{seasonal.priceMultiplier.toFixed(2)}</div>
					<div class="text-xs text-amber-700 dark:text-amber-300 mt-0.5">vs. non-peak baseline</div>
				</div>
			{/if}
		</div>
		{#if seasonal.seasonalTrends?.length}
			<ul class="mt-4 space-y-1 text-xs text-neutral-600 dark:text-neutral-400">
				{#each seasonal.seasonalTrends.slice(0, 4) as trend (trend)}
					<li class="flex gap-1.5"><Calendar class="w-3 h-3 mt-0.5 text-neutral-400 flex-shrink-0" /><span>{trend}</span></li>
				{/each}
			</ul>
		{/if}
	{/if}
</ChartShell>
