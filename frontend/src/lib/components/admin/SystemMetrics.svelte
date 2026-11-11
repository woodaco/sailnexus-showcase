<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';
	import type {
		SystemMetricsSnapshot,
		ContainerMetric,
		ContainerCategory,
		FailedJobSummary
	} from '$lib/types/analytics';
	import ContainerLogsDrawer from './ContainerLogsDrawer.svelte';
	import { showConfirm } from '$lib/stores/confirmDialog.svelte';

	let snapshot = $state<SystemMetricsSnapshot | null>(null);
	let loading = $state(true);
	let logsTarget = $state<string | null>(null);
	let actionInFlight = $state<string | null>(null);
	let actionError = $state<string | null>(null);

	// Cumulative byte counters → live rate. Keyed by container name.
	// We only update when the snapshot's collectedAt advances so a
	// repeated cached response (backend caches snapshots for ~30s) doesn't
	// collapse the rate to zero.
	interface NetSample {
		rx: number;
		tx: number;
		atMs: number;
	}
	let prevNetByName = $state<Record<string, NetSample>>({});
	let netRates = $state<Record<string, { rxPerSec: number; txPerSec: number }>>({});
	let lastSeenCollectedAt = '';

	onMount(() => {
		loadMetrics();
		const unsubscribe = onPoll('fast', loadMetrics);
		return unsubscribe;
	});

	async function loadMetrics() {
		try {
			const response = await apiService.get<SystemMetricsSnapshot>(
				'/api/admin/analytics/system/metrics'
			);
			if (response.success && response.data) {
				const next = response.data;
				if (next.collectedAt && next.collectedAt !== lastSeenCollectedAt) {
					updateNetRates(next);
					lastSeenCollectedAt = next.collectedAt;
				}
				snapshot = next;
			}
		} catch (error) {
			logger.error('Error loading system metrics:', error);
		} finally {
			loading = false;
		}
	}

	function updateNetRates(next: SystemMetricsSnapshot) {
		const items = next.containers?.items ?? [];
		const nowMs = next.collectedAt ? new Date(next.collectedAt).getTime() : Date.now();
		const nextPrev: Record<string, NetSample> = {};
		const nextRates: Record<string, { rxPerSec: number; txPerSec: number }> = {};
		for (const c of items) {
			const sample: NetSample = {
				rx: c.networkRxBytes,
				tx: c.networkTxBytes,
				atMs: nowMs
			};
			const prev = prevNetByName[c.name];
			if (prev && nowMs > prev.atMs) {
				const dt = (nowMs - prev.atMs) / 1000;
				nextRates[c.name] = {
					rxPerSec: Math.max(0, (sample.rx - prev.rx) / dt),
					txPerSec: Math.max(0, (sample.tx - prev.tx) / dt)
				};
			}
			nextPrev[c.name] = sample;
		}
		prevNetByName = nextPrev;
		netRates = nextRates;
	}

	function formatBytes(n: number | undefined | null): string {
		if (n === undefined || n === null || n <= 0) return '0 B';
		const units = ['B', 'KB', 'MB', 'GB', 'TB'];
		let i = 0;
		let v = n;
		while (v >= 1024 && i < units.length - 1) {
			v /= 1024;
			i++;
		}
		return `${v.toFixed(v >= 100 ? 0 : 1)} ${units[i]}`;
	}

	function formatRate(n: number | undefined): string {
		if (n === undefined || n <= 0) return '0 B/s';
		return `${formatBytes(n)}/s`;
	}

	function formatUptime(seconds: number | undefined): string {
		if (!seconds || seconds <= 0) return '0s';
		const d = Math.floor(seconds / 86400);
		const h = Math.floor((seconds % 86400) / 3600);
		const m = Math.floor((seconds % 3600) / 60);
		if (d > 0) return `${d}d ${h}h ${m}m`;
		if (h > 0) return `${h}h ${m}m`;
		return `${m}m ${Math.floor(seconds % 60)}s`;
	}

	function usageColor(pct: number): string {
		if (pct >= 90) return 'bg-gradient-to-r from-red-400 to-orange-500';
		if (pct >= 70) return 'bg-gradient-to-r from-yellow-400 to-orange-400';
		return 'bg-gradient-to-r from-emerald-400 to-cyan-500';
	}

	function usageTextColor(pct: number): string {
		if (pct >= 90) return 'text-red-300';
		if (pct >= 70) return 'text-yellow-300';
		return 'text-emerald-300';
	}

	function stateBadgeClass(state: string): string {
		const s = state.toLowerCase();
		if (s === 'running') return 'bg-emerald-500/20 text-emerald-300 border-emerald-400/30';
		if (s === 'exited' || s === 'dead') return 'bg-red-500/20 text-red-300 border-red-400/30';
		if (s === 'paused' || s === 'restarting')
			return 'bg-yellow-500/20 text-yellow-300 border-yellow-400/30';
		return 'bg-slate-500/20 text-slate-300 border-slate-400/30';
	}

	const CATEGORY_ORDER: ContainerCategory[] = [
		'Application',
		'Infrastructure',
		'ManagedLlm',
		'Other'
	];
	const CATEGORY_LABEL: Record<ContainerCategory, string> = {
		Application: 'Application',
		Infrastructure: 'Infrastructure',
		ManagedLlm: 'Managed LLMs',
		Other: 'Other'
	};

	let containers = $derived<ContainerMetric[]>(snapshot?.containers?.items ?? []);
	let containersAvailable = $derived(snapshot?.containers?.available ?? false);
	let containersScope = $derived(snapshot?.containers?.scope ?? null);
	let actionsEnabled = $derived(snapshot?.containers?.actionsEnabled ?? false);
	let groupedContainers = $derived.by(() => {
		const groups = new Map<ContainerCategory, ContainerMetric[]>();
		for (const c of containers) {
			const list = groups.get(c.category);
			if (list) list.push(c);
			else groups.set(c.category, [c]);
		}
		return CATEGORY_ORDER.filter((cat) => groups.has(cat)).map((cat) => ({
			category: cat,
			label: CATEGORY_LABEL[cat],
			items: groups.get(cat)!
		}));
	});
	let hangfire = $derived(snapshot?.hangfire ?? null);
	let redis = $derived(snapshot?.redis ?? null);
	let sql = $derived(snapshot?.sql ?? null);
	let proc = $derived(snapshot?.process ?? null);
	let recentFailures = $derived<FailedJobSummary[]>(hangfire?.recentFailures ?? []);

	async function runAction(name: string, verb: 'start' | 'stop' | 'restart') {
		if (verb === 'stop' || verb === 'restart') {
			const action = verb === 'stop' ? 'Stop' : 'Restart';
			const confirmed = await showConfirm({
				title: `${action} container?`,
				message: `${action} container "${name}"?`,
				confirmLabel: action,
				variant: 'destructive'
			});
			if (!confirmed) return;
		}
		actionInFlight = `${verb}:${name}`;
		actionError = null;
		try {
			const response = await apiService.post(
				`/api/admin/system/containers/${encodeURIComponent(name)}/${verb}`
			);
			if (!response.success) {
				actionError = response.message ?? `${verb} failed`;
			}
			// Force-bust the GET dedupe cache and refetch immediately so the
			// admin sees the new state without waiting for the next poll.
			apiService.invalidateCachedGets((endpoint) =>
				endpoint.includes('/api/admin/analytics/system/metrics')
			);
			await loadMetrics();
		} catch (err) {
			actionError = String(err);
		} finally {
			actionInFlight = null;
		}
	}
</script>

<div class="cyber-card p-6 data-stream relative overflow-hidden space-y-6">
	<div class="absolute inset-0 bg-gradient-to-br from-cyan-500/5 via-transparent to-blue-500/5"></div>

	<div class="relative flex items-center justify-between">
		<h3 class="holographic-text text-lg font-semibold">System Resources</h3>
		{#if snapshot?.collectedAt}
			<span class="text-xs text-cyan-300/60">
				{new Date(snapshot.collectedAt).toLocaleTimeString()}
			</span>
		{/if}
	</div>

	{#if loading && !snapshot}
		<div class="relative text-sm text-cyan-300/70">Loading system metrics…</div>
	{:else}
		<!-- Process summary -->
		{#if proc}
			<div class="relative grid grid-cols-2 md:grid-cols-4 gap-3 text-sm">
				<div>
					<div class="text-cyan-300/70">Backend CPU</div>
					<div class="font-medium {usageTextColor(proc.processCpuPercent)}">
						{proc.processCpuPercent.toFixed(1)}%
					</div>
				</div>
				<div>
					<div class="text-cyan-300/70">Backend RSS</div>
					<div class="font-medium text-cyan-100">{formatBytes(proc.processMemoryBytes)}</div>
				</div>
				<div>
					<div class="text-cyan-300/70">GC Heap</div>
					<div class="font-medium text-cyan-100">{formatBytes(proc.gcHeapBytes)}</div>
				</div>
				<div>
					<div class="text-cyan-300/70">Threads</div>
					<div class="font-medium text-cyan-100">{proc.threadCount}</div>
				</div>
				<div class="col-span-2 md:col-span-4">
					<div class="text-cyan-300/70">Backend Uptime</div>
					<div class="font-medium text-emerald-300">{formatUptime(proc.uptimeSeconds)}</div>
				</div>
			</div>
		{/if}

		<!-- Containers -->
		<div class="relative pt-4 border-t border-cyan-400/20">
			<div class="flex items-center justify-between mb-3 gap-2">
				<div class="flex items-center gap-2 min-w-0">
					<h4 class="text-sm font-semibold text-cyan-200">Containers</h4>
					{#if containersScope}
						<span
							class="text-[10px] font-mono px-2 py-0.5 rounded border border-cyan-400/30 text-cyan-300/80"
							title="Scoped via ManagedLlm:ComposeProjectLabel — only containers in this compose project are shown"
						>
							{containersScope}
						</span>
					{/if}
					{#if containersAvailable && !actionsEnabled}
						<span
							class="text-[10px] px-2 py-0.5 rounded border border-yellow-400/40 text-yellow-300/90"
							title="ManagedLlm:AllowContainerActions=false — Start/Stop/Restart disabled by config"
						>
							read-only
						</span>
					{/if}
				</div>
				{#if !containersAvailable}
					<span class="text-xs text-slate-400">Docker unavailable</span>
				{/if}
			</div>

			{#if actionError}
				<div class="mb-3 text-xs text-red-300 bg-red-500/10 border border-red-400/30 rounded p-2">
					{actionError}
				</div>
			{/if}

			{#if containersAvailable && groupedContainers.length > 0}
				<div class="space-y-4">
					{#each groupedContainers as group (group.category)}
						<section>
							<div class="text-[11px] uppercase tracking-wide text-cyan-300/60 mb-2">
								{group.label}
							</div>
							<div class="grid grid-cols-1 md:grid-cols-2 gap-3">
								{#each group.items as c (c.name)}
									{@const rate = netRates[c.name]}
									{@const isRunning = c.state.toLowerCase() === 'running'}
									{@const busy = actionInFlight !== null && actionInFlight.endsWith(`:${c.name}`)}
									<div class="rounded border border-cyan-400/20 bg-slate-800/40 p-3">
										<div class="flex items-center justify-between mb-2 gap-2">
											<span class="font-mono text-xs text-cyan-100 truncate" title={c.name}>
												{c.name}
											</span>
											<span class="text-[10px] px-2 py-0.5 rounded border {stateBadgeClass(c.state)}">
												{c.state}
											</span>
										</div>

										{#if isRunning}
											<div class="space-y-1 text-xs">
												<div class="flex justify-between">
													<span class="text-cyan-300/70">CPU</span>
													<span class={usageTextColor(c.cpuPercent)}>{c.cpuPercent.toFixed(1)}%</span>
												</div>
												<div class="w-full bg-slate-700/50 rounded-full h-1.5">
													<div
														class="h-1.5 rounded-full {usageColor(c.cpuPercent)}"
														style="width: {Math.min(100, c.cpuPercent)}%"
													></div>
												</div>

												<div class="flex justify-between">
													<span class="text-cyan-300/70">Memory</span>
													{#if c.memoryLimitBytes && c.memoryLimitBytes > 0}
														<span class={usageTextColor(c.memoryPercent)}>
															{formatBytes(c.memoryBytes)} / {formatBytes(c.memoryLimitBytes)}
															({c.memoryPercent.toFixed(1)}%)
														</span>
													{:else}
														<span class="text-cyan-100" title="No explicit cgroup memory limit">
															{formatBytes(c.memoryBytes)}
														</span>
													{/if}
												</div>
												{#if c.memoryLimitBytes && c.memoryLimitBytes > 0}
													<div class="w-full bg-slate-700/50 rounded-full h-1.5">
														<div
															class="h-1.5 rounded-full {usageColor(c.memoryPercent)}"
															style="width: {Math.min(100, c.memoryPercent)}%"
														></div>
													</div>
												{/if}

												<div class="flex justify-between text-cyan-300/70">
													<span title="Network receive (live rate · cumulative)">
														↓ {formatRate(rate?.rxPerSec)}
														<span class="text-cyan-300/40">· {formatBytes(c.networkRxBytes)}</span>
													</span>
													<span title="Network transmit (live rate · cumulative)">
														↑ {formatRate(rate?.txPerSec)}
														<span class="text-cyan-300/40">· {formatBytes(c.networkTxBytes)}</span>
													</span>
												</div>
											</div>
										{:else}
											<div class="text-xs text-slate-400">not running</div>
										{/if}

										<!-- Controls -->
										<div class="mt-3 flex items-center gap-1.5 flex-wrap">
											{#if actionsEnabled}
												{#if !isRunning}
													<button
														type="button"
														disabled={busy}
														onclick={() => runAction(c.name, 'start')}
														class="text-[10px] px-2 py-1 rounded border border-emerald-400/40 text-emerald-200 hover:bg-emerald-400/10 disabled:opacity-50"
														title="Start container"
													>
														▶ Start
													</button>
												{:else if !c.isSelf}
													<button
														type="button"
														disabled={busy}
														onclick={() => runAction(c.name, 'restart')}
														class="text-[10px] px-2 py-1 rounded border border-cyan-400/40 text-cyan-200 hover:bg-cyan-400/10 disabled:opacity-50"
														title="Restart container"
													>
														↻ Restart
													</button>
													<button
														type="button"
														disabled={busy}
														onclick={() => runAction(c.name, 'stop')}
														class="text-[10px] px-2 py-1 rounded border border-red-400/40 text-red-200 hover:bg-red-400/10 disabled:opacity-50"
														title="Stop container"
													>
														◼ Stop
													</button>
												{:else}
													<span
														class="text-[10px] text-cyan-300/50"
														title="This is the backend's own container"
													>
														self
													</span>
												{/if}
											{/if}
											<button
												type="button"
												onclick={() => (logsTarget = c.name)}
												class="text-[10px] px-2 py-1 rounded border border-cyan-400/30 text-cyan-200 hover:bg-cyan-400/10 ml-auto"
												title="Stream container logs"
											>
												Logs
											</button>
										</div>
									</div>
								{/each}
							</div>
						</section>
					{/each}
				</div>
			{:else if containersAvailable}
				<div class="text-sm text-slate-400">No SailNexus containers reported.</div>
			{/if}
		</div>

		<!-- Hangfire + Redis + SQL -->
		<div class="relative pt-4 border-t border-cyan-400/20 grid grid-cols-1 md:grid-cols-3 gap-4">
			<div class="rounded border border-cyan-400/20 bg-slate-800/40 p-3">
				<h4 class="text-sm font-semibold text-cyan-200 mb-2">Hangfire</h4>
				{#if hangfire}
					<div class="grid grid-cols-2 gap-1 text-xs">
						<div class="text-cyan-300/70">Enqueued</div>
						<div class="text-right text-cyan-100">{hangfire.enqueued}</div>
						<div class="text-cyan-300/70">Scheduled</div>
						<div class="text-right text-cyan-100">{hangfire.scheduled}</div>
						<div class="text-cyan-300/70">Processing</div>
						<div class="text-right text-cyan-100">{hangfire.processing}</div>
						<div class="text-cyan-300/70">Succeeded</div>
						<div class="text-right text-emerald-300">{hangfire.succeeded}</div>
						<div class="text-cyan-300/70">Failed</div>
						<div class="text-right {hangfire.failed > 0 ? 'text-red-300' : 'text-emerald-300'}">
							{hangfire.failed}
						</div>
					</div>
					{#if recentFailures.length > 0}
						<div class="mt-3 pt-2 border-t border-cyan-400/10 space-y-1">
							<div class="text-[11px] text-cyan-300/70 uppercase tracking-wide">
								Recent failures
							</div>
							{#each recentFailures as f (f.jobId)}
								<div
									class="text-[11px] font-mono text-red-300/90 truncate"
									title="{f.exceptionType}: {f.exceptionMessage}"
								>
									{f.method}
								</div>
							{/each}
						</div>
					{/if}
				{:else}
					<div class="text-xs text-slate-400">unavailable</div>
				{/if}
			</div>

			<div class="rounded border border-cyan-400/20 bg-slate-800/40 p-3">
				<h4 class="text-sm font-semibold text-cyan-200 mb-2">Redis</h4>
				{#if redis}
					<div class="grid grid-cols-2 gap-1 text-xs">
						<div class="text-cyan-300/70">Memory</div>
						<div class="text-right text-cyan-100">{formatBytes(redis.usedMemoryBytes)}</div>
						<div class="text-cyan-300/70">Clients</div>
						<div class="text-right text-cyan-100">{redis.connectedClients}</div>
						<div class="text-cyan-300/70">Uptime</div>
						<div class="text-right text-emerald-300">{formatUptime(redis.uptimeSeconds)}</div>
					</div>
				{:else}
					<div class="text-xs text-slate-400">unavailable</div>
				{/if}
			</div>

			<div class="rounded border border-cyan-400/20 bg-slate-800/40 p-3">
				<h4 class="text-sm font-semibold text-cyan-200 mb-2">SQL Server</h4>
				{#if sql}
					<div class="grid grid-cols-2 gap-1 text-xs">
						<div class="text-cyan-300/70">Connections</div>
						<div class="text-right text-cyan-100">{sql.connectionCount}</div>
						<div class="text-cyan-300/70">Sessions</div>
						<div class="text-right text-cyan-100">{sql.sessionCount}</div>
						<div class="text-cyan-300/70">Tx/sec</div>
						<div class="text-right text-cyan-100">{sql.transactionsPerSecond}</div>
						<div class="text-cyan-300/70">Logical reads</div>
						<div class="text-right text-cyan-100">
							{sql.totalLogicalReads.toLocaleString()}
						</div>
					</div>
				{:else}
					<div class="text-xs text-slate-400">unavailable</div>
				{/if}
			</div>
		</div>
	{/if}
</div>

<ContainerLogsDrawer containerName={logsTarget} onClose={() => (logsTarget = null)} />
