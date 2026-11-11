<script lang="ts">
	import AttributionTooltip from './AttributionTooltip.svelte';

	type Impact = 'High' | 'Medium' | 'Low';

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
		body: string;
		impact?: Impact;
		confidence?: number | null;
		category?: string | null;
		recommendedAction?: string | null;
		attribution?: Attribution | null;
	}

	const {
		title,
		body,
		impact = 'Medium',
		confidence = null,
		category = null,
		recommendedAction = null,
		attribution = null
	}: Props = $props();

	const impactDot: Record<Impact, string> = {
		High: 'bg-red-500',
		Medium: 'bg-amber-500',
		Low: 'bg-green-500'
	};

	const impactText: Record<Impact, string> = {
		High: 'text-red-600 dark:text-red-400',
		Medium: 'text-amber-600 dark:text-amber-400',
		Low: 'text-green-600 dark:text-green-400'
	};
</script>

<div
	class="bg-white dark:bg-neutral-800 rounded-lg p-4 border border-neutral-200 dark:border-neutral-700 shadow-sm hover:shadow-md transition-shadow duration-200"
>
	<div class="flex items-start gap-3">
		<div class="flex-shrink-0 w-2 h-2 rounded-full mt-2 {impactDot[impact]}"></div>
		<div class="flex-1 min-w-0">
			<div class="flex items-center justify-between gap-2 mb-1">
				<h4 class="font-medium text-neutral-900 dark:text-white text-sm">{title}</h4>
				{#if attribution}
					<AttributionTooltip {...attribution} />
				{/if}
			</div>
			<p class="text-sm text-neutral-600 dark:text-neutral-400 leading-relaxed">{body}</p>
			<div class="flex items-center flex-wrap gap-x-3 gap-y-1 mt-3 text-xs">
				{#if category}
					<span class="px-2 py-0.5 rounded bg-neutral-100 dark:bg-neutral-700 text-neutral-700 dark:text-neutral-300">
						{category}
					</span>
				{/if}
				{#if confidence != null}
					<span class="text-neutral-500 dark:text-neutral-400 tabular-nums">
						Confidence: {confidence}%
					</span>
				{/if}
				<span class={impactText[impact]}>{impact} impact</span>
				{#if recommendedAction}
					<span class="text-ocean-600 dark:text-ocean-400">→ {recommendedAction}</span>
				{/if}
			</div>
		</div>
	</div>
</div>
