<script lang="ts">
	import { Checkbox } from '$lib/components/ui/checkbox';

	interface Props {
		label: string;
		labelId: string;
		options: string[];
		selected: string[];
		onToggle: (value: string, checked: boolean) => void;
		collapsible?: boolean;
		initialShowCount?: number;
		grid?: boolean;
		testId?: string;
	}

	let {
		label,
		labelId,
		options,
		selected,
		onToggle,
		collapsible = false,
		initialShowCount = 5,
		grid = false,
		testId
	}: Props = $props();

	let showAll = $state(false);

	const labelClass =
		'flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150';

	const visible = $derived(
		collapsible && !showAll && options.length > initialShowCount
			? options.slice(0, initialShowCount)
			: options
	);

	const containerClass = $derived(grid ? 'grid grid-cols-2 gap-2' : 'space-y-2');
</script>

<div class="space-y-2">
	<span id={labelId} class="block text-sm font-medium">{label}</span>
	<div class={containerClass} role="group" aria-labelledby={labelId} data-testid={testId}>
		{#each visible as option}
			<label class={labelClass}>
				<Checkbox
					checked={selected.includes(option)}
					onCheckedChange={(checked) => onToggle(option, checked === true)}
				/>
				<span class="text-sm">{option}</span>
			</label>
		{/each}
		{#if collapsible && options.length > initialShowCount}
			<button
				type="button"
				class="text-xs text-primary hover:underline pl-2"
				onclick={() => (showAll = !showAll)}
			>
				{showAll ? 'Show less' : `+ ${options.length - initialShowCount} more`}
			</button>
		{/if}
	</div>
</div>
