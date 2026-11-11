<script lang="ts">
	import { Bed } from '@lucide/svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import * as Button from '$lib/components/ui/button';
	import * as Accordion from '$lib/components/ui/accordion';

	interface Props {
		onFilterChange?: () => void;
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let { onFilterChange, mode = 'listings', compact = false }: Props = $props();

	// Accommodation options
	const accommodationOptions = {
		berths: [1, 2, 3, 4, 6, 8],
		cabins: [1, 2, 3, 4],
		heads: [1, 2, 3]
	};

	function setMinBerths(value: number | null) {
		filterStore.setFilter('minBerths', value);
		onFilterChange?.();
	}

	function setMinCabins(value: number | null) {
		filterStore.setFilter('minCabins', value);
		onFilterChange?.();
	}

	function setMinHeads(value: number | null) {
		filterStore.setFilter('minHeads', value);
		onFilterChange?.();
	}
</script>

<Accordion.Item value="accommodations" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-purple-500/10 rounded-lg">
				<Bed class="w-4 h-4 text-purple-600 dark:text-purple-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Accommodations</span>
				<div class="text-xs text-muted-foreground">Berths, cabins & heads</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<!-- Minimum Berths -->
			<div class="space-y-2">
				<span class="text-sm font-medium" id="min-berths-label">Minimum Berths</span>
				<div class="flex flex-wrap gap-2" role="group" aria-labelledby="min-berths-label">
					<Button.Root
						variant={filterStore.state.minBerths === null ? 'default' : 'outline'}
						size="sm"
						onclick={() => setMinBerths(null)}
						class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
					>
						Any
					</Button.Root>
					{#each accommodationOptions.berths as option}
						<Button.Root
							variant={filterStore.state.minBerths === option ? 'default' : 'outline'}
							size="sm"
							onclick={() => setMinBerths(option)}
							class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
						>
							{option}+
						</Button.Root>
					{/each}
				</div>
			</div>

			<!-- Minimum Cabins -->
			<div class="space-y-2">
				<span class="text-sm font-medium" id="min-cabins-label">Minimum Cabins</span>
				<div class="flex flex-wrap gap-2" role="group" aria-labelledby="min-cabins-label">
					<Button.Root
						variant={filterStore.state.minCabins === null ? 'default' : 'outline'}
						size="sm"
						onclick={() => setMinCabins(null)}
						class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
					>
						Any
					</Button.Root>
					{#each accommodationOptions.cabins as option}
						<Button.Root
							variant={filterStore.state.minCabins === option ? 'default' : 'outline'}
							size="sm"
							onclick={() => setMinCabins(option)}
							class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
						>
							{option}+
						</Button.Root>
					{/each}
				</div>
			</div>

			<!-- Minimum Heads -->
			<div class="space-y-2">
				<span class="text-sm font-medium" id="min-heads-label">Minimum Heads</span>
				<div class="flex flex-wrap gap-2" role="group" aria-labelledby="min-heads-label">
					<Button.Root
						variant={filterStore.state.minHeads === null ? 'default' : 'outline'}
						size="sm"
						onclick={() => setMinHeads(null)}
						class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
					>
						Any
					</Button.Root>
					{#each accommodationOptions.heads as option}
						<Button.Root
							variant={filterStore.state.minHeads === option ? 'default' : 'outline'}
							size="sm"
							onclick={() => setMinHeads(option)}
							class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
						>
							{option}+
						</Button.Root>
					{/each}
				</div>
			</div>
		</div>
	</Accordion.Content>
</Accordion.Item>
