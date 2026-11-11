<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { apiService } from '$lib/services/apiService';
	import { onMount, onDestroy } from 'svelte';
	import {
		Eye,
		Search,
		Filter,
		RefreshCw,
		Download,
		Trash2,
		Play,
		Pause,
		Target,
		Brain,
		Compass,
		AlertTriangle,
		Globe,
		Zap,
		BarChart3
	} from '@lucide/svelte';
	import LogEntry from './LogViewer/LogEntry.svelte';
	import type { ActivityLogEntry } from './LogViewer/types';

	let { scraperId } = $props<{
		scraperId: number;
	}>();

	// Types

	interface ActivityLogsResponse {
		logs: ActivityLogEntry[];
		totalCount: number;
		hasMore: boolean;
		message: string | null;
	}

	// State

	let logs = $state<ActivityLogEntry[]>([]);
	let searchTerm = $state('');
	let phaseFilter = $state<string>('all');
	let isStreaming = $state(true);
	let autoScroll = $state(true);
	let maxLines = $state(1000);
	let expandedLogIds = $state<Set<string>>(new Set());

	let isLoading = $state(false);
	let loadError = $state<string | null>(null);
	let systemStatus = $state<'active' | 'idle' | 'never_run' | 'error' | 'loading'>('loading');
	let noLogsMessage = $state<string>('');

	let logContainer: HTMLDivElement;

	// Derived

	// Log entries carry cumulative totals; the max value is the current total
	let stats = $derived.by(() => {
		const totalPagesLoaded = logs.reduce((max, l) => Math.max(max, l.pagesLoaded), 0);
		const totalItemsProcessed = logs.reduce((max, l) => Math.max(max, l.itemsProcessed), 0);
		const totalErrors = logs.reduce((max, l) => Math.max(max, l.errorsEncountered), 0);
		const qualityScores = logs.filter(l => l.averageQualityScore > 0).map(l => l.averageQualityScore);
		const avgQuality = qualityScores.length > 0
			? qualityScores.reduce((a, b) => a + b, 0) / qualityScores.length
			: 0;
		return { totalPagesLoaded, totalItemsProcessed, totalErrors, avgQuality };
	});

	let availablePhases = $derived.by(() => {
		const phases = new Set(logs.map(l => l.phase).filter(Boolean));
		return Array.from(phases).sort();
	});

	let filteredLogs = $derived.by(() => {
		let filtered = logs;
		if (searchTerm) {
			const term = searchTerm.toLowerCase();
			filtered = filtered.filter((log) =>
				(log.currentAction?.toLowerCase().includes(term)) ||
				(log.currentUrl?.toLowerCase().includes(term)) ||
				(log.phaseDisplayName?.toLowerCase().includes(term)) ||
				(log.subPhaseDisplayName?.toLowerCase().includes(term)) ||
				(log.phase.toLowerCase().includes(term)) ||
				(log.currentElement?.toLowerCase().includes(term))
			);
		}
		if (phaseFilter !== 'all') {
			filtered = filtered.filter((log) => log.phase.toLowerCase() === phaseFilter.toLowerCase());
		}
		return filtered;
	});

	// Helpers

	// Monotonically increasing counter scoped to this component, used so that
	// synthetic log entries with no backend id get a stable, unique key without
	// resorting to Math.random().
	let entrySeq = 0;

	function mapRawToEntry(raw: Record<string, unknown>, idPrefix: string): ActivityLogEntry {
		entrySeq++;
		return {
			id: raw.id != null ? `${idPrefix}-${raw.id}` : `${idPrefix}-${entrySeq}`,
			scraperRunId: (raw.scraperRunId as number) || 0,
			scraperConfigurationId: (raw.scraperConfigurationId as number) || scraperId,
			timestamp: (raw.timestamp as string) || new Date().toISOString(),
			phase: (raw.phase as string) || 'unknown',
			phaseDisplayName: (raw.phaseDisplayName as string) || (raw.phase as string) || null,
			subPhase: (raw.subPhase as string) || null,
			subPhaseDisplayName: (raw.subPhaseDisplayName as string) || null,
			progressPercentage: (raw.progressPercentage as number) || 0,
			phaseProgress: (raw.phaseProgress as number) || 0,
			itemsFound: (raw.itemsFound as number) || 0,
			itemsProcessed: (raw.itemsProcessed as number) || 0,
			itemsSuccessful: (raw.itemsSuccessful as number) || 0,
			itemsFailed: (raw.itemsFailed as number) || 0,
			currentUrl: (raw.currentUrl as string) || null,
			currentAction: (raw.currentAction as string) || null,
			currentElement: (raw.currentElement as string) || null,
			phaseElapsedMs: (raw.phaseElapsedMs as number) || 0,
			estimatedRemainingMs: (raw.estimatedRemainingMs as number) || null,
			totalElapsedMs: (raw.totalElapsedMs as number) || 0,
			averageQualityScore: (raw.averageQualityScore as number) || 0,
			extractionConfidence: (raw.extractionConfidence as number) || 0,
			pagesLoaded: (raw.pagesLoaded as number) || 0,
			bytesDownloaded: (raw.bytesDownloaded as number) || 0,
			requestsMade: (raw.requestsMade as number) || 0,
			errorsEncountered: (raw.errorsEncountered as number) || 0,
		};
	}

	function formatDuration(ms: number): string {
		if (ms < 1000) return `${ms}ms`;
		if (ms < 60000) return `${(ms / 1000).toFixed(1)}s`;
		const mins = Math.floor(ms / 60000);
		const secs = Math.floor((ms % 60000) / 1000);
		return `${mins}m ${secs}s`;
	}

	function toggleExpanded(id: string) {
		const next = new Set(expandedLogIds);
		if (next.has(id)) {
			next.delete(id);
		} else {
			next.add(id);
		}
		expandedLogIds = next;
	}

	// Real-time event handlers

	function addLogEntry(entry: ActivityLogEntry) {
		if (!isStreaming) return;
		logs = [entry, ...logs.slice(0, maxLines - 1)];
		if (autoScroll && logContainer) {
			requestAnimationFrame(() => { logContainer.scrollTop = 0; });
		}
	}

	function handleScraperLog(event: CustomEvent) {
		const { scraperId: logScraperId, logEntry } = event.detail;
		if (logScraperId?.toString() === scraperId?.toString()) {
			addLogEntry(mapRawToEntry(logEntry, 'log'));
		}
	}

	function handlePythonLog(event: CustomEvent) {
		const logEntry = event.detail;
		const logScraperId = logEntry.scraperId?.toString();
		if (!logScraperId || logScraperId === scraperId?.toString()) {
			addLogEntry(mapRawToEntry(logEntry, 'python'));
		}
	}

	function handleScrapingProgress(event: CustomEvent) {
		const data = event.detail;
		if (data.scraperId?.toString() === scraperId?.toString()) {
			addLogEntry(mapRawToEntry(data, 'progress'));
		}
	}

	// Lifecycle

	onMount(() => {
		loadInitialLogs();
		if (typeof window !== 'undefined') {
			window.addEventListener('scraperLog', handleScraperLog as EventListener);
			window.addEventListener('pythonServiceLog', handlePythonLog as EventListener);
			window.addEventListener('scrapingProgress', handleScrapingProgress as EventListener);
			window.addEventListener('scrapingDetailedProgress', handleScrapingProgress as EventListener);
		}
	});

	onDestroy(() => {
		if (typeof window !== 'undefined') {
			window.removeEventListener('scraperLog', handleScraperLog as EventListener);
			window.removeEventListener('pythonServiceLog', handlePythonLog as EventListener);
			window.removeEventListener('scrapingProgress', handleScrapingProgress as EventListener);
			window.removeEventListener('scrapingDetailedProgress', handleScrapingProgress as EventListener);
		}
	});

	async function loadInitialLogs() {
		isLoading = true;
		loadError = null;
		systemStatus = 'loading';

		try {
			const response = await apiService.get<ActivityLogsResponse>(
				`/api/scrapers/${scraperId}/activity-logs?limit=200`
			);

			if (response.success && response.data) {
				const activityLogs = response.data.logs || [];

				if (activityLogs.length > 0) {
					logs = activityLogs.map((log, idx) => ({
						...log,
						id: `activity-${log.id || idx}`,
						phase: log.phase || 'unknown',
						phaseDisplayName: log.phaseDisplayName || log.phase || null
					})) as ActivityLogEntry[];
					systemStatus = 'idle';
					return;
				} else {
					systemStatus = 'never_run';
					noLogsMessage = response.data.message || 'No logs available. Run the scraper to generate activity logs.';
					logs = [];
				}
			} else {
				systemStatus = 'never_run';
				noLogsMessage = 'No logs available yet. Start the scraper to begin collecting activity data.';
				logs = [];
			}
		} catch (error) {
			logger.error('Failed to load initial scraper logs:', error);
			loadError = `Failed to load logs: ${error instanceof Error ? error.message : 'Unknown error'}`;
			systemStatus = 'error';
			logs = [];
		} finally {
			isLoading = false;
		}

	}

	function toggleStreaming() {
		isStreaming = !isStreaming;
	}

	function clearLogs() {
		logs = [];
	}

	function exportLogs() {
		const lines = filteredLogs.map((log) => {
			const parts = [
				`[${log.timestamp}]`,
				`[${log.phase}${log.subPhase ? '/' + log.subPhase : ''}]`,
				`${log.progressPercentage}%`,
				log.currentAction || '-',
				`items:${log.itemsProcessed}/${log.itemsFound}`,
				`ok:${log.itemsSuccessful} fail:${log.itemsFailed}`,
				`quality:${log.averageQualityScore.toFixed(2)}`,
				`confidence:${log.extractionConfidence.toFixed(2)}`,
				`elapsed:${formatDuration(log.totalElapsedMs)}`,
				log.currentUrl || ''
			];
			return parts.join('\t');
		});

		const blob = new Blob([lines.join('\n')], { type: 'text/plain' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `scraper-${scraperId}-activity-logs-${new Date().toISOString().split('T')[0]}.tsv`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);
	}

</script>

<!-- Log Viewer -->
<div class="bg-card rounded-xl shadow-lg border border-border p-6 relative overflow-hidden">

	<!-- Header -->
	<div class="flex items-center justify-between mb-6">
		<div class="flex items-center space-x-3">
			<div class="p-2 bg-muted rounded-lg">
				<Eye class="w-6 h-6 text-foreground" />
			</div>
			<div>
				<h3 class="text-xl font-semibold text-foreground">
					Activity Log Viewer
				</h3>
				<p class="text-muted-foreground text-sm">
					Structured activity logs from Scraper #{scraperId}
				</p>
			</div>
		</div>
		<div class="flex items-center space-x-3">
			<button type="button"
				onclick={exportLogs}
				disabled={filteredLogs.length === 0}
				class="flex items-center space-x-2 px-4 py-2 bg-gradient-to-r from-green-700 to-green-600 text-white font-bold rounded-lg hover:from-green-600 hover:to-green-500 disabled:opacity-50 disabled:cursor-not-allowed transition-all duration-300 font-mono text-sm"
			>
				<Download class="w-4 h-4" />
				<span>EXPORT</span>
			</button>
			<button type="button"
				onclick={clearLogs}
				disabled={logs.length === 0}
				class="flex items-center space-x-2 px-4 py-2 bg-gradient-to-r from-red-700 to-red-600 text-white font-bold rounded-lg hover:from-red-600 hover:to-red-500 disabled:opacity-50 disabled:cursor-not-allowed transition-all duration-300 font-mono text-sm"
			>
				<Trash2 class="w-4 h-4" />
				<span>Clear Logs</span>
			</button>
			<button type="button"
				onclick={toggleStreaming}
				class="flex items-center space-x-2 px-4 py-2 bg-gradient-to-r {isStreaming ? 'from-red-700 to-red-600' : 'from-cyan-700 to-cyan-600'} text-white font-bold rounded-lg hover:{isStreaming ? 'from-red-600 hover:to-red-500' : 'from-cyan-600 hover:to-cyan-500'} transition-all duration-300 font-mono text-sm"
			>
				{#if isStreaming}
					<Pause class="w-4 h-4" />
					<span>Pause</span>
				{:else}
					<Play class="w-4 h-4" />
					<span>Resume</span>
				{/if}
			</button>
		</div>
	</div>

	<div class="space-y-6 relative z-10">
		<!-- Control Panel -->
		<div class="flex flex-col sm:flex-row gap-4">
			<div class="relative flex-1">
				<div class="absolute left-4 top-1/2 transform -translate-y-1/2">
					<Search class="w-4 h-4 text-cyan-400" />
				</div>
				<input
					bind:value={searchTerm}
					placeholder="Search actions, URLs, phases..."
					class="w-full pl-12 pr-4 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 placeholder-purple-400 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
				/>
			</div>

			<div class="relative">
				<select
					bind:value={phaseFilter}
					class="w-full sm:w-52 px-4 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono appearance-none"
				>
					<option value="all">All Phases</option>
					{#each availablePhases as phase}
						<option value={phase}>{phase.charAt(0).toUpperCase() + phase.slice(1)}</option>
					{/each}
				</select>
				<Filter class="absolute right-3 top-1/2 transform -translate-y-1/2 w-4 h-4 text-cyan-400 pointer-events-none" />
			</div>

			<div class="flex items-center space-x-3 px-4 py-3 bg-slate-700/50 rounded-lg border border-purple-500/30">
				<label class="relative inline-flex items-center cursor-pointer">
					<input type="checkbox" bind:checked={autoScroll} class="sr-only peer" />
					<div class="relative w-11 h-6 bg-slate-600 peer-focus:outline-none peer-focus:ring-4 peer-focus:ring-cyan-300/20 rounded-full peer peer-checked:after:translate-x-full peer-checked:after:border-white after:content-[''] after:absolute after:top-[2px] after:left-[2px] after:bg-white after:rounded-full after:h-5 after:w-5 after:transition-all peer-checked:bg-cyan-600"></div>
				</label>
				<span class="text-sm text-cyan-300 font-mono font-bold">AUTO-SCROLL</span>
			</div>
		</div>

		<!-- Status Panel -->
		<div class="flex items-center justify-between text-sm border-b-2 border-purple-500/30 pb-4">
			<div class="flex items-center space-x-6">
				<div class="flex items-center space-x-2">
					<Target class="w-4 h-4 text-purple-400" />
					<span class="text-purple-200 font-mono">
						{filteredLogs.length} entries
						{#if searchTerm || phaseFilter !== 'all'}
							(filtered from {logs.length})
						{/if}
					</span>
				</div>
				<div class="flex items-center space-x-2 px-3 py-1 rounded-lg border {isStreaming ? 'bg-cyan-700/50 text-cyan-300 border-cyan-500/30' : 'bg-slate-700/50 text-slate-300 border-slate-500/30'}">
					<Zap class="w-3 h-3" />
					<span class="font-mono font-bold text-xs">
						{isStreaming ? 'STREAMING' : 'PAUSED'}
					</span>
				</div>
			</div>
			<div class="flex items-center space-x-4">
				<div class="flex items-center space-x-2 text-purple-300">
					<Compass class="w-4 h-4" />
					<span class="font-mono">Max: {maxLines} lines</span>
				</div>
				{#if isStreaming}
					<RefreshCw class="w-4 h-4 text-cyan-400 animate-spin" />
				{/if}
			</div>
		</div>

		<!-- Log Terminal -->
		<div
			bind:this={logContainer}
			class="bg-gradient-to-br from-slate-900 to-slate-800 text-cyan-400 font-mono text-sm p-4 rounded-xl h-[32rem] overflow-y-auto border-2 border-cyan-500/30 relative"
		>
			<!-- Terminal Background Pattern -->
			<div class="absolute inset-0 opacity-5">
				<div class="absolute inset-0 bg-gradient-to-br from-cyan-500/10 via-transparent to-purple-500/10"></div>
			</div>

			{#if isLoading}
				<div class="text-center text-purple-400 mt-20 relative z-10">
					<div class="flex flex-col items-center space-y-4">
						<div class="p-4 bg-slate-700/50 rounded-full border border-purple-500/30 animate-pulse">
							<Eye class="w-8 h-8 opacity-50" />
						</div>
						<p class="font-mono">Loading activity logs...</p>
					</div>
				</div>
			{:else if systemStatus === 'error'}
				<div class="text-center text-red-400 mt-16 relative z-10">
					<div class="flex flex-col items-center space-y-4">
						<div class="p-4 bg-red-900/30 rounded-full border border-red-500/30">
							<AlertTriangle class="w-8 h-8" />
						</div>
						<p class="font-mono">{loadError}</p>
						<button type="button"
							onclick={() => loadInitialLogs()}
							class="px-4 py-2 bg-red-700/50 hover:bg-red-600/50 text-white rounded-lg font-mono text-sm transition-colors"
						>
							Retry
						</button>
					</div>
				</div>
			{:else if systemStatus === 'never_run' && filteredLogs.length === 0}
				<div class="text-center text-purple-400 mt-16 relative z-10">
					<div class="flex flex-col items-center space-y-4">
						<div class="p-4 bg-slate-700/50 rounded-full border border-purple-500/30">
							<Eye class="w-8 h-8 opacity-50" />
						</div>
						<p class="font-mono">{noLogsMessage || 'No activity logs available yet.'}</p>
						<p class="text-sm text-purple-300/70 max-w-md">
							Activity logs are generated when the scraper runs. Start the scraper to begin collecting real-time activity data.
						</p>
					</div>
				</div>
			{:else if filteredLogs.length === 0}
				<div class="text-center text-purple-400 mt-20 relative z-10">
					<div class="flex flex-col items-center space-y-4">
						<div class="p-4 bg-slate-700/50 rounded-full border border-purple-500/30">
							<Eye class="w-8 h-8 opacity-50" />
						</div>
						<p class="font-mono">
							{searchTerm || phaseFilter !== 'all'
								? 'No entries match your filters'
								: 'Waiting for scraper activity...'
							}
						</p>
					</div>
				</div>
			{:else}
				<div class="space-y-1 relative z-10">
					{#each filteredLogs as log (log.id)}
						<LogEntry
							{log}
							isExpanded={expandedLogIds.has(log.id)}
							onToggle={() => toggleExpanded(log.id)}
						/>
					{/each}
				</div>
			{/if}
		</div>

		<!-- Statistics Panel -->
		<div class="grid grid-cols-2 md:grid-cols-4 gap-4 pt-6 border-t border-border">
			<div class="bg-muted rounded-xl p-4 text-center">
				<div class="flex items-center justify-center space-x-2 mb-2">
					<Globe class="w-4 h-4 text-muted-foreground" />
					<span class="text-xs text-muted-foreground font-medium">Pages Loaded</span>
				</div>
				<div class="text-2xl font-bold text-foreground font-mono">
					{stats.totalPagesLoaded}
				</div>
			</div>
			<div class="bg-muted rounded-xl p-4 text-center">
				<div class="flex items-center justify-center space-x-2 mb-2">
					<BarChart3 class="w-4 h-4 text-muted-foreground" />
					<span class="text-xs text-muted-foreground font-medium">Items Processed</span>
				</div>
				<div class="text-2xl font-bold text-foreground font-mono">
					{stats.totalItemsProcessed}
				</div>
			</div>
			<div class="bg-muted rounded-xl p-4 text-center">
				<div class="flex items-center justify-center space-x-2 mb-2">
					<Brain class="w-4 h-4 text-muted-foreground" />
					<span class="text-xs text-muted-foreground font-medium">Avg Quality</span>
				</div>
				<div class="text-2xl font-bold text-foreground font-mono">
					{stats.avgQuality.toFixed(2)}
				</div>
			</div>
			<div class="bg-muted rounded-xl p-4 text-center">
				<div class="flex items-center justify-center space-x-2 mb-2">
					<AlertTriangle class="w-4 h-4 text-muted-foreground" />
					<span class="text-xs text-muted-foreground font-medium">Errors</span>
				</div>
				<div class="text-2xl font-bold text-foreground font-mono">
					{stats.totalErrors}
				</div>
			</div>
		</div>
	</div>
</div>
