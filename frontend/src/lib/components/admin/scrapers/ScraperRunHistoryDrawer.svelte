<script lang="ts">
	import { onDestroy } from 'svelte';
	import { apiService, type PagedResult } from '$lib/services/apiService';
	import { WindowEvents } from '$lib/constants/signalr';
	import type { ScraperRun } from '$lib/types/scraper';
	import { logger } from '$lib/utils/logger';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import {
		X,
		ChevronDown,
		ChevronRight,
		AlertTriangle,
		CheckCircle,
		Clock,
		RefreshCw,
		RotateCcw
	} from '@lucide/svelte';

	interface Props {
		open: boolean;
		scraperId: number | null;
		scraperName: string;
		onClose: () => void;
	}

	let { open, scraperId, scraperName, onClose }: Props = $props();

	const PAGE_SIZE = 20;
	// Polling is a fallback safety net — the primary update path is the
	// SignalR scraperRunCompleted window event (see handleScraperRunCompleted).
	const POLL_INTERVAL_MS = 30000;

	let runs = $state<ScraperRun[]>([]);
	let loading = $state(false);
	let error = $state<string | null>(null);
	let lastRefreshed = $state<Date | null>(null);
	let totalCount = $state(0);
	let page = $state(1);
	let totalPages = $state(1);
	let expandedRunId = $state<number | null>(null);
	let pollHandle: ReturnType<typeof setInterval> | null = null;
	let activeRequestKey = $state<string>('');
	let replayingRunId = $state<number | null>(null);

	function pickItems(result: PagedResult<ScraperRun> | null | undefined): ScraperRun[] {
		if (!result) return [];
		return result.items ?? [];
	}

	function pickTotalCount(result: PagedResult<ScraperRun> | null | undefined): number {
		if (!result) return 0;
		return result.totalCount ?? 0;
	}

	function pickTotalPages(result: PagedResult<ScraperRun> | null | undefined): number {
		if (!result) return 1;
		return result.totalPages ?? 1;
	}

	async function loadRuns(opts: { silent?: boolean } = {}) {
		if (scraperId == null) return;
		const requestKey = `${scraperId}:${page}`;
		activeRequestKey = requestKey;
		if (!opts.silent) {
			loading = true;
		}
		try {
			const response = await apiService.getScraperRuns(scraperId, page, PAGE_SIZE);
			// Stale response guard — drawer state may have changed during the request.
			if (activeRequestKey !== requestKey) return;
			if (response.success && response.data) {
				runs = pickItems(response.data);
				totalCount = pickTotalCount(response.data);
				totalPages = Math.max(1, pickTotalPages(response.data));
				error = null;
			} else {
				error = response.error || 'Failed to load runs';
			}
			lastRefreshed = new Date();
		} catch (err) {
			if (activeRequestKey !== requestKey) return;
			logger.error('Failed to load scraper runs:', err);
			error = err instanceof Error ? err.message : 'Failed to load runs';
		} finally {
			if (activeRequestKey === requestKey && !opts.silent) {
				loading = false;
			}
		}
	}

	function startPolling() {
		stopPolling();
		pollHandle = setInterval(() => {
			void loadRuns({ silent: true });
		}, POLL_INTERVAL_MS);
	}

	function stopPolling() {
		if (pollHandle != null) {
			clearInterval(pollHandle);
			pollHandle = null;
		}
	}

	$effect(() => {
		if (open && scraperId != null) {
			page = 1;
			expandedRunId = null;
			void loadRuns();
			startPolling();

			const handleScraperRunCompleted = (event: Event) => {
				const detail = (event as CustomEvent).detail as { scraperId: string; result: unknown } | undefined;
				if (detail && detail.scraperId === String(scraperId)) {
					void loadRuns({ silent: true });
				}
			};

			window.addEventListener(WindowEvents.scraperRunCompleted, handleScraperRunCompleted);
			return () => {
				window.removeEventListener(WindowEvents.scraperRunCompleted, handleScraperRunCompleted);
			};
		} else {
			stopPolling();
			runs = [];
			expandedRunId = null;
			error = null;
		}
	});

	$effect(() => {
		// Reload when page changes while open
		if (open && scraperId != null) {
			void loadRuns();
		}
	});

	onDestroy(() => {
		stopPolling();
	});

	function toggleExpand(runId: number) {
		expandedRunId = expandedRunId === runId ? null : runId;
	}

	function handleClose() {
		stopPolling();
		onClose();
	}

	function handleBackdropKey(e: KeyboardEvent) {
		if (e.key === 'Escape') handleClose();
	}

	function statusClass(status: string | undefined): string {
		switch ((status || '').toLowerCase()) {
			case 'success':
			case 'completed':
				return 'bg-green-500/20 text-green-400 border-green-500/30';
			case 'running':
			case 'inprogress':
				return 'bg-blue-500/20 text-blue-400 border-blue-500/30';
			case 'failed':
			case 'error':
				return 'bg-red-500/20 text-red-400 border-red-500/30';
			case 'cancelled':
			case 'canceled':
				return 'bg-yellow-500/20 text-yellow-400 border-yellow-500/30';
			default:
				return 'bg-gray-500/20 text-gray-400 border-gray-500/30';
		}
	}

	function formatTime(ts: string | undefined | null): string {
		if (!ts) return '—';
		try {
			return new Date(ts).toLocaleString();
		} catch {
			return ts;
		}
	}

	function formatDuration(run: ScraperRun): string {
		const d = run.duration as unknown;
		if (d == null) {
			if (!run.endTime) return '—';
			const start = new Date(run.startTime).getTime();
			const end = new Date(run.endTime).getTime();
			if (Number.isNaN(start) || Number.isNaN(end)) return '—';
			return `${Math.max(0, Math.round((end - start) / 1000))}s`;
		}
		if (typeof d === 'number') return `${d}s`;
		if (typeof d === 'string') return d;
		if (typeof d === 'object') {
			const obj = d as { totalSeconds?: number; humanized?: string };
			if (obj.humanized) return obj.humanized;
			if (typeof obj.totalSeconds === 'number') return `${Math.round(obj.totalSeconds)}s`;
		}
		return '—';
	}

	function errorsCount(run: ScraperRun): number {
		const fromArr = Array.isArray(run.errors) ? run.errors.length : 0;
		return fromArr || run.itemsErrored || 0;
	}

	function extractedFields(run: ScraperRun): Array<{ label: string; value: number }> {
		return [
			{ label: 'Items found', value: run.itemsFound ?? 0 },
			{ label: 'Processed', value: run.itemsProcessed ?? 0 },
			{ label: 'Added', value: run.itemsAdded ?? 0 },
			{ label: 'Updated', value: run.itemsUpdated ?? 0 },
			{ label: 'Skipped', value: run.itemsSkipped ?? 0 },
			{ label: 'Errored', value: run.itemsErrored ?? 0 },
			{ label: 'HTTP requests', value: run.httpRequests ?? 0 },
			{ label: 'HTTP errors', value: run.httpErrors ?? 0 }
		];
	}

	async function handleReplay(runId: number) {
		if (replayingRunId != null) return;
		replayingRunId = runId;
		try {
			const response = await apiService.replayScraperRun(runId);
			if (response.success) {
				notifications.add({
					title: 'Replay started',
					message: `Re-running scraper with the same parameters as run #${runId}`,
					type: 'success'
				});
				await loadRuns({ silent: true });
			} else {
				notifications.add({
					title: 'Replay failed',
					message: response.error || 'Failed to replay scraper run',
					type: 'error'
				});
			}
		} catch (err) {
			logger.error('Failed to replay scraper run:', err);
			notifications.add({
				title: 'Replay failed',
				message: err instanceof Error ? err.message : 'Failed to replay scraper run',
				type: 'error'
			});
		} finally {
			replayingRunId = null;
		}
	}

	function nextPage() {
		if (page < totalPages) page += 1;
	}

	function prevPage() {
		if (page > 1) page -= 1;
	}
</script>

{#if open}
	<!-- Backdrop -->
	<div
		class="fixed inset-0 z-40 bg-black/50 backdrop-blur-sm"
		role="button"
		tabindex="-1"
		aria-label="Close run history"
		onclick={handleClose}
		onkeydown={handleBackdropKey}
	></div>

	<!-- Drawer -->
	<div
		class="fixed top-0 right-0 z-50 h-full w-full max-w-2xl bg-white dark:bg-slate-900 shadow-2xl border-l border-gray-200 dark:border-slate-700 flex flex-col"
		role="dialog"
		aria-modal="true"
		aria-label="Scraper run history"
		data-testid="scraper-run-history-drawer"
	>
		<!-- Header -->
		<header class="flex items-start justify-between px-6 py-4 border-b border-gray-200 dark:border-slate-700">
			<div class="min-w-0">
				<h2 class="text-lg font-semibold text-gray-900 dark:text-white truncate">
					Run history — {scraperName || `Scraper ${scraperId ?? ''}`}
				</h2>
				<p class="text-xs text-gray-500 dark:text-gray-400 mt-1">
					{#if lastRefreshed}
						Auto-refreshing every 5s · last update {lastRefreshed.toLocaleTimeString()}
					{:else}
						Auto-refreshing every 5s
					{/if}
					· {totalCount} total runs
				</p>
			</div>
			<div class="flex items-center gap-2">
				<button
					type="button"
					onclick={() => loadRuns()}
					class="p-2 text-gray-500 hover:text-gray-700 dark:text-gray-400 dark:hover:text-white rounded-md hover:bg-gray-100 dark:hover:bg-slate-800 transition-colors"
					aria-label="Refresh run history"
					data-testid="refresh-runs-btn"
				>
					<RefreshCw class="w-4 h-4 {loading ? 'animate-spin' : ''}" />
				</button>
				<button
					type="button"
					onclick={handleClose}
					class="p-2 text-gray-500 hover:text-gray-700 dark:text-gray-400 dark:hover:text-white rounded-md hover:bg-gray-100 dark:hover:bg-slate-800 transition-colors"
					aria-label="Close run history"
					data-testid="close-run-history"
				>
					<X class="w-5 h-5" />
				</button>
			</div>
		</header>

		<!-- Body -->
		<div class="flex-1 overflow-y-auto">
			{#if loading && runs.length === 0}
				<div class="flex items-center justify-center h-48">
					<LoadingSpinner />
				</div>
			{:else if error}
				<div class="m-6 bg-red-500/20 border border-red-500/30 rounded-lg p-4 text-red-300 flex items-start gap-2">
					<AlertTriangle class="w-5 h-5 flex-shrink-0 mt-0.5" />
					<span>{error}</span>
				</div>
			{:else if runs.length === 0}
				<div class="flex flex-col items-center justify-center h-48 gap-3 text-gray-500 dark:text-gray-400">
					<Clock class="w-10 h-10" />
					<p class="text-sm">No runs recorded yet</p>
				</div>
			{:else}
				<ul class="divide-y divide-gray-200 dark:divide-slate-700">
					{#each runs as run (run.id)}
						{@const expanded = expandedRunId === run.id}
						<li class="bg-white dark:bg-slate-900" data-testid="scraper-run-row">
							<div class="flex items-stretch hover:bg-gray-50 dark:hover:bg-slate-800/50 transition-colors">
								<button
									type="button"
									onclick={() => toggleExpand(run.id)}
									class="flex-1 text-left px-6 py-4 flex items-start gap-3"
									aria-expanded={expanded}
									data-testid="scraper-run-toggle"
								>
									<div class="pt-0.5 text-gray-400">
										{#if expanded}
											<ChevronDown class="w-4 h-4" />
										{:else}
											<ChevronRight class="w-4 h-4" />
										{/if}
									</div>
									<div class="flex-1 min-w-0">
										<div class="flex items-center gap-2 flex-wrap">
											<span class="font-mono text-xs text-gray-500 dark:text-gray-400">#{run.id}</span>
											<span class={`inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium border ${statusClass(run.status)}`}>
												{#if (run.status || '').toLowerCase() === 'success' || (run.status || '').toLowerCase() === 'completed'}
													<CheckCircle class="w-3 h-3" />
												{:else if (run.status || '').toLowerCase() === 'failed' || (run.status || '').toLowerCase() === 'error'}
													<AlertTriangle class="w-3 h-3" />
												{:else}
													<Clock class="w-3 h-3" />
												{/if}
												{run.status || 'Unknown'}
											</span>
											<span class="text-xs text-gray-500 dark:text-gray-400">{formatDuration(run)}</span>
										</div>
										<div class="mt-1 grid grid-cols-2 gap-x-4 gap-y-0.5 text-xs text-gray-600 dark:text-gray-400">
											<div><span class="text-gray-400">Started:</span> {formatTime(run.startTime)}</div>
											<div><span class="text-gray-400">Finished:</span> {formatTime(run.endTime)}</div>
											<div><span class="text-gray-400">Listings:</span> <span class="text-gray-900 dark:text-white font-medium">{run.itemsFound ?? 0}</span></div>
											<div><span class="text-gray-400">Errors:</span> <span class={errorsCount(run) > 0 ? 'text-red-400 font-medium' : 'text-gray-900 dark:text-white'}>{errorsCount(run)}</span></div>
										</div>
									</div>
								</button>
								<div class="flex items-center pr-4">
									<button
										type="button"
										onclick={() => handleReplay(run.id)}
										disabled={replayingRunId === run.id}
										class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-md bg-amber-500/15 text-amber-500 border border-amber-500/30 hover:bg-amber-500/25 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
										title="Re-run with the same parameters captured from this run"
										aria-label="Replay run #{run.id}"
										data-testid="scraper-run-replay"
									>
										<RotateCcw class="w-3.5 h-3.5 {replayingRunId === run.id ? 'animate-spin' : ''}" />
										{replayingRunId === run.id ? 'Replaying…' : 'Replay'}
									</button>
								</div>
							</div>

							{#if expanded}
								<div class="px-6 pb-5 pt-1 bg-gray-50 dark:bg-slate-800/30" data-testid="scraper-run-detail">
									<div class="grid grid-cols-2 gap-2 mb-4">
										{#each extractedFields(run) as field}
											<div class="flex items-baseline justify-between bg-white dark:bg-slate-900 border border-gray-200 dark:border-slate-700 rounded-md px-3 py-2">
												<span class="text-xs text-gray-500 dark:text-gray-400">{field.label}</span>
												<span class="text-sm font-mono font-medium text-gray-900 dark:text-white">{field.value}</span>
											</div>
										{/each}
									</div>

									{#if run.errorMessage}
										<div class="mb-4">
											<h4 class="text-xs font-semibold uppercase tracking-wide text-gray-500 dark:text-gray-400 mb-1">Error message</h4>
											<pre class="text-xs text-red-400 whitespace-pre-wrap bg-red-500/10 border border-red-500/20 rounded-md p-3 font-mono">{run.errorMessage}</pre>
										</div>
									{/if}

									{#if Array.isArray(run.errors) && run.errors.length > 0}
										<div class="mb-4">
											<h4 class="text-xs font-semibold uppercase tracking-wide text-gray-500 dark:text-gray-400 mb-1">Error log ({run.errors.length})</h4>
											<ul class="text-xs space-y-1 max-h-48 overflow-y-auto bg-white dark:bg-slate-900 border border-gray-200 dark:border-slate-700 rounded-md p-3">
												{#each run.errors as err, i (i)}
													<li class="text-red-400 font-mono whitespace-pre-wrap">{err}</li>
												{/each}
											</ul>
										</div>
									{/if}

									{#if run.logOutput}
										<div>
											<h4 class="text-xs font-semibold uppercase tracking-wide text-gray-500 dark:text-gray-400 mb-1">Log output</h4>
											<pre class="text-xs text-gray-700 dark:text-gray-300 whitespace-pre-wrap bg-white dark:bg-slate-900 border border-gray-200 dark:border-slate-700 rounded-md p-3 font-mono max-h-64 overflow-y-auto">{run.logOutput}</pre>
										</div>
									{/if}

									{#if !run.errorMessage && (!Array.isArray(run.errors) || run.errors.length === 0) && !run.logOutput}
										<p class="text-xs text-gray-500 dark:text-gray-400 italic">No additional log output recorded for this run.</p>
									{/if}
								</div>
							{/if}
						</li>
					{/each}
				</ul>
			{/if}
		</div>

		<!-- Footer / pagination -->
		{#if totalPages > 1}
			<footer class="px-6 py-3 border-t border-gray-200 dark:border-slate-700 flex items-center justify-between bg-white dark:bg-slate-900">
				<span class="text-xs text-gray-500 dark:text-gray-400">
					Page {page} of {totalPages}
				</span>
				<div class="flex items-center gap-2">
					<button
						type="button"
						onclick={prevPage}
						disabled={page <= 1}
						class="px-3 py-1.5 text-sm rounded-md bg-gray-100 dark:bg-slate-800 text-gray-700 dark:text-gray-200 hover:bg-gray-200 dark:hover:bg-slate-700 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
						data-testid="runs-prev-page"
					>
						Previous
					</button>
					<button
						type="button"
						onclick={nextPage}
						disabled={page >= totalPages}
						class="px-3 py-1.5 text-sm rounded-md bg-gray-100 dark:bg-slate-800 text-gray-700 dark:text-gray-200 hover:bg-gray-200 dark:hover:bg-slate-700 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
						data-testid="runs-next-page"
					>
						Next
					</button>
				</div>
			</footer>
		{/if}
	</div>
{/if}
