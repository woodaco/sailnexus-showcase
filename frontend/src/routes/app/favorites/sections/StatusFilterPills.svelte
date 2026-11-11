<script lang="ts">
	import { Eye as EyeIcon, Target as TargetIcon, X as XIcon, Sparkles as SparklesIcon } from '@lucide/svelte';
	import { InterestStatus } from '$lib/types/journey';

	type Props = {
		statusFilter: number | null;
	};

	let { statusFilter = $bindable() }: Props = $props();

	const pills = [
		{
			id: null,
			label: 'All',
			icon: null,
			activeClass:
				'bg-neutral-800 text-white dark:bg-neutral-200 dark:text-neutral-900'
		},
		{ id: InterestStatus.Watching, label: 'Watching', icon: EyeIcon, activeClass: 'bg-sky-500 text-white' },
		{ id: InterestStatus.Pursuing, label: 'Pursuing', icon: TargetIcon, activeClass: 'bg-rose-500 text-white' },
		{ id: InterestStatus.Passed, label: 'Passed', icon: XIcon, activeClass: 'bg-neutral-500 text-white' },
		{ id: InterestStatus.Dream, label: 'Dream', icon: SparklesIcon, activeClass: 'bg-amber-500 text-white' }
	];
</script>

<div class="mb-4 flex items-center gap-2 flex-wrap">
	<span
		class="text-[11px] uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-semibold mr-1"
	>
		Status
	</span>
	{#each pills as pill}
		{@const active = statusFilter === pill.id}
		{@const PillIcon = pill.icon}
		<button
			type="button"
			onclick={() => (statusFilter = pill.id as number | null)}
			class="flex items-center gap-1.5 px-3 py-1.5 rounded-full text-xs font-semibold transition-all
				{active
				? pill.activeClass + ' shadow-depth-1'
				: 'bg-neutral-100 dark:bg-neutral-900 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-800'}"
		>
			{#if PillIcon}<PillIcon class="w-3.5 h-3.5" />{/if}
			<span>{pill.label}</span>
		</button>
	{/each}
</div>
