<script lang="ts">
	/**
	 * Full LLM activity dashboard.
	 *
	 * Layout: aggregates header, responsive per-server card grid,
	 * live event ticker with aria-live region for assistive tech.
	 */
	import { onMount } from 'svelte';
	import { llmActivity } from '$lib/stores/llmActivityStore.svelte';
	import ServerStage from './ServerStage.svelte';
	import LlmActivityDiagnosticOverlay from './LlmActivityDiagnosticOverlay.svelte';

	let mounted = $state(false);
	let diagnosticsOpen = $state(false);

	onMount(async () => {
		await llmActivity.start();
		mounted = true;
	});

	const aggregates = $derived(llmActivity.aggregates);
	const connected = $derived(llmActivity.connected);
	const authFailed = $derived(llmActivity.authFailed);
	const lastError = $derived(llmActivity.lastError);
	const serverIds = $derived(Array.from(llmActivity.servers.keys()).sort((a, b) => a - b));
	const tpsLive = $derived(llmActivity.totalTpsLive);
	const recent = $derived(llmActivity.recent.slice(-25).reverse());

	function tpsDisplay(tps: number): string {
		if (tps < 1) return '0';
		if (tps < 10) return tps.toFixed(1);
		return Math.round(tps).toString();
	}

	function eventLabel(kind: string): string {
		return kind.replace(/_/g, ' ');
	}

	function eventColor(kind: string): string {
		if (kind.includes('failed') || kind.includes('tripped')) return 'text-rose-300';
		if (kind.includes('cancelled')) return 'text-amber-300';
		if (kind.includes('completed') || kind.includes('closed') || kind.includes('ready'))
			return 'text-emerald-300';
		if (kind.includes('started') || kind.includes('chosen')) return 'text-sky-300';
		if (kind.includes('queued') || kind.includes('chunk')) return 'text-violet-300';
		return 'text-slate-300';
	}

	function shortId(id: string | null | undefined): string {
		if (!id) return '';
		return id.length > 12 ? `${id.slice(0, 8)}…` : id;
	}
</script>

<div class="relative flex h-full flex-col gap-4 p-4">
	<LlmActivityDiagnosticOverlay bind:open={diagnosticsOpen} />
	<header class="flex flex-wrap items-end justify-end gap-3">
		<div class="flex items-center gap-4 text-xs">
			<button
				class="rounded border border-white/10 px-2 py-1 text-slate-300 hover:bg-white/5"
				onclick={() => (diagnosticsOpen = !diagnosticsOpen)}
				aria-label="Toggle diagnostics overlay"
				aria-pressed={diagnosticsOpen}
			>
				{diagnosticsOpen ? 'Hide diag' : 'Diag'}
			</button>
			<div class="flex items-center gap-2" aria-live="polite">
				<span
					class={`inline-block h-2 w-2 rounded-full ${
						connected
							? 'bg-emerald-400 shadow-emerald-400/40'
							: authFailed
								? 'bg-rose-500 shadow-rose-500/40'
								: 'bg-amber-400 shadow-amber-400/40'
					} shadow-[0_0_0_3px_var(--tw-shadow-color)]`}
				></span>
				<span class="text-slate-400">
					{connected ? 'live' : authFailed ? 'auth required' : 'connecting…'}
				</span>
			</div>
			<div class="grid grid-cols-4 gap-x-4 rounded-md border border-white/5 bg-slate-900/40 px-3 py-2">
				<div>
					<div class="text-[10px] uppercase tracking-wide text-slate-500">active</div>
					<div class="font-mono text-base text-sky-300">{llmActivity.activeRequestsLive}</div>
				</div>
				<div>
					<div class="text-[10px] uppercase tracking-wide text-slate-500">queued</div>
					<div class="font-mono text-base text-amber-300">{aggregates.queueDepth}</div>
				</div>
				<div>
					<div class="text-[10px] uppercase tracking-wide text-slate-500">t/s</div>
					<div class="font-mono text-base text-emerald-300">{tpsDisplay(tpsLive)}</div>
				</div>
				<div>
					<div class="text-[10px] uppercase tracking-wide text-slate-500">fails/60s</div>
					<div
						class="font-mono text-base"
						class:text-rose-300={aggregates.failuresLast60s > 0}
						class:text-slate-300={aggregates.failuresLast60s === 0}
					>
						{aggregates.failuresLast60s}
					</div>
				</div>
			</div>
		</div>
	</header>

	{#if authFailed}
		<div
			role="alert"
			class="rounded-md border border-rose-500/30 bg-rose-500/10 px-3 py-2 text-xs text-rose-200"
		>
			Your session does not have admin access to the LLM activity stream. Re-authenticate as
			an Admin or SuperAdmin to see live activity.
		</div>
	{:else if lastError && !connected}
		<div
			role="status"
			class="rounded-md border border-amber-500/30 bg-amber-500/10 px-3 py-2 text-xs text-amber-200"
		>
			LLM activity stream not yet connected: {lastError}
		</div>
	{/if}

	<section
		class="grid flex-1 grid-cols-1 gap-3 overflow-auto md:grid-cols-2 xl:grid-cols-3"
		aria-label="LLM server cards"
	>
		{#if mounted && serverIds.length === 0 && !authFailed}
			<div class="col-span-full rounded-lg border border-dashed border-white/10 p-8 text-center text-sm text-slate-500">
				No LLM servers registered yet. As soon as the router boots they'll show up here.
			</div>
		{/if}
		{#each serverIds as id (id)}
			<ServerStage serverId={id} />
		{/each}
	</section>

	<aside class="rounded-lg border border-white/5 bg-slate-900/60 p-2" aria-label="Live event log">
		<div class="mb-1 flex items-center justify-between px-2 text-[10px] uppercase tracking-wider text-slate-500">
			<span>Event Stream</span>
			<span>last {recent.length} events</span>
		</div>
		<div class="max-h-40 overflow-y-auto" role="log" aria-live="polite" aria-atomic="false">
			{#each recent as e (e.eventId)}
				<div
					class="flex items-center gap-3 border-t border-white/[0.03] px-2 py-1 font-mono text-[11px]"
				>
					<span class="w-20 shrink-0 text-slate-500">
						{new Date(e.occurredAt).toLocaleTimeString([], { hour12: false })}
					</span>
					<span class={`w-44 shrink-0 ${eventColor(e.kind)}`}>{eventLabel(e.kind)}</span>
					<span class="w-12 shrink-0 text-slate-500">
						{e.serverId != null ? `s${e.serverId}` : ''}
					</span>
					<span class="truncate text-slate-400" title={e.requestId ?? ''}>
						{shortId(e.requestId)}
					</span>
				</div>
			{:else}
				<div class="px-2 py-4 text-center text-[11px] text-slate-500">
					Waiting for events…
				</div>
			{/each}
		</div>
	</aside>
</div>
