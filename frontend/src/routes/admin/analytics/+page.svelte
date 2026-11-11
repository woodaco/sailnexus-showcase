<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, onDestroy } from 'svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import { scraperStore } from '$lib/stores/scraperStore.svelte';
	import { adminAnalyticsStore } from '$lib/stores/adminAnalyticsStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { BarChart3, TrendingUp, Activity, AlertTriangle, RefreshCw, Clock, BarChart2 } from '@lucide/svelte';
	import { formatDurationSeconds } from '$lib/utils/dateUtils';
	import DataVolumeChart from '$lib/components/admin/DataVolumeChart.svelte';
	import AnalyticsConnectionBanner from '$lib/components/admin/analytics/AnalyticsConnectionBanner.svelte';
	import { AdminPage, AdminLoading } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';

	const analyticsTabs = tabsForParent('Analytics');

	let unsubscribePoll: (() => void) | undefined;

	onMount(async () => {
		try {
			// Load all analytics data through the dedicated store
			await Promise.all([
				scraperStore.loadScrapers(),
				adminAnalyticsStore.loadAll()
			]);

			// Use centralized polling manager for auto-refresh (visibility-aware)
			unsubscribePoll = onPoll('medium', () => adminAnalyticsStore.loadAll());

			// Set up SignalR listeners for real-time updates
			setupSignalRListeners();

		} catch (error) {
			logger.error('Error loading analytics:', error);
			if (notifications) {
				notifications.add({
					type: 'error',
					title: 'Analytics Error',
					message: 'Failed to load analytics data',
					duration: 5000
				});
			}
		}
	});

	onDestroy(() => {
		unsubscribePoll?.();
		signalrService.off('ScrapingCompleted', handleScrapingCompleted);
		signalrService.off('ScrapingError', handleScrapingError);
	});
	
	const handleScrapingCompleted = () => {
		// Refresh analytics after scraping completion
		setTimeout(() => adminAnalyticsStore.loadAll(), 2000);
	};

	const handleScrapingError = () => {
		// Refresh analytics after errors
		setTimeout(() => adminAnalyticsStore.loadAll(), 2000);
	};

	function setupSignalRListeners() {
		// Listen for scraper events to trigger analytics refresh
		signalrService.on('ScrapingCompleted', handleScrapingCompleted);
		signalrService.on('ScrapingError', handleScrapingError);
	}
	
	async function handleRefresh() {
		await adminAnalyticsStore.loadAll();
		if (notifications) {
			notifications.add({
				type: 'success',
				title: 'Analytics Refreshed',
				message: 'All analytics data has been updated',
				duration: 3000
			});
		}
	}

	// Computed properties that integrate multiple data sources
	const overviewMetrics = $derived.by(() => {
		if (adminAnalyticsStore.overview) {
			const ov = adminAnalyticsStore.overview;
			return {
				totalScrapers: ov.totalScrapers,
				activeScrapers: ov.activeScrapers,
				totalListings: ov.totalListings,
				newListingsToday: ov.newListingsToday,
				systemHealth: adminAnalyticsStore.systemHealthStatus,
				dataQualityScore: ov.dataQualityScore,
				recentErrors: ov.recentErrors,
				successRate: Math.round(ov.successRate)
			};
		} else {
			// Fallback to scraperStore data
			const safeScrapers = Array.isArray(scraperStore.scrapers) ? scraperStore.scrapers : [];
			const totalRuns = safeScrapers.reduce((sum, s) => sum + (s.successfulRuns || 0) + (s.failedRuns || 0), 0);
			const successfulRuns = safeScrapers.reduce((sum, s) => sum + (s.successfulRuns || 0), 0);
			const successRate = totalRuns > 0 ? Math.round((successfulRuns / totalRuns) * 100) : 0;

			return {
				totalScrapers: scraperStore.totalScrapersCount || 0,
				activeScrapers: scraperStore.activeScrapersCount || 0,
				totalListings: safeScrapers.reduce((sum, s) => sum + (s.totalItemsScraped || 0), 0),
				newListingsToday: scraperStore.totalItemsToday || 0,
				systemHealth: 'unknown',
				dataQualityScore: 0,
				recentErrors: scraperStore.recentErrorsCount,
				successRate
			};
		}
	});
	
	const isLoading = $derived.by(() => {
		return adminAnalyticsStore.isLoading || scraperStore.loading;
	});
	
	const systemHealthColor = $derived.by(() => {
		const health = adminAnalyticsStore.systemHealthStatus;
		if (health === 'healthy') return 'text-green-500';
		if (health === 'degraded') return 'text-yellow-500';
		if (health === 'critical') return 'text-red-500';
		return 'text-gray-500';
	});
	
	const performanceStatusColor = $derived.by(() => {
		const status = adminAnalyticsStore.performanceStatus;
		if (status === 'good') return 'text-green-500';
		if (status === 'warning') return 'text-yellow-500';
		if (status === 'critical') return 'text-red-500';
		return 'text-gray-500';
	});
</script>

<svelte:head>
	<title>Analytics Overview — SailNexus</title>
</svelte:head>

<AdminPage
	title="Analytics"
	description="Monitor your scraper performance and data quality"
	tabs={analyticsTabs}
>
	{#snippet actions()}
		<Badge variant="outline" class={systemHealthColor}>
			<Activity class="w-3 h-3 mr-1" />
			{adminAnalyticsStore.systemHealthStatus}
		</Badge>
		<Button variant="outline" size="sm" onclick={handleRefresh} disabled={isLoading}>
			<RefreshCw class="w-4 h-4 sm:mr-2 {isLoading ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">{isLoading ? 'Updating…' : 'Refresh'}</span>
		</Button>
	{/snippet}

<div class="space-y-6">
	<AnalyticsConnectionBanner />
	{#if adminAnalyticsStore.lastUpdated.overview}
		<p class="text-xs text-cyan-300/60">
			<Clock class="inline w-3 h-3 mr-1" />
			Last updated: {adminAnalyticsStore.lastUpdated.overview.toLocaleTimeString()}
		</p>
	{/if}

	{#if isLoading && !adminAnalyticsStore.overview}
		<AdminLoading label="Loading analytics data…" />
	{:else}
		<!-- Key Metrics -->
		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
			<Card class="relative">
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Total Scrapers</CardTitle>
					<BarChart3 class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{overviewMetrics.totalScrapers}</div>
					<p class="text-xs text-muted-foreground">
						{overviewMetrics.activeScrapers} currently active
					</p>
				</CardContent>
				{#if isLoading}
					<div class="absolute inset-0 bg-background/50 flex items-center justify-center">
						<RefreshCw class="w-4 h-4 animate-spin" />
					</div>
				{/if}
			</Card>

			<Card class="relative">
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Success Rate</CardTitle>
					<TrendingUp class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold {overviewMetrics.successRate >= 80 ? 'text-green-500' : overviewMetrics.successRate >= 60 ? 'text-yellow-500' : 'text-red-500'}">
						{overviewMetrics.successRate}%
					</div>
					<p class="text-xs text-muted-foreground">
						Based on recent runs
					</p>
				</CardContent>
				{#if isLoading}
					<div class="absolute inset-0 bg-background/50 flex items-center justify-center">
						<RefreshCw class="w-4 h-4 animate-spin" />
					</div>
				{/if}
			</Card>

			<Card class="relative">
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Total Listings</CardTitle>
					<Activity class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{(overviewMetrics.totalListings || 0).toLocaleString()}</div>
					<p class="text-xs text-muted-foreground">
						{overviewMetrics.newListingsToday || 0} added today
					</p>
				</CardContent>
				{#if isLoading}
					<div class="absolute inset-0 bg-background/50 flex items-center justify-center">
						<RefreshCw class="w-4 h-4 animate-spin" />
					</div>
				{/if}
			</Card>

			<Card class="relative">
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Data Quality</CardTitle>
					<AlertTriangle class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold {overviewMetrics.dataQualityScore >= 80 ? 'text-green-500' : overviewMetrics.dataQualityScore >= 60 ? 'text-yellow-500' : 'text-red-500'}">
						{overviewMetrics.dataQualityScore}%
					</div>
					<p class="text-xs text-muted-foreground">
						{overviewMetrics.recentErrors} recent errors
					</p>
				</CardContent>
				{#if isLoading}
					<div class="absolute inset-0 bg-background/50 flex items-center justify-center">
						<RefreshCw class="w-4 h-4 animate-spin" />
					</div>
				{/if}
			</Card>
		</div>

		<!-- Data Volume Chart -->
		<Card>
			<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
				<CardTitle class="flex items-center gap-2">
					<BarChart2 class="h-5 w-5" />
					Weekly Data Volume
				</CardTitle>
			</CardHeader>
			<CardContent>
				<DataVolumeChart />
			</CardContent>
		</Card>

		<!-- Performance Status Cards -->
		{#if adminAnalyticsStore.performanceAnalytics}
			{@const perf = adminAnalyticsStore.performanceAnalytics}
			<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
				<Card>
					<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
						<CardTitle class="text-sm font-medium">Avg Run Time ({perf.period})</CardTitle>
						<Activity class="h-4 w-4 text-muted-foreground" />
					</CardHeader>
					<CardContent>
						<div class="text-2xl font-bold">
							{formatDurationSeconds(perf.averageRunSeconds)}
						</div>
						<p class="text-xs text-muted-foreground">p95: {formatDurationSeconds(perf.p95RunSeconds)}</p>
					</CardContent>
				</Card>

				<Card>
					<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
						<CardTitle class="text-sm font-medium">System Load</CardTitle>
						<TrendingUp class="h-4 w-4 text-muted-foreground" />
					</CardHeader>
					<CardContent>
						<div class="text-2xl font-bold {performanceStatusColor}">
							{perf.systemLoad}%
						</div>
						<p class="text-xs text-muted-foreground">Backend process CPU</p>
					</CardContent>
				</Card>

				<Card>
					<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
						<CardTitle class="text-sm font-medium">Error Rate</CardTitle>
						<AlertTriangle class="h-4 w-4 text-muted-foreground" />
					</CardHeader>
					<CardContent>
						<div class="text-2xl font-bold {perf.errorRate > 5 ? 'text-red-500' : perf.errorRate > 2 ? 'text-yellow-500' : 'text-green-500'}">
							{perf.errorRate}%
						</div>
						<p class="text-xs text-muted-foreground">Failed runs ({perf.period})</p>
					</CardContent>
				</Card>
			</div>
		{/if}

		<!-- Data Quality Details -->
		{#if adminAnalyticsStore.qualityAnalytics}
			{@const qa = adminAnalyticsStore.qualityAnalytics}
			<Card>
				<CardHeader>
					<CardTitle>Data Quality Breakdown</CardTitle>
				</CardHeader>
				<CardContent>
					<div class="grid grid-cols-2 md:grid-cols-4 gap-4">
						<div class="text-center p-3 bg-muted rounded-lg">
							<p class="text-2xl font-bold text-green-500">{qa.dataCompleteness.toFixed(1)}%</p>
							<p class="text-sm text-muted-foreground">Completeness</p>
						</div>
						<div class="text-center p-3 bg-muted rounded-lg">
							<p class="text-2xl font-bold text-blue-500">{qa.dataAccuracy.toFixed(1)}%</p>
							<p class="text-sm text-muted-foreground">Accuracy</p>
						</div>
						<div class="text-center p-3 bg-muted rounded-lg">
							<p class="text-2xl font-bold text-purple-500">{qa.dataConsistency.toFixed(1)}%</p>
							<p class="text-sm text-muted-foreground">Consistency</p>
						</div>
						<div class="text-center p-3 bg-muted rounded-lg">
							<p class="text-2xl font-bold text-orange-500">{qa.totalRecords > 0 ? ((qa.duplicateRecords / qa.totalRecords) * 100).toFixed(1) : '0'}%</p>
							<p class="text-sm text-muted-foreground">Duplicate Rate</p>
						</div>
					</div>
					<div class="mt-4 grid grid-cols-3 gap-4 text-center text-sm">
						<div>
							<p class="text-lg font-medium">{qa.totalRecords.toLocaleString()}</p>
							<p class="text-muted-foreground">Total Records</p>
						</div>
						<div>
							<p class="text-lg font-medium text-green-500">{qa.validRecords.toLocaleString()}</p>
							<p class="text-muted-foreground">Valid Records</p>
						</div>
						<div>
							<p class="text-lg font-medium text-yellow-500">{qa.incompleteRecords.toLocaleString()}</p>
							<p class="text-muted-foreground">Incomplete</p>
						</div>
					</div>
				</CardContent>
			</Card>
		{/if}

		<!-- Quick Actions -->
		<Card>
			<CardHeader>
				<CardTitle>Quick Actions</CardTitle>
			</CardHeader>
			<CardContent class="space-y-4">
				<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
					<Button variant="outline" onclick={() => window.location.href = '/admin/scrapers'}>
						<BarChart3 class="mr-2 h-4 w-4" />
						Scraper Dashboard
					</Button>
					<Button variant="outline" onclick={() => window.location.href = '/admin/system'}>
						<Activity class="mr-2 h-4 w-4" />
						System Status
					</Button>
					<Button variant="outline" onclick={() => window.location.href = '/admin/schedule'}>
						<TrendingUp class="mr-2 h-4 w-4" />
						Scheduling
					</Button>
				</div>
			</CardContent>
		</Card>

		<!-- Top Performing Scrapers -->
		{#if adminAnalyticsStore.topPerformingScrapers.length > 0}
			<Card>
				<CardHeader>
					<CardTitle>Top Performing Scrapers</CardTitle>
				</CardHeader>
				<CardContent>
					<div class="space-y-3">
						{#each adminAnalyticsStore.topPerformingScrapers as scraper}
							<div class="flex items-center justify-between p-3 rounded-lg border">
								<div>
									<h4 class="font-medium">{scraper.name}</h4>
									<p class="text-sm text-muted-foreground">
										{scraper.avgListingsPerRun} avg listings per run
									</p>
								</div>
								<div class="text-right">
									<Badge variant={scraper.successRate >= 90 ? 'default' : scraper.successRate >= 70 ? 'secondary' : 'destructive'}>
										{Math.round(scraper.successRate)}% success
									</Badge>
									<p class="text-xs text-muted-foreground mt-1">
										Last run: {scraper.lastRun && new Date(scraper.lastRun).getTime() > 0
											? new Date(scraper.lastRun).toLocaleDateString()
											: 'Never'}
									</p>
								</div>
							</div>
						{/each}
					</div>
				</CardContent>
			</Card>
		{/if}
		
		<!-- Data Quality Issues -->
		{#if adminAnalyticsStore.criticalIssues.length > 0}
			<Card class="border-amber-200 bg-amber-50">
				<CardHeader>
					<CardTitle class="text-amber-800 flex items-center">
						<AlertTriangle class="w-5 h-5 mr-2" />
						Data Quality Issues
					</CardTitle>
					<p class="text-sm text-amber-600">Listings with missing or incomplete data</p>
				</CardHeader>
				<CardContent>
					<div class="space-y-3">
						{#each adminAnalyticsStore.criticalIssues as issue}
							<div class="flex items-center justify-between p-2 bg-white rounded border border-amber-100">
								<div>
									<span class="text-amber-800 font-medium">{issue.type}</span>
									{#if issue.description}
										<p class="text-xs text-amber-600">{issue.description}</p>
									{/if}
								</div>
								<Badge variant="outline" class="bg-amber-100 text-amber-800 border-amber-300">{issue.count} listings</Badge>
							</div>
						{/each}
					</div>
				</CardContent>
			</Card>
		{/if}
	{/if}
</div>
</AdminPage>
