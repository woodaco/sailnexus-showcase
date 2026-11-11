<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import { RefreshCw, AlertTriangle, Loader2 } from '@lucide/svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import PromotedFixturesPanel from '$lib/components/admin/scrapers/extraction/PromotedFixturesPanel.svelte';

	const log = logger.scoped('FixturePipelineTab');
	import type {
		PipelineStatusResponse,
		PipelineRunHistoryEntry,
		ExtractionProgress,
		SubprocessOutput
	} from '$lib/types/fixturePipeline';
	import FixtureSummaryCards from './fixture-pipeline/FixtureSummaryCards.svelte';
	import PipelineControls from './fixture-pipeline/PipelineControls.svelte';
	import LiveLlmStreamCard from './fixture-pipeline/LiveLlmStreamCard.svelte';
	import ExtractionProgressCard from './fixture-pipeline/ExtractionProgressCard.svelte';
	import RunHistoryCard from './fixture-pipeline/RunHistoryCard.svelte';
	import SubprocessOutputDialog from './fixture-pipeline/SubprocessOutputDialog.svelte';

	const API_BASE = '/api/admin/fixture-pipeline';

	// State

	let statusData = $state<PipelineStatusResponse | null>(null);
	let runHistory = $state<PipelineRunHistoryEntry[]>([]);
	let extractionProgress = $state<ExtractionProgress | null>(null);
	let subprocessOutput = $state<SubprocessOutput | null>(null);

	let loading = $state(true);
	let refreshing = $state(false);
	let actionInProgress = $state<string | null>(null);
	let showLogsDialog = $state(false);
	let loadingLogs = $state(false);
	let historyExpanded = $state(true);
	let progressExpanded = $state(true);

	// Polling
	let statusPollTimer: ReturnType<typeof setInterval> | null = null;
	let progressPollTimer: ReturnType<typeof setInterval> | null = null;

	// Derived

	let pipelineStatus = $derived(statusData?.pipeline?.status ?? 'idle');

	let isRunning = $derived(
		pipelineStatus === 'capturing' ||
		pipelineStatus === 'extracting' ||
		pipelineStatus === 'cancelling'
	);

	let isExtracting = $derived(pipelineStatus === 'extracting');

	let progressPercent = $derived.by(() => {
		if (!extractionProgress?.available || !statusData?.fixtures?.total) return 0;
		return Math.round(((extractionProgress.completed_count ?? 0) / statusData.fixtures.total) * 100);
	});

	// Lifecycle & Polling

	onMount(async () => {
		await loadStatus();
		await loadRunHistory();
	});

	onDestroy(() => {
		if (statusPollTimer) clearInterval(statusPollTimer);
		if (progressPollTimer) clearInterval(progressPollTimer);
	});

	// Reactive polling: fast when running, slow when idle
	$effect(() => {
		const running = isRunning; // capture the reactive dependency
		if (statusPollTimer) clearInterval(statusPollTimer);
		const interval = running ? 3000 : 30000;
		statusPollTimer = setInterval(() => {
			if (!actionInProgress) refreshStatus();
		}, interval);
		return () => {
			if (statusPollTimer) clearInterval(statusPollTimer);
		};
	});

	// Extraction progress polling: only when extracting
	$effect(() => {
		if (isExtracting) {
			if (!progressPollTimer) {
				loadExtractionProgress();
				progressPollTimer = setInterval(loadExtractionProgress, 5000);
			}
		} else {
			if (progressPollTimer) {
				clearInterval(progressPollTimer);
				progressPollTimer = null;
			}
			if (!isExtracting) extractionProgress = null;
		}
	});

	// API Functions

	async function loadStatus() {
		loading = true;
		try {
			const response = await apiService.get<PipelineStatusResponse>(`${API_BASE}/status`);
			if (response.success && response.data) statusData = response.data;
		} catch (err) {
			log.error('Failed to load pipeline status', err);
			notifications.add({ title: 'Error', message: 'Failed to load pipeline status', type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function refreshStatus() {
		try {
			const response = await apiService.get<PipelineStatusResponse>(`${API_BASE}/status`);
			if (response.success && response.data) statusData = response.data;
		} catch (err) {
			log.warn('Silent pipeline status refresh failed', { error: String(err) });
		}
	}

	async function manualRefresh() {
		refreshing = true;
		try {
			await loadStatus();
			await loadRunHistory();
			if (isExtracting) await loadExtractionProgress();
		} finally {
			refreshing = false;
		}
	}

	async function loadRunHistory() {
		try {
			const response = await apiService.get<{ runs: PipelineRunHistoryEntry[]; total: number }>(`${API_BASE}/run-history`);
			if (response.success && response.data) runHistory = response.data.runs;
		} catch (err) {
			log.warn('Silent run-history load failed', { error: String(err) });
		}
	}

	async function loadExtractionProgress() {
		try {
			const response = await apiService.get<ExtractionProgress>(`${API_BASE}/extraction-progress`);
			if (response.success && response.data) extractionProgress = response.data;
		} catch (err) {
			log.warn('Silent extraction-progress load failed', { error: String(err) });
		}
	}

	async function loadSubprocessOutput() {
		loadingLogs = true;
		try {
			const response = await apiService.get<SubprocessOutput>(`${API_BASE}/subprocess-output`);
			if (response.success && response.data) subprocessOutput = response.data;
		} catch (err) {
			log.error('Failed to load subprocess output logs', err);
			notifications.add({ title: 'Error', message: 'Failed to load logs', type: 'error' });
		} finally {
			loadingLogs = false;
		}
	}

	async function triggerCapture() {
		actionInProgress = 'capture';
		try {
			const response = await apiService.post(`${API_BASE}/capture`);
			if (response.success && response.data) {
				notifications.add({ title: 'Capture Started', message: 'HTML fixture capture initiated in background', type: 'success' });
				await loadStatus();
			} else {
				notifications.add({ title: 'Error', message: 'Failed to start capture', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to start fixture capture', err);
			notifications.add({ title: 'Error', message: 'Failed to start capture', type: 'error' });
		} finally {
			actionInProgress = null;
		}
	}

	async function triggerExtract() {
		actionInProgress = 'extract';
		try {
			const response = await apiService.post(`${API_BASE}/extract`);
			if (response.success && response.data) {
				notifications.add({ title: 'Extraction Started', message: 'LLM data extraction initiated in background', type: 'success' });
				await loadStatus();
			} else {
				notifications.add({ title: 'Error', message: 'Failed to start extraction', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to start extraction', err);
			notifications.add({ title: 'Error', message: 'Failed to start extraction', type: 'error' });
		} finally {
			actionInProgress = null;
		}
	}

	async function triggerFullRun() {
		actionInProgress = 'run';
		try {
			const response = await apiService.post(`${API_BASE}/run`);
			if (response.success && response.data) {
				notifications.add({ title: 'Full Pipeline Started', message: 'Capture + extraction pipeline initiated in background', type: 'success' });
				await loadStatus();
			} else {
				notifications.add({ title: 'Error', message: 'Failed to start pipeline', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to start pipeline', err);
			notifications.add({ title: 'Error', message: 'Failed to start pipeline', type: 'error' });
		} finally {
			actionInProgress = null;
		}
	}

	async function cancelPipeline() {
		actionInProgress = 'cancel';
		try {
			const response = await apiService.post(`${API_BASE}/cancel`);
			if (response.success && response.data) {
				notifications.add({ title: 'Pipeline Cancelled', message: 'Pipeline cancellation requested', type: 'info' });
				await loadStatus();
				await loadRunHistory();
			} else {
				notifications.add({ title: 'Error', message: 'Failed to cancel pipeline', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to cancel pipeline', err);
			notifications.add({ title: 'Error', message: 'Failed to cancel pipeline', type: 'error' });
		} finally {
			actionInProgress = null;
		}
	}

	async function clearSeedData() {
		actionInProgress = 'clear';
		try {
			const response = await apiService.post(`${API_BASE}/clear-seed-data`);
			if (response.success && response.data) {
				notifications.add({ title: 'Seed Data Cleared', message: 'Seed data deleted and pipeline re-triggered', type: 'success' });
				await loadStatus();
				await loadRunHistory();
			} else {
				notifications.add({ title: 'Error', message: 'Failed to clear seed data', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to clear seed data', err);
			notifications.add({ title: 'Error', message: 'Failed to clear seed data', type: 'error' });
		} finally {
			actionInProgress = null;
		}
	}

	async function clearRunHistory() {
		actionInProgress = 'clear-history';
		try {
			const response = await apiService.delete(`${API_BASE}/run-history`);
			if (response.success && response.data) {
				notifications.add({ title: 'History Cleared', message: `Cleared ${(response.data as { cleared: number }).cleared} run history entries`, type: 'success' });
				runHistory = [];
			} else {
				notifications.add({ title: 'Error', message: 'Failed to clear run history', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to clear run history', err);
			notifications.add({ title: 'Error', message: 'Failed to clear run history', type: 'error' });
		} finally {
			actionInProgress = null;
		}
	}

	function copyToClipboard(text: string) {
		navigator.clipboard.writeText(text);
		notifications.add({ title: 'Copied', message: 'Copied to clipboard', type: 'info' });
	}

	async function openLogsDialog() {
		showLogsDialog = true;
		await loadSubprocessOutput();
	}
</script>

<div class="space-y-6">
	<!-- Header -->
	<div class="flex items-center justify-between">
		<div>
			<h2 class="text-lg font-semibold">Fixture Pipeline</h2>
			<p class="text-sm text-muted-foreground">Capture HTML fixtures and extract structured boat data using LLM</p>
		</div>
		<Button variant="outline" size="sm" onclick={manualRefresh} disabled={refreshing}>
			<RefreshCw class="h-4 w-4 mr-2 {refreshing ? 'animate-spin' : ''}" />
			Refresh
		</Button>
	</div>

	{#if loading && !statusData}
		<div class="flex items-center justify-center py-12 text-muted-foreground">
			<Loader2 class="h-6 w-6 animate-spin mr-2" />
			Loading pipeline status...
		</div>
	{:else if statusData}
		<FixtureSummaryCards {statusData} {pipelineStatus} {isRunning} />

		<PipelineControls
			{isRunning}
			{actionInProgress}
			hasSubprocessOutput={statusData.pipeline.has_subprocess_output}
			onCapture={triggerCapture}
			onExtract={triggerExtract}
			onFullRun={triggerFullRun}
			onCancel={cancelPipeline}
			onClearSeedData={clearSeedData}
			onViewLogs={openLogsDialog}
		/>

		{#if isExtracting && statusData?.pipeline}
			<LiveLlmStreamCard stream={statusData.pipeline} />
		{/if}

		{#if isExtracting && extractionProgress?.available}
			<ExtractionProgressCard
				progress={extractionProgress}
				totalFixtures={statusData.fixtures.total}
				percent={progressPercent}
				expanded={progressExpanded}
				onToggle={() => progressExpanded = !progressExpanded}
			/>
		{/if}

		<RunHistoryCard
			{runHistory}
			expanded={historyExpanded}
			{actionInProgress}
			onToggle={() => historyExpanded = !historyExpanded}
			onClearHistory={clearRunHistory}
		/>
	{:else}
		<Card>
			<CardContent class="py-8">
				<div class="flex flex-col items-center gap-2 text-muted-foreground">
					<AlertTriangle class="h-8 w-8" />
					<p>Could not load pipeline status</p>
					<p class="text-xs">The Python service may be unavailable</p>
					<Button variant="outline" size="sm" onclick={loadStatus} class="mt-2">
						<RefreshCw class="h-4 w-4 mr-2" />
						Retry
					</Button>
				</div>
			</CardContent>
		</Card>
	{/if}
</div>

<SubprocessOutputDialog
	bind:open={showLogsDialog}
	loading={loadingLogs}
	{subprocessOutput}
	onCopy={copyToClipboard}
/>

<!-- Promoted Fixtures admin panel: inventory of scrapes promoted from moderation -->
<div class="mt-8 border-t pt-6">
	<PromotedFixturesPanel />
</div>
