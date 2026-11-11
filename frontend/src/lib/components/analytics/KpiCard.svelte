<script lang="ts">
	import { TrendingUp, TrendingDown, Minus } from '@lucide/svelte';
	import type { Component, Snippet } from 'svelte';
	import AttributionTooltip from './AttributionTooltip.svelte';

	type Accent = 'ocean' | 'purple' | 'green' | 'amber' | 'neutral';

	interface Attribution {
		source: string;
		sampleSize?: number | null;
		windowStart?: string | Date | null;
		windowEnd?: string | Date | null;
		computedAt: string | Date;
		varianceCoeff?: number | null;
		methodology?: string | null;
	}

	interface Props {
		title: string;
		value: string;
		subtitle?: string;
		delta?: number | null;
		deltaLabel?: string;
		/**
		 * Optional non-delta score badge (e.g. a 0-100 deal score). Rendered
		 * alongside the value, never formatted as a percent change.
		 */
		badge?: string | null;
		icon?: Component;
		accent?: Accent;
		onclick?: () => void;
		attribution?: Attribution | null;
		loading?: boolean;
		footer?: Snippet;
	}

	const {
		title,
		value,
		subtitle,
		delta = null,
		deltaLabel,
		badge = null,
		icon: Icon,
		accent = 'neutral',
		onclick,
		attribution = null,
		loading = false,
		footer
	}: Props = $props();

	const accentClasses: Record<Accent, { ring: string; iconBg: string; iconText: string }> = {
		ocean: { ring: 'ring-ocean-500/20', iconBg: 'bg-ocean-500/10', iconText: 'text-ocean-600 dark:text-ocean-400' },
		purple: { ring: 'ring-purple-500/20', iconBg: 'bg-purple-500/10', iconText: 'text-purple-600 dark:text-purple-400' },
		green: { ring: 'ring-green-500/20', iconBg: 'bg-green-500/10', iconText: 'text-green-600 dark:text-green-400' },
		amber: { ring: 'ring-amber-500/20', iconBg: 'bg-amber-500/10', iconText: 'text-amber-600 dark:text-amber-400' },
		neutral: { ring: 'ring-neutral-500/10', iconBg: 'bg-neutral-500/10', iconText: 'text-neutral-600 dark:text-neutral-400' }
	};

	const a = $derived(accentClasses[accent]);
	const isClickable = $derived(typeof onclick === 'function');
	// Treat |x| < 0.05% as effectively flat so we never render "-0.0%".
	const trendDir = $derived(
		delta == null ? null : Math.abs(delta) < 0.05 ? 'flat' : delta > 0 ? 'up' : 'down'
	);
	const deltaDisplay = $derived(
		delta == null
			? null
			: Math.abs(delta) < 0.05
				? '0.0%'
				: `${delta > 0 ? '+' : ''}${delta.toFixed(1)}%`
	);
</script>

{#snippet cardBody()}
	<div class="flex items-center justify-between mb-3">
		<div class="flex items-center gap-1.5">
			<h3 class="text-sm font-medium text-neutral-600 dark:text-neutral-400">{title}</h3>
			{#if attribution}
				<AttributionTooltip {...attribution} />
			{/if}
		</div>
		{#if Icon}
			<div class="w-9 h-9 rounded-full {a.iconBg} flex items-center justify-center">
				<Icon class="w-4 h-4 {a.iconText}" />
			</div>
		{/if}
	</div>

	<div class="flex items-baseline gap-2">
		<div class="text-2xl font-bold text-neutral-900 dark:text-white tabular-nums">{value}</div>
		{#if badge}
			<span
				class="inline-flex items-center px-1.5 py-0.5 rounded text-xs font-bold tabular-nums bg-neutral-100 dark:bg-neutral-700 text-neutral-700 dark:text-neutral-200"
			>
				{badge}
			</span>
		{/if}
	</div>

	{#if deltaDisplay || subtitle}
		<div class="mt-2 flex items-center gap-2 text-sm">
			{#if deltaDisplay}
				<span
					class="inline-flex items-center gap-0.5 font-medium tabular-nums {trendDir === 'up'
						? 'text-green-600 dark:text-green-400'
						: trendDir === 'down'
							? 'text-red-600 dark:text-red-400'
							: 'text-neutral-500'}"
				>
					{#if trendDir === 'up'}
						<TrendingUp class="w-3.5 h-3.5" />
					{:else if trendDir === 'down'}
						<TrendingDown class="w-3.5 h-3.5" />
					{:else}
						<Minus class="w-3.5 h-3.5" />
					{/if}
					{deltaDisplay}
				</span>
				{#if deltaLabel}
					<span class="text-neutral-500 dark:text-neutral-400">{deltaLabel}</span>
				{/if}
			{/if}
			{#if subtitle && !deltaDisplay}
				<span class="text-neutral-500 dark:text-neutral-400">{subtitle}</span>
			{/if}
		</div>
	{/if}

	{#if subtitle && deltaDisplay}
		<div class="mt-1 text-xs text-neutral-500 dark:text-neutral-400">{subtitle}</div>
	{/if}

	{#if footer}
		<div class="mt-3 pt-3 border-t border-neutral-100 dark:border-neutral-700/50">
			{@render footer()}
		</div>
	{/if}
{/snippet}

{#if loading}
	<div class="bg-white dark:bg-neutral-800 rounded-lg p-6 border border-neutral-200 dark:border-neutral-700 shadow-sm">
		<div class="animate-pulse space-y-3">
			<div class="flex items-center justify-between">
				<div class="h-4 w-24 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
				<div class="h-8 w-8 bg-neutral-200 dark:bg-neutral-700 rounded-full"></div>
			</div>
			<div class="h-8 w-32 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
			<div class="h-3 w-40 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
		</div>
	</div>
{:else if isClickable}
	<button
		type="button"
		{onclick}
		class="group relative w-full text-left bg-white dark:bg-neutral-800 rounded-lg p-6 border border-neutral-200 dark:border-neutral-700 shadow-sm hover:shadow-md hover:-translate-y-0.5 hover:ring-1 {a.ring} transition-all duration-200 cursor-pointer focus:outline-none focus-visible:ring-2"
	>
		{@render cardBody()}
	</button>
{:else}
	<div
		class="group relative w-full text-left bg-white dark:bg-neutral-800 rounded-lg p-6 border border-neutral-200 dark:border-neutral-700 shadow-sm transition-all duration-200"
	>
		{@render cardBody()}
	</div>
{/if}
