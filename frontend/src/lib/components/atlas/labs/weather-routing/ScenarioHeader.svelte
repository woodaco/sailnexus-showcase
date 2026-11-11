<script lang="ts">
	import { fade } from 'svelte/transition';
	import { Navigation, RotateCcw, Info } from '@lucide/svelte';
	import type { Scenario } from './types';

	interface Props {
		scenario: Scenario;
		scenarioIdx: number;
		showTips: boolean;
		onResetScenario: () => void;
		onResetAll: () => void;
		onToggleTips: () => void;
	}

	const {
		scenario,
		scenarioIdx,
		showTips,
		onResetScenario,
		onResetAll,
		onToggleTips,
	}: Props = $props();
</script>

<div class="flex items-start justify-between gap-4 flex-wrap">
	<div>
		<h2
			class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2"
		>
			<Navigation class="w-6 h-6 text-ocean-500" />
			Weather Routing Lab
		</h2>
		<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
			Scenario {scenarioIdx + 1}/3: <span class="font-semibold text-ocean-400"
				>{scenario.title}</span
			>
			<span
				class="ml-2 px-2 py-0.5 text-xs rounded-full {scenario.difficulty === 'Easy'
					? 'bg-emerald-500/20 text-emerald-400'
					: scenario.difficulty === 'Medium'
						? 'bg-amber-500/20 text-amber-400'
						: 'bg-red-500/20 text-red-400'}"
			>
				{scenario.difficulty}
			</span>
		</p>
	</div>
	<div class="flex items-center gap-2">
		<button
			type="button"
			onclick={onResetScenario}
			class="inline-flex items-center gap-1 px-3 py-1.5 text-xs rounded-lg bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700 transition-colors"
		>
			<RotateCcw class="w-3 h-3" />
			Clear Route
		</button>
		<button
			type="button"
			onclick={onResetAll}
			class="inline-flex items-center gap-1 px-3 py-1.5 text-xs rounded-lg bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700 transition-colors"
		>
			<RotateCcw class="w-3 h-3" />
			Reset All
		</button>
	</div>
</div>

<div class="rounded-xl bg-ocean-950/40 border border-ocean-800/50 p-3 text-sm text-neutral-300">
	{scenario.description}
	<button
		type="button"
		onclick={onToggleTips}
		class="ml-2 text-ocean-400 hover:text-ocean-300 underline text-xs"
	>
		{showTips ? 'Hide tips' : 'Show tips'}
	</button>
	{#if showTips}
		<ul class="mt-2 space-y-1 text-xs text-neutral-400" transition:fade={{ duration: 200 }}>
			{#each scenario.tips as tip}
				<li class="flex items-start gap-1.5">
					<Info class="w-3 h-3 text-ocean-500 flex-shrink-0 mt-0.5" />
					{tip}
				</li>
			{/each}
		</ul>
	{/if}
</div>
