<script lang="ts">
	import { CheckCircle2 } from '@lucide/svelte';

	interface PointOfSailLite {
		name: string;
		label: string;
		color: string;
	}

	interface Props {
		points: readonly PointOfSailLite[];
		completedPoints: Set<string>;
	}

	let { points, completedPoints }: Props = $props();
</script>

<div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
	<h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">
		Trim Checklist
	</h4>
	<div class="grid grid-cols-2 sm:grid-cols-3 gap-2">
		{#each points as point}
			{@const done = completedPoints.has(point.name)}
			<div class="flex items-center gap-2">
				<div
					class="w-4 h-4 rounded-full border-2 flex items-center justify-center transition-colors"
					style="border-color: {point.color}; {done ? `background: ${point.color}` : ''}"
				>
					{#if done}
						<CheckCircle2 class="w-3 h-3 text-white" />
					{/if}
				</div>
				<span
					class="text-sm {done ? 'text-neutral-900 dark:text-white font-medium' : 'text-neutral-500 dark:text-neutral-400'}"
				>
					{point.label}
				</span>
			</div>
		{/each}
	</div>
</div>
