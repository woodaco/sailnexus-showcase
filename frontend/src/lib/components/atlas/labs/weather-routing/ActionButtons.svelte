<script lang="ts">
	import { fly } from 'svelte/transition';
	import { Minus, Gauge, RotateCcw, ChevronRight } from '@lucide/svelte';
	import type { RouteEval } from './types';

	interface Props {
		waypointCount: number;
		canEvaluate: boolean;
		evaluation: RouteEval | null;
		canAdvance: boolean;
		isLastScenario: boolean;
		onRemoveLast: () => void;
		onEvaluate: () => void;
		onResetScenario: () => void;
		onNextScenario: () => void;
	}

	const {
		waypointCount,
		canEvaluate,
		evaluation,
		canAdvance,
		isLastScenario,
		onRemoveLast,
		onEvaluate,
		onResetScenario,
		onNextScenario,
	}: Props = $props();
</script>

<div class="flex flex-wrap gap-2">
	<button
		type="button"
		onclick={onRemoveLast}
		disabled={waypointCount === 0 || !!evaluation}
		class="inline-flex items-center gap-1.5 px-3 py-2 text-xs rounded-lg bg-neutral-800 text-neutral-400 hover:bg-neutral-700 hover:text-neutral-200 transition-colors disabled:opacity-30 disabled:cursor-not-allowed"
	>
		<Minus class="w-3 h-3" />
		Remove Last Waypoint
	</button>
	<button
		type="button"
		onclick={onEvaluate}
		disabled={!canEvaluate || !!evaluation}
		class="inline-flex items-center gap-1.5 px-4 py-2 text-xs rounded-lg font-semibold transition-colors disabled:opacity-30 disabled:cursor-not-allowed
			{canEvaluate && !evaluation
			? 'bg-ocean-600 text-white hover:bg-ocean-500'
			: 'bg-neutral-800 text-neutral-500'}"
	>
		<Gauge class="w-3 h-3" />
		Evaluate Route
	</button>
	{#if evaluation && !evaluation.passed}
		<button
			type="button"
			onclick={onResetScenario}
			class="inline-flex items-center gap-1.5 px-3 py-2 text-xs rounded-lg bg-amber-900/40 text-amber-400 hover:bg-amber-900/60 transition-colors"
		>
			<RotateCcw class="w-3 h-3" />
			Try Again
		</button>
	{/if}
	{#if canAdvance && !isLastScenario}
		<button
			type="button"
			onclick={onNextScenario}
			class="inline-flex items-center gap-1.5 px-4 py-2 text-xs rounded-lg font-semibold bg-emerald-700 text-white hover:bg-emerald-600 transition-colors"
			transition:fly={{ x: 8, duration: 300 }}
		>
			Next Scenario
			<ChevronRight class="w-3 h-3" />
		</button>
	{/if}
</div>
