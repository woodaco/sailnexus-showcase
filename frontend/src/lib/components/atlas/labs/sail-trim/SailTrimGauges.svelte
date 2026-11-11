<script lang="ts">
	import { Gauge } from '@lucide/svelte';

	interface Props {
		currentSpeed: number;
		speedFraction: number;
		heelDegrees: number;
	}

	let { currentSpeed, speedFraction, heelDegrees }: Props = $props();
</script>

<div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
	<!-- Speed gauge -->
	<div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
		<div class="flex items-center justify-between mb-2">
			<span class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium flex items-center gap-1.5">
				<Gauge class="w-3.5 h-3.5" /> Speed
			</span>
			<span class="text-sm font-mono font-bold text-neutral-800 dark:text-neutral-200">{currentSpeed} kt</span>
		</div>
		<div class="h-3 rounded-full bg-neutral-100 dark:bg-neutral-800 overflow-hidden">
			<div
				class="h-full rounded-full transition-all duration-300"
				style="width: {speedFraction * 100}%;
				       background: {speedFraction > 0.85 ? '#22c55e' : speedFraction > 0.5 ? '#eab308' : '#ef4444'}"
			></div>
		</div>
	</div>

	<!-- Heel gauge -->
	<div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
		<div class="flex items-center justify-between mb-2">
			<span class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">
				Heel
			</span>
			<span class="text-sm font-mono font-bold text-neutral-800 dark:text-neutral-200">{heelDegrees}°</span>
		</div>
		<div class="h-3 rounded-full bg-neutral-100 dark:bg-neutral-800 overflow-hidden">
			<div
				class="h-full rounded-full transition-all duration-300"
				style="width: {Math.min(heelDegrees / 35 * 100, 100)}%;
				       background: {heelDegrees > 25 ? '#ef4444' : heelDegrees > 18 ? '#eab308' : '#22c55e'}"
			></div>
		</div>
	</div>
</div>
