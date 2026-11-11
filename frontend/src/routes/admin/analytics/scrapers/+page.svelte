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
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { Switch } from '$lib/components/ui/switch';

	import {
		ArrowLeft,
		RefreshCw,
		AlertTriangle,
		CheckCircle,
		XCircle,
		Clock,
		TrendingUp,
		TrendingDown,
		Download,
		BarChart3,
		Activity,
		Server
	} from '@lucide/svelte';

	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';

	const analyticsTabs = tabsForParent('Analytics');

	let user = $derived(authStore.user);
	let autoRefresh = $state(true);
	let unsubscribePoll: (() => void) | null = null;

	// Use adminAnalyticsStore for all data
	const loading = $derived(adminAnalyticsStore.loading.scrapers);
	const error = $derived(adminAnalyticsStore.errors.scrapers);
	const scraperAnalytics = $derived(adminAnalyticsStore.scraperAnalytics);

	const handleScrapingCompleted = () => {
		setTimeout(() => adminAnalyticsStore.loadScraperAnalytics(), 2000);
	};

	onMount(async () => {
		if (!user?.roles.includes('Admin') && !user?.roles.includes('SuperAdmin')) {
			goto('/admin/scrapers');
			return;
		}

		await adminAnalyticsStore.loadScraperAnalytics();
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

	async function loadScraperMetrics() {
		await adminAnalyticsStore.loadScraperAnalytics();

		if (adminAnalyticsStore.errors.scrapers && notifications) {
			notifications.add({
				type: 'error',
				title: 'Scraper Analytics Error',
				message: adminAnalyticsStore.errors.scrapers,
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
				adminAnalyticsStore.loadScraperAnalytics();
			});
		}
	}

	function getSuccessRateColor(rate: number): string {
		if (rate >= 90) return 'text-green-600';
		if (rate >= 70) return 'text-yellow-600';
		return 'text-red-600';
	}

	function getStatusColor(status: string): string {
		switch (status?.toLowerCase()) {
			case 'active': return 'bg-green-500';
			case 'inactive': return 'bg-gray-500';
			default: return 'bg-gray-500';
		}
	}

	function exportScraperReport() {
		if (!scraperAnalytics) return;

		const report = {
			timestamp: new Date().toISOString(),
			metrics: scraperAnalytics,
			lastUpdated: adminAnalyticsStore.lastUpdated.scrapers
		};

		const blob = new Blob([JSON.stringify(report, null, 2)], { type: 'application/json' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `scraper-analytics-${new Date().toISOString().split('T')[0]}.json`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);

		if (notifications) {
			notifications.add({ title: 'Success', message: 'Scraper report exported', type: 'success' });
		}
	}

	$effect(() => {
		startAutoRefresh();
	});
</script>

<svelte:head>
	<title>Scraper Analytics — SailNexus</title>
</svelte:head>

<AdminPage
	title="Scraper analytics"
	description="Monitor scraper performance and success rates"
	tabs={analyticsTabs}
>
	{#snippet actions()}
		<label class="hidden items-center gap-2 text-sm text-cyan-300/70 sm:inline-flex">
			Auto
			<Switch bind:checked={autoRefresh} />
		</label>
		<Button variant="outline" size="sm" onclick={loadScraperMetrics} disabled={loading}>
			<RefreshCw class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
		<Button variant="outline" size="sm" onclick={exportScraperReport}>
			<Download class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Export</span>
		</Button>
	{/snippet}

{#if loading}
	<AdminLoading label="Loading scraper analytics…" />
{:else if error}
	<AdminError message={error} onRetry={loadScraperMetrics} />
{:else if scraperAnalytics}
	<div class="space-y-6">
		{#if adminAnalyticsStore.lastUpdated.scrapers}
			<p class="text-xs text-cyan-300/60">
				Last updated: {adminAnalyticsStore.lastUpdated.scrapers.toLocaleTimeString()}
			</p>
		{/if}

		<!-- Overview Cards -->
		<div class="grid grid-cols-1 md:grid-cols-4 gap-6">
			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Total Runs</CardTitle>
					<BarChart3 class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{scraperAnalytics.totalRuns?.toLocaleString() || 0}</div>
					<p class="text-xs text-muted-foreground">All time scraper runs</p>
				</CardContent>
			</Card>

			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Successful Runs</CardTitle>
					<CheckCircle class="h-4 w-4 text-green-500" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold text-green-600">{scraperAnalytics.successfulRuns?.toLocaleString() || 0}</div>
					<p class="text-xs text-muted-foreground">
						{scraperAnalytics.totalRuns > 0 ? ((scraperAnalytics.successfulRuns / scraperAnalytics.totalRuns) * 100).toFixed(1) : 0}% success rate
					</p>
				</CardContent>
			</Card>

			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Failed Runs</CardTitle>
					<XCircle class="h-4 w-4 text-red-500" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold text-red-600">{scraperAnalytics.failedRuns?.toLocaleString() || 0}</div>
					<p class="text-xs text-muted-foreground">
						{scraperAnalytics.totalRuns > 0 ? ((scraperAnalytics.failedRuns / scraperAnalytics.totalRuns) * 100).toFixed(1) : 0}% failure rate
					</p>
				</CardContent>
			</Card>

			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Avg Run Time</CardTitle>
					<Clock class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{formatDurationSeconds(scraperAnalytics.averageRunTime)}</div>
					<p class="text-xs text-muted-foreground">Average execution time</p>
				</CardContent>
			</Card>
		</div>

		<!-- Scraper Performance Table -->
		<Card>
			<CardHeader>
				<CardTitle>Scraper Performance</CardTitle>
				<CardDescription>Performance metrics for each scraper</CardDescription>
			</CardHeader>
			<CardContent>
				{#if scraperAnalytics.scraperPerformance && scraperAnalytics.scraperPerformance.length > 0}
					<div class="overflow-x-auto">
						<table class="w-full">
							<thead>
								<tr class="border-b">
									<th class="text-left py-3 px-4 font-medium">Scraper</th>
									<th class="text-left py-3 px-4 font-medium">Status</th>
									<th class="text-left py-3 px-4 font-medium">Success Rate</th>
									<th class="text-left py-3 px-4 font-medium">Avg Listings</th>
									<th class="text-left py-3 px-4 font-medium">Last Run</th>
								</tr>
							</thead>
							<tbody>
								{#each scraperAnalytics.scraperPerformance as scraper}
									<tr class="border-b hover:bg-muted/50 transition-colors">
										<td class="py-3 px-4">
											<div class="flex items-center space-x-2">
												<Server class="h-4 w-4 text-muted-foreground" />
												<span class="font-medium">{scraper.name}</span>
											</div>
										</td>
										<td class="py-3 px-4">
											<Badge class={getStatusColor(scraper.status)}>
												{scraper.status}
											</Badge>
										</td>
										<td class="py-3 px-4">
											<div class="flex items-center space-x-2">
												<span class={getSuccessRateColor(scraper.successRate)}>
													{scraper.successRate.toFixed(1)}%
												</span>
												{#if scraper.successRate >= 90}
													<TrendingUp class="h-4 w-4 text-green-500" />
												{:else if scraper.successRate < 70}
													<TrendingDown class="h-4 w-4 text-red-500" />
												{/if}
											</div>
										</td>
										<td class="py-3 px-4">
											{scraper.avgListingsPerRun?.toFixed(0) || 0}
										</td>
										<td class="py-3 px-4 text-muted-foreground">
											{#if scraper.lastRun && !isNaN(new Date(scraper.lastRun).getTime())}
												{new Date(scraper.lastRun).toLocaleString()}
											{:else}
												Never
											{/if}
										</td>
									</tr>
								{/each}
							</tbody>
						</table>
					</div>
				{:else}
					<div class="text-center py-8">
						<Activity class="h-12 w-12 text-muted-foreground mx-auto mb-4" />
						<p class="text-muted-foreground">No scraper performance data available</p>
					</div>
				{/if}
			</CardContent>
		</Card>

	</div>
{:else}
	<div class="flex items-center justify-center h-64">
		<p class="text-cyan-300/60">No scraper analytics data available</p>
	</div>
{/if}
</AdminPage>
