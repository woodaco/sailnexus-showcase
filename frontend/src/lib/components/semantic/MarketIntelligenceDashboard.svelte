<script lang="ts">
	import { onMount } from 'svelte';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Button } from '$lib/components/ui/button';
	import {
		BarChart3, RefreshCw, AlertCircle, PieChart,
		DollarSign, ChevronUp, ChevronDown, Activity,
		LineChart, Users
	} from '@lucide/svelte';
	import { semanticStore } from '$lib/stores/semanticStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('MarketIntelligenceDashboard');
	import MarketSegmentCard from './MarketSegmentCard.svelte';
	import SemanticClusterViewer from './SemanticClusterViewer.svelte';
	import MarketTrendsSection from './dashboard/MarketTrendsSection.svelte';
	import ForecastResultsSection from './dashboard/ForecastResultsSection.svelte';
	import CompetitiveAnalysisSection from './dashboard/CompetitiveAnalysisSection.svelte';
	import { formatPrice, getTrendColor } from './dashboard/marketHelpers';
	import type { MarketSegmentDto, SemanticClusterDto } from '$lib/types/semanticIntelligence';

	interface Props {
		autoLoad?: boolean;
	}

	let { autoLoad = true }: Props = $props();

	let selectedSegment = $state<MarketSegmentDto | null>(null);
	let showAdvancedMetrics = $state(false);
	let showForecast = $state(false);
	let showCompetitiveAnalysis = $state(false);
	let forecastCategory = $state('');
	let forecastDays = $state(30);
	let forecastLoading = $state(false);
	let competitiveLoading = $state(false);

	const averagePrice = $derived.by(() => {
		const segments = semanticStore.dashboard?.topMarketSegments;
		if (!segments || segments.length === 0) return undefined;
		const prices = segments.map(s => s.averagePrice).filter((p): p is number => p != null && p > 0);
		if (prices.length === 0) return undefined;
		return prices.reduce((sum, p) => sum + p, 0) / prices.length;
	});

	// T-0107: market-analysis and market-intelligence used to disagree on
	// the listing count. market-analysis pulls from `/api/market/insights`
	// (canonical totalListings across the corpus); this dashboard used to
	// sum `marketSize` over only the top-N segments, which understated the
	// total. We now fetch the canonical insights here and fall back to
	// segment-sum only if the canonical call has not resolved yet, so both
	// pages are sourced from the same endpoint.
	let canonicalTotalListings = $state<number | null>(null);

	const totalListings = $derived.by(() => {
		if (canonicalTotalListings != null) return canonicalTotalListings;
		const segments = semanticStore.dashboard?.topMarketSegments;
		if (!segments || segments.length === 0) return 0;
		return segments.reduce((sum, s) => sum + (s.marketSize ?? 0), 0);
	});

	async function loadCanonicalListingTotal() {
		try {
			const res = await apiService.getMarketInsights();
			if (res.success && res.data) {
				const raw = (res.data as unknown) as { totalListings?: number };
				const total = raw.totalListings;
				if (typeof total === 'number' && total >= 0) {
					canonicalTotalListings = total;
				}
			}
		} catch (err) {
			log.warn('Market intelligence load failed; UI falls back to segment-sum', { error: String(err) });
		}
	}

	const handleSelectCluster = (cluster: SemanticClusterDto) => {
		semanticStore.selectCluster(cluster);
	};

	const handleSelectSegment = (segment: MarketSegmentDto) => {
		selectedSegment = segment;
		semanticStore.selectSegment(segment);
	};

	const refresh = async () => {
		await Promise.all([
			semanticStore.loadDashboard({
				includeDetailedMetrics: true,
				includeRecentAnalyses: true,
				includeMarketInsights: true,
				includeLearningStatistics: true,
				maxRecentItems: 10
			}),
			loadCanonicalListingTotal()
		]);
	};

	onMount(() => {
		if (autoLoad) {
			refresh();
		}
	});

	const loadForecast = async () => {
		forecastLoading = true;
		try {
			await semanticStore.loadMarketForecast(forecastCategory || 'all', forecastDays);
			showForecast = true;
		} finally {
			forecastLoading = false;
		}
	};

	const loadCompetitiveAnalysis = async () => {
		competitiveLoading = true;
		try {
			await semanticStore.loadCompetitiveAnalysis([]);
			showCompetitiveAnalysis = true;
		} finally {
			competitiveLoading = false;
		}
	};
</script>

<div class="space-y-6">
	<!-- Header -->
	<div class="flex items-center justify-between">
		<div>
			<h2 class="text-2xl font-bold flex items-center gap-2">
				<BarChart3 class="h-6 w-6 text-blue-600" />
				Market Intelligence
			</h2>
			<p class="text-muted-foreground">AI-powered market analysis and insights</p>
		</div>
		<Button variant="outline" onclick={refresh} disabled={semanticStore.loading.dashboard} class="active:scale-[0.97] transition-transform duration-150">
			<RefreshCw class="h-4 w-4 mr-2 {semanticStore.loading.dashboard ? 'animate-spin' : ''}" />
			Refresh
		</Button>
	</div>

	<!-- Error Display -->
	{#if semanticStore.error}
		<Card class="border-red-200 bg-red-50">
			<CardContent class="py-4">
				<div class="flex items-center gap-3">
					<AlertCircle class="h-5 w-5 text-red-600" />
					<div>
						<p class="font-medium text-red-800">Error Loading Data</p>
						<p class="text-sm text-red-600">{semanticStore.error}</p>
					</div>
					<Button variant="outline" size="sm" class="ml-auto" onclick={refresh}>
						Retry
					</Button>
				</div>
			</CardContent>
		</Card>
	{/if}

	<!-- Loading State -->
	{#if semanticStore.loading.dashboard}
		<div class="flex items-center justify-center h-48">
			<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-primary"></div>
		</div>
	{:else}
		<!-- Dashboard Overview -->
		{#if semanticStore.dashboard}
			<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
				<!-- Average Price -->
				<Card class="hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
					<CardContent class="pt-6">
						<div class="flex items-center justify-between">
							<div>
								<p class="text-sm text-muted-foreground">Average Price</p>
								<p class="text-2xl font-bold">{averagePrice != null ? formatPrice(averagePrice) : 'N/A'}</p>
							</div>
							<div class="h-12 w-12 rounded-full bg-green-100 flex items-center justify-center">
								<DollarSign class="h-6 w-6 text-green-600" />
							</div>
						</div>
					</CardContent>
				</Card>

				<!-- Active Listings -->
				<Card class="hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
					<CardContent class="pt-6">
						<div class="flex items-center justify-between">
							<div>
								<p class="text-sm text-muted-foreground">Active Listings</p>
								<p class="text-2xl font-bold">{totalListings.toLocaleString()}</p>
							</div>
							<div class="h-12 w-12 rounded-full bg-blue-100 flex items-center justify-center">
								<BarChart3 class="h-6 w-6 text-blue-600" />
							</div>
						</div>
					</CardContent>
				</Card>

				<!-- Market Segments -->
				<Card class="hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
					<CardContent class="pt-6">
						<div class="flex items-center justify-between">
							<div>
								<p class="text-sm text-muted-foreground">Market Segments</p>
								<p class="text-2xl font-bold">{semanticStore.marketSegments.length}</p>
							</div>
							<div class="h-12 w-12 rounded-full bg-purple-100 flex items-center justify-center">
								<PieChart class="h-6 w-6 text-purple-600" />
							</div>
						</div>
					</CardContent>
				</Card>

				<!-- Market Trend -->
				<Card class="hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
					<CardContent class="pt-6">
						{@const marketTrend = semanticStore.dashboard.marketInsights?.marketTrend}
						<div class="flex items-center justify-between">
							<div>
								<p class="text-sm text-muted-foreground">Market Trend</p>
								<p class="text-2xl font-bold {getTrendColor(marketTrend)}">{marketTrend || 'Stable'}</p>
							</div>
							<div class="h-12 w-12 rounded-full flex items-center justify-center {marketTrend && getTrendColor(marketTrend).includes('green') ? 'bg-green-100' : marketTrend && getTrendColor(marketTrend).includes('red') ? 'bg-red-100' : 'bg-gray-100'}">
								<Activity class="h-6 w-6 {getTrendColor(marketTrend)}" />
							</div>
						</div>
					</CardContent>
				</Card>
			</div>
		{/if}

		<!-- Market Insights Section -->
		{#if semanticStore.dashboard?.marketInsights}
			<MarketTrendsSection insights={semanticStore.dashboard.marketInsights} />
		{/if}

		<!-- Main Content Grid -->
		<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
			<!-- Clusters -->
			<SemanticClusterViewer
				clusters={semanticStore.clusters}
				selectedCluster={semanticStore.selectedCluster}
				loading={semanticStore.loading.clusters}
				onSelectCluster={handleSelectCluster}
			/>

			<!-- Market Segments -->
			<Card>
				<CardHeader>
					<CardTitle class="flex items-center justify-between">
						<div class="flex items-center gap-2">
							<PieChart class="h-5 w-5 text-blue-600" />
							Market Segments
						</div>
						<Badge variant="secondary">{semanticStore.marketSegments.length} segments</Badge>
					</CardTitle>
				</CardHeader>
				<CardContent class="space-y-3">
					{#if semanticStore.loading.marketSegments}
						<div class="flex items-center justify-center h-48">
							<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-primary"></div>
						</div>
					{:else if semanticStore.marketSegments.length > 0}
						<div class="grid gap-4">
							{#each semanticStore.marketSegments.slice(0, 4) as segment}
								<button type="button"
									class="w-full text-left"
									onclick={() => handleSelectSegment(segment)}
								>
									<MarketSegmentCard {segment} compact />
								</button>
							{/each}
						</div>
						{#if semanticStore.marketSegments.length > 4}
							<p class="text-center text-sm text-muted-foreground pt-2">
								+{semanticStore.marketSegments.length - 4} more segments
							</p>
						{/if}
					{:else}
						<p class="text-center text-muted-foreground py-8">
							No market segments available yet. Run a scraper to collect boat listings, then analyze them to generate market intelligence.
						</p>
					{/if}
				</CardContent>
			</Card>
		</div>

		<!-- Forecast & Competitive Analysis Actions -->
		<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
			<Card class="hover:shadow-md transition-shadow duration-300">
				<CardContent class="pt-6">
					<div class="flex items-center justify-between mb-4">
						<div class="flex items-center gap-2">
							<LineChart class="h-5 w-5 text-indigo-600" />
							<h3 class="font-semibold">Price Forecast</h3>
						</div>
						<Button
							variant="outline"
							size="sm"
							onclick={loadForecast}
							disabled={forecastLoading}
							class="active:scale-[0.97] transition-transform duration-150"
						>
							{#if forecastLoading}
								<RefreshCw class="h-4 w-4 mr-1 animate-spin" />
								Loading...
							{:else}
								<LineChart class="h-4 w-4 mr-1" />
								Generate Forecast
							{/if}
						</Button>
					</div>
					<p class="text-sm text-muted-foreground">
						Generate AI-powered price forecasts with confidence bands using time-series analysis
					</p>
				</CardContent>
			</Card>

			<Card class="hover:shadow-md transition-shadow duration-300">
				<CardContent class="pt-6">
					<div class="flex items-center justify-between mb-4">
						<div class="flex items-center gap-2">
							<Users class="h-5 w-5 text-orange-600" />
							<h3 class="font-semibold">Competitive Analysis</h3>
						</div>
						<Button
							variant="outline"
							size="sm"
							onclick={loadCompetitiveAnalysis}
							disabled={competitiveLoading}
							class="active:scale-[0.97] transition-transform duration-150"
						>
							{#if competitiveLoading}
								<RefreshCw class="h-4 w-4 mr-1 animate-spin" />
								Analyzing...
							{:else}
								<Users class="h-4 w-4 mr-1" />
								Analyze Competition
							{/if}
						</Button>
					</div>
					<p class="text-sm text-muted-foreground">
						Analyze market leaders, competitive gaps, and strategic opportunities
					</p>
				</CardContent>
			</Card>
		</div>

		<!-- Forecast Results -->
		{#if showForecast && semanticStore.marketForecasts.length > 0}
			<ForecastResultsSection />
		{/if}

		<!-- Competitive Analysis Results -->
		{#if showCompetitiveAnalysis && semanticStore.competitiveAnalysis}
			<CompetitiveAnalysisSection />
		{/if}

		<!-- Selected Segment Detail -->
		{#if selectedSegment}
			<Card>
				<CardHeader>
					<CardTitle class="flex items-center justify-between">
						<span>Segment Details: {selectedSegment.segmentName}</span>
						<Button variant="ghost" size="sm" onclick={() => selectedSegment = null}>
							Close
						</Button>
					</CardTitle>
				</CardHeader>
				<CardContent>
					<MarketSegmentCard segment={selectedSegment} />
				</CardContent>
			</Card>
		{/if}

		<!-- Advanced Metrics (admin-only, collapsed by default) -->
		{#if semanticStore.performanceMetrics}
			<div class="space-y-2">
				<Button
					variant="ghost"
					size="sm"
					class="text-muted-foreground"
					onclick={() => showAdvancedMetrics = !showAdvancedMetrics}
				>
					{#if showAdvancedMetrics}
						<ChevronUp class="h-4 w-4 mr-1" />
					{:else}
						<ChevronDown class="h-4 w-4 mr-1" />
					{/if}
					Advanced Metrics
				</Button>
				{#if showAdvancedMetrics}
					<Card>
						<CardHeader>
							<CardTitle class="flex items-center gap-2">
								<BarChart3 class="h-5 w-5" />
								Performance Metrics
							</CardTitle>
						</CardHeader>
						<CardContent>
							<div class="grid grid-cols-2 md:grid-cols-4 gap-4">
								<div class="p-4 bg-muted rounded-lg text-center">
									<p class="text-2xl font-bold">{semanticStore.performanceMetrics.totalAnalyses}</p>
									<p class="text-sm text-muted-foreground">Total Analyses</p>
								</div>
								<div class="p-4 bg-muted rounded-lg text-center">
									<p class="text-2xl font-bold text-green-600">{semanticStore.performanceMetrics.successfulAnalyses}</p>
									<p class="text-sm text-muted-foreground">Successful</p>
								</div>
								<div class="p-4 bg-muted rounded-lg text-center">
									<p class="text-2xl font-bold">{(semanticStore.performanceMetrics.averageProcessingTime ?? 0).toFixed(0)}ms</p>
									<p class="text-sm text-muted-foreground">Avg Processing</p>
								</div>
								<div class="p-4 bg-muted rounded-lg text-center">
									<p class="text-2xl font-bold">{((semanticStore.performanceMetrics.averageConfidenceScore ?? 0) * 100).toFixed(0)}%</p>
									<p class="text-sm text-muted-foreground">Avg Confidence</p>
								</div>
							</div>
						</CardContent>
					</Card>
				{/if}
			</div>
		{/if}

		<!-- Recent Analyses -->
		{#if semanticStore.recentAnalyses && semanticStore.recentAnalyses.length > 0}
			<Card>
				<CardHeader>
					<CardTitle class="flex items-center gap-2">
						<Activity class="h-5 w-5" />
						Recent Analyses
					</CardTitle>
				</CardHeader>
				<CardContent>
					<div class="space-y-2">
						{#each semanticStore.recentAnalyses.slice(0, 5) as analysis}
							<div class="flex items-center justify-between p-3 border rounded-lg hover:bg-neutral-50 dark:hover:bg-neutral-800/40 transition-colors duration-200">
								<div>
									<p class="font-medium">{analysis.analysisType}</p>
									<p class="text-sm text-muted-foreground">
										{new Date(analysis.createdAt).toLocaleString()}
									</p>
								</div>
								<div class="flex items-center gap-2">
									<Badge variant={analysis.success ? 'default' : 'destructive'}>
										{analysis.success ? 'Success' : 'Failed'}
									</Badge>
									<span class="text-sm text-muted-foreground">
										{((analysis.confidenceScore ?? 0) * 100).toFixed(0)}% confidence
									</span>
								</div>
							</div>
						{/each}
					</div>
				</CardContent>
			</Card>
		{/if}

		<!-- Last Updated -->
		{#if semanticStore.lastFetch}
			<p class="text-xs text-muted-foreground text-right">
				Last updated: {semanticStore.lastFetch.toLocaleString()}
			</p>
		{/if}
	{/if}
</div>
