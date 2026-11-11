<script lang="ts">
	import { onMount } from 'svelte';
	import { TrendingUp, TrendingDown, Award, BarChart3 } from '@lucide/svelte';
	import { marketStore } from '$lib/stores/analytics/marketStore.svelte';
	import ChartShell from '$lib/components/analytics/ChartShell.svelte';
	import InsightCard from '$lib/components/analytics/InsightCard.svelte';
	import SegmentSelector, { type Segment } from '$lib/components/analytics/SegmentSelector.svelte';
	import PriceTrendChart from '$lib/components/charts/PriceTrendChart.svelte';
	import GrowthForecastChart from '$lib/components/charts/GrowthForecastChart.svelte';
	import MarketSnapshotCard from '$lib/components/analytics/MarketSnapshotCard.svelte';
	import FairPriceWidget from './market/FairPriceWidget.svelte';
	import SeasonalPatternsCard from './market/SeasonalPatternsCard.svelte';

	const dailyMetrics = $derived(marketStore.dailyMetrics);
	const performers = $derived(marketStore.topPerformers);
	const insights = $derived(marketStore.insights);
	const forecast = $derived(marketStore.growthForecast);
	const savedSearches = $derived(marketStore.savedSearches);

	const metricsState = $derived(marketStore.metricsState);
	const performersState = $derived(marketStore.performersState);
	const insightsState = $derived(marketStore.insightsState);
	const forecastState = $derived(marketStore.forecastState);
	const narrative = $derived(marketStore.narrative);
	const narrativeState = $derived(marketStore.narrativeState);

	// Confidence gate: if the model itself reports low confidence (< 30%), it
	// emits a LowSignal status (W7-4, R² < 0.1), or its keyDrivers say
	// "Insufficient historical data", hide the confident-looking +0.0%
	// headline and show an honest empty-state instead.
	const forecastConfidence = $derived(forecast?.confidenceInterval ?? 0);
	const forecastInsufficient = $derived(
		!forecast ||
			forecast.status === 'LowSignal' ||
			forecastConfidence < 30 ||
			(forecast.keyDrivers?.some((d: string) => d.toLowerCase().includes('insufficient')) ?? false)
	);

	let selectedSegment = $state<string>('all');

	const segmentName = $derived(
		selectedSegment !== 'all'
			? (savedSearches.find((s) => String(s.id) === selectedSegment)?.name ?? null)
			: null
	);
	const segmentSuffix = $derived(segmentName ? ` — scoped to "${segmentName}"` : '');

	const segments = $derived<Segment[]>(
		[
			{ id: 'all', label: 'All market', hint: 'No filter applied' },
			...savedSearches.map((s) => ({
				id: String(s.id),
				label: s.name,
				hint: [
					s.make,
					s.model,
					s.minLength != null && s.maxLength != null
						? `${s.minLength}–${s.maxLength}ft`
						: null
				]
					.filter(Boolean)
					.join(' • ')
			}))
		]
	);

	onMount(() => {
		void marketStore.loadAll();
	});
</script>

<div class="space-y-6">
	<!-- Segment selector + 3 KPI tiles row -->
	<div class="flex flex-col md:flex-row md:items-center md:justify-between gap-3">
		<div class="space-y-1">
			<h2 class="text-xl font-semibold text-neutral-900 dark:text-white">Where the market is heading</h2>
			<p class="text-sm text-neutral-500 dark:text-neutral-400">
				Trends, forecasts, and a fair-price calculator — filtered by your saved searches.
			</p>
		</div>
		<SegmentSelector
			bind:value={selectedSegment}
			{segments}
			loading={marketStore.segmentsState.loading}
			onchange={(id) => marketStore.selectSegment(id)}
		/>
	</div>

	<!-- LLM-authored market snapshot (its own freshness indicator is the
	     single source of truth for "when was this updated?") -->
	<MarketSnapshotCard
		{narrative}
		loading={narrativeState.loading}
		error={narrativeState.error}
		segmentLabel={segmentName ?? 'All market'}
		onRetry={() => marketStore.loadNarrative()}
	/>

	<!-- Price trend chart -->
	<ChartShell
		title="Price Trend"
		subtitle={`Daily aggregate prices across active inventory${segmentSuffix}`}
		height={320}
		loading={metricsState.loading}
		error={metricsState.error}
		empty={!metricsState.loading && !metricsState.error && dailyMetrics.length === 0}
		emptyTitle="No daily metrics yet"
		emptyBody="Daily metrics are computed nightly. Once a few days have rolled over, this chart will populate."
		emptyIcon={BarChart3}
		onRetry={() => marketStore.loadDailyMetrics()}
		attribution={{
			source: 'DailyMetrics (rolling 90d)',
			sampleSize: dailyMetrics.length,
			computedAt: dailyMetrics[0]?.date ?? new Date()
		}}
	>
		<PriceTrendChart
			data={dailyMetrics.map((m) => ({
				x: m.date,
				y: m.averagePrice,
				date: m.date,
				volume: m.totalListings,
				avgLength: m.averageLength
			}))}
			timeRange="6M"
		/>
	</ChartShell>

	<!-- Fair Price + Growth Forecast row -->
	<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
		<FairPriceWidget />

		<!-- Growth Forecast. forecastInsufficient / forecastConfidence are
		     derived in the <script> block — see above. -->
		<ChartShell
			title="12-Month Growth Forecast"
			subtitle={forecast && !forecastInsufficient
				? `${forecast.trend === 'bullish' ? 'Bullish' : forecast.trend === 'bearish' ? 'Bearish' : 'Stable'} outlook — projected ${forecast.projectedGrowthPercent >= 0 ? '+' : ''}${forecast.projectedGrowthPercent.toFixed(1)}%`
				: undefined}
			height={360}
			loading={forecastState.loading}
			error={forecastState.error}
			empty={!forecastState.loading && !forecastState.error && forecastInsufficient}
			emptyTitle="Not enough data"
			emptyBody="The forecast model needs at least 30 days of daily metrics with consistent priced activity before it can produce a credible 12-month projection. Check back once enough history accumulates."
			emptyIcon={TrendingUp}
			onRetry={() => marketStore.loadGrowthForecast()}
			attribution={{
				source: 'AnalyticsManager.GetGrowthForecastAsync',
				methodology: forecast?.methodology ?? 'Linear regression on DailyMetrics',
				computedAt: forecast?.generatedAt ?? new Date()
			}}
		>
			{#if forecast?.monthlyProjections?.length && !forecastInsufficient}
				<GrowthForecastChart
					data={forecast.monthlyProjections}
					title=""
					height={300}
				/>
			{:else if forecast && !forecastInsufficient}
				<!-- Real trend data but no monthly points yet — show summary inline -->
				<div class="h-full flex flex-col items-center justify-center text-center px-6">
					<div
						class="text-4xl font-bold tabular-nums {forecast.projectedGrowthPercent >= 0
							? 'text-green-600 dark:text-green-400'
							: 'text-red-600 dark:text-red-400'}"
					>
						{forecast.projectedGrowthPercent >= 0 ? '+' : ''}{forecast.projectedGrowthPercent.toFixed(1)}%
					</div>
					<div class="text-sm text-neutral-500 dark:text-neutral-400 mt-1 capitalize">
						{forecast.trend} outlook • {forecast.confidenceInterval}% confidence
					</div>
					{#if forecast.keyDrivers?.length}
						<div class="mt-4 max-w-sm">
							<div class="text-xs uppercase tracking-wide text-neutral-500 dark:text-neutral-400 mb-2">
								Key drivers
							</div>
							<ul class="text-sm text-neutral-700 dark:text-neutral-300 space-y-0.5">
								{#each forecast.keyDrivers.slice(0, 4) as driver (driver)}
									<li>• {driver}</li>
								{/each}
							</ul>
						</div>
					{/if}
					<p class="text-xs text-neutral-500 dark:text-neutral-400 mt-4 max-w-sm">
						Monthly projection curve will appear once the forecast model accumulates enough historical
						points.
					</p>
				</div>
			{/if}
		</ChartShell>
	</div>

	<!-- Insights row -->
	<ChartShell
		title="Market Insights"
		subtitle="Computed signals across pricing, inventory, and demand"
		height={260}
		loading={insightsState.loading}
		error={insightsState.error}
		empty={!insightsState.loading && !insightsState.error && insights.length === 0}
		onRetry={() => marketStore.loadInsights()}
	>
		<div class="grid grid-cols-1 md:grid-cols-2 gap-3">
			{#each insights as insight (insight.id)}
				{@const rawImpact = (insight.impact as 'High' | 'Medium' | 'Low') ?? 'Medium'}
				{@const conf = insight.confidence ?? 0}
				<!-- Honest impact: a 1%-confidence insight cannot honestly be
				     "High impact". Downgrade impact when the model itself
				     reports low confidence. -->
				{@const effectiveImpact = conf < 30 ? 'Low' : conf < 60 && rawImpact === 'High' ? 'Medium' : rawImpact}
				<InsightCard
					title={insight.title}
					body={insight.insight}
					impact={effectiveImpact}
					confidence={insight.confidence}
					category={insight.category}
					recommendedAction={insight.recommendedAction}
					attribution={insight.attribution
						? {
								source: insight.attribution.source,
								sampleSize: insight.attribution.sampleSize,
								windowStart: insight.attribution.windowStart,
								windowEnd: insight.attribution.windowEnd,
								varianceCoeff: insight.attribution.varianceCoeff,
								computedAt: insight.attribution.computedAtUtc
							}
						: null}
				/>
			{/each}
		</div>
	</ChartShell>

	<!-- Top Performers -->
	<ChartShell
		title="Top Manufacturers"
		subtitle="Volume + 30-day price change leaders"
		height={260}
		loading={performersState.loading}
		error={performersState.error}
		empty={!performersState.loading && !performersState.error && performers.length === 0}
		emptyIcon={Award}
		onRetry={() => marketStore.loadTopPerformers()}
		attribution={{
			source: 'AnalyticsManager.GetTopPerformersAsync',
			sampleSize: performers.length,
			windowStart: new Date(Date.now() - 30 * 86400000),
			windowEnd: new Date(),
			computedAt: new Date()
		}}
	>
		<div class="space-y-2">
			{#each performers as performer (performer.rank)}
				<div class="flex items-center justify-between p-3 rounded-md hover:bg-neutral-50 dark:hover:bg-neutral-800/50 transition-colors">
					<div class="flex items-center gap-3 min-w-0">
						<span class="flex-shrink-0 w-7 h-7 rounded-full bg-gradient-to-br from-ocean-500 to-ocean-600 text-white text-xs font-bold flex items-center justify-center">
							{performer.rank}
						</span>
						<div class="min-w-0">
							<div class="font-medium text-neutral-900 dark:text-white truncate">{performer.manufacturer}</div>
							<div class="text-xs text-neutral-500 dark:text-neutral-400 tabular-nums">
								{performer.volume.toLocaleString()} {performer.volume === 1 ? 'listing' : 'listings'} • {performer.avgPrice} avg
							</div>
						</div>
					</div>
					<!-- Suppress "+0.0%" stuck-at-zero chips: with tiny sample sizes
					     they make the page look stale/broken. Only render the chip
					     when the underlying movement is non-trivial. -->
					{#if Math.abs(performer.changePercent) > 0.05}
						<div class="flex items-center gap-1.5 flex-shrink-0">
							<span
								class="text-sm font-semibold tabular-nums {performer.changePercent >= 0
									? 'text-green-600 dark:text-green-400'
									: 'text-red-600 dark:text-red-400'}"
							>
								{performer.change}
							</span>
							{#if performer.trend === 'up'}
								<TrendingUp class="w-4 h-4 text-green-600 dark:text-green-400" />
							{:else if performer.trend === 'down'}
								<TrendingDown class="w-4 h-4 text-red-600 dark:text-red-400" />
							{/if}
						</div>
					{:else}
						<span class="text-xs text-neutral-400 dark:text-neutral-500 flex-shrink-0" title="Not enough price history to compute a meaningful change">flat</span>
					{/if}
				</div>
			{/each}
		</div>
	</ChartShell>

	<SeasonalPatternsCard />
</div>
