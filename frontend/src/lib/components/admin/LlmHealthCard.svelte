<script lang="ts">
	/**
	 * LLM health summary card for the admin dashboard right rail.
	 *
	 * Replaces the deleted LlmRouterStatusPanel + LlmStatus pair. Reads
	 * directly from the singleton llmActivityStore (no extra fetching) so
	 * everything you see here is always in sync with the global header
	 * indicator and the /admin/llm/activity theatre.
	 *
	 * State semantics:
	 *   green   = idle (no active, no failures, connected)
	 *   blue    = active load, no failures
	 *   amber   = failures > 20% of activity in last 60s
	 *   red     = disconnected from /llmActivityHub
	 *   gray    = never connected yet (initial / hub missing on this build)
	 */
	import { onMount } from 'svelte';
	import { Activity, AlertTriangle, Loader2, Zap } from '@lucide/svelte';
	import { llmActivity } from '$lib/stores/llmActivityStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { AdminSection } from '$lib/components/admin/shell';

	let everConnected = $state(false);

	onMount(async () => {
		if (!authStore.isAdmin?.()) return;
		// Idempotent: the store dedupes start() calls across mounts.
		await llmActivity.start();
	});

	$effect(() => {
		if (llmActivity.connected) everConnected = true;
	});

	const aggregates = $derived(llmActivity.aggregates);
	const connected = $derived(llmActivity.connected);
	const servers = $derived([...llmActivity.servers.values()]);
	const activeLive = $derived(llmActivity.activeRequestsLive);
	const tpsLive = $derived(llmActivity.totalTpsLive);

	const status = $derived.by<'idle' | 'active' | 'degraded' | 'disconnected' | 'pending'>(() => {
		if (!everConnected) return 'pending';
		if (!connected) return 'disconnected';
		if (
			aggregates.failuresLast60s > 0 &&
			aggregates.failuresLast60s >= Math.max(1, aggregates.requestsLast60s / 5)
		) {
			return 'degraded';
		}
		if (activeLive > 0) return 'active';
		return 'idle';
	});

	const statusLabel = $derived.by(() => {
		switch (status) {
			case 'idle':
				return 'Idle';
			case 'active':
				return 'Active load';
			case 'degraded':
				return 'Failures detected';
			case 'disconnected':
				return 'Disconnected';
			case 'pending':
				return 'Connecting…';
		}
	});

	const statusTone = $derived.by(() => {
		switch (status) {
			case 'idle':
				return 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200';
			case 'active':
				return 'border-sky-400/40 bg-sky-400/10 text-sky-200';
			case 'degraded':
				return 'border-amber-400/40 bg-amber-400/10 text-amber-200';
			case 'disconnected':
				return 'border-rose-400/40 bg-rose-400/10 text-rose-200';
			case 'pending':
				return 'border-cyan-400/30 bg-cyan-400/5 text-cyan-300/70';
		}
	});

	function tpsDisplay(tps: number): string {
		if (tps < 1) return '0';
		if (tps < 10) return tps.toFixed(1);
		return Math.round(tps).toString();
	}

	const circuitOpenCount = $derived(servers.filter((s) => s.circuitOpen).length);
</script>

<AdminSection title="LLM health">
	{#snippet actions()}
		<a
			href="/admin/llm/activity"
			class="text-xs font-medium text-cyan-300 hover:text-cyan-100"
		>
			Theatre →
		</a>
	{/snippet}

	<div class="flex flex-col gap-3">
		<div
			class="inline-flex items-center gap-2 rounded-md border px-2.5 py-1.5 text-xs font-medium {statusTone}"
			aria-label="LLM health status: {statusLabel}"
		>
			{#if status === 'pending'}
				<Loader2 class="h-3.5 w-3.5 animate-spin" aria-hidden="true" />
			{:else if status === 'active'}
				<Zap class="h-3.5 w-3.5" aria-hidden="true" />
			{:else if status === 'degraded' || status === 'disconnected'}
				<AlertTriangle class="h-3.5 w-3.5" aria-hidden="true" />
			{:else}
				<Activity class="h-3.5 w-3.5" aria-hidden="true" />
			{/if}
			{statusLabel}
		</div>

		<dl class="grid grid-cols-2 gap-2">
			<div class="rounded-md border border-cyan-400/15 bg-slate-900/50 p-2">
				<dt class="text-[10px] uppercase tracking-wide text-cyan-300/60">In-flight</dt>
				<dd class="font-mono text-lg font-semibold text-cyan-50">{activeLive}</dd>
			</div>
			<div class="rounded-md border border-cyan-400/15 bg-slate-900/50 p-2">
				<dt class="text-[10px] uppercase tracking-wide text-cyan-300/60">Queue</dt>
				<dd class="font-mono text-lg font-semibold text-cyan-50">{aggregates.queueDepth}</dd>
			</div>
			<div class="rounded-md border border-cyan-400/15 bg-slate-900/50 p-2">
				<dt class="text-[10px] uppercase tracking-wide text-cyan-300/60">Tokens/s</dt>
				<dd class="font-mono text-lg font-semibold text-emerald-200">{tpsDisplay(tpsLive)}</dd>
			</div>
			<div class="rounded-md border border-cyan-400/15 bg-slate-900/50 p-2">
				<dt class="text-[10px] uppercase tracking-wide text-cyan-300/60">Fails / 60s</dt>
				<dd
					class="font-mono text-lg font-semibold"
					class:text-rose-300={aggregates.failuresLast60s > 0}
					class:text-cyan-50={aggregates.failuresLast60s === 0}
				>
					{aggregates.failuresLast60s}
				</dd>
			</div>
		</dl>

		{#if circuitOpenCount > 0}
			<div
				role="alert"
				class="flex items-center gap-2 rounded-md border border-rose-500/40 bg-rose-500/10 px-2.5 py-1.5 text-xs text-rose-200"
			>
				<AlertTriangle class="h-3.5 w-3.5" aria-hidden="true" />
				{circuitOpenCount} circuit breaker{circuitOpenCount === 1 ? '' : 's'} open
			</div>
		{/if}

		{#if servers.length > 0}
			<ul class="flex flex-col gap-1.5 text-xs">
				{#each servers as server (server.serverId)}
					<li class="flex items-center justify-between gap-2 rounded-md border border-cyan-400/10 bg-slate-900/40 px-2 py-1.5">
						<span class="min-w-0 truncate text-cyan-100" title={server.loadedModels ?? ''}>
							<span
								class="mr-1.5 inline-block h-1.5 w-1.5 rounded-full {server.circuitOpen
									? 'bg-rose-400'
									: server.activeCount > 0
										? 'bg-sky-400'
										: 'bg-emerald-400'}"
								aria-hidden="true"
							></span>
							{server.name}
						</span>
						<span class="font-mono text-[11px] text-cyan-300/70">
							{server.activeCount}/{server.queueDepth + server.activeCount}
						</span>
					</li>
				{/each}
			</ul>
		{/if}
	</div>
</AdminSection>
