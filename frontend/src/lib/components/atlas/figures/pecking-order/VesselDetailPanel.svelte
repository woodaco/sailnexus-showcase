<script lang="ts">
	import { LEVELS, type Level } from './types';

	interface Props {
		activeLevel: Level;
		activeRank: number;
		givesWayCount: number;
		hasPriorityOver: number;
	}

	let { activeLevel, activeRank, givesWayCount, hasPriorityOver }: Props = $props();
</script>

<div class="max-w-[520px] mx-auto rounded-lg border p-4 space-y-2" style="border-color: {activeLevel.color}40; background: {activeLevel.color}08">
	<div class="flex items-center gap-2">
		<span class="text-xl">{activeLevel.icon}</span>
		<div>
			<div class="text-sm font-bold" style="color: {activeLevel.color}">{activeLevel.name} ({activeLevel.abbrev})</div>
			<div class="text-xs text-neutral-600 dark:text-neutral-400">{activeLevel.description}</div>
		</div>
	</div>
	<div class="text-xs text-neutral-500 dark:text-neutral-400">
		<span class="font-semibold text-neutral-400">Night signals:</span> {activeLevel.lights}
	</div>
	<div class="grid grid-cols-2 gap-2">
		<div class="rounded-lg bg-green-50 dark:bg-green-950/20 border border-green-200 dark:border-green-900 p-2">
			<div class="text-xs text-green-600 font-medium uppercase tracking-wider">Must yield to me</div>
			<div class="text-lg font-bold text-green-600">{givesWayCount} vessel types</div>
			{#if givesWayCount > 0}
				<div class="text-xs text-green-700 dark:text-green-400 mt-1">
					{LEVELS.filter(l => l.rank > activeRank).map(l => l.abbrev).join(', ')}
				</div>
			{/if}
		</div>
		<div class="rounded-lg bg-red-50 dark:bg-red-950/20 border border-red-200 dark:border-red-900 p-2">
			<div class="text-xs text-red-500 font-medium uppercase tracking-wider">I give way to</div>
			<div class="text-lg font-bold text-red-500">{hasPriorityOver} vessel types</div>
			{#if hasPriorityOver > 0}
				<div class="text-xs text-red-600 dark:text-red-400 mt-1">
					{LEVELS.filter(l => l.rank < activeRank).map(l => l.abbrev).join(', ')}
				</div>
			{/if}
		</div>
	</div>
</div>
