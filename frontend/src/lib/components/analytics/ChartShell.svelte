<script lang="ts">
	import type { Component, Snippet } from 'svelte';
	import { AlertCircle, RefreshCw } from '@lucide/svelte';
	import AttributionTooltip from './AttributionTooltip.svelte';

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
		subtitle?: string;
		height?: number;
		loading?: boolean;
		error?: string | null;
		empty?: boolean;
		emptyTitle?: string;
		emptyBody?: string;
		emptyIcon?: Component;
		onRetry?: () => void;
		attribution?: Attribution | null;
		actions?: Snippet;
		children?: Snippet;
	}

	const {
		title,
		subtitle,
		height = 320,
		loading = false,
		error = null,
		empty = false,
		emptyTitle = 'Not enough data yet',
		emptyBody = 'This chart will populate as more market activity is recorded.',
		emptyIcon: EmptyIcon,
		onRetry,
		attribution = null,
		actions,
		children
	}: Props = $props();
</script>

<section
	class="bg-white dark:bg-neutral-800 rounded-lg p-6 border border-neutral-200 dark:border-neutral-700 shadow-sm"
>
	<header class="flex items-start justify-between gap-4 mb-4">
		<div class="min-w-0">
			<div class="flex items-center gap-1.5">
				<h3 class="text-base font-semibold text-neutral-900 dark:text-white">{title}</h3>
				{#if attribution}
					<AttributionTooltip {...attribution} size="md" />
				{/if}
			</div>
			{#if subtitle}
				<p class="text-sm text-neutral-500 dark:text-neutral-400 mt-0.5">{subtitle}</p>
			{/if}
		</div>
		{#if actions}
			<div class="flex items-center gap-2 flex-shrink-0">
				{@render actions()}
			</div>
		{/if}
	</header>

	<div class="relative" style="min-height: {height}px;">
		{#if loading}
			<div class="absolute inset-0 flex items-center justify-center">
				<div
					class="w-full h-full bg-gradient-to-br from-neutral-100 to-neutral-50 dark:from-neutral-900 dark:to-neutral-800/50 rounded animate-pulse"
				></div>
			</div>
		{:else if error}
			<div class="absolute inset-0 flex flex-col items-center justify-center text-center px-4">
				<AlertCircle class="w-8 h-8 text-red-500 mb-2" />
				<p class="text-sm font-medium text-neutral-900 dark:text-white mb-1">Could not load this chart</p>
				<p class="text-xs text-neutral-500 dark:text-neutral-400 max-w-xs mb-3">{error}</p>
				{#if onRetry}
					<button
						type="button"
						onclick={onRetry}
						class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-md bg-neutral-100 dark:bg-neutral-700 hover:bg-neutral-200 dark:hover:bg-neutral-600 text-neutral-700 dark:text-neutral-200 transition-colors"
					>
						<RefreshCw class="w-3.5 h-3.5" /> Retry
					</button>
				{/if}
			</div>
		{:else if empty}
			<div class="absolute inset-0 flex flex-col items-center justify-center text-center px-4">
				{#if EmptyIcon}
					<EmptyIcon class="w-10 h-10 text-neutral-500 dark:text-neutral-400 mb-2" />
				{/if}
				<p class="text-sm font-medium text-neutral-900 dark:text-white mb-1">{emptyTitle}</p>
				<p class="text-xs text-neutral-500 dark:text-neutral-400 max-w-sm">{emptyBody}</p>
			</div>
		{:else}
			{@render children?.()}
		{/if}
	</div>
</section>
