<script lang="ts">
	import type { HistogramBucketDto } from '$lib/types/clusterAdmin';

	interface Props {
		buckets: HistogramBucketDto[];
		title: string;
		xLabel?: string;
		colorVar?: string;
		formatLabel?: (b: HistogramBucketDto) => string;
	}

	let {
		buckets,
		title,
		xLabel,
		colorVar = 'var(--color-cyan-400)',
		formatLabel = (b) => `${b.min.toFixed(2)}–${b.max.toFixed(2)}`
	}: Props = $props();

	const maxCount = $derived(buckets.reduce((m, b) => Math.max(m, b.count), 0) || 1);
	const totalCount = $derived(buckets.reduce((s, b) => s + b.count, 0));
</script>

<figure class="flex flex-col gap-2">
	<figcaption class="flex items-baseline justify-between text-xs">
		<span class="font-medium text-cyan-200">{title}</span>
		<span class="font-mono text-cyan-300/60">{totalCount.toLocaleString()} items</span>
	</figcaption>
	<div
		class="grid items-end gap-0.5 rounded-md border border-cyan-400/10 bg-slate-900/40 p-2"
		style="grid-template-columns: repeat({buckets.length}, minmax(0, 1fr)); height: 8rem;"
		data-testid="cluster-histogram"
		data-bucket-count={buckets.length}
	>
		{#each buckets as bucket, i (i)}
			<div class="flex h-full flex-col items-stretch justify-end">
				<div
					class="rounded-t-sm transition-all"
					title="{formatLabel(bucket)}: {bucket.count}"
					style="height: {(bucket.count / maxCount) * 100}%; background: {colorVar}; min-height: {bucket.count > 0 ? '2px' : '0'};"
					data-bucket-min={bucket.min}
					data-bucket-max={bucket.max}
					data-bucket-count={bucket.count}
				></div>
			</div>
		{/each}
	</div>
	<div class="flex justify-between font-mono text-[10px] text-cyan-300/60">
		<span>{buckets[0]?.min.toFixed(2) ?? '—'}</span>
		{#if xLabel}<span>{xLabel}</span>{/if}
		<span>{buckets[buckets.length - 1]?.max.toFixed(2) ?? '—'}</span>
	</div>
</figure>
