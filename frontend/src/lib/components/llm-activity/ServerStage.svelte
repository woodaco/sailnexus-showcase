<script lang="ts">
	/**
	 * Per-server card. Live model name, health badge, gauges, and one
	 * card per in-flight request with token cascade + cancel action.
	 */
	import { llmActivity, type InflightRequest, type ServerActivity } from '$lib/stores/llmActivityStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';

	let { serverId }: { serverId: number } = $props();

	const server = $derived<ServerActivity | undefined>(llmActivity.servers.get(serverId));

	let confirmingCancelId = $state<string | null>(null);

	function healthColor(h: string): string {
		const v = (h || '').toLowerCase();
		if (v.includes('healthy') || v.includes('online')) return 'bg-emerald-400/80';
		if (v.includes('degrade')) return 'bg-amber-400/80';
		if (v.includes('offline') || v.includes('unhealthy')) return 'bg-rose-400/80';
		return 'bg-slate-400/60';
	}

	function pctBar(pct: number | null | undefined): string {
		if (pct == null) return '0%';
		return `${Math.max(0, Math.min(100, pct))}%`;
	}

	function tpsLabel(r: InflightRequest): string {
		if (r.lastTpsInst <= 0) return '—';
		if (r.lastTpsInst < 10) return r.lastTpsInst.toFixed(1);
		return Math.round(r.lastTpsInst).toString();
	}

	function elapsedSeconds(r: InflightRequest): string {
		const startIso = r.startedAtUtc ?? r.queuedAtUtc;
		if (!startIso) return '—';
		const startMs = Date.parse(startIso);
		if (!Number.isFinite(startMs)) return '—';
		const s = Math.max(0, (Date.now() - startMs) / 1000);
		if (s < 1) return '<1s';
		if (s < 60) return `${s.toFixed(0)}s`;
		const mins = Math.floor(s / 60);
		const rem = Math.floor(s % 60);
		return `${mins}m${rem.toString().padStart(2, '0')}s`;
	}

	function shortId(id: string): string {
		if (!id) return '';
		return id.length > 12 ? `${id.slice(0, 8)}…` : id;
	}

	function tickAt(_now: number, _r: InflightRequest): number {
		// Force re-evaluation of elapsedSeconds by reading the tick.
		return _now;
	}

	let tick = $state(Date.now());
	$effect(() => {
		const id = setInterval(() => (tick = Date.now()), 1000);
		return () => clearInterval(id);
	});

	async function attemptCancel(requestId: string) {
		if (confirmingCancelId !== requestId) {
			confirmingCancelId = requestId;
			// Auto-clear after 4s so the confirmation doesn't linger.
			setTimeout(() => {
				if (confirmingCancelId === requestId) confirmingCancelId = null;
			}, 4000);
			return;
		}
		confirmingCancelId = null;
		const result = await llmActivity.cancelRequest(requestId);
		if (result.ok) {
			notifications.add({
				type: 'info',
				title: 'Cancel requested',
				message: 'The LLM worker will stop the request at its next checkpoint.',
				duration: 4000
			});
		} else {
			notifications.add({
				type: 'error',
				title: 'Cancel failed',
				message: result.error ?? 'Could not deliver the cancel signal.',
				duration: 6000
			});
		}
	}

	function callerLine(r: InflightRequest): string {
		if (r.caller && r.op && r.caller !== r.op) return `${r.caller} · ${r.op}`;
		return r.caller ?? r.op ?? 'unknown';
	}

	function totalTokens(r: InflightRequest): number {
		return r.outputTokens + r.thinkingTokens;
	}

	function thinkingFraction(r: InflightRequest): number {
		const t = totalTokens(r);
		if (t <= 0) return 0;
		return Math.min(100, Math.max(0, (r.thinkingTokens / t) * 100));
	}
</script>

{#if server}
	<article
		class="relative flex flex-col gap-3 rounded-xl border border-white/5 bg-slate-900/60 p-4 shadow-lg backdrop-blur"
		class:ring-2={server.circuitOpen}
		class:ring-rose-500={server.circuitOpen}
		aria-labelledby={`server-stage-${server.serverId}`}
	>
		<header class="flex items-start justify-between gap-3">
			<div>
				<div class="flex items-center gap-2">
					<span
						class={`inline-block h-2 w-2 rounded-full ${healthColor(server.health)}`}
						aria-hidden="true"
					></span>
					<h3
						id={`server-stage-${server.serverId}`}
						class="text-sm font-semibold text-slate-100"
					>
						{server.name}
					</h3>
				</div>
				<p class="mt-0.5 truncate text-[11px] text-slate-400" title={server.loadedModels ?? ''}>
					{server.loadedModels ?? 'no model loaded'}
				</p>
			</div>
			<div class="text-right text-[10px] uppercase tracking-wide text-slate-500">
				<div>queue {server.queueDepth}</div>
				<div>active {server.activeCount}</div>
			</div>
		</header>

		<div class="grid grid-cols-3 gap-2 text-[10px] text-slate-400" aria-label="Server resource gauges">
			{#each [{ label: 'CPU', val: server.cpuPct, color: 'bg-sky-400/70' }, { label: 'MEM', val: server.memPct, color: 'bg-violet-400/70' }, { label: 'GPU', val: server.gpuPct, color: 'bg-emerald-400/70' }] as g}
				<div>
					<div class="mb-1 flex items-center justify-between">
						<span>{g.label}</span>
						<span class="font-mono text-slate-300">
							{g.val != null ? `${Math.round(g.val)}%` : '—'}
						</span>
					</div>
					<div
						class="h-1.5 overflow-hidden rounded-full bg-white/5"
						role="progressbar"
						aria-label={`${g.label} usage`}
						aria-valuenow={g.val ?? 0}
						aria-valuemin="0"
						aria-valuemax="100"
					>
						<div
							class={`h-full transition-[width] duration-500 ease-out ${g.color}`}
							style:width={pctBar(g.val)}
						></div>
					</div>
				</div>
			{/each}
		</div>

		{#if server.circuitOpen}
			<div
				role="alert"
				class="rounded-md border border-rose-500/40 bg-rose-500/10 px-2 py-1 text-[11px] font-medium text-rose-200"
			>
				Circuit open — routing skipping this server
			</div>
		{/if}

		<div class="flex flex-col gap-2">
			{#if server.inflight.length === 0}
				<div class="rounded-md border border-dashed border-white/5 px-2 py-2 text-center text-[11px] text-slate-500">
					idle
				</div>
			{:else}
				{#each server.inflight as r (r.requestId)}
					<div
						class="rounded-md border border-white/5 bg-slate-950/60 px-2.5 py-2 transition hover:border-sky-400/40"
					>
						<div class="flex items-center justify-between gap-2 text-[11px]">
							<span class="truncate text-slate-200" title={r.op ?? r.caller ?? ''}>
								{callerLine(r)}
							</span>
							<span class="shrink-0 font-mono text-slate-500" title="elapsed time">
								{tickAt(tick, r) > 0 ? elapsedSeconds(r) : elapsedSeconds(r)}
							</span>
						</div>
						<div class="mt-1 flex items-center justify-between gap-2 text-[10px] text-slate-500">
							<span class="truncate font-mono">{r.model ?? '—'}</span>
							<span class="shrink-0 text-emerald-300" title="tokens · tokens-per-second">
								{totalTokens(r)}t · {tpsLabel(r)} t/s
							</span>
						</div>
						{#if totalTokens(r) > 0}
							<div
								class="mt-1 h-0.5 overflow-hidden rounded-full bg-violet-500/20"
								role="img"
								aria-label="Thinking vs output token ratio"
							>
								<div
									class="h-full bg-gradient-to-r from-violet-400 to-sky-400 transition-[width] duration-300"
									style:width={`${100 - thinkingFraction(r)}%`}
								></div>
							</div>
						{/if}
						<div class="mt-1.5 flex items-center justify-between">
							<span class="font-mono text-[10px] text-slate-600" title={r.requestId}>
								{shortId(r.requestId)}
							</span>
							{#if confirmingCancelId === r.requestId}
								<button
									type="button"
									class="rounded bg-rose-500/15 px-1.5 py-0.5 text-[10px] font-medium text-rose-200 transition hover:bg-rose-500/30"
									onclick={() => attemptCancel(r.requestId)}
									aria-label="Confirm cancel request"
								>
									confirm cancel
								</button>
							{:else}
								<button
									type="button"
									class="rounded px-1.5 py-0.5 text-[10px] text-slate-500 transition hover:bg-rose-500/10 hover:text-rose-300"
									onclick={() => attemptCancel(r.requestId)}
									aria-label="Cancel this request"
								>
									cancel
								</button>
							{/if}
						</div>
					</div>
				{/each}
			{/if}
		</div>
	</article>
{/if}
