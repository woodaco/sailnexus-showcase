<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import type { ScraperConfiguration } from '$lib/types/scraper';
	import { apiService } from '$lib/services/apiService';
	import type { SystemMetricsSnapshot } from '$lib/types/analytics';
	import { onPoll } from '$lib/utils/pollingManager';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Progress } from '$lib/components/ui/progress';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { Button } from '$lib/components/ui/button';
	import {
		Heart,
		AlertTriangle,
		CheckCircle,
		XCircle,
		Activity,
		Cpu,
		HardDrive,
		Wifi,
		Clock,
		Zap,
		Shield,
		Lightbulb,
		RefreshCw,
		Loader2
	} from '@lucide/svelte';

	interface ScraperHealthData {
		scraperConfigurationId: number;
		status: string;
		lastError: string | null;
		lastSuccessfulRun: string | null;
		lastRun: string | null;
		consecutiveFailures: number;
		issues: string[];
		recommendations: string[];
	}

	interface ActiveAlert {
		alertId: number;
		alertName: string;
		scraperName: string;
		alertType: string;
		message: string;
		severity: string;
		triggeredAt: string;
	}

	let { scraper, realtimeData } = $props<{
		scraper: ScraperConfiguration | null;
		realtimeData: {
			cpuUsage: number;
			memoryUsage: number;
			requestsPerMinute: number;
			activeConnections: number;
			lastResponseTime: number;
		};
	}>();

	let loading = $state(true);
	let error = $state<string | null>(null);

	let healthData = $state<ScraperHealthData | null>(null);
	let activeAlerts = $state<ActiveAlert[]>([]);
	let systemMetrics = $state<SystemMetricsSnapshot | null>(null);

	let healthScore = $derived(calculateHealthScore());

	onMount(() => {
		loadHealthData();
		const unsubscribe = onPoll('medium', loadHealthData);
		return unsubscribe;
	});

	async function loadHealthData() {
		if (!scraper) return;

		try {
			loading = true;
			error = null;

			const scraperName = scraper.name;
			const [healthResponse, alertsResponse, metricsResponse] = await Promise.all([
				apiService.get<ScraperHealthData>(`/api/scrapers/${scraper.id}/health`),
				apiService.get<ActiveAlert[]>('/api/admin/alerts/active'),
				apiService.getSystemMetrics()
			]);

			if (healthResponse.success && healthResponse.data) {
				healthData = healthResponse.data;
			}

			if (alertsResponse.success && alertsResponse.data) {
				// Filter alerts relevant to this scraper
				activeAlerts = Array.isArray(alertsResponse.data)
					? alertsResponse.data.filter(a => a.scraperName === scraperName)
					: [];
			}

			if (metricsResponse.success && metricsResponse.data) {
				systemMetrics = metricsResponse.data;
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load health data';
			logger.error('Failed to load health data:', err);
		} finally {
			loading = false;
		}
	}

	function calculateHealthScore(): number {
		if (!healthData) return 0;

		let score = 100;

		// Deduct for consecutive failures (up to -40)
		score -= Math.min(healthData.consecutiveFailures * 10, 40);

		// Deduct for active issues (up to -30)
		score -= Math.min(healthData.issues.length * 10, 30);

		// Deduct for unhealthy/degraded status
		const status = healthData.status.toLowerCase();
		if (status === 'unhealthy' || status === 'error') {
			score -= 30;
		} else if (status === 'degraded') {
			score -= 15;
		}

		// Deduct if there's a last error present
		if (healthData.lastError) {
			score -= 10;
		}

		return Math.max(0, Math.min(100, score));
	}

	function calculateReliability(): number {
		if (!scraper) return 0;
		const total = (scraper.successfulRuns || 0) + (scraper.failedRuns || 0);
		if (total === 0) return 100;
		return Math.round(((scraper.successfulRuns || 0) / total) * 100);
	}

	function calculateErrorRate(): number {
		if (!scraper) return 0;
		const total = (scraper.successfulRuns || 0) + (scraper.failedRuns || 0);
		if (total === 0) return 0;
		return Math.round(((scraper.failedRuns || 0) / total) * 100 * 10) / 10;
	}

	function formatUptime(seconds: number): string {
		const days = Math.floor(seconds / 86400);
		const hours = Math.floor((seconds % 86400) / 3600);
		const minutes = Math.floor((seconds % 3600) / 60);
		return `${days}d ${hours}h ${minutes}m`;
	}

	function getHealthColor(score: number): string {
		if (score >= 80) return 'text-green-600';
		if (score >= 60) return 'text-yellow-600';
		return 'text-red-600';
	}

	function getHealthBadgeVariant(score: number): 'default' | 'secondary' | 'destructive' {
		if (score >= 80) return 'default';
		if (score >= 60) return 'secondary';
		return 'destructive';
	}

	function getHealthStatus(score: number): string {
		if (score >= 90) return 'Excellent';
		if (score >= 80) return 'Good';
		if (score >= 60) return 'Fair';
		return 'Poor';
	}

	function getAlertIcon(severity: string) {
		switch (severity.toLowerCase()) {
			case 'error':
			case 'critical':
				return XCircle;
			case 'warning':
				return AlertTriangle;
			case 'info':
				return CheckCircle;
			default:
				return AlertTriangle;
		}
	}

	function getAlertVariant(severity: string): 'default' | 'destructive' {
		const s = severity.toLowerCase();
		return s === 'error' || s === 'critical' ? 'destructive' : 'default';
	}

	function formatTimeAgo(dateStr: string | null): string {
		if (!dateStr) return 'Never';
		const date = new Date(dateStr);
		const now = new Date();
		const diffMs = now.getTime() - date.getTime();
		const diffMins = Math.floor(diffMs / 60000);
		if (diffMins < 1) return 'Just now';
		if (diffMins < 60) return `${diffMins}m ago`;
		const diffHours = Math.floor(diffMins / 60);
		if (diffHours < 24) return `${diffHours}h ago`;
		const diffDays = Math.floor(diffHours / 24);
		return `${diffDays}d ago`;
	}

</script>

{#if scraper}
<div class="space-y-6">
	<!-- Overall Health Score -->
	<Card>
		<CardHeader>
			<CardTitle class="flex items-center space-x-2">
				<Heart class="h-5 w-5" />
				<span>Scraper Health</span>
			</CardTitle>
			<CardDescription>
				Real-time health monitoring for {scraper.name}
			</CardDescription>
		</CardHeader>
		<CardContent>
			{#if loading && !healthData}
				<div class="flex items-center justify-center py-6">
					<Loader2 class="h-6 w-6 animate-spin text-muted-foreground" />
					<span class="ml-2 text-muted-foreground">Loading health data...</span>
				</div>
			{:else if error && !healthData}
				<div class="text-center py-6 text-red-600">
					<XCircle class="h-8 w-8 mx-auto mb-2" />
					<p>{error}</p>
				</div>
			{:else}
				<div class="flex items-center justify-between mb-6">
					<div>
						<div class="text-4xl font-bold {getHealthColor(healthScore)}">
							{healthScore}
						</div>
						<div class="text-sm text-muted-foreground">Health Score</div>
					</div>
					<div class="text-right">
						<Badge variant={getHealthBadgeVariant(healthScore)} class="text-lg px-3 py-1">
							{getHealthStatus(healthScore)}
						</Badge>
						{#if healthData}
							<div class="text-xs text-muted-foreground mt-1">
								Status: {healthData.status}
							</div>
						{/if}
					</div>
				</div>

				<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
					<div class="space-y-2">
						<div class="flex items-center justify-between text-sm">
							<span class="flex items-center space-x-1">
								<Zap class="h-4 w-4" />
								<span>Performance</span>
							</span>
							<span class="font-medium">{realtimeData ? Math.max(0, 100 - Math.round(realtimeData.cpuUsage)) : 0}%</span>
						</div>
						<Progress value={realtimeData ? Math.max(0, 100 - realtimeData.cpuUsage) : 0} class="h-2" />
					</div>

					<div class="space-y-2">
						<div class="flex items-center justify-between text-sm">
							<span class="flex items-center space-x-1">
								<Shield class="h-4 w-4" />
								<span>Reliability</span>
							</span>
							<span class="font-medium">{calculateReliability()}%</span>
						</div>
						<Progress value={calculateReliability()} class="h-2" />
					</div>

					<div class="space-y-2">
						<div class="flex items-center justify-between text-sm">
							<span class="flex items-center space-x-1">
								<Activity class="h-4 w-4" />
								<span>Last Run</span>
							</span>
							<span class="font-medium text-xs">{formatTimeAgo(healthData?.lastRun ?? null)}</span>
						</div>
						<div class="text-xs text-muted-foreground">
							Last success: {formatTimeAgo(healthData?.lastSuccessfulRun ?? null)}
						</div>
					</div>

					<div class="space-y-2">
						<div class="flex items-center justify-between text-sm">
							<span class="flex items-center space-x-1">
								<AlertTriangle class="h-4 w-4" />
								<span>Failures</span>
							</span>
							<span class="font-medium {(healthData?.consecutiveFailures ?? 0) > 0 ? 'text-red-600' : 'text-green-600'}">
								{healthData?.consecutiveFailures ?? 0} consecutive
							</span>
						</div>
						{#if (healthData?.consecutiveFailures ?? 0) > 0}
							<Progress value={Math.min((healthData?.consecutiveFailures ?? 0) * 20, 100)} class="h-2" />
						{/if}
					</div>
				</div>
			{/if}
		</CardContent>
	</Card>

	<!-- Consecutive Failures Warning -->
	{#if healthData && healthData.consecutiveFailures > 0}
		<Alert variant="destructive">
			<XCircle class="h-4 w-4" />
			<AlertDescription>
				<div class="font-medium">
					{healthData.consecutiveFailures} Consecutive Failure{healthData.consecutiveFailures > 1 ? 's' : ''}
				</div>
				{#if healthData.lastError}
					<div class="text-sm mt-1 font-mono bg-red-50 dark:bg-red-950 p-2 rounded mt-2 break-all">
						{healthData.lastError}
					</div>
				{/if}
			</AlertDescription>
		</Alert>
	{/if}

	<!-- Resource Usage & System Statistics -->
	<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
		<Card>
			<CardHeader>
				<CardTitle class="flex items-center space-x-2">
					<Activity class="h-5 w-5" />
					<span>Resource Usage</span>
				</CardTitle>
			</CardHeader>
			<CardContent class="space-y-4">
				<div class="space-y-3">
					<div>
						<div class="flex items-center justify-between text-sm mb-1">
							<span class="flex items-center space-x-1">
								<Cpu class="h-4 w-4" />
								<span>CPU Usage</span>
							</span>
							<span class="font-medium">{Math.round(realtimeData.cpuUsage)}%</span>
						</div>
						<Progress value={realtimeData.cpuUsage} class="h-3" />
					</div>

					<div>
						<div class="flex items-center justify-between text-sm mb-1">
							<span class="flex items-center space-x-1">
								<HardDrive class="h-4 w-4" />
								<span>Memory Usage</span>
							</span>
							<span class="font-medium">{Math.round(realtimeData.memoryUsage)}%</span>
						</div>
						<Progress value={realtimeData.memoryUsage} class="h-3" />
					</div>

					<div>
						<div class="flex items-center justify-between text-sm mb-1">
							<span class="flex items-center space-x-1">
								<Wifi class="h-4 w-4" />
								<span>Requests/Min</span>
							</span>
							<span class="font-medium">
								{realtimeData.requestsPerMinute}
							</span>
						</div>
					</div>
				</div>

				<div class="grid grid-cols-2 gap-4 pt-4 border-t">
					<div class="text-center">
						<div class="text-lg font-bold">{realtimeData.activeConnections}</div>
						<div class="text-xs text-muted-foreground">Active Connections</div>
					</div>
					<div class="text-center">
						<div class="text-lg font-bold">{realtimeData.lastResponseTime}ms</div>
						<div class="text-xs text-muted-foreground">Response Time</div>
					</div>
				</div>
			</CardContent>
		</Card>

		<Card>
			<CardHeader>
				<CardTitle class="flex items-center space-x-2">
					<Clock class="h-5 w-5" />
					<span>System Statistics</span>
				</CardTitle>
			</CardHeader>
			<CardContent class="space-y-4">
				<div class="grid grid-cols-2 gap-4">
					<div>
						<div class="text-sm text-muted-foreground">Uptime</div>
						<div class="font-medium">
							{systemMetrics?.process ? formatUptime(systemMetrics.process.uptimeSeconds || 0) : 'Loading...'}
						</div>
					</div>
					<div>
						<div class="text-sm text-muted-foreground">Total Items Scraped</div>
						<div class="font-medium">{(scraper.totalItemsScraped || 0).toLocaleString()}</div>
					</div>
					<div>
						<div class="text-sm text-muted-foreground">Error Rate</div>
						<div class="font-medium {calculateErrorRate() > 5 ? 'text-red-600' : 'text-green-600'}">{calculateErrorRate()}%</div>
					</div>
					<div>
						<div class="text-sm text-muted-foreground">Avg Response</div>
						<div class="font-medium">{realtimeData?.lastResponseTime || 0}ms</div>
					</div>
					<div>
						<div class="text-sm text-muted-foreground">Queued Jobs</div>
						<div class="font-medium">{systemMetrics?.hangfire?.enqueued ?? 0}</div>
					</div>
					<div>
						<div class="text-sm text-muted-foreground">Failed Jobs</div>
						<div class="font-medium {(systemMetrics?.hangfire?.failed ?? 0) > 0 ? 'text-red-600' : 'text-green-600'}">
							{systemMetrics?.hangfire?.failed ?? 0}
						</div>
					</div>
				</div>

				<Button onclick={loadHealthData} variant="outline" class="w-full">
					<RefreshCw class="h-4 w-4 mr-2" />
					Run Health Check
				</Button>
			</CardContent>
		</Card>
	</div>

	<!-- Active Alerts -->
	{#if activeAlerts.length > 0}
		<Card>
			<CardHeader>
				<CardTitle class="flex items-center space-x-2">
					<AlertTriangle class="h-5 w-5" />
					<span>Active Alerts</span>
				</CardTitle>
				<CardDescription>
					{activeAlerts.length} active alert{activeAlerts.length > 1 ? 's' : ''} for this scraper
				</CardDescription>
			</CardHeader>
			<CardContent class="space-y-4">
				{#each activeAlerts as alert}
					{@const AlertIcon = getAlertIcon(alert.severity)}
					<Alert variant={getAlertVariant(alert.severity)}>
						<AlertIcon class="h-4 w-4" />
						<AlertDescription>
							<div class="font-medium">{alert.alertName}</div>
							<div class="text-sm mt-1">{alert.message}</div>
							<div class="flex items-center gap-3 text-xs text-muted-foreground mt-2">
								<span>Type: {alert.alertType}</span>
								<span>Triggered: {new Date(alert.triggeredAt).toLocaleString()}</span>
							</div>
						</AlertDescription>
					</Alert>
				{/each}
			</CardContent>
		</Card>
	{/if}

	<!-- Issues & Recommendations -->
	{#if healthData && (healthData.issues.length > 0 || healthData.recommendations.length > 0)}
		<Card>
			<CardHeader>
				<CardTitle class="flex items-center space-x-2">
					<Lightbulb class="h-5 w-5" />
					<span>Issues & Recommendations</span>
				</CardTitle>
			</CardHeader>
			<CardContent class="space-y-6">
				{#if healthData.issues.length > 0}
					<div>
						<h4 class="text-sm font-medium text-red-600 mb-2 flex items-center gap-1">
							<XCircle class="h-4 w-4" />
							Issues ({healthData.issues.length})
						</h4>
						<ul class="space-y-2">
							{#each healthData.issues as issue}
								<li class="text-sm p-2 bg-red-50 dark:bg-red-950/30 border border-red-200 dark:border-red-800 rounded">
									{issue}
								</li>
							{/each}
						</ul>
					</div>
				{/if}

				{#if healthData.recommendations.length > 0}
					<div>
						<h4 class="text-sm font-medium text-blue-600 mb-2 flex items-center gap-1">
							<Lightbulb class="h-4 w-4" />
							Recommendations ({healthData.recommendations.length})
						</h4>
						<ul class="space-y-2">
							{#each healthData.recommendations as rec}
								<li class="text-sm p-2 bg-blue-50 dark:bg-blue-950/30 border border-blue-200 dark:border-blue-800 rounded">
									{rec}
								</li>
							{/each}
						</ul>
					</div>
				{/if}
			</CardContent>
		</Card>
	{/if}
</div>
{:else}
<div class="text-center py-8 text-muted-foreground">
	<p>No scraper data available</p>
</div>
{/if}
