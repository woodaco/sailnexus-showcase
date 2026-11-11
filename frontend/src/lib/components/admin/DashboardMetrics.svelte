<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';
	import type { ScraperConfiguration, ScraperRun } from '$lib/types/scraper';

	interface Props {
		scrapers: ScraperConfiguration[];
	}

	let { scrapers = [] }: Props = $props();

	// Ensure scrapers is always an array
	let safescrapers = $derived(Array.isArray(scrapers) ? scrapers : []);

	// API-fetched metrics state
	interface DashboardStats {
		totalScrapers: number;
		activeScrapers: number;
		runningScrapers: number;
		totalRuns: number;
		successRate: number;
		totalItemsToday: number;
		itemsYesterday: number;
		recentErrors: number;
		alertsLastHour: number;
		totalItemsProcessed: number;
		avgResponseTimeSeconds: number;
		successRateLastWeek: number;
		systemHealth: string;
		uptime: number;
	}

	let apiStats = $state<DashboardStats | null>(null);
	let loadingStats = $state(true);

	onMount(() => {
		loadDashboardStats();
		const unsubscribe = onPoll('medium', loadDashboardStats);
		return unsubscribe;
	});

	async function loadDashboardStats() {
		try {
			const response = await apiService.get('/api/admin/analytics/overview');
			if (response.success && response.data) {
				const data = response.data as Record<string, unknown>;
				apiStats = {
					totalScrapers: (data.totalScrapers as number) ?? 0,
					activeScrapers: (data.activeScrapers as number) ?? 0,
					runningScrapers: (data.runningScrapers as number) ?? 0,
					totalRuns: (data.totalRuns as number) ?? 0,
					successRate: (data.successRate as number) ?? 0,
					totalItemsToday: (data.totalItemsToday as number) ?? 0,
					itemsYesterday: (data.itemsYesterday as number) ?? 0,
					recentErrors: (data.recentErrors as number) ?? 0,
					alertsLastHour: (data.alertsLastHour as number) ?? 0,
					totalItemsProcessed: (data.totalItemsProcessed as number) ?? 0,
					avgResponseTimeSeconds: (data.avgResponseTimeSeconds as number) ?? 0,
					successRateLastWeek: (data.successRateLastWeek as number) ?? 0,
					systemHealth: (data.systemHealth as string) ?? 'unknown',
					uptime: (data.uptime as number) ?? 100
				};
			}
		} catch (error) {
			logger.error('Error loading dashboard stats:', error);
		} finally {
			loadingStats = false;
		}
	}
	

	// Use API stats when available, fallback to calculated values from scrapers
	let totalScrapers = $derived(apiStats?.totalScrapers ?? safescrapers.length);
	// Active = enabled scrapers (IsActive=true), Running = currently executing
	let activeScrapers = $derived(apiStats?.activeScrapers ?? safescrapers.filter(s => s.isActive).length);
	let runningScrapers = $derived(apiStats?.runningScrapers ?? safescrapers.filter(s => s.status === 'Running' || s.status === 'running').length);
	let errorScrapers = $derived(safescrapers.filter(s => s.status === 'Error' || s.status === 'error').length);
	let idleScrapers = $derived(safescrapers.filter(s => s.status === 'Idle' || s.status === 'idle').length);

	// Calculate today's items processed - prefer API stats
	let itemsProcessedToday = $derived(apiStats?.totalItemsToday ?? calculateItemsProcessedToday(safescrapers));
	let totalItemsScraped = $derived(apiStats?.totalItemsProcessed ?? safescrapers.reduce((sum, s) => sum + (s.totalItemsScraped || 0), 0));
	let averageSuccessRate = $derived(apiStats?.successRate ?? calculateAverageSuccessRate(safescrapers));
	let recentErrors = $derived(apiStats?.alertsLastHour ?? calculateRecentErrors(safescrapers));

	function calculateItemsProcessedToday(scrapers: ScraperConfiguration[]) {
		const today = new Date();
		today.setHours(0, 0, 0, 0);
		
		let totalItems = 0;
		scrapers.forEach((scraper: ScraperConfiguration) => {
			if (scraper.scraperRuns) {
				scraper.scraperRuns.forEach((run: ScraperRun) => {
					const runDate = new Date(run.startTime);
					if (runDate >= today) {
						totalItems += run.itemsProcessed || 0;
					}
				});
			}
		});
		return totalItems;
	}

	function calculateAverageSuccessRate(scrapers: ScraperConfiguration[]) {
		if (scrapers.length === 0) return 0;
		
		const totalRuns = scrapers.reduce((sum, s) => sum + (s.successfulRuns || 0) + (s.failedRuns || 0), 0);
		const successfulRuns = scrapers.reduce((sum, s) => sum + (s.successfulRuns || 0), 0);
		
		return totalRuns > 0 ? Math.round((successfulRuns / totalRuns) * 100) : 0;
	}

	function calculateRecentErrors(scrapers: ScraperConfiguration[]) {
		const lastHour = new Date();
		lastHour.setHours(lastHour.getHours() - 1);
		
		let errorCount = 0;
		scrapers.forEach((scraper: ScraperConfiguration) => {
			if (scraper.status === 'Error') {
				errorCount++;
			}
			if (scraper.scraperRuns) {
				scraper.scraperRuns.forEach((run: ScraperRun) => {
					const runDate = new Date(run.startTime);
					if (runDate >= lastHour && run.status === 'Failed') {
						errorCount++;
					}
				});
			}
		});
		return errorCount;
	}

	function calculateAverageResponseTime(scrapers: ScraperConfiguration[]) {
		let totalDuration = 0;
		let totalRuns = 0;

		scrapers.forEach((scraper: ScraperConfiguration) => {
			if (scraper.scraperRuns) {
				scraper.scraperRuns.forEach((run: ScraperRun) => {
					// Handle different Duration formats - could be an object or directly a number
					let seconds = 0;
					if (run.duration) {
						if (typeof run.duration === 'number') {
							seconds = run.duration;
						} else if (typeof run.duration === 'object') {
							seconds = run.duration.totalSeconds ??
								(run.duration.hours ?? 0) * 3600 +
								(run.duration.minutes ?? 0) * 60 +
								(run.duration.seconds ?? 0);
						}
					}
					// Sanity check - ignore durations over 1 hour (3600s) as likely bad data
					if (seconds > 0 && seconds < 3600) {
						totalDuration += seconds;
						totalRuns++;
					}
				});
			}
		});

		return totalRuns > 0 ? (totalDuration / totalRuns).toFixed(1) : '0.0';
	}

	function getMetricTrend(current: number, previous: number): {
		direction: 'none' | 'up' | 'down' | 'neutral';
		percentage: number | string;
	} {
		// Handle edge cases more gracefully
		// Zero on both sides means we have no signal at all — distinguish from
		// a genuine flat trend so the UI can render "No data yet" instead of
		// a misleading "Stable".
		if (previous === 0 && current === 0) return { direction: 'none', percentage: 0 };
		if (previous === 0 && current > 0) return { direction: 'up', percentage: 'New' };
		if (current === 0 && previous > 0) return { direction: 'down', percentage: 'None' };

		const change = ((current - previous) / previous) * 100;
		// Cap extremely large percentage changes for display
		const cappedChange = Math.min(Math.abs(change), 999);
		return {
			direction: change > 0 ? 'up' : change < 0 ? 'down' : 'neutral',
			percentage: cappedChange.toFixed(1)
		};
	}

	// Calculate real previous period data from historical runs
	function calculateYesterdayItems(scrapers: ScraperConfiguration[]) {
		const today = new Date();
		today.setHours(0, 0, 0, 0);
		const yesterday = new Date(today);
		yesterday.setDate(yesterday.getDate() - 1);

		let totalItems = 0;
		scrapers.forEach((scraper: ScraperConfiguration) => {
			if (scraper.scraperRuns) {
				scraper.scraperRuns.forEach((run: ScraperRun) => {
					const runDate = new Date(run.startTime);
					if (runDate >= yesterday && runDate < today) {
						totalItems += run.itemsProcessed || 0;
					}
				});
			}
		});
		return totalItems;
	}

	function calculateYesterdayErrors(scrapers: ScraperConfiguration[]) {
		const today = new Date();
		today.setHours(0, 0, 0, 0);
		const yesterday = new Date(today);
		yesterday.setDate(yesterday.getDate() - 1);

		let errorCount = 0;
		scrapers.forEach((scraper: ScraperConfiguration) => {
			if (scraper.scraperRuns) {
				scraper.scraperRuns.forEach((run: ScraperRun) => {
					const runDate = new Date(run.startTime);
					if (runDate >= yesterday && runDate < today && run.status === 'Failed') {
						errorCount++;
					}
				});
			}
		});
		return errorCount;
	}

	function calculateLastWeekSuccessRate(scrapers: ScraperConfiguration[]) {
		const oneWeekAgo = new Date();
		oneWeekAgo.setDate(oneWeekAgo.getDate() - 7);
		const twoWeeksAgo = new Date();
		twoWeeksAgo.setDate(twoWeeksAgo.getDate() - 14);

		let totalRuns = 0;
		let successfulRuns = 0;

		scrapers.forEach((scraper: ScraperConfiguration) => {
			if (scraper.scraperRuns) {
				scraper.scraperRuns.forEach((run: ScraperRun) => {
					const runDate = new Date(run.startTime);
					if (runDate >= twoWeeksAgo && runDate < oneWeekAgo) {
						totalRuns++;
						if (run.status === 'Completed') {
							successfulRuns++;
						}
					}
				});
			}
		});

		return totalRuns > 0 ? Math.round((successfulRuns / totalRuns) * 100) : averageSuccessRate;
	}

	// Calculate previous period data for trend comparison - prefer API stats
	let yesterdayItems = $derived(apiStats?.itemsYesterday ?? calculateYesterdayItems(safescrapers));
	let yesterdayErrors = $derived(calculateYesterdayErrors(safescrapers));
	let lastWeekSuccessRate = $derived(apiStats?.successRateLastWeek ?? calculateLastWeekSuccessRate(safescrapers));

	// hasData per card — driven by the underlying source-count
	// (run-count / alert-count), not by the metric value itself. A zero
	// metric with a nonzero source is a real signal; a zero metric with
	// zero source is "no data yet" and must not render a Stable/Up/Down
	// pill.
	type Trend = { direction: 'none' | 'up' | 'down' | 'neutral'; percentage: number | string };
	const NO_DATA: Trend = { direction: 'none', percentage: 0 };

	// We have no historical baseline for active scraper count — always
	// "No data yet".
	let activeTrend: Trend = $derived(NO_DATA);

	let totalRuns = $derived(apiStats?.totalRuns ?? 0);
	let totalAlerts = $derived(
		(apiStats?.alertsLastHour ?? 0) + yesterdayErrors
	);

	let processedTrend: Trend = $derived(
		totalRuns === 0 ? NO_DATA : getMetricTrend(itemsProcessedToday, yesterdayItems)
	);
	let successRateTrend: Trend = $derived(
		totalRuns === 0 ? NO_DATA : getMetricTrend(averageSuccessRate, lastWeekSuccessRate)
	);
	let errorsTrend: Trend = $derived(
		totalAlerts === 0 ? NO_DATA : getMetricTrend(recentErrors, yesterdayErrors)
	);

	let avgResponseTime = $derived(apiStats?.avgResponseTimeSeconds ?? parseFloat(calculateAverageResponseTime(safescrapers)));

	// Derive system health status text from API data
	let systemHealthStatus = $derived.by(() => {
		const health = apiStats?.systemHealth ?? 'unknown';
		switch (health) {
			case 'good': return { text: 'All Systems Operational', color: 'text-emerald-300/60' };
			case 'degraded': return { text: 'Minor Performance Issues', color: 'text-yellow-300/60' };
			case 'warning': return { text: 'Attention Needed', color: 'text-orange-300/60' };
			case 'error': return { text: 'System Errors Detected', color: 'text-red-300/60' };
			case 'critical': return { text: 'Critical Issues', color: 'text-red-400' };
			case 'unknown':
			default: return { text: totalScrapers > 0 ? 'Awaiting Data' : 'No Scrapers Configured', color: 'text-cyan-300/60' };
		}
	});

	let healthPercentage = $derived.by(() => {
		// Don't show fake 100% - show actual success rate or 0 if no data
		if (apiStats?.successRate !== undefined && apiStats.successRate > 0) {
			return apiStats.successRate;
		}
		if (averageSuccessRate > 0) {
			return averageSuccessRate;
		}
		// Show 0 if no runs, not fake 100%
		return apiStats?.totalRuns === 0 ? 0 : averageSuccessRate;
	});

	let healthStatusText = $derived.by(() => {
		const rate = healthPercentage;
		if (apiStats?.totalRuns === 0) return 'No Runs Yet';
		if (rate >= 90) return 'Excellent';
		if (rate >= 75) return 'Good';
		if (rate >= 50) return 'Needs Attention';
		return 'Critical';
	});
</script>

<div class="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-4 gap-6">
	<!-- Active Systems -->
	<div class="metric-card p-6 data-stream relative overflow-hidden">
		<div class="absolute inset-0 bg-gradient-to-br from-cyan-500/5 via-transparent to-blue-500/5"></div>
		<div class="relative flex items-center">
			<div class="flex-shrink-0">
				<div class="w-12 h-12 bg-gradient-to-br from-cyan-500/20 to-blue-600/20 rounded-lg flex items-center justify-center border border-cyan-400/30">
					<svg class="w-6 h-6 text-cyan-300" fill="none" stroke="currentColor" viewBox="0 0 24 24"><path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 3v2m6-2v2M9 19v2m6-2v2M5 9H3m2 6H3m18-6h-2m2 6h-2M7 19h10a2 2 0 002-2V7a2 2 0 00-2-2H7a2 2 0 00-2 2v10a2 2 0 002 2zM9 9h6v6H9V9z" /></svg>
				</div>
			</div>
			<div class="ml-4 flex-1">
				<div class="flex items-baseline">
					<p class="metric-display text-2xl font-bold text-cyan-100">{activeScrapers}</p>
					<p class="ml-2 text-sm font-medium text-cyan-300/70">/ {totalScrapers}</p>
				</div>
				<p class="text-sm text-cyan-200/80">Active Systems</p>
			</div>
		</div>
		<div class="relative mt-4 pt-3 border-t border-cyan-400/20">
			<div class="flex items-center text-sm">
				{#if activeTrend.direction === 'up'}
					<svg class="w-4 h-4 text-emerald-400 mr-1" fill="currentColor" viewBox="0 0 20 20">
						<path fill-rule="evenodd" d="M5.293 9.707a1 1 0 010-1.414l4-4a1 1 0 011.414 0l4 4a1 1 0 01-1.414 1.414L11 7.414V15a1 1 0 11-2 0V7.414L6.707 9.707a1 1 0 01-1.414 0z" clip-rule="evenodd" />
					</svg>
					<span class="text-emerald-300 font-medium">+{activeTrend.percentage}%</span>
				{:else if activeTrend.direction === 'down'}
					<svg class="w-4 h-4 text-red-400 mr-1" fill="currentColor" viewBox="0 0 20 20">
						<path fill-rule="evenodd" d="M14.707 10.293a1 1 0 010 1.414l-4 4a1 1 0 01-1.414 0l-4-4a1 1 0 111.414-1.414L9 12.586V5a1 1 0 012 0v7.586l2.293-2.293a1 1 0 011.414 0z" clip-rule="evenodd" />
					</svg>
					<span class="text-red-300 font-medium">-{activeTrend.percentage}%</span>
				{:else if activeTrend.direction === 'none'}
					<span class="text-cyan-300/60">No data yet</span>
				{:else}
					<span class="text-cyan-300/60">Stable</span>
				{/if}
				{#if activeTrend.direction !== 'none'}
					<span class="text-cyan-300/60 ml-1">vs yesterday</span>
				{/if}
			</div>
		</div>
	</div>

	<!-- Data Processed Today -->
	<div class="metric-card-emerald p-6 data-stream relative overflow-hidden">
		<div class="absolute inset-0 bg-gradient-to-br from-emerald-500/5 via-transparent to-teal-500/5"></div>
		<div class="relative flex items-center">
			<div class="flex-shrink-0">
				<div class="w-12 h-12 bg-gradient-to-br from-emerald-500/20 to-teal-600/20 rounded-lg flex items-center justify-center border border-emerald-400/30">
					<svg class="w-6 h-6 text-emerald-300" fill="none" stroke="currentColor" viewBox="0 0 24 24"><path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 19v-6a2 2 0 00-2-2H5a2 2 0 00-2 2v6a2 2 0 002 2h2a2 2 0 002-2zm0 0V9a2 2 0 012-2h2a2 2 0 012 2v10m-6 0a2 2 0 002 2h2a2 2 0 002-2m0 0V5a2 2 0 012-2h2a2 2 0 012 2v14a2 2 0 01-2 2h-2a2 2 0 01-2-2z" /></svg>
				</div>
			</div>
			<div class="ml-4 flex-1">
				<p class="metric-display text-2xl font-bold text-emerald-100">{itemsProcessedToday.toLocaleString()}</p>
				<p class="text-sm text-emerald-200/80">Data Processed Today</p>
			</div>
		</div>
		<div class="relative mt-4 pt-3 border-t border-emerald-400/20">
			<div class="flex items-center text-sm">
				{#if processedTrend.direction === 'up'}
					<svg class="w-4 h-4 text-emerald-400 mr-1" fill="currentColor" viewBox="0 0 20 20">
						<path fill-rule="evenodd" d="M5.293 9.707a1 1 0 010-1.414l4-4a1 1 0 011.414 0l4 4a1 1 0 01-1.414 1.414L11 7.414V15a1 1 0 11-2 0V7.414L6.707 9.707a1 1 0 01-1.414 0z" clip-rule="evenodd" />
					</svg>
					<span class="text-emerald-300 font-medium">+{processedTrend.percentage}%</span>
				{:else if processedTrend.direction === 'down'}
					<svg class="w-4 h-4 text-red-400 mr-1" fill="currentColor" viewBox="0 0 20 20">
						<path fill-rule="evenodd" d="M14.707 10.293a1 1 0 010 1.414l-4 4a1 1 0 01-1.414 0l-4-4a1 1 0 111.414-1.414L9 12.586V5a1 1 0 012 0v7.586l2.293-2.293a1 1 0 011.414 0z" clip-rule="evenodd" />
					</svg>
					<span class="text-red-300 font-medium">-{processedTrend.percentage}%</span>
				{:else if processedTrend.direction === 'none'}
					<span class="text-emerald-300/60">No data yet</span>
				{:else}
					<span class="text-emerald-300/60">Stable</span>
				{/if}
				{#if processedTrend.direction !== 'none'}
					<span class="text-emerald-300/60 ml-1">vs yesterday</span>
				{/if}
			</div>
		</div>
	</div>

	<!-- Success Rate -->
	<div class="metric-card-purple p-6 data-stream relative overflow-hidden">
		<div class="absolute inset-0 bg-gradient-to-br from-purple-500/5 via-transparent to-pink-500/5"></div>
		<div class="relative flex items-center">
			<div class="flex-shrink-0">
				<div class="w-12 h-12 bg-gradient-to-br from-purple-500/20 to-pink-600/20 rounded-lg flex items-center justify-center border border-purple-400/30">
					<svg class="w-6 h-6 text-purple-300" fill="none" stroke="currentColor" viewBox="0 0 24 24"><path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12l2 2 4-4M7.835 4.697a3.42 3.42 0 001.946-.806 3.42 3.42 0 014.438 0 3.42 3.42 0 001.946.806 3.42 3.42 0 013.138 3.138 3.42 3.42 0 00.806 1.946 3.42 3.42 0 010 4.438 3.42 3.42 0 00-.806 1.946 3.42 3.42 0 01-3.138 3.138 3.42 3.42 0 00-1.946.806 3.42 3.42 0 01-4.438 0 3.42 3.42 0 00-1.946-.806 3.42 3.42 0 01-3.138-3.138 3.42 3.42 0 00-.806-1.946 3.42 3.42 0 010-4.438 3.42 3.42 0 00.806-1.946 3.42 3.42 0 013.138-3.138z" /></svg>
				</div>
			</div>
			<div class="ml-4 flex-1">
				<p class="metric-display text-2xl font-bold text-purple-100">{averageSuccessRate}%</p>
				<p class="text-sm text-purple-200/80">Success Rate</p>
			</div>
		</div>
		<div class="relative mt-4 pt-3 border-t border-purple-400/20">
			<div class="flex items-center text-sm">
				{#if successRateTrend.direction === 'up'}
					<svg class="w-4 h-4 text-emerald-400 mr-1" fill="currentColor" viewBox="0 0 20 20">
						<path fill-rule="evenodd" d="M5.293 9.707a1 1 0 010-1.414l4-4a1 1 0 011.414 0l4 4a1 1 0 01-1.414 1.414L11 7.414V15a1 1 0 11-2 0V7.414L6.707 9.707a1 1 0 01-1.414 0z" clip-rule="evenodd" />
					</svg>
					<span class="text-emerald-300 font-medium">+{successRateTrend.percentage}%</span>
				{:else if successRateTrend.direction === 'down'}
					<svg class="w-4 h-4 text-red-400 mr-1" fill="currentColor" viewBox="0 0 20 20">
						<path fill-rule="evenodd" d="M14.707 10.293a1 1 0 010 1.414l-4 4a1 1 0 01-1.414 0l-4-4a1 1 0 111.414-1.414L9 12.586V5a1 1 0 012 0v7.586l2.293-2.293a1 1 0 011.414 0z" clip-rule="evenodd" />
					</svg>
					<span class="text-red-300 font-medium">-{successRateTrend.percentage}%</span>
				{:else if successRateTrend.direction === 'none'}
					<span class="text-purple-300/60">No data yet</span>
				{:else}
					<span class="text-purple-300/60">Stable</span>
				{/if}
				{#if successRateTrend.direction !== 'none'}
					<span class="text-purple-300/60 ml-1">this week</span>
				{/if}
			</div>
		</div>
	</div>

	<!-- System Alerts -->
	<div class="metric-card-red p-6 data-stream relative overflow-hidden">
		<div class="absolute inset-0 bg-gradient-to-br from-red-500/5 via-transparent to-orange-500/5"></div>
		<div class="relative flex items-center">
			<div class="flex-shrink-0">
				<div class="w-12 h-12 bg-gradient-to-br from-red-500/20 to-orange-600/20 rounded-lg flex items-center justify-center border border-red-400/30">
					<svg class="w-6 h-6 text-red-300" fill="none" stroke="currentColor" viewBox="0 0 24 24"><path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-2.5L13.732 4c-.77-.833-1.732-.833-2.464 0L4.35 16.5c-.77.833.192 2.5 1.732 2.5z" /></svg>
				</div>
			</div>
			<div class="ml-4 flex-1">
				<p class="metric-display text-2xl font-bold text-red-100">{recentErrors}</p>
				<p class="text-sm text-red-200/80">System Alerts</p>
			</div>
		</div>
		<div class="relative mt-4 pt-3 border-t border-red-400/20">
			<div class="flex items-center text-sm">
				{#if errorsTrend.direction === 'down'}
					<svg class="w-4 h-4 text-emerald-400 mr-1" fill="currentColor" viewBox="0 0 20 20">
						<path fill-rule="evenodd" d="M14.707 10.293a1 1 0 010 1.414l-4 4a1 1 0 01-1.414 0l-4-4a1 1 0 111.414-1.414L9 12.586V5a1 1 0 012 0v7.586l2.293-2.293a1 1 0 011.414 0z" clip-rule="evenodd" />
					</svg>
					<span class="text-emerald-300 font-medium">-{errorsTrend.percentage}% alerts</span>
				{:else if errorsTrend.direction === 'up'}
					<svg class="w-4 h-4 text-red-400 mr-1" fill="currentColor" viewBox="0 0 20 20">
						<path fill-rule="evenodd" d="M5.293 9.707a1 1 0 010-1.414l4-4a1 1 0 011.414 0l4 4a1 1 0 01-1.414 1.414L11 7.414V15a1 1 0 11-2 0V7.414L6.707 9.707a1 1 0 01-1.414 0z" clip-rule="evenodd" />
					</svg>
					<span class="text-red-300 font-medium">+{errorsTrend.percentage}% alerts</span>
				{:else if errorsTrend.direction === 'none'}
					<span class="text-red-300/60">No data yet</span>
				{:else}
					<span class="text-red-300/60">Systems Stable</span>
				{/if}
				{#if errorsTrend.direction !== 'none'}
					<span class="text-red-300/60 ml-1">vs last hour</span>
				{/if}
			</div>
		</div>
	</div>
</div>

<!-- System Status Display Row - Fleet Operations -->
<div class="grid grid-cols-1 md:grid-cols-3 gap-6 mt-6">
	<!-- Total Data Processed -->
	<div class="metric-card p-6 data-stream relative overflow-hidden group">
		<div class="absolute inset-0 bg-gradient-to-br from-cyan-500/10 via-blue-500/5 to-purple-500/10 group-hover:from-cyan-500/20 group-hover:via-blue-500/10 group-hover:to-purple-500/20 transition-all duration-500"></div>
		<div class="relative flex items-center">
			<div class="flex-shrink-0">
				<div class="w-12 h-12 bg-gradient-to-br from-cyan-500/30 to-blue-600/30 rounded-lg flex items-center justify-center border-2 border-cyan-400/50 group-hover:border-cyan-400/80 transition-all duration-300">
					<svg class="w-8 h-8 text-cyan-200 group-hover:text-cyan-100 transition-colors duration-300" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 7v10c0 2.21 3.582 4 8 4s8-1.79 8-4V7M4 7c0 2.21 3.582 4 8 4s8-1.79 8-4M4 7c0-2.21 3.582-4 8-4s8 1.79 8 4m0 5c0 2.21-3.582 4-8 4s-8-1.79-8-4" />
					</svg>
				</div>
			</div>
			<div class="ml-4 flex-1">
				<p class="metric-display text-3xl font-bold text-cyan-100 group-hover:text-white transition-colors duration-300">{totalItemsScraped.toLocaleString()}</p>
				<p class="holographic-text text-sm">Total Data Processed</p>
				<p class="text-xs {systemHealthStatus.color} mt-1">{systemHealthStatus.text}</p>
			</div>
		</div>
	</div>

	<!-- System Health Status -->
	<div class="metric-card-emerald p-6 data-stream relative overflow-hidden group">
		<div class="absolute inset-0 bg-gradient-to-br from-emerald-500/10 via-teal-500/5 to-green-500/10 group-hover:from-emerald-500/20 group-hover:via-teal-500/10 group-hover:to-green-500/20 transition-all duration-500"></div>
		<div class="relative flex items-center">
			<div class="flex-shrink-0">
				<div class="w-12 h-12 bg-gradient-to-br from-emerald-500/30 to-teal-600/30 rounded-lg flex items-center justify-center border-2 border-emerald-400/50 group-hover:border-emerald-400/80 transition-all duration-300">
					<svg class="w-8 h-8 text-emerald-200 group-hover:text-emerald-100 transition-colors duration-300 animate-pulse" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 8v4l3 3m6-3a9 9 0 11-18 0 9 9 0 0118 0z" />
					</svg>
				</div>
			</div>
			<div class="ml-4 flex-1">
				<p class="metric-display text-3xl font-bold text-emerald-100 group-hover:text-white transition-colors duration-300">{healthPercentage}%</p>
				<p class="holographic-text text-sm">System Health</p>
				<p class="text-xs text-emerald-300/60 mt-1">{healthStatusText}</p>
			</div>
		</div>
	</div>

	<!-- Average Response Time -->
	<div class="metric-card-purple p-6 data-stream relative overflow-hidden group">
		<div class="absolute inset-0 bg-gradient-to-br from-purple-500/10 via-pink-500/5 to-violet-500/10 group-hover:from-purple-500/20 group-hover:via-pink-500/10 group-hover:to-violet-500/20 transition-all duration-500"></div>
		<div class="relative flex items-center">
			<div class="flex-shrink-0">
				<div class="w-12 h-12 bg-gradient-to-br from-purple-500/30 to-pink-600/30 rounded-lg flex items-center justify-center border-2 border-purple-400/50 group-hover:border-purple-400/80 transition-all duration-300">
					<svg class="w-8 h-8 text-purple-200 group-hover:text-purple-100 transition-colors duration-300" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M13 10V3L4 14h7v7l9-11h-7z" />
					</svg>
				</div>
			</div>
			<div class="ml-4 flex-1">
				<p class="metric-display text-3xl font-bold text-purple-100 group-hover:text-white transition-colors duration-300">{avgResponseTime.toFixed(1)}s</p>
				<p class="holographic-text text-sm">Avg Response Time</p>
				<p class="text-xs text-purple-300/60 mt-1">Maritime Speed</p>
			</div>
		</div>
	</div>
</div>

