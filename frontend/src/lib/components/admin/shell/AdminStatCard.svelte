<script lang="ts">
	import type { Component, Snippet } from 'svelte';

	type Tone = 'default' | 'good' | 'warn' | 'bad' | 'neutral';

	interface Props {
		label: string;
		value: string | number;
		sub?: string;
		icon?: Component;
		tone?: Tone;
		testid?: string;
		footer?: Snippet;
	}

	const {
		label,
		value,
		sub,
		icon,
		tone = 'default',
		testid,
		footer
	}: Props = $props();

	const Icon = $derived(icon);

	const valueClass = $derived.by(() => {
		switch (tone) {
			case 'good':
				return 'text-emerald-300';
			case 'warn':
				return 'text-amber-300';
			case 'bad':
				return 'text-red-300';
			case 'neutral':
				return 'text-cyan-200';
			default:
				return 'text-cyan-50';
		}
	});
</script>

<div
	class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3 flex flex-col gap-1"
	data-testid={testid}
>
	<div class="flex items-center justify-between gap-2">
		<span class="text-xs uppercase tracking-wide text-cyan-300/70">{label}</span>
		{#if Icon}
			<Icon class="h-3.5 w-3.5 text-cyan-400/60" />
		{/if}
	</div>
	<div class="mt-1 font-mono text-2xl tabular-nums {valueClass}">{value}</div>
	{#if sub}
		<div class="mt-0.5 text-[10px] text-cyan-300/60">{sub}</div>
	{/if}
	{#if footer}
		<div class="mt-1">{@render footer()}</div>
	{/if}
</div>
