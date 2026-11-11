<script lang="ts">
	import { CheckCircle2 } from '@lucide/svelte';
	import type { Scenario } from './types';

	interface Props {
		scenarios: Scenario[];
		scenarioIdx: number;
		scenariosPassed: Set<number>;
	}

	const { scenarios, scenarioIdx, scenariosPassed }: Props = $props();
</script>

<div class="rounded-xl border border-neutral-700/40 bg-[#0c1425]/50 p-3">
	<h4 class="text-[10px] uppercase tracking-wider text-neutral-600 font-medium mb-2">
		Scenario Progress
	</h4>
	<div class="flex gap-4">
		{#each scenarios as sc, i}
			{@const passed = scenariosPassed.has(sc.id)}
			{@const active = i === scenarioIdx}
			<div class="flex items-center gap-1.5 text-xs">
				{#if passed}
					<CheckCircle2 class="w-4 h-4 text-emerald-400" />
				{:else}
					<div
						class="w-4 h-4 rounded-full border-2 {active
							? 'border-ocean-400'
							: 'border-neutral-600'}"
					></div>
				{/if}
				<span
					class="{active
						? 'text-neutral-200 font-semibold'
						: passed
							? 'text-emerald-400'
							: 'text-neutral-500'}"
				>
					{sc.title}
				</span>
			</div>
		{/each}
	</div>
</div>
