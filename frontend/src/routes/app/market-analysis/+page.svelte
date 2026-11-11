<script lang="ts">
	import { onMount } from 'svelte';
	import { formatPriceCompact } from '$lib/utils/boat';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { TrendingUp, TrendingDown, BarChart3, DollarSign, Target, Activity, RefreshCw, AlertCircle, Package, Lightbulb, Download } from '@lucide/svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import Select from '$lib/components/ui/Select.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import { apiService } from '$lib/services/apiService';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { logger } from '$lib/utils/logger';
	import SignupPrompt from '$lib/components/common/SignupPrompt.svelte';

	import type {
		MarketInsightsData,
		MarketTrendsData,
		PricePredictionsData,
		MarketSegmentData,
		DemandAnalysisData,
		CompetitiveAnalysisData,
		InventoryAnalysisData,
		SeasonalPatternsData,
		MarketOpportunitiesData,
		MarketSentimentData
	} from './tabs/types';
	import InsightsTab from './tabs/InsightsTab.svelte';
	import TrendsTab from './tabs/TrendsTab.svelte';
	import SegmentsTab from './tabs/SegmentsTab.svelte';
	import OpportunitiesTab from './tabs/OpportunitiesTab.svelte';

	const isPro = $derived(authStore.isPro);

	// State management
	let loading = $state(false);
	let error = $state<string | null>(null);
	let activeTab = $state<'insights' | 'trends' | 'segments' | 'opportunities'>('insights');

	// Filters
	let selectedTimeframe = $state(30);
	let selectedCategory = $state<string>('all');
	let selectedLocation = $state<string>('all');
	let selectedManufacturer = $state<string>('all');

	// Data
	let marketInsights = $state<MarketInsightsData | null>(null);
	let marketTrends = $state<MarketTrendsData | null>(null);
	let pricePredictions = $state<PricePredictionsData | null>(null);
	let marketSegments = $state<MarketSegmentData[]>([]);
	let demandAnalysis = $state<DemandAnalysisData | null>(null);
	let competitiveAnalysis = $state<CompetitiveAnalysisData | null>(null);
	let inventoryAnalysis = $state<InventoryAnalysisData | null>(null);
	let seasonalPatterns = $state<SeasonalPatternsData | null>(null);
	let marketOpportunities = $state<MarketOpportunitiesData | null>(null);
	let marketSentiment = $state<MarketSentimentData | null>(null);

	const timeframes = [
		{ value: 7, label: '7 Days' },
		{ value: 30, label: '30 Days' },
		{ value: 90, label: '3 Months' },
		{ value: 180, label: '6 Months' },
		{ value: 365, label: '1 Year' }
	];

	const categories = [
		{ value: 'all', label: 'All Categories' },
		{ value: 'monohull', label: 'Monohulls' },
		{ value: 'catamaran', label: 'Catamarans' },
		{ value: 'cruiser', label: 'Cruisers' },
		{ value: 'racer', label: 'Racers' }
	];

	onMount(() => {
		// /api/market/inventory-analysis and /api/market/sentiment are Pro-only
		// — firing them as a Basic user produces 403s in the console (see
		// audit/findings/06-playwright.md P1-4). Gate the data load on tier.
		if (isPro) {
			loadAllMarketData();
		}
	});

	async function loadAllMarketData() {
		loading = true;
		error = null;

		try {
			await Promise.all([
				loadMarketInsights(),
				loadMarketTrends(),
				loadMarketSentiment(),
				loadInventoryAnalysis()
			]);
		} catch (err: unknown) {
			logger.error('Error loading market data:', err);
			error = err instanceof Error ? err.message : 'Failed to load market data';
		} finally {
			loading = false;
		}
	}

	async function loadMarketInsights() {
		try {
			const response = await apiService.getMarketInsights();
			if (!response.success) throw new Error('Failed to load market insights');
			marketInsights = (response.data as unknown) as MarketInsightsData | null;
		} catch (err: unknown) {
			logger.error('Error loading market insights:', err);
		}
	}

	async function loadMarketTrends() {
		try {
			const response = await apiService.getMarketTrends(
				selectedTimeframe,
				selectedCategory !== 'all' ? selectedCategory : undefined,
				selectedLocation !== 'all' ? selectedLocation : undefined
			);
			if (!response.success) throw new Error('Failed to load market trends');
			marketTrends = response.data as Record<string, unknown> | null;
		} catch (err: unknown) {
			logger.error('Error loading market trends:', err);
		}
	}

	async function loadPricePredictions() {
		try {
			// The forecast endpoint anchors on a specific boat (make + a length
			// it derives from the make's median listing). Without a manufacturer
			// there's nothing to anchor on — show an honest prompt rather than 400.
			if (selectedManufacturer === 'all') {
				pricePredictions = {
					status: 'InsufficientData',
					statusReason: 'Select a manufacturer above to forecast its typical boat.'
				};
				return;
			}
			const response = await apiService.getPricePredictions({ make: selectedManufacturer });
			if (!response.success) throw new Error('Failed to load price predictions');
			pricePredictions = response.data as Record<string, unknown> | null;
		} catch (err: unknown) {
			logger.error('Error loading price predictions:', err);
		}
	}

	async function loadMarketSegments() {
		try {
			const response = await apiService.getMarketSegmentsWithMetrics();
			if (!response.success) throw new Error('Failed to load market segments');
			marketSegments = (response.data as Record<string, unknown>[] | null) || [];
		} catch (err: unknown) {
			logger.error('Error loading market segments:', err);
		}
	}

	async function loadDemandAnalysis() {
		try {
			const request = {
				category: selectedCategory !== 'all' ? selectedCategory : undefined,
				timeRangeMonths: 6,
				includeTrends: true
			};
			const response = await apiService.getDemandAnalysis(request);
			if (!response.success) throw new Error('Failed to load demand analysis');
			demandAnalysis = response.data as Record<string, unknown> | null;
		} catch (err: unknown) {
			logger.error('Error loading demand analysis:', err);
		}
	}

	async function loadCompetitiveAnalysis() {
		try {
			// CompetitiveAnalysisRequest binds make/category/location/topCompetitors.
			// The old makes[]/includeMarketShare keys didn't exist, so the
			// manufacturer filter never reached the backend.
			const request = {
				make: selectedManufacturer !== 'all' ? selectedManufacturer : undefined,
				topCompetitors: 10
			};
			const response = await apiService.getCompetitiveAnalysisMarket(request);
			if (!response.success) throw new Error('Failed to load competitive analysis');
			competitiveAnalysis = response.data as Record<string, unknown> | null;
		} catch (err: unknown) {
			logger.error('Error loading competitive analysis:', err);
		}
	}

	async function loadInventoryAnalysis() {
		// Pro-only endpoint — short-circuit before the network call so the
		// filter onchange handlers that call this directly don't 403 for
		// non-Pro users (the onMount gate alone isn't enough; race windows
		// during auth hydration can leave isPro stale at first render).
		if (!isPro) return;
		try {
			const response = await apiService.getInventoryAnalysis(
				selectedLocation !== 'all' ? selectedLocation : undefined,
				selectedManufacturer !== 'all' ? selectedManufacturer : undefined
			);
			if (!response.success) throw new Error('Failed to load inventory analysis');
			inventoryAnalysis = response.data as Record<string, unknown> | null;
		} catch (err: unknown) {
			logger.error('Error loading inventory analysis:', err);
		}
	}

	async function loadSeasonalPatterns() {
		try {
			const response = await apiService.getSeasonalPatterns(
				'3',
				selectedCategory !== 'all' ? selectedCategory : undefined
			);
			if (!response.success) throw new Error('Failed to load seasonal patterns');
			seasonalPatterns = response.data as Record<string, unknown> | null;
		} catch (err: unknown) {
			logger.error('Error loading seasonal patterns:', err);
		}
	}

	async function loadMarketOpportunities() {
		try {
			// MarketOpportunityRequest binds category/location/budget/investmentType.
			// The earlier investmentRange/includeRiskAssessment/includeROIEstimates
			// keys didn't exist on the DTO, so the analysis silently ran unfiltered.
			const request = {
				category: selectedCategory !== 'all' ? selectedCategory : undefined,
				location: selectedLocation !== 'all' ? selectedLocation : undefined,
				budget: 500000,
				investmentType: 'any'
			};
			const response = await apiService.getMarketOpportunities(request);
			if (!response.success) throw new Error('Failed to load market opportunities');
			marketOpportunities = response.data as Record<string, unknown> | null;
		} catch (err: unknown) {
			logger.error('Error loading market opportunities:', err);
		}
	}

	async function loadMarketSentiment() {
		// Pro-only endpoint — see loadInventoryAnalysis for rationale.
		if (!isPro) return;
		try {
			const response = await apiService.getMarketSentiment(
				selectedTimeframe,
				selectedCategory !== 'all' ? selectedCategory : undefined
			);
			if (!response.success) throw new Error('Failed to load market sentiment');
			marketSentiment = response.data as Record<string, unknown> | null;
		} catch (err: unknown) {
			logger.error('Error loading market sentiment:', err);
		}
	}

	async function exportMarketReport(format: 'pdf' | 'excel' | 'csv') {
		try {
			const request = {
				format,
				includeCharts: true,
				includeForecasts: true,
				timeRangeMonths: 6
			};
			const response = await apiService.exportMarketReport(request);
			if (!response.success) throw new Error('Failed to export report');

			const blob = response.data as Blob;
			const url = window.URL.createObjectURL(blob);
			const a = document.createElement('a');
			a.href = url;
			a.download = `market-report-${Date.now()}.${format}`;
			document.body.appendChild(a);
			a.click();
			window.URL.revokeObjectURL(url);
			document.body.removeChild(a);

			notifications.add({
				type: 'success',
				title: 'Report Exported',
				message: `Market report exported as ${format.toUpperCase()}`
			});
		} catch (err: unknown) {
			notifications.add({
				type: 'error',
				title: 'Export Failed',
				message: err instanceof Error ? err.message : 'Failed to export market report'
			});
		}
	}

	const formatPrice = (price: number) => formatPriceCompact(price);

	function formatPercent(value: number): string {
		return `${(value * 100).toFixed(1)}%`;
	}

	function getTrendIcon(direction: string) {
		return direction === 'up' || direction === 'increasing' ? TrendingUp : TrendingDown;
	}

	function getTrendColor(direction: string) {
		return direction === 'up' || direction === 'increasing' ? 'text-green-600' : 'text-red-600';
	}
</script>

<svelte:head>
	<title>Market Analysis — SailNexus</title>
</svelte:head>

<div data-testid="market-analysis-page" class="container-wide py-8">
	{#if !isPro}
		<div class="mb-8">
			<h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font mb-2">
				Market Analysis
			</h1>
			<p class="text-neutral-600 dark:text-neutral-300">
				Comprehensive sailboat market insights, trends, and forecasting
			</p>
		</div>
		<SignupPrompt feature="market insights" variant="inline" tier="pro" />
	{:else}
	<!-- Header -->
	<div class="mb-8">
		<div class="flex flex-col sm:flex-row sm:items-center justify-between mb-6">
			<div>
				<h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font mb-2">
					Market Analysis
				</h1>
				<p class="text-neutral-600 dark:text-neutral-300">
					Comprehensive sailboat market insights, trends, and forecasting
				</p>
			</div>

			<div class="flex items-center space-x-3 mt-4 sm:mt-0">
				<Button data-testid="market-refresh" onclick={() => loadAllMarketData()} variant="outline" size="sm" disabled={loading} class="active:scale-[0.97] transition-transform duration-150">
					<RefreshCw class="w-4 h-4 mr-2 {loading ? 'animate-spin' : ''}" />
					Refresh
				</Button>
				<div class="relative">
					<Button onclick={() => exportMarketReport('csv')} class="bg-gradient-to-r from-ocean-600 to-ocean-700">
						<Download class="w-4 h-4 mr-2" />
						Export
					</Button>
				</div>
			</div>
		</div>

		<!-- Filters -->
		<div class="bg-white dark:bg-neutral-800 rounded-lg border border-neutral-200 dark:border-neutral-700 p-4">
			<div class="grid grid-cols-1 md:grid-cols-4 gap-4">
				<Select
					data-testid="market-timeframe-select"
					bind:value={selectedTimeframe}
					onchange={() => { loadMarketTrends(); loadMarketSentiment(); }}
					options={timeframes}
					label="Time Range"
					size="sm"
				/>
				<Select
					data-testid="market-category-select"
					bind:value={selectedCategory}
					onchange={() => loadAllMarketData()}
					options={categories}
					label="Category"
					size="sm"
				/>
				<Select
					data-testid="market-location-select"
					bind:value={selectedLocation}
					onchange={() => { loadMarketTrends(); loadInventoryAnalysis(); }}
					options={[
						{ value: 'all', label: 'All Locations' },
						{ value: 'northeast', label: 'Northeast' },
						{ value: 'southeast', label: 'Southeast' },
						{ value: 'west-coast', label: 'West Coast' },
						{ value: 'europe', label: 'Europe' }
					]}
					label="Location"
					size="sm"
				/>
				<Select
					data-testid="market-manufacturer-select"
					bind:value={selectedManufacturer}
					onchange={() => { loadPricePredictions(); loadCompetitiveAnalysis(); loadInventoryAnalysis(); }}
					options={[
						{ value: 'all', label: 'All Manufacturers' },
						{ value: 'Beneteau', label: 'Beneteau' },
						{ value: 'Jeanneau', label: 'Jeanneau' },
						{ value: 'Catalina', label: 'Catalina' },
						{ value: 'Hunter', label: 'Hunter' }
					]}
					label="Manufacturer"
					size="sm"
				/>
			</div>
		</div>
	</div>

	{#if loading && !marketInsights}
		<div class="flex justify-center py-12">
			<LoadingSpinner size="lg" message="Loading market analysis..." />
		</div>
	{:else if error && !marketInsights}
		<div class="empty-state py-12">
			<AlertCircle class="empty-state-icon text-red-500" />
			<h3 class="empty-state-title text-neutral-700 dark:text-neutral-300">Unable to Load Market Data</h3>
			<p class="empty-state-description text-neutral-500">{error}</p>
			<Button onclick={() => loadAllMarketData()} variant="primary" class="mt-4">
				Try Again
			</Button>
		</div>
	{:else}
		<!-- Key Metrics Dashboard -->
		{#if marketInsights}
			<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-6 mb-8">
				<!-- Total Listings -->
				<Card data-testid="market-stat-total-listings" class="hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
					<div class="p-6">
						<div class="flex items-center justify-between mb-4">
							<h3 class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Total Market</h3>
							<BarChart3 class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
						</div>
						<div class="text-2xl font-bold text-neutral-900 dark:text-white">
							{marketInsights.totalListings?.toLocaleString() || '0'}
						</div>
						<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">Active listings</p>
					</div>
				</Card>

				<!-- Average Price -->
				<Card data-testid="market-stat-avg-price" class="hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
					<div class="p-6">
						<div class="flex items-center justify-between mb-4">
							<h3 class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Avg Price</h3>
							<DollarSign class="w-5 h-5 text-green-600" />
						</div>
						<div class="text-2xl font-bold text-neutral-900 dark:text-white">
							{formatPrice(marketInsights.avgPrice || 0)}
						</div>
						<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
							Median: {formatPrice(marketInsights.medianPrice || 0)}
						</p>
					</div>
				</Card>

				<!-- Market Trend -->
				<Card data-testid="market-stat-new-listings" class="hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
					<div class="p-6">
						<div class="flex items-center justify-between mb-4">
							<h3 class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Price Trend</h3>
							{#if marketTrends?.priceChange != null}
								{@const dir = marketTrends.priceChange >= 0 ? 'up' : 'down'}
								{@const TrendIcon = getTrendIcon(dir)}
								<TrendIcon class="w-5 h-5 {getTrendColor(dir)}" />
							{:else}
								<Activity class="w-5 h-5 text-neutral-600" />
							{/if}
						</div>
						<div class="text-2xl font-bold text-neutral-900 dark:text-white">
							{marketTrends?.priceChange != null ?
								(marketTrends.priceChange > 0 ? '+' : '') +
								marketTrends.priceChange.toFixed(1) + '%' :
								'--'}
						</div>
						<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
							{selectedTimeframe} day trend
						</p>
					</div>
				</Card>

				<!-- Market Sentiment -->
				<Card data-testid="market-stat-price-change" class="hover:-translate-y-1 hover:shadow-lg transition-all duration-300">
					<div class="p-6">
						<div class="flex items-center justify-between mb-4">
							<h3 class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Sentiment</h3>
							<Target class="w-5 h-5 text-purple-600" />
						</div>
						<div class="text-2xl font-bold text-neutral-900 dark:text-white">
							{#if marketSentiment?.sentimentLabel === 'InsufficientData'}
								UNAVAILABLE
							{:else if marketSentiment?.sentimentLabel}
								{marketSentiment.sentimentLabel.toUpperCase()}
							{:else}
								UNAVAILABLE
							{/if}
						</div>
						<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
							{#if marketSentiment?.sentimentLabel === 'InsufficientData'}
								Not enough listings in window
							{:else if typeof marketSentiment?.sentimentScore === 'number'}
								score {marketSentiment.sentimentScore.toFixed(2)}
							{:else}
								sentiment unavailable
							{/if}
						</p>
					</div>
				</Card>
			</div>
		{/if}

		<!-- Tab Navigation -->
		<div class="bg-white dark:bg-neutral-800 rounded-lg border border-neutral-200 dark:border-neutral-700 shadow-lg">
			<div class="border-b border-neutral-200 dark:border-neutral-700">
				<nav class="flex space-x-8 px-6" aria-label="Tabs">
					<button type="button"
						data-testid="market-tab-insights"
						onclick={() => activeTab = 'insights'}
						class="py-4 px-1 border-b-2 font-medium text-sm transition-all duration-200 hover:scale-[1.02] active:scale-[0.98]
							{activeTab === 'insights'
								? 'border-ocean-600 text-ocean-600 dark:text-ocean-400 dark:border-ocean-400'
								: 'border-transparent text-neutral-500 hover:text-neutral-700 dark:hover:text-neutral-300'}"
					>
						<div class="flex items-center space-x-2">
							<BarChart3 class="w-4 h-4" />
							<span>Market Insights</span>
						</div>
					</button>

					<button type="button"
						data-testid="market-tab-trends"
						onclick={() => { activeTab = 'trends'; loadPricePredictions(); }}
						class="py-4 px-1 border-b-2 font-medium text-sm transition-all duration-200 hover:scale-[1.02] active:scale-[0.98]
							{activeTab === 'trends'
								? 'border-green-600 text-green-600'
								: 'border-transparent text-neutral-500 hover:text-neutral-700 dark:hover:text-neutral-300'}"
					>
						<div class="flex items-center space-x-2">
							<TrendingUp class="w-4 h-4" />
							<span>Trends & Forecasting</span>
						</div>
					</button>

					<button type="button"
						data-testid="market-tab-segments"
						onclick={() => { activeTab = 'segments'; loadMarketSegments(); loadDemandAnalysis(); }}
						class="py-4 px-1 border-b-2 font-medium text-sm transition-all duration-200 hover:scale-[1.02] active:scale-[0.98]
							{activeTab === 'segments'
								? 'border-purple-600 text-purple-600'
								: 'border-transparent text-neutral-500 hover:text-neutral-700 dark:hover:text-neutral-300'}"
					>
						<div class="flex items-center space-x-2">
							<Package class="w-4 h-4" />
							<span>Segments & Demand</span>
						</div>
					</button>

					<button type="button"
						data-testid="market-tab-opportunities"
						onclick={() => { activeTab = 'opportunities'; loadMarketOpportunities(); loadCompetitiveAnalysis(); }}
						class="py-4 px-1 border-b-2 font-medium text-sm transition-all duration-200 hover:scale-[1.02] active:scale-[0.98]
							{activeTab === 'opportunities'
								? 'border-yellow-600 text-yellow-600'
								: 'border-transparent text-neutral-500 hover:text-neutral-700 dark:hover:text-neutral-300'}"
					>
						<div class="flex items-center space-x-2">
							<Lightbulb class="w-4 h-4" />
							<span>Opportunities</span>
						</div>
					</button>
				</nav>
			</div>

			<!-- Tab Content -->
			<div class="p-6">
				{#if activeTab === 'insights'}
					<InsightsTab
						{marketInsights}
						{marketTrends}
						{inventoryAnalysis}
					/>
				{:else if activeTab === 'trends'}
					<TrendsTab
						{pricePredictions}
						{seasonalPatterns}
						onLoadPredictions={loadPricePredictions}
						onLoadSeasonalPatterns={loadSeasonalPatterns}
					/>
				{:else if activeTab === 'segments'}
					<SegmentsTab
						{marketSegments}
						{demandAnalysis}
						onLoadSegments={loadMarketSegments}
					/>
				{:else if activeTab === 'opportunities'}
					<OpportunitiesTab
						{competitiveAnalysis}
						{marketOpportunities}
						{marketInsights}
						onLoadOpportunities={loadMarketOpportunities}
					/>
				{/if}
			</div>
		</div>
	{/if}
	{/if}
</div>

<style>
	.maritime-font {
		font-family: 'Inter', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
	}

	.empty-state {
		display: flex;
		flex-direction: column;
		align-items: center;
		justify-content: center;
		text-align: center;
	}

	:global(.empty-state-icon) {
		width: 3rem;
		height: 3rem;
		margin-bottom: 1rem;
	}

	.empty-state-title {
		font-size: 1.25rem;
		font-weight: 600;
		margin-bottom: 0.5rem;
	}

	.empty-state-description {
		font-size: 1rem;
		max-width: 28rem;
	}
</style>
