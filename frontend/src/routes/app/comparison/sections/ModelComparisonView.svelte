<script lang="ts">
	import { scale } from 'svelte/transition';
	import ModelComparisonMatrix from '$lib/components/boats/ModelComparisonMatrix.svelte';
	import * as Button from '$lib/components/ui/button';
	import { GitCompare, Sailboat, Plus } from '@lucide/svelte';
	import type { Boat } from '$lib/types/boat';

	interface Props {
		comparisonModels: Boat[];
		onRemove: (id: number) => void;
		onClear: () => void;
	}

	const { comparisonModels, onRemove, onClear }: Props = $props();
</script>

{#if comparisonModels.length >= 2}
	<ModelComparisonMatrix
		boats={comparisonModels}
		onRemove={(id) => onRemove(id)}
		onClose={() => onClear()}
	/>
{:else if comparisonModels.length === 1}
	<div
		class="flex flex-col items-center justify-center py-16 text-center"
		data-testid="models-need-more"
		in:scale={{ duration: 400, delay: 200 }}
	>
		<div class="relative mb-6">
			<div class="w-24 h-24 bg-indigo-100 dark:bg-indigo-900/30 rounded-full flex items-center justify-center">
				<GitCompare class="w-12 h-12 text-indigo-300 dark:text-indigo-700" />
			</div>
		</div>
		<h3 class="text-xl font-bold text-neutral-700 dark:text-neutral-300 mb-2">Add one more model</h3>
		<p class="text-neutral-500 dark:text-neutral-500 mb-6 max-w-md">
			You have <span class="font-semibold">{comparisonModels[0].make} {comparisonModels[0].model}</span> selected. Add at least one more model to start comparing.
		</p>
		<Button.Root href="/app/boats" variant="default" size="lg" class="bg-indigo-600 hover:bg-indigo-700 active:scale-[0.97] transition-transform duration-150">
			<Plus class="w-5 h-5 mr-2" />
			Browse Boat Models
		</Button.Root>
	</div>
{:else}
	<div
		class="flex flex-col items-center justify-center py-16 text-center"
		data-testid="models-empty"
		in:scale={{ duration: 400, delay: 200 }}
	>
		<div class="relative mb-6">
			<div class="w-24 h-24 bg-indigo-100 dark:bg-indigo-900/30 rounded-full flex items-center justify-center">
				<Sailboat class="w-12 h-12 text-indigo-300 dark:text-indigo-700" />
			</div>
		</div>
		<h3 class="text-xl font-bold text-neutral-700 dark:text-neutral-300 mb-2">No models selected</h3>
		<p class="text-neutral-500 dark:text-neutral-500 mb-6 max-w-md">
			Browse boat models and add them to your comparison.
		</p>
		<Button.Root href="/app/boats" variant="default" size="lg" class="bg-indigo-600 hover:bg-indigo-700 active:scale-[0.97] transition-transform duration-150">
			<Plus class="w-5 h-5 mr-2" />
			Browse Boat Models
		</Button.Root>
	</div>
{/if}
