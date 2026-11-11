<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';

	interface ScraperRunSummary {
		id: number;
		scraperConfigurationId: number;
		scraperName: string;
		status: string;
		startTime: string;
		endTime?: string;
		durationMinutes?: number;
		itemsProcessed: number;
		itemsFound: number;
		itemsAdded: number;
		itemsUpdated: number;
		itemsErrored: number;
	}

	let recentRuns = $state<ScraperRunSummary[]>([]);
	let loading = $state(true);
	let error = $state<string | null>(null);

	onMount(() => {
		loadRecentRuns();
		const unsubscribe = onPoll('medium', loadRecentRuns);
		return unsubscribe;
	});

	async function loadRecentRuns() {
		try {
			loading = recentRuns.length === 0;
			error = null;

			const response = await apiService.get('/api/admin/analytics/scraper-runs?days=7');

			if (response?.success && response.data) {
				const data = response.data as { items?: ScraperRunSummary[] };
				const runs: ScraperRunSummary[] = data.items ?? [];

				// Take only the 10 most recent runs
				recentRuns = runs.slice(0, 10);
			} else {
				error = 'Failed to load scraper runs';
			}
		} catch (err) {
			logger.error('Error loading recent scraper runs:', err);
			error = err instanceof Error ? err.message : 'Failed to load scraper runs';
		} finally {
			loading = false;
		}
	}

	function formatDuration(minutes?: number, status?: string): string {
		if (status?.toLowerCase() === 'running') {
			return 'In Progress';
		}
		if (!minutes || minutes <= 0) {
			return '-';
		}
		if (minutes < 1) {
			return `${Math.round(minutes * 60)}s`;
		}
		if (minutes >= 60) {
			const hours = Math.floor(minutes / 60);
			const mins = Math.round(minutes % 60);
			return `${hours}h ${mins}m`;
		}
		return `${Math.round(minutes)}m`;
	}

	function formatItems(run: ScraperRunSummary): string {
		if (run.status?.toLowerCase() === 'running') {
			return run.itemsProcessed > 0 ? `${run.itemsProcessed} (in progress)` : 'Processing...';
		}

		const parts: string[] = [];
		if (run.itemsProcessed > 0) {
			parts.push(`${run.itemsProcessed} processed`);
		}
		if (run.itemsAdded > 0) {
			parts.push(`+${run.itemsAdded} new`);
		}
		if (run.itemsUpdated > 0) {
			parts.push(`${run.itemsUpdated} updated`);
		}

		if (parts.length === 0) {
			return run.itemsFound > 0 ? `${run.itemsFound} found` : '0';
		}
		return parts.join(', ');
	}

	function getStatusClass(status: string): string {
		const s = status?.toLowerCase() || '';
		if (s === 'completed' || s === 'success') {
			return 'status-active';
		}
		if (s === 'failed' || s === 'error') {
			return 'status-error';
		}
		if (s === 'running') {
			return 'bg-gradient-to-r from-blue-500/20 to-cyan-500/20 text-cyan-300 border-cyan-400/30 animate-pulse';
		}
		return 'status-inactive';
	}

	function getStatusLabel(status: string): string {
		const s = status?.toLowerCase() || '';
		if (s === 'completed' || s === 'success') {
			return 'Completed';
		}
		if (s === 'failed' || s === 'error') {
			return 'Failed';
		}
		if (s === 'running') {
			return 'Running';
		}
		return status || 'Unknown';
	}

	function formatTime(dateString: string): string {
		const date = new Date(dateString);
		const now = new Date();
		const diffInMinutes = Math.floor((now.getTime() - date.getTime()) / (1000 * 60));

		if (diffInMinutes < 1) return 'Just now';
		if (diffInMinutes < 60) return `${diffInMinutes}m ago`;
		if (diffInMinutes < 1440) return `${Math.floor(diffInMinutes / 60)}h ago`;
		return date.toLocaleDateString('en-US', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
	}
</script>

<div class="command-card">
	<div class="p-6 border-b border-cyan-400/20">
		<div class="flex items-center justify-between">
			<h3 class="holographic-text text-lg font-semibold">Recent Scraper Runs</h3>
			<div class="flex items-center gap-3">
				<button type="button"
					onclick={loadRecentRuns}
					class="text-xs text-cyan-400 hover:text-cyan-300 flex items-center gap-1 transition-colors"
					disabled={loading}
				>
					<svg class="w-3 h-3 {loading ? 'animate-spin' : ''}" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15" />
					</svg>
					Refresh
				</button>
				<a href="/admin/audit" class="text-sm text-cyan-400 hover:text-cyan-300 transition-colors">
					View audit logs →
				</a>
			</div>
		</div>
	</div>

	{#if loading && recentRuns.length === 0}
		<div class="flex items-center justify-center py-12">
			<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-cyan-400"></div>
			<span class="ml-3 text-cyan-300/70">Loading recent runs...</span>
		</div>
	{:else if error && recentRuns.length === 0}
		<div class="text-center py-12">
			<svg class="w-12 h-12 mx-auto mb-3 text-red-400/60" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" />
			</svg>
			<p class="text-red-400 mb-2">{error}</p>
			<button type="button" onclick={loadRecentRuns} class="text-xs text-cyan-400 hover:text-cyan-300 underline">Retry</button>
		</div>
	{:else if recentRuns.length === 0}
		<div class="text-center py-12">
			<svg class="w-12 h-12 mx-auto mb-3 text-cyan-400/40" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z" />
			</svg>
			<p class="text-cyan-300/60">No scraper runs in the last 7 days</p>
		</div>
	{:else}
		<div class="overflow-x-auto">
			<table class="min-w-full divide-y divide-cyan-400/20">
				<thead class="bg-slate-800/30">
					<tr>
						<th class="px-6 py-3 text-left text-xs font-medium text-cyan-300 uppercase tracking-wider">
							Scraper
						</th>
						<th class="px-6 py-3 text-left text-xs font-medium text-cyan-300 uppercase tracking-wider">
							Status
						</th>
						<th class="px-6 py-3 text-left text-xs font-medium text-cyan-300 uppercase tracking-wider">
							Started
						</th>
						<th class="px-6 py-3 text-left text-xs font-medium text-cyan-300 uppercase tracking-wider">
							Duration
						</th>
						<th class="px-6 py-3 text-left text-xs font-medium text-cyan-300 uppercase tracking-wider">
							Results
						</th>
						<th class="px-6 py-3 text-left text-xs font-medium text-cyan-300 uppercase tracking-wider">
							Actions
						</th>
					</tr>
				</thead>
				<tbody class="bg-slate-800/10 divide-y divide-cyan-400/10">
					{#each recentRuns as run (run.id)}
						<tr class="hover:bg-cyan-400/5 transition-colors">
							<td class="px-6 py-4 whitespace-nowrap">
								<div class="flex items-center">
									<div class="flex-shrink-0">
										<div class="w-8 h-8 bg-cyan-500/20 rounded-full flex items-center justify-center border border-cyan-400/30">
											<svg class="w-4 h-4 text-cyan-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
												<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M21 12a9 9 0 01-9 9m9-9a9 9 0 00-9-9m9 9H3m9 9a9 9 0 01-9-9m9 9c1.657 0 3-4.03 3-9s-1.343-9-3-9m0 18c-1.657 0-3-4.03-3-9s1.343-9 3-9m-9 9a9 9 0 019-9" />
											</svg>
										</div>
									</div>
									<div class="ml-4">
										<div class="text-sm font-medium text-cyan-100">{run.scraperName || 'Unknown'}</div>
										<div class="text-xs text-cyan-300/50">Run #{run.id}</div>
									</div>
								</div>
							</td>
							<td class="px-6 py-4 whitespace-nowrap">
								<span class="inline-flex px-3 py-1 text-xs font-semibold rounded-full border {getStatusClass(run.status)}">
									{getStatusLabel(run.status)}
								</span>
							</td>
							<td class="px-6 py-4 whitespace-nowrap">
								<div class="text-sm text-cyan-100">{formatTime(run.startTime)}</div>
								<div class="text-xs text-cyan-300/50">{new Date(run.startTime).toLocaleTimeString()}</div>
							</td>
							<td class="px-6 py-4 whitespace-nowrap">
								<span class="text-sm {run.status?.toLowerCase() === 'running' ? 'text-cyan-300 animate-pulse' : 'text-cyan-100'}">
									{formatDuration(run.durationMinutes, run.status)}
								</span>
							</td>
							<td class="px-6 py-4 whitespace-nowrap">
								<div class="text-sm text-emerald-300">{formatItems(run)}</div>
								{#if run.itemsErrored > 0}
									<div class="text-xs text-red-400">{run.itemsErrored} errors</div>
								{/if}
							</td>
							<td class="px-6 py-4 whitespace-nowrap text-sm font-medium">
								<a href="/admin/scrapers/{run.scraperConfigurationId}" class="cyber-button text-xs px-3 py-1">
									View Scraper
								</a>
							</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</div>

		<!-- Summary Footer -->
		<div class="p-4 border-t border-cyan-400/20 bg-slate-800/20">
			<div class="flex items-center justify-between text-xs text-cyan-300/60">
				<span>Showing {recentRuns.length} most recent runs from the last 7 days</span>
				<a href="/admin/scrapers" class="text-cyan-400 hover:text-cyan-300">View all scrapers →</a>
			</div>
		</div>
	{/if}
</div>
