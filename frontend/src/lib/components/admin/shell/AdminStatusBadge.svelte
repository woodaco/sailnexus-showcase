<script lang="ts">
	/**
	 * Single shared status pill used across the admin section. Standardises
	 * the four health states (ok / degraded / down / unknown) plus an optional
	 * "pending" state so every pill in the admin reads the same way.
	 *
	 * Backed by plan §7.2 — the goal is that no admin page rolls its own
	 * status colour scheme; every pill looks and behaves identically and
	 * carries a stable accessible label.
	 */
	import { CheckCircle2, AlertTriangle, AlertOctagon, HelpCircle, Loader2 } from '@lucide/svelte';
	import type { Snippet } from 'svelte';

	export type AdminStatus = 'ok' | 'degraded' | 'down' | 'unknown' | 'pending';

	interface Props {
		state: AdminStatus;
		label?: string;
		/** Override the default icon for this state. */
		size?: 'sm' | 'md';
		/** Tighter rendering for inline use (no border ring). */
		flush?: boolean;
		/** Slot for trailing content (e.g. a count, an arrow). */
		trailing?: Snippet;
	}

	let { state, label, size = 'md', flush = false, trailing }: Props = $props();

	const toneClass = $derived.by(() => {
		switch (state) {
			case 'ok':
				return 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200';
			case 'degraded':
				return 'border-amber-400/40 bg-amber-400/10 text-amber-200';
			case 'down':
				return 'border-rose-500/40 bg-rose-500/10 text-rose-200';
			case 'unknown':
				return 'border-slate-400/30 bg-slate-400/10 text-slate-300';
			case 'pending':
				return 'border-cyan-400/30 bg-cyan-400/10 text-cyan-200';
		}
	});

	const Icon = $derived.by(() => {
		switch (state) {
			case 'ok':
				return CheckCircle2;
			case 'degraded':
				return AlertTriangle;
			case 'down':
				return AlertOctagon;
			case 'unknown':
				return HelpCircle;
			case 'pending':
				return Loader2;
		}
	});

	const defaultLabel = $derived.by(() => {
		switch (state) {
			case 'ok':
				return 'Healthy';
			case 'degraded':
				return 'Degraded';
			case 'down':
				return 'Down';
			case 'unknown':
				return 'Unknown';
			case 'pending':
				return 'Checking…';
		}
	});

	const sizeClass = $derived(size === 'sm' ? 'gap-1 px-1.5 py-0.5 text-[10px]' : 'gap-1.5 px-2 py-1 text-xs');
	const iconClass = $derived(size === 'sm' ? 'h-3 w-3' : 'h-3.5 w-3.5');
</script>

<span
	class="inline-flex items-center rounded-full font-medium {flush ? '' : 'border'} {toneClass} {sizeClass}"
	role="status"
	aria-label={`Status: ${label ?? defaultLabel}`}
>
	<Icon class="{iconClass} {state === 'pending' ? 'animate-spin' : ''}" aria-hidden="true" />
	<span>{label ?? defaultLabel}</span>
	{#if trailing}
		<span class="ml-1">{@render trailing()}</span>
	{/if}
</span>
