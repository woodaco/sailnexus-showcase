<script lang="ts">
	/**
	 * Toggleable diagnostic overlay for /admin/llm/activity.
	 *
	 * Surfaces the full LLM activity pipeline state in one place:
	 *
	 *   - Snapshot fetch status (bytes/age/server count from the REST endpoint)
	 *   - Hub: state, transport, connection id, last activity timestamp
	 *   - Store cardinalities: servers, inflight, recent, topology, lastEventAt
	 *   - Per-event-kind counters since mount
	 *   - Backend diagnostics (stream length, pending, DLQ, consumer probe, hub subs)
	 *   - Last 5 client-side errors (signalR + apply)
	 *   - Inject lifecycle button — fires queued/started/completed against an
	 *     existing server id so the whole pipeline can be verified live
	 *
	 * Closed by default. Toggle via the "diagnostics" button on the dashboard
	 * header. Backend diagnostics auto-poll every 5s while the overlay is open.
	 */
	import { untrack } from 'svelte';
	import { SvelteMap } from 'svelte/reactivity';
	import { llmActivity } from '$lib/stores/llmActivityStore.svelte';
	import {
		llmActivityDiagnosticsService,
		type LlmActivityDiagnostics
	} from '$lib/services/llmActivityDiagnosticsService';

	let { open = $bindable(false) }: { open?: boolean } = $props();

	let backend = $state<LlmActivityDiagnostics | null>(null);
	let lastFetchMs = $state<number>(0);
	let fetching = $state(false);
	let fetchError = $state<string | null>(null);
	let synthBusy = $state(false);
	let synthResult = $state<string | null>(null);

	// SvelteMap so .set() mutations flow through reactivity into the markup.
	const kindCounts = new SvelteMap<string, number>();
	let totalEventsSeen = $state(0);
	let lastApplyError = $state<string | null>(null);
	// Tracked outside reactivity so the effect doesn't loop on its own writes.
	let lastSeenEventId: string | null = null;

	// Subscribe to store's recent ring to maintain per-kind tally. The reads
	// inside `untrack` don't subscribe — only `llmActivity.recent` outside
	// triggers a re-run, so the increment loop terminates after one tick.
	$effect(() => {
		const r = llmActivity.recent;
		if (r.length === 0) return;
		untrack(() => {
			// Walk forward from the last-seen marker so we never miss an event
			// when multiple arrive in one tick.
			let startIdx = 0;
			if (lastSeenEventId !== null) {
				const idx = r.findIndex((e) => e.eventId === lastSeenEventId);
				startIdx = idx >= 0 ? idx + 1 : 0;
			}
			for (let i = startIdx; i < r.length; i++) {
				const e = r[i];
				if (!e) continue;
				const prev = kindCounts.get(e.kind) ?? 0;
				kindCounts.set(e.kind, prev + 1);
				totalEventsSeen += 1;
				lastSeenEventId = e.eventId;
			}
		});
	});

	async function refreshBackend() {
		if (fetching) return;
		fetching = true;
		fetchError = null;
		try {
			const resp = await llmActivityDiagnosticsService.get();
			if (resp.success && resp.data) {
				backend = resp.data;
				lastFetchMs = Date.now();
			} else {
				fetchError = resp.error ?? `HTTP ${resp.statusCode ?? '???'}`;
			}
		} catch (err) {
			fetchError = err instanceof Error ? err.message : 'fetch failed';
		} finally {
			fetching = false;
		}
	}

	async function injectLifecycle() {
		if (synthBusy) return;
		synthBusy = true;
		synthResult = null;
		try {
			// Pick the first known server id from the store; fall back to 1.
			const ids = Array.from(llmActivity.servers.keys()).sort((a, b) => a - b);
			const serverId = ids[0] ?? 1;
			const result = await llmActivityDiagnosticsService.synthLifecycle(serverId);
			synthResult = result.ok
				? `Injected lifecycle for ${result.requestId} on server ${serverId}`
				: `Injection failed for ${result.requestId}`;
		} finally {
			synthBusy = false;
			await refreshBackend();
			setTimeout(() => (synthResult = null), 5000);
		}
	}

	// Poll backend diagnostics while open. The initial fetch is untracked so
	// the effect depends on `open` only — refreshBackend() reads and writes
	// `fetching`/`fetchError`, and tracking those made this effect re-run on
	// every fetch completion, each run leaking another 5s interval (the
	// previous handle was never cleared). Within a minute the page had
	// hundreds of overlapping pollers and its main thread stalled in 5s
	// bursts. The cleanup return tears the interval down on close/unmount.
	$effect(() => {
		if (!open) return;
		untrack(() => void refreshBackend());
		const handle = setInterval(refreshBackend, 5000);
		return () => clearInterval(handle);
	});

	function fmtAge(iso: string | null | undefined): string {
		if (!iso) return '—';
		const ms = Date.now() - new Date(iso).getTime();
		if (ms < 1000) return 'now';
		if (ms < 60_000) return `${Math.round(ms / 1000)}s ago`;
		if (ms < 3_600_000) return `${Math.round(ms / 60_000)}m ago`;
		return `${Math.round(ms / 3_600_000)}h ago`;
	}

	function fmtMs(ms: number | null | undefined): string {
		if (ms == null) return '—';
		if (ms < 1000) return `${ms}ms`;
		if (ms < 60_000) return `${(ms / 1000).toFixed(1)}s`;
		return `${(ms / 60_000).toFixed(1)}m`;
	}
</script>

{#if open}
	<div
		class="absolute right-2 top-2 z-50 max-h-[calc(100vh-6rem)] w-[480px] overflow-auto rounded-lg border border-white/10 bg-slate-950/95 p-3 text-xs shadow-2xl backdrop-blur"
		aria-label="LLM activity diagnostic overlay"
	>
		<div class="mb-2 flex items-center justify-between">
			<h2 class="text-sm font-semibold text-slate-100">Diagnostics</h2>
			<button
				class="text-slate-400 hover:text-slate-200"
				aria-label="Close diagnostics"
				onclick={() => (open = false)}>×</button
			>
		</div>

		<!-- Store snapshot -->
		<section class="mb-3 rounded border border-white/5 bg-slate-900/40 p-2">
			<div class="mb-1 text-[10px] uppercase tracking-wider text-slate-500">Client store</div>
			<div class="grid grid-cols-2 gap-x-3 gap-y-1 font-mono">
				<span class="text-slate-500">connected</span>
				<span class={llmActivity.connected ? 'text-emerald-300' : 'text-rose-300'}>
					{llmActivity.connected ? 'true' : 'false'}
				</span>
				<span class="text-slate-500">authFailed</span>
				<span class={llmActivity.authFailed ? 'text-rose-300' : 'text-slate-200'}>
					{llmActivity.authFailed ? 'true' : 'false'}
				</span>
				<span class="text-slate-500">lastError</span>
				<span class="truncate text-amber-300" title={llmActivity.lastError ?? ''}>
					{llmActivity.lastError ?? '—'}
				</span>
				<span class="text-slate-500">servers</span>
				<span class="text-slate-200">{llmActivity.servers.size}</span>
				<span class="text-slate-500">inflight</span>
				<span class="text-slate-200">{llmActivity.inflight.size}</span>
				<span class="text-slate-500">recent</span>
				<span class="text-slate-200">{llmActivity.recent.length}</span>
				<span class="text-slate-500">topology</span>
				<span class="text-slate-200">{llmActivity.topology.length}</span>
				<span class="text-slate-500">lastEventAt</span>
				<span class="text-slate-200">
					{llmActivity.lastEventAt > 0
						? `${Math.round((Date.now() - llmActivity.lastEventAt) / 1000)}s ago`
						: '—'}
				</span>
				<span class="text-slate-500">events seen</span>
				<span class="text-slate-200">{totalEventsSeen}</span>
			</div>
		</section>

		<!-- Per-kind tally -->
		{#if kindCounts.size > 0}
			<section class="mb-3 rounded border border-white/5 bg-slate-900/40 p-2">
				<div class="mb-1 text-[10px] uppercase tracking-wider text-slate-500">Per-kind tally</div>
				<div class="grid grid-cols-2 gap-x-3 gap-y-0.5 font-mono text-[11px]">
					{#each Array.from(kindCounts.entries()).sort((a, b) => b[1] - a[1]) as [kind, count] (kind)}
						<span class="truncate text-violet-300">{kind}</span>
						<span class="text-right text-slate-200">{count}</span>
					{/each}
				</div>
			</section>
		{/if}

		<!-- Backend pipeline -->
		<section class="mb-3 rounded border border-white/5 bg-slate-900/40 p-2">
			<div class="mb-1 flex items-center justify-between">
				<div class="text-[10px] uppercase tracking-wider text-slate-500">Backend pipeline</div>
				<div class="text-[10px] text-slate-500">
					{lastFetchMs > 0 ? `${Math.round((Date.now() - lastFetchMs) / 1000)}s ago` : '—'}
					{#if fetching}
						<span class="text-slate-400"> · refreshing</span>
					{/if}
				</div>
			</div>
			{#if fetchError}
				<div class="mb-1 rounded border border-rose-500/30 bg-rose-500/10 px-2 py-1 text-rose-200">
					{fetchError}
				</div>
			{/if}
			{#if backend}
				<div class="grid grid-cols-2 gap-x-3 gap-y-1 font-mono">
					<span class="text-slate-500">stream length</span>
					<span class="text-slate-200">{backend.stream.length}</span>
					<span class="text-slate-500">pending</span>
					<span class={backend.stream.pendingTotal > 0 ? 'text-amber-300' : 'text-slate-200'}>
						{backend.stream.pendingTotal}
					</span>
					<span class="text-slate-500">oldest pending</span>
					<span class="text-slate-200">{fmtMs(backend.stream.oldestPendingMs)}</span>
					<span class="text-slate-500">dlq length</span>
					<span class={backend.stream.dlqLength > 0 ? 'text-rose-300' : 'text-slate-200'}>
						{backend.stream.dlqLength}
					</span>
					<span class="text-slate-500">main loop</span>
					<span class={backend.consumer.mainLoopRunning ? 'text-emerald-300' : 'text-rose-300'}>
						{backend.consumer.mainLoopRunning ? 'running' : 'stopped'}
					</span>
					<span class="text-slate-500">consumer</span>
					<span class="truncate text-slate-200" title={backend.consumer.consumerName}>
						{backend.consumer.consumerName}
					</span>
					<span class="text-slate-500">last seed</span>
					<span class="text-slate-200">
						{fmtAge(backend.consumer.lastTopologySeedAtUtc)} ({backend.consumer.lastTopologyServerCount})
					</span>
					<span class="text-slate-500">rollup pending</span>
					<span class="text-slate-200">{backend.consumer.rollupPendingCount}</span>
					<span class="text-slate-500">hub: all/srv/caller</span>
					<span class="text-slate-200">
						{backend.hub.allSubscribers}/{backend.hub.serverSubscribers}/{backend.hub
							.callerSubscribers}
					</span>
					<span class="text-slate-500">state: srv/inflight</span>
					<span class="text-slate-200">{backend.state.serverSlotCount}/{backend.state.inflightCount}</span>
					<span class="text-slate-500">recent ring</span>
					<span class="text-slate-200">{backend.state.recentRingCount}</span>
					<span class="text-slate-500">idemp window</span>
					<span class="text-slate-200">{backend.state.idempotencyWindowCount}</span>
					<span class="text-slate-500">completion log</span>
					<span class="text-slate-200">{backend.state.completionLogCount}</span>
				</div>
				{#if backend.consumer.lastHousekeepingError}
					<div class="mt-1 truncate rounded border border-amber-500/30 bg-amber-500/10 px-2 py-1 text-amber-200" title={backend.consumer.lastHousekeepingError}>
						housekeeping: {backend.consumer.lastHousekeepingError}
					</div>
				{/if}
			{:else if !fetchError}
				<div class="text-slate-500">Loading…</div>
			{/if}
		</section>

		<!-- Actions -->
		<section class="mb-3 flex flex-wrap gap-2">
			<button
				class="rounded border border-white/10 px-3 py-1 text-slate-200 hover:bg-white/5 disabled:opacity-40"
				disabled={fetching}
				onclick={refreshBackend}
			>
				Refresh backend
			</button>
			<button
				class="rounded border border-emerald-500/30 px-3 py-1 text-emerald-300 hover:bg-emerald-500/10 disabled:opacity-40"
				disabled={synthBusy}
				onclick={injectLifecycle}
			>
				{synthBusy ? 'Injecting…' : 'Inject lifecycle'}
			</button>
			<a
				href="/admin/llm/activity/dlq"
				class="rounded border border-rose-500/30 px-3 py-1 text-rose-300 hover:bg-rose-500/10"
			>
				DLQ admin →
			</a>
		</section>

		{#if synthResult}
			<div role="status" class="rounded border border-emerald-500/30 bg-emerald-500/10 px-2 py-1 text-emerald-200">
				{synthResult}
			</div>
		{/if}

		{#if lastApplyError}
			<div role="alert" class="mt-2 rounded border border-rose-500/30 bg-rose-500/10 px-2 py-1 text-rose-200">
				{lastApplyError}
			</div>
		{/if}
	</div>
{/if}
