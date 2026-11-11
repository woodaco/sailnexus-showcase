<script lang="ts">
	/**
	 * LLM activity top-bar live indicator.
	 *
	 * A small pulsing dot that's always visible to admins. Hover/click
	 * reveals a popover with at-a-glance aggregates: active requests,
	 * queue depth, tokens/sec, recent failures. Click again to jump to
	 * /admin/llm/activity.
	 *
	 * Wiring: starts the activity stream on mount (idempotent — safe
	 * to mount in multiple places; the store is a singleton). Stops
	 * cleanly on destroy.
	 *
	 * Color semantics:
	 *   green  = idle (no active)   |  pulse-blue  = healthy active load
	 *   amber  = recent failures    |  red         = circuit open / disconnected
	 */
	import { onMount, onDestroy } from 'svelte';
	import { goto } from '$app/navigation';
	import { llmActivity } from '$lib/stores/llmActivityStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';

	let stop: (() => Promise<void> | void) | null = null;
	let popoverOpen = $state(false);
	// Track whether the LLM activity hub ever connected. If we never connect
	// (backend not implementing /llmActivityHub), hide the indicator entirely
	// instead of showing "offline" forever.
	let everConnected = $state(false);

	onMount(async () => {
		if (!authStore.isAdmin?.()) return;
		stop = (await llmActivity.start()) as () => Promise<void> | void;
	});

	$effect(() => {
		if (llmActivity.connected) everConnected = true;
	});

	onDestroy(() => {
		// Don't stop the singleton when one consumer unmounts — other
		// embedders may still need it. The store survives the lifetime
		// of the SPA session.
		stop = null;
	});

	const aggregates = $derived(llmActivity.aggregates);
	const connected = $derived(llmActivity.connected);
	const activeLive = $derived(llmActivity.activeRequestsLive);
	const tpsLive = $derived(llmActivity.totalTpsLive);

	const status = $derived.by(() => {
		if (!connected) return 'disconnected';
		if (aggregates.failuresLast60s > 0 && aggregates.failuresLast60s >= Math.max(1, aggregates.requestsLast60s / 5)) {
			return 'degraded';
		}
		if (activeLive > 0) return 'active';
		return 'idle';
	});

	const dotClass = $derived.by(() => {
		switch (status) {
			case 'disconnected':
				return 'bg-rose-500 shadow-rose-500/40';
			case 'degraded':
				return 'bg-amber-400 shadow-amber-400/50 animate-pulse';
			case 'active':
				return 'bg-sky-400 shadow-sky-400/60 animate-pulse';
			default:
				return 'bg-emerald-400 shadow-emerald-400/40';
		}
	});

	const label = $derived.by(() => {
		if (status === 'disconnected') return 'LLM: offline';
		if (activeLive === 0) return 'LLM: idle';
		return `LLM: ${activeLive} active`;
	});

	function jumpToActivity() {
		goto('/admin/llm/activity');
	}

	function tpsDisplay(tps: number): string {
		if (tps < 1) return '0';
		if (tps < 10) return tps.toFixed(1);
		return Math.round(tps).toString();
	}
</script>

{#if authStore.isAdmin?.() && everConnected}
	<button
		type="button"
		class="relative flex items-center gap-2 rounded-md px-2 py-1 text-xs text-slate-200 hover:bg-white/5 focus:outline-none focus:ring-1 focus:ring-sky-400/60"
		onmouseenter={() => (popoverOpen = true)}
		onmouseleave={() => (popoverOpen = false)}
		onfocus={() => (popoverOpen = true)}
		onblur={() => (popoverOpen = false)}
		onclick={jumpToActivity}
		aria-label={label}
		title={label}
	>
		<span class={`inline-block h-2 w-2 rounded-full shadow-[0_0_0_3px_var(--tw-shadow-color)] ${dotClass}`}></span>
		<span class="hidden sm:inline">{label}</span>

		{#if popoverOpen}
			<div
				role="tooltip"
				class="absolute right-0 top-full z-50 mt-2 min-w-[280px] rounded-lg border border-white/10 bg-slate-950/95 p-3 text-left shadow-2xl backdrop-blur"
			>
				<div class="mb-2 flex items-center justify-between">
					<span class="text-[11px] font-semibold uppercase tracking-wide text-slate-400">
						LLM Activity
					</span>
					<span class="text-[10px] text-slate-500">
						{connected ? 'live' : 'disconnected'}
					</span>
				</div>

				<div class="grid grid-cols-2 gap-x-4 gap-y-2 text-xs">
					<div>
						<div class="text-slate-400">Active</div>
						<div class="font-mono text-base text-sky-300">{activeLive}</div>
					</div>
					<div>
						<div class="text-slate-400">Queued</div>
						<div class="font-mono text-base text-amber-300">{aggregates.queueDepth}</div>
					</div>
					<div>
						<div class="text-slate-400">Tokens/s</div>
						<div class="font-mono text-base text-emerald-300">{tpsDisplay(tpsLive)}</div>
					</div>
					<div>
						<div class="text-slate-400">Fails / 60s</div>
						<div
							class="font-mono text-base"
							class:text-rose-300={aggregates.failuresLast60s > 0}
							class:text-slate-300={aggregates.failuresLast60s === 0}
						>
							{aggregates.failuresLast60s}
						</div>
					</div>
				</div>

				<div class="mt-3 border-t border-white/5 pt-2 text-[10px] text-slate-500">
					Click to open the activity dashboard →
				</div>
			</div>
		{/if}
	</button>
{/if}
