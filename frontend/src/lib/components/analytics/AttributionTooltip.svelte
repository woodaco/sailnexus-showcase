<script lang="ts">
	import { Info } from '@lucide/svelte';

	interface Props {
		source: string;
		sampleSize?: number | null;
		windowStart?: string | Date | null;
		windowEnd?: string | Date | null;
		computedAt: string | Date;
		varianceCoeff?: number | null;
		methodology?: string | null;
		size?: 'sm' | 'md';
	}

	const {
		source,
		sampleSize = null,
		windowStart = null,
		windowEnd = null,
		computedAt,
		varianceCoeff = null,
		methodology = null,
		size = 'sm'
	}: Props = $props();

	function fmtDate(d: string | Date | null | undefined): string {
		if (!d) return '';
		const date = typeof d === 'string' ? new Date(d) : d;
		return date.toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
	}

	const tooltip = $derived(
		[
			`Source: ${source}`,
			sampleSize != null ? `Sample size: ${sampleSize.toLocaleString()}` : null,
			windowStart && windowEnd
				? `Window: ${fmtDate(windowStart)} → ${fmtDate(windowEnd)}`
				: null,
			varianceCoeff != null ? `Variance coefficient: ${varianceCoeff.toFixed(4)}` : null,
			methodology ? `Method: ${methodology}` : null,
			`Computed: ${fmtDate(computedAt)}`
		]
			.filter(Boolean)
			.join('\n')
	);

	const iconSize = $derived(size === 'sm' ? 'w-3.5 h-3.5' : 'w-4 h-4');
</script>

<button
	type="button"
	class="inline-flex items-center text-neutral-400 hover:text-neutral-600 dark:hover:text-neutral-200 transition-colors cursor-help"
	title={tooltip}
	aria-label="Data source attribution"
>
	<Info class={iconSize} />
</button>
