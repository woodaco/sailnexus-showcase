<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, onDestroy } from 'svelte';
	import { page } from '$app/stores';
	import { goto } from '$app/navigation';
	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { scraperStore, type ScraperConfiguration, type ScraperRun, type ScraperStatistics } from '$lib/stores/scraperStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';
	
	// Shadcn components
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Separator } from '$lib/components/ui/separator';
	import { Progress } from '$lib/components/ui/progress';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import { buttonVariants } from '$lib/components/ui/button';
	
	// Icons
	import { ArrowLeft, Play, Square, Settings, TrendingUp, Activity, Clock, AlertTriangle, CheckCircle, XCircle, Edit, Trash2, Database, Globe, Zap, BarChart3, Target, Timer } from '@lucide/svelte';
	
	// Custom components
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import ScraperChart from '$lib/components/admin/ScraperChart.svelte';
	import RunHistoryTable from '$lib/components/admin/RunHistoryTable.svelte';
	import LogViewer from '$lib/components/admin/LogViewer.svelte';
	// PerformanceMetrics pulls in Chart.js + the date-fns adapter — only the
	// "performance" tab needs it, so lazy-load to keep the default scraper
	// detail tab snappy.
	const PerformanceMetricsLazy = import('$lib/components/admin/PerformanceMetrics.svelte').then(
		(m) => m.default
	);
	import HealthIndicator from '$lib/components/admin/HealthIndicator.svelte';
	import LiveRunProgress from '$lib/components/admin/LiveRunProgress.svelte';
	import ExtractionPipelinePanel from '$lib/components/admin/ExtractionPipelinePanel.svelte';
	import LiveLogPanel from '$lib/components/admin/scrapers/LiveLogPanel.svelte';
	import ScraperDetailOverviewTab from '$lib/components/admin/scrapers/ScraperDetailOverviewTab.svelte';
	import ScraperDetailSettingsTab from '$lib/components/admin/scrapers/ScraperDetailSettingsTab.svelte';

	let scraperId = $derived.by(() => parseInt($page.params.id || '0'));
	let scraper = $derived.by(() => scraperStore.currentScraper);
	let loading = $derived.by(() => scraperStore.loading);
	let error = $derived(scraperStore.error);
	let user = $derived.by(() => authStore.user);
	
	let realtimeData = $state({
		cpuUsage: 0,
		memoryUsage: 0,
		requestsPerMinute: 0,
		activeConnections: 0,
		lastResponseTime: 0
	});
	
	let runs = $state<ScraperRun[]>([]);
	let runsLoading = $state(false);
	let statistics = $state<ScraperStatistics | null>(null);
	let showDeleteConfirmDialog = $state(false);
	let activeTab = $state('overview');
	
	// Track the active run ID for this scraper from detailedProgress or runs list
	let activeRunId = $derived.by(() => {
		// First check detailedProgress map for a run belonging to this scraper
		for (const [runId, dp] of scraperStore.detailedProgress) {
			if (dp.scraperId === scraperId) {
				return runId;
			}
		}
		// Fall back to the most recent running run from the runs list
		const runningRun = runs.find(r => r.status === 'Running' || r.status === 'running');
		return runningRun?.id ?? null;
	});

	let currentProgress = $derived.by(() => {
		for (const [runId, dp] of scraperStore.detailedProgress) {
			if (dp.scraperId === scraperId) {
				return dp;
			}
		}
		return null;
	});

	// Reactive SignalR group join/leave: joins when an active run is detected, leaves on cleanup
	$effect(() => {
		const runId = activeRunId;
		if (runId == null) return;

		scraperStore.joinRunGroup(runId);

		return () => {
			scraperStore.leaveRunGroup(runId);
		};
	});

	// Real-time updates
	let unsubscribePoll: (() => void) | null = null;

	// SignalR event handlers for this specific scraper
	// Handlers use (...args: unknown[]) signature to match signalrService.on/off type
	const handleScraperProgress = (...args: unknown[]) => {
		const scraperIdParam = args[0] as string;
		const progress = args[1] as Record<string, unknown> | undefined;
		if (parseInt(scraperIdParam) === scraperId) {
			// Update realtime metrics from scraper progress
			if (progress && progress.items_processed !== undefined) {
				updateRealtimeData();
			}
		}
	};

	const handleScraperLog = (...args: unknown[]) => {
		const scraperIdParam = args[0] as string;
		if (parseInt(scraperIdParam) === scraperId) {
			// Logs are handled by LogViewer component
			// This handler is just for potential future use
		}
	};

	const handleScraperRunComplete = (...args: unknown[]) => {
		const scraperIdParam = args[0] as string;
		if (parseInt(scraperIdParam) === scraperId) {
			// Refresh scraper data and runs when a run completes
			loadScraperData();
		}
	};

	onMount(async () => {
		// Wait for the auth store to finish initializing before checking roles.
		// When navigating from the scraper list page to the detail page, the auth store
		// may not be hydrated yet when onMount fires, causing an incorrect redirect.
		const maxWait = 50; // 50 iterations * 100ms = 5 seconds max
		for (let i = 0; i < maxWait; i++) {
			if (authStore.isReady) break;
			await new Promise(r => setTimeout(r, 100));
		}

		if (!user?.roles?.includes('Admin') && !user?.roles?.includes('SuperAdmin')) {
			goto('/admin/scrapers');
			return;
		}

		await loadScraperData();

		// Set up real-time updates via shared polling manager
		unsubscribePoll = onPoll('medium', () => {
			if (scraper?.status === 'Running' || currentProgress) {
				updateRealtimeData();
			}
		});

		// Register SignalR event handlers for scraper-specific updates
		signalrService.on('ReceiveScraperProgress', handleScraperProgress);
		signalrService.on('ReceiveScraperLog', handleScraperLog);
		signalrService.on('ReceiveScraperRunComplete', handleScraperRunComplete);
	});

	onDestroy(() => {
		if (unsubscribePoll) unsubscribePoll();

		// Clean up SignalR event handlers
		signalrService.off('ReceiveScraperProgress', handleScraperProgress);
		signalrService.off('ReceiveScraperLog', handleScraperLog);
		signalrService.off('ReceiveScraperRunComplete', handleScraperRunComplete);
	});
	
	async function loadScraperData() {
		try {
			await scraperStore.loadScraper(scraperId);
			await loadRuns();
			await loadStatistics();
		} catch (err) {
			notifications.add({ title: 'Error', message: 'Failed to load scraper data', type: 'error' });
		}
	}
	
	async function loadRuns() {
		runsLoading = true;
		try {
			runs = await scraperStore.loadScraperRuns(scraperId, 1, 50);
		} finally {
			runsLoading = false;
		}
	}
	
	async function loadStatistics() {
		statistics = await scraperStore.loadScraperStatistics(scraperId, 30);
	}
	
	async function updateRealtimeData() {
		try {
			const [metricsResponse, perfResponse] = await Promise.all([
				apiService.getSystemMetrics(),
				apiService.getScraperPerformance(scraperId, 1) // Last hour
			]);

			if (metricsResponse.success && metricsResponse.data) {
				const metrics = metricsResponse.data;
				// memoryUsagePercent: no reliable host-memory denominator in the
				// new snapshot (process RSS / container limit is misleading).
				// Leave 0 for now — the Progress bar renders gracefully.
				realtimeData.memoryUsage = 0;
				realtimeData.activeConnections = metrics.process?.threadCount ?? 0;
				realtimeData.cpuUsage = Math.round(metrics.process?.processCpuPercent ?? 0);
			}

			if (perfResponse.success && perfResponse.data) {
				const perf = perfResponse.data;
				// Use average response time from recent performance data
				realtimeData.lastResponseTime = Math.round((perf.summary?.avgResponseTime || 0) * 1000);
				// Calculate runs per minute from hourly data
				const recentHour = perf.hourlyMetrics?.find((h: { runCount: number }) => h.runCount > 0);
				realtimeData.requestsPerMinute = recentHour ? Math.round(recentHour.runCount / 60) : 0;
			}
		} catch (err) {
			logger.error('[ScraperDetail] Error fetching realtime metrics:', err);
		}
	}
	
	async function startScraper() {
		const success = await scraperStore.startScraper(scraperId);
		if (success) {
			notifications.add({ title: 'Success', message: 'Scraper started successfully', type: 'success' });
		} else {
			notifications.add({ title: 'Error', message: 'Failed to start scraper', type: 'error' });
		}
	}
	
	async function stopScraper() {
		const success = await scraperStore.stopScraper(scraperId);
		if (success) {
			notifications.add({ title: 'Success', message: 'Scraper stopped successfully', type: 'success' });
		} else {
			notifications.add({ title: 'Error', message: 'Failed to stop scraper', type: 'error' });
		}
	}
	
	function requestDeleteScraper() {
		showDeleteConfirmDialog = true;
	}

	async function confirmDeleteScraper() {
		showDeleteConfirmDialog = false;
		const success = await scraperStore.deleteScraper(scraperId);
		if (success) {
			notifications.add({ title: 'Success', message: 'Scraper deleted successfully', type: 'success' });
			goto('/admin/scrapers');
		} else {
			notifications.add({ title: 'Error', message: 'Failed to delete scraper', type: 'error' });
		}
	}

	function getStatusColor(status: string): string {
		switch (status?.toLowerCase()) {
			case 'running': return 'bg-green-500';
			case 'idle': return 'bg-gray-500';
			case 'error': return 'bg-red-500';
			case 'paused': return 'bg-yellow-500';
			default: return 'bg-gray-500';
		}
	}
	
	function getStatusVariant(status: string): 'default' | 'secondary' | 'destructive' | 'outline' {
		switch (status?.toLowerCase()) {
			case 'running': return 'default';
			case 'idle': return 'secondary';
			case 'error': return 'destructive';
			default: return 'outline';
		}
	}
	
	function formatDuration(duration: { totalSeconds?: number; totalMinutes?: number } | number | string | null | undefined): string {
		if (!duration && duration !== 0) return 'N/A';
		if (typeof duration === 'number') return duration < 60 ? `${duration}s` : `${Math.floor(duration / 60)}m`;
		if (typeof duration === 'string') return duration;
		const totalSec = duration.totalSeconds ?? 0;
		const totalMin = duration.totalMinutes ?? 0;
		if (totalSec < 60) return `${totalSec}s`;
		if (totalMin < 60) return `${Math.floor(totalMin)}m`;
		return `${Math.floor(totalMin / 60)}h ${Math.floor(totalMin % 60)}m`;
	}
	
</script>

<svelte:head>
	<title>{scraper?.name || 'Loading...'} — SailNexus</title>
</svelte:head>

{#if loading}
	<AdminLoading label="Loading scraper…" />
{:else if !scraper && error}
	<AdminError message={error} />
{:else if scraper}
<AdminPage
	title={scraper?.name ?? 'Scraper'}
	description={scraper?.description}
	breadcrumbs={[{ label: 'Scrapers', href: '/admin/scrapers' }, { label: scraper?.name ?? '' }]}
>
	{#snippet actions()}
		<Badge variant={getStatusVariant(scraper?.status || '')} class="inline-flex items-center gap-1">
			<span class="w-1.5 h-1.5 rounded-full {getStatusColor(scraper?.status || '')}"></span>
			{scraper?.status}
		</Badge>
		{#if scraper?.status === 'Idle' || scraper?.status === 'Error' || scraper?.status === 'Paused'}
			<Button onclick={startScraper} size="sm">
				<Play class="h-4 w-4 sm:mr-1" />
				<span class="hidden sm:inline">Start</span>
			</Button>
		{:else if scraper?.status === 'Running'}
			<Button onclick={stopScraper} variant="destructive" size="sm">
				<Square class="h-4 w-4 sm:mr-1" />
				<span class="hidden sm:inline">Stop</span>
			</Button>
		{/if}
		<a href="/admin/scrapers/{scraperId}/edit">
			<Button variant="outline" size="sm">
				<Edit class="h-4 w-4 sm:mr-1" />
				<span class="hidden sm:inline">Edit</span>
			</Button>
		</a>
		{#if user?.roles.includes('SuperAdmin')}
			<Button onclick={requestDeleteScraper} variant="destructive" size="sm">
				<Trash2 class="h-4 w-4 sm:mr-1" />
				<span class="hidden sm:inline">Delete</span>
			</Button>
		{/if}
	{/snippet}

	<div class="space-y-6">
	{#if error}
		<AdminError message={error} />
	{/if}

		<!-- Key Metrics Cards -->
		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Total Items</CardTitle>
					<Database class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{(scraper?.totalItemsScraped ?? 0).toLocaleString()}</div>
					<p class="text-xs text-muted-foreground">All time</p>
				</CardContent>
			</Card>
			
			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Success Rate</CardTitle>
					<TrendingUp class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">
						{(scraper?.successfulRuns || 0) + (scraper?.failedRuns || 0) > 0 
							? Math.round(((scraper?.successfulRuns || 0) / ((scraper?.successfulRuns || 0) + (scraper?.failedRuns || 0))) * 100)
							: 0}%
					</div>
					<p class="text-xs text-muted-foreground">
						{scraper?.successfulRuns || 0} / {(scraper?.successfulRuns || 0) + (scraper?.failedRuns || 0)} runs
					</p>
				</CardContent>
			</Card>
			
			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Response Time</CardTitle>
					<Timer class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{realtimeData.lastResponseTime}ms</div>
					<p class="text-xs text-muted-foreground">Last request</p>
				</CardContent>
			</Card>
			
			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Requests/Min</CardTitle>
					<Activity class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">{realtimeData.requestsPerMinute}</div>
					<p class="text-xs text-muted-foreground">Current rate</p>
				</CardContent>
			</Card>
		</div>

		<!-- Live Run Progress (shown when a scraper run is active) -->
		{#if currentProgress}
			<LiveRunProgress progress={currentProgress} />
		{/if}

		<!-- Main Content Tabs (custom native tabs; bits-ui Tabs had a Svelte 5 reactivity
		     issue in headless Chromium where external state updates didn't propagate to
		     TabsPrimitive.Root and click events on triggers didn't flip panels). -->
		<div class="space-y-4" data-slot="tabs">
			<div role="tablist" class="grid w-full grid-cols-7 bg-muted text-muted-foreground inline-flex h-9 items-center justify-center rounded-lg p-1" data-slot="tabs-list">
				{#each [
					{ value: 'overview', label: 'Overview' },
					{ value: 'performance', label: 'Performance' },
					{ value: 'runs', label: 'Run History' },
					{ value: 'extractions', label: 'Extractions' },
					{ value: 'logs', label: 'Logs' },
					{ value: 'health', label: 'Health' },
					{ value: 'settings', label: 'Settings' }
				] as tab}
					<button
						type="button"
						role="tab"
						aria-selected={activeTab === tab.value}
						data-state={activeTab === tab.value ? 'active' : 'inactive'}
						data-value={tab.value}
						data-slot="tabs-trigger"
						onclick={() => (activeTab = tab.value)}
						class="data-[state=active]:bg-background dark:data-[state=active]:text-foreground focus-visible:ring-ring/50 inline-flex flex-1 items-center justify-center whitespace-nowrap rounded-md border border-transparent px-2 py-1 text-sm font-medium transition-[color,box-shadow] focus-visible:outline-none focus-visible:ring-2 disabled:pointer-events-none disabled:opacity-50 data-[state=active]:shadow-sm"
					>
						{tab.label}
					</button>
				{/each}
			</div>

			<!-- Overview Tab -->
			{#if activeTab === 'overview'}
			<div role="tabpanel" data-slot="tabs-content" data-value="overview" data-state="active" data-testid="scraper-overview-tab">
				<ScraperDetailOverviewTab scraper={scraper || null} {runs} {realtimeData} {formatDuration} />
			</div>
			{/if}

			<!-- Performance Tab -->
			{#if activeTab === 'performance'}
			<div role="tabpanel" data-slot="tabs-content" data-value="performance" data-state="active">
				{#await PerformanceMetricsLazy}
					<div class="flex items-center justify-center p-12">
						<LoadingSpinner size="md" />
					</div>
				{:then PerformanceMetrics}
					<PerformanceMetrics scraper={scraper || null} {statistics} />
				{:catch err}
					<div class="text-red-400 p-6">Failed to load performance metrics: {err?.message ?? 'unknown error'}</div>
				{/await}
			</div>
			{/if}

			<!-- Run History Tab -->
			{#if activeTab === 'runs'}
			<div role="tabpanel" data-slot="tabs-content" data-value="runs" data-state="active" data-testid="scraper-run-history">
				<RunHistoryTable {runs} loading={runsLoading} onRefresh={loadRuns} />
			</div>
			{/if}

			<!-- Extractions Tab -->
			{#if activeTab === 'extractions'}
			<div role="tabpanel" data-slot="tabs-content" data-value="extractions" data-state="active" data-testid="scraper-extractions">
				<ExtractionPipelinePanel {scraperId} />
			</div>
			{/if}

			<!-- Logs Tab -->
			{#if activeTab === 'logs'}
			<div role="tabpanel" data-slot="tabs-content" data-value="logs" data-state="active" data-testid="scraper-logs" class="space-y-4">
				<LiveLogPanel {scraperId} runId={activeRunId} />
				<LogViewer scraperId={scraperId} />
			</div>
			{/if}

			<!-- Health Tab -->
			{#if activeTab === 'health'}
			<div role="tabpanel" data-slot="tabs-content" data-value="health" data-state="active" data-testid="scraper-health">
				<HealthIndicator scraper={scraper || null} {realtimeData} />
			</div>
			{/if}

			<!-- Settings Tab -->
			{#if activeTab === 'settings'}
			<div role="tabpanel" data-slot="tabs-content" data-value="settings" data-state="active">
				<ScraperDetailSettingsTab scraper={scraper || null} {scraperId} />
			</div>
			{/if}
		</div>
	</div>
</AdminPage>

{:else}
	<Alert>
		<AlertTriangle class="h-4 w-4" />
		<AlertDescription>Scraper not found</AlertDescription>
	</Alert>
{/if}

<!-- Delete Scraper Confirmation Dialog -->
<AlertDialog.Root bind:open={showDeleteConfirmDialog}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Delete Scraper</AlertDialog.Title>
			<AlertDialog.Description>
				Are you sure you want to delete this scraper? This action cannot be undone.
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel>Cancel</AlertDialog.Cancel>
			<AlertDialog.Action
				class={buttonVariants({ variant: 'destructive' })}
				onclick={confirmDeleteScraper}
			>
				Delete
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>