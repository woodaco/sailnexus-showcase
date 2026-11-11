<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { goto } from '$app/navigation';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { adminAnalyticsStore } from '$lib/stores/adminAnalyticsStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import { formatDurationSeconds } from '$lib/utils/dateUtils';

	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Progress } from '$lib/components/ui/progress';
	import { Switch } from '$lib/components/ui/switch';

	import { TrendingUp, Clock, RefreshCw, AlertTriangle, Activity, Monitor, Download } from '@lucide/svelte';

	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';

	const analyticsTabs = tabsForParent('Analytics');

	// Run-duration health bands for scrape jobs (seconds). A scrape run that
	// finishes inside 2 minutes is fast; beyond 10 minutes is worth a look.
	const RUN_FAST_SECONDS = 120;
	const RUN_NORMAL_SECONDS = 600;

	let user = $derived(authStore.user);
	let autoRefresh = $state(true);
	let unsubscribePoll: (() => void) | null = null;

	// Use adminAnalyticsStore for all data
	const loading = $derived(adminAnalyticsStore.loading.performance);
	const error = $derived(adminAnalyticsStore.errors.performance);
	const perf = $derived(adminAnalyticsStore.performanceAnalytics);

	const handleScrapingCompleted = () => {
		// Refresh performance metrics after scraping completion
		setTimeout(() => adminAnalyticsStore.loadPerformanceAnalytics(), 2000);
	};

	onMount(async () => {
		if (!user?.roles.includes('Admin') && !user?.roles.includes('SuperAdmin')) {
			goto('/admin/scrapers');
			return;
		}

		await adminAnalyticsStore.loadPerformanceAnalytics();
		startAutoRefresh();

		// Set up SignalR listeners for real-time updates
		signalrService.on('ScrapingCompleted', handleScrapingCompleted);
	});

	onDestroy(() => {
		if (unsubscribePoll) {
			unsubscribePoll();
			unsubscribePoll = null;
		}
		signalrService.off('ScrapingCompleted', handleScrapingCompleted);
	});

	async function loadPerformanceMetrics() {
		await adminAnalyticsStore.loadPerformanceAnalytics();

		if (adminAnalyticsStore.errors.performance && notifications) {
			notifications.add({
				type: 'error',
				title: 'Performance Analytics Error',
				message: adminAnalyticsStore.errors.performance,
				duration: 5000
			});
		}
	}

	function startAutoRefresh() {
		if (unsubscribePoll) {
			unsubscribePoll();
			unsubscribePoll = null;
		}

		if (autoRefresh) {
			unsubscribePoll = onPoll('medium', () => {
				adminAnalyticsStore.loadPerformanceAnalytics();
			});
		}
	}

	function getStatusColor(status: string): string {
		switch (status) {
			case 'excellent': return 'bg-green-500';
			case 'good': return 'bg-blue-500';
			case 'needs_attention': return 'bg-yellow-500';
			case 'poor': return 'bg-red-500';
			default: return 'bg-gray-500';
		}
	}

	function getStatusText(status: string): string {
		switch (status) {
			case 'excellent': return 'Excellent';
			case 'good': return 'Good';
			case 'needs_attention': return 'Needs Attention';
			case 'poor': return 'Poor';
			default: return 'Unknown';
		}
	}

	function exportPerformanceReport() {
		if (!perf) return;

		const report = {
			timestamp: new Date().toISOString(),
			metrics: perf,
			lastUpdated: adminAnalyticsStore.lastUpdated.performance
		};

		const blob = new Blob([JSON.stringify(report, null, 2)], { type: 'application/json' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `performance-report-${new Date().toISOString().split('T')[0]}.json`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);

		if (notifications) {
			notifications.add({ title: 'Success', message: 'Performance report exported', type: 'success' });
		}
	}

	// Update auto-refresh when setting changes
	$effect(() => {
		startAutoRefresh();
	});
</script>

<svelte:head>
	<title>Performance Analytics — SailNexus</title>
</svelte:head>

<AdminPage
	title="Performance"
	description="Monitor scraper run performance and backend health"
	tabs={analyticsTabs}
>
	{#snippet actions()}
		<label class="hidden items-center gap-2 text-sm text-cyan-300/70 sm:inline-flex">
			Auto
			<Switch bind:checked={autoRefresh} />
		</label>
		<Button variant="outline" size="sm" onclick={loadPerformanceMetrics} disabled={loading}>
			<RefreshCw class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
		<Button variant="outline" size="sm" onclick={exportPerformanceReport}>
			<Download class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Export</span>
		</Button>
	{/snippet}

{#if loading}
	<AdminLoading label="Loading performance metrics…" />
{:else if error}
	<AdminError message={error} onRetry={loadPerformanceMetrics} />
{:else if perf}
	<div class="space-y-6">
		{#if adminAnalyticsStore.lastUpdated.performance}
			<p class="text-xs text-cyan-300/60">
				Last updated: {adminAnalyticsStore.lastUpdated.performance.toLocaleTimeString()}
			</p>
		{/if}
		<!-- Performance Overview -->
		<div class="grid grid-cols-1 md:grid-cols-4 gap-6">
			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Avg Run Time ({perf.period})</CardTitle>
					<Clock class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{formatDurationSeconds(perf.averageRunSeconds)}</div>
					<div class="flex items-center text-xs {perf.averageRunSeconds <= RUN_NORMAL_SECONDS ? 'text-green-500' : 'text-yellow-500'}">
						{#if perf.averageRunSeconds <= RUN_FAST_SECONDS}
							<TrendingUp class="h-3 w-3 mr-1" />
							Fast runs
						{:else if perf.averageRunSeconds <= RUN_NORMAL_SECONDS}
							<Activity class="h-3 w-3 mr-1" />
							Normal runs
						{:else}
							<AlertTriangle class="h-3 w-3 mr-1" />
							Slow runs
						{/if}
						<span class="ml-2 text-muted-foreground">p95 {formatDurationSeconds(perf.p95RunSeconds)} · p99 {formatDurationSeconds(perf.p99RunSeconds)}</span>
					</div>
				</CardContent>
			</Card>

			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">System Load</CardTitle>
					<Monitor class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{perf.systemLoad}%</div>
					<div class="flex items-center text-xs {perf.systemLoad > 80 ? 'text-red-500' : perf.systemLoad > 60 ? 'text-yellow-500' : 'text-green-500'}">
						{#if perf.systemLoad <= 60}
							<TrendingUp class="h-3 w-3 mr-1" />
							Normal load
						{:else if perf.systemLoad <= 80}
							<Activity class="h-3 w-3 mr-1" />
							Moderate load
						{:else}
							<AlertTriangle class="h-3 w-3 mr-1" />
							High load
						{/if}
					</div>
				</CardContent>
			</Card>

			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Memory Usage</CardTitle>
					<Activity class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{perf.memoryUsage}%</div>
					<div class="flex items-center text-xs {perf.memoryUsage > 85 ? 'text-red-500' : perf.memoryUsage > 70 ? 'text-yellow-500' : 'text-green-500'}">
						{#if perf.memoryUsage <= 70}
							<TrendingUp class="h-3 w-3 mr-1" />
							Normal usage
						{:else if perf.memoryUsage <= 85}
							<Activity class="h-3 w-3 mr-1" />
							Moderate usage
						{:else}
							<AlertTriangle class="h-3 w-3 mr-1" />
							High usage
						{/if}
					</div>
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
					<p class="text-xs text-muted-foreground">
						{perf.errorRate <= 2 ? 'Excellent' : perf.errorRate <= 5 ? 'Acceptable' : 'Needs attention'} — failed runs ({perf.period})
					</p>
				</CardContent>
			</Card>
		</div>

		<!-- System Resources -->
		<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
			<Card>
				<CardHeader>
					<CardTitle>System Resources</CardTitle>
					<CardDescription>Current backend resource utilization</CardDescription>
				</CardHeader>
				<CardContent class="space-y-4">
					<div>
						<div class="flex justify-between text-sm mb-1">
							<span>Disk Usage</span>
							<span>{perf.diskUsage}%</span>
						</div>
						<Progress value={perf.diskUsage} class="h-2" />
					</div>
					<div>
						<div class="flex justify-between text-sm mb-1">
							<span>Memory Usage</span>
							<span>{perf.memoryUsage}%</span>
						</div>
						<Progress value={perf.memoryUsage} class="h-2" />
					</div>
					<div>
						<div class="flex justify-between text-sm mb-1">
							<span>Scrape Runs Per Day ({perf.period} avg)</span>
							<span>{perf.runsPerDay}</span>
						</div>
					</div>
					<div>
						<div class="flex justify-between text-sm mb-1">
							<span>Backend Uptime</span>
							<span>{formatDurationSeconds(perf.uptimeSeconds)}</span>
						</div>
						<div class="text-xs text-muted-foreground">Since the backend process last started</div>
					</div>
				</CardContent>
			</Card>

			<Card>
				<CardHeader>
					<CardTitle>Performance Status</CardTitle>
					<CardDescription>Current system health indicators</CardDescription>
				</CardHeader>
				<CardContent class="space-y-4">
					<div class="flex items-center justify-between">
						<span class="text-sm">Run Duration</span>
						<Badge variant={perf.averageRunSeconds <= RUN_FAST_SECONDS ? 'default' : perf.averageRunSeconds <= RUN_NORMAL_SECONDS ? 'secondary' : 'destructive'}>
							{perf.averageRunSeconds <= RUN_FAST_SECONDS ? 'Fast' : perf.averageRunSeconds <= RUN_NORMAL_SECONDS ? 'Normal' : 'Slow'}
						</Badge>
					</div>
					<div class="flex items-center justify-between">
						<span class="text-sm">System Load</span>
						<Badge variant={perf.systemLoad <= 60 ? 'default' : perf.systemLoad <= 80 ? 'secondary' : 'destructive'}>
							{perf.systemLoad <= 60 ? 'Normal' : perf.systemLoad <= 80 ? 'Moderate' : 'High'}
						</Badge>
					</div>
					<div class="flex items-center justify-between">
						<span class="text-sm">Memory Usage</span>
						<Badge variant={perf.memoryUsage <= 70 ? 'default' : perf.memoryUsage <= 85 ? 'secondary' : 'destructive'}>
							{perf.memoryUsage <= 70 ? 'Normal' : perf.memoryUsage <= 85 ? 'Moderate' : 'High'}
						</Badge>
					</div>
					<div class="flex items-center justify-between">
						<span class="text-sm">Error Rate</span>
						<Badge variant={perf.errorRate <= 2 ? 'default' : perf.errorRate <= 5 ? 'secondary' : 'destructive'}>
							{perf.errorRate <= 2 ? 'Excellent' : perf.errorRate <= 5 ? 'Acceptable' : 'Poor'}
						</Badge>
					</div>
				</CardContent>
			</Card>
		</div>

		<!-- Per-Scraper Performance -->
		{#if perf.scraperPerformance.length > 0}
			<Card>
				<CardHeader>
					<CardTitle>Per-Scraper Performance ({perf.period})</CardTitle>
					<CardDescription>Run duration, throughput, and error rate per scraper</CardDescription>
				</CardHeader>
				<CardContent>
					<div class="overflow-x-auto">
						<table class="w-full">
							<thead>
								<tr class="border-b">
									<th class="text-left py-3 px-4 font-medium">Scraper</th>
									<th class="text-left py-3 px-4 font-medium">Avg Run Time</th>
									<th class="text-left py-3 px-4 font-medium">Items / Hour</th>
									<th class="text-left py-3 px-4 font-medium">Error Rate</th>
									<th class="text-left py-3 px-4 font-medium">Status</th>
								</tr>
							</thead>
							<tbody>
								{#each perf.scraperPerformance as scraper}
									<tr class="border-b hover:bg-muted/50 transition-colors">
										<td class="py-3 px-4 font-medium">{scraper.name}</td>
										<td class="py-3 px-4">{formatDurationSeconds(scraper.responseTime)}</td>
										<td class="py-3 px-4">{scraper.throughput.toLocaleString()}</td>
										<td class="py-3 px-4 {scraper.errorRate > 5 ? 'text-red-500' : scraper.errorRate > 2 ? 'text-yellow-500' : 'text-green-500'}">
											{scraper.errorRate}%
										</td>
										<td class="py-3 px-4">
											<Badge class={getStatusColor(scraper.status)}>{getStatusText(scraper.status)}</Badge>
										</td>
									</tr>
								{/each}
							</tbody>
						</table>
					</div>
				</CardContent>
			</Card>
		{/if}

		<!-- Performance Optimization Recommendations -->
		<Card>
			<CardHeader>
				<CardTitle>Performance Optimization Recommendations</CardTitle>
				<CardDescription>Automated suggestions based on current metrics</CardDescription>
			</CardHeader>
			<CardContent>
				<div class="space-y-4">
					{#if perf.averageRunSeconds > RUN_NORMAL_SECONDS}
						<div class="p-4 bg-red-50 border border-red-200 rounded-lg">
							<h4 class="font-medium text-red-800 flex items-center">
								<AlertTriangle class="w-4 h-4 mr-2" />
								Slow Scrape Runs Detected
							</h4>
							<p class="text-sm text-red-600 mt-1">
								Average run duration is {formatDurationSeconds(perf.averageRunSeconds)}.
								Review page volume per run, anti-bot wait times, and extraction selectors for the slowest scrapers below.
							</p>
						</div>
					{:else if perf.averageRunSeconds > RUN_FAST_SECONDS}
						<div class="p-4 bg-yellow-50 border border-yellow-200 rounded-lg">
							<h4 class="font-medium text-yellow-800 flex items-center">
								<Clock class="w-4 h-4 mr-2" />
								Run Duration Watch
							</h4>
							<p class="text-sm text-yellow-600 mt-1">
								Average run duration is {formatDurationSeconds(perf.averageRunSeconds)} (p95 {formatDurationSeconds(perf.p95RunSeconds)}).
								Normal for full scrapes; check the per-scraper table if a single scraper dominates.
							</p>
						</div>
					{/if}

					{#if perf.systemLoad > 80}
						<div class="p-4 bg-red-50 border border-red-200 rounded-lg">
							<h4 class="font-medium text-red-800 flex items-center">
								<AlertTriangle class="w-4 h-4 mr-2" />
								High System Load
							</h4>
							<p class="text-sm text-red-600 mt-1">
								Backend CPU load is critically high ({perf.systemLoad}%).
								Consider scaling resources or spreading scraper schedules.
							</p>
						</div>
					{:else if perf.systemLoad > 60}
						<div class="p-4 bg-yellow-50 border border-yellow-200 rounded-lg">
							<h4 class="font-medium text-yellow-800 flex items-center">
								<Monitor class="w-4 h-4 mr-2" />
								Moderate System Load
							</h4>
							<p class="text-sm text-yellow-600 mt-1">
								Backend CPU load is moderate ({perf.systemLoad}%).
								Monitor closely and consider load balancing if it increases.
							</p>
						</div>
					{/if}

					{#if perf.memoryUsage > 85}
						<div class="p-4 bg-red-50 border border-red-200 rounded-lg">
							<h4 class="font-medium text-red-800 flex items-center">
								<AlertTriangle class="w-4 h-4 mr-2" />
								High Memory Usage
							</h4>
							<p class="text-sm text-red-600 mt-1">
								Memory usage is critically high ({perf.memoryUsage}%).
								Review memory leaks, optimize data structures, or increase available memory.
							</p>
						</div>
					{/if}

					{#if perf.errorRate <= 2 && perf.systemLoad <= 60 && perf.averageRunSeconds <= RUN_NORMAL_SECONDS && perf.memoryUsage <= 70}
						<div class="p-4 bg-green-50 border border-green-200 rounded-lg">
							<h4 class="font-medium text-green-800 flex items-center">
								<TrendingUp class="w-4 h-4 mr-2" />
								Excellent System Performance
							</h4>
							<p class="text-sm text-green-600 mt-1">
								All performance metrics are within optimal ranges. System is running efficiently.
							</p>
						</div>
					{/if}
				</div>
			</CardContent>
		</Card>
	</div>
{:else}
	<div class="flex items-center justify-center h-64">
		<p class="text-cyan-300/60">No performance data available</p>
	</div>
{/if}
</AdminPage>
