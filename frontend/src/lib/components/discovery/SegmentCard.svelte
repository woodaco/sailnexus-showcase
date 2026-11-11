<script lang="ts">
	import { TrendingUp, TrendingDown, Anchor } from '@lucide/svelte';
	import { AdminBadge } from '$lib/components/admin/shell';
	import type { SegmentDto } from '$lib/services/discovery/clusterDiscoveryService';

	interface Props {
		segment: SegmentDto;
		momentum30dPercent?: number | null;
		href?: string;
	}

	const { segment, momentum30dPercent = null, href }: Props = $props();

	function fmtPrice(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return `$${Math.round(n).toLocaleString()}`;
	}

	function fmtPct(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		const sign = n > 0 ? '+' : '';
		return `${sign}${n.toFixed(1)}%`;
	}

	const target = $derived(
		href ?? `/app/market-map?segment=${encodeURIComponent(segment.key)}`
	);
</script>

<a
	href={target}
	class="flex flex-col gap-2 rounded-lg border border-cyan-400/15 bg-slate-900/40 p-4 transition hover:border-cyan-400/40 hover:bg-slate-900/60"
	data-testid="segment-card"
	data-cluster-key={segment.key}
>
	<header class="flex items-start justify-between gap-2">
		<div class="min-w-0 flex-1">
			<h3 class="truncate text-base font-semibold text-cyan-100">{segment.label}</h3>
			{#if segment.marketCategory}
				<p class="mt-0.5 text-xs text-cyan-300/70">{segment.marketCategory}</p>
			{/if}
		</div>
		<AdminBadge tone="cyan">
			{segment.size.toLocaleString()} boats
		</AdminBadge>
	</header>

	<dl class="mt-1 grid grid-cols-2 gap-2 text-xs">
		<div>
			<dt class="text-cyan-300/60">Median price</dt>
			<dd class="mt-0.5 flex items-center gap-1 font-mono text-sm text-cyan-50">
				<Anchor class="h-3 w-3 text-cyan-300/60" />
				{fmtPrice(segment.centroidPriceP50)}
			</dd>
		</div>
		<div>
			<dt class="text-cyan-300/60">30d momentum</dt>
			<dd
				class="mt-0.5 flex items-center gap-1 font-mono text-sm"
				class:text-emerald-300={momentum30dPercent !== null && momentum30dPercent > 0.5}
				class:text-red-300={momentum30dPercent !== null && momentum30dPercent < -0.5}
				class:text-cyan-50={momentum30dPercent === null
					|| (momentum30dPercent >= -0.5 && momentum30dPercent <= 0.5)}
			>
				{#if momentum30dPercent !== null && momentum30dPercent > 0.5}
					<TrendingUp class="h-3 w-3" />
				{:else if momentum30dPercent !== null && momentum30dPercent < -0.5}
					<TrendingDown class="h-3 w-3" />
				{/if}
				{fmtPct(momentum30dPercent)}
			</dd>
		</div>
	</dl>

	<footer class="mt-1 flex items-center justify-between text-[11px] text-cyan-300/60">
		<span>Coherence {segment.coherenceScore.toFixed(2)}</span>
		<span class="text-cyan-300 underline-offset-2 hover:underline">Browse →</span>
	</footer>
</a>
