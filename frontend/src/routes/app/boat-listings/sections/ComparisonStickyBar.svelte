<script lang="ts">
	import Button from '$lib/components/ui/Button.svelte';
	import { GitCompare, X } from '@lucide/svelte';
	import type { BoatListing } from '$lib/types/boat';

	interface Props {
		comparisonBoats: BoatListing[];
		onRemove: (boat: BoatListing) => void;
		onClearAll: () => void;
		onCompare: () => void;
	}

	const { comparisonBoats, onRemove, onClearAll, onCompare }: Props = $props();
</script>

<div class="fixed bottom-0 left-0 right-0 bg-gradient-to-r from-ocean-600 to-aqua-600 dark:from-ocean-800 dark:to-aqua-800 border-t border-ocean-500/30 z-50 shadow-2xl backdrop-blur-lg" data-testid="comparison-bar">
	<div class="container-wide py-4">
		<div class="flex items-center justify-between">
			<div class="flex items-center space-x-4">
				<div class="text-white font-semibold text-lg" data-testid="comparison-count">
					<GitCompare class="w-5 h-5 inline-block mr-2" />
					{comparisonBoats.length} boat{comparisonBoats.length !== 1 ? 's' : ''} selected
				</div>
				<div class="flex items-center space-x-2 overflow-x-auto">
					{#each comparisonBoats as boat}
						<div class="bg-white/20 backdrop-blur-md text-white px-4 py-2 rounded-xl flex items-center space-x-2 text-sm border border-white/30 shadow-glass" data-testid="comparison-item">
							<span class="font-medium">{boat.year ?? 'Unknown'} {boat.make ?? 'Unknown'} {boat.model ?? 'Unknown'}</span>
							<button type="button"
								onclick={() => onRemove(boat)}
								class="hover:bg-white/20 rounded-full p-1 transition-all duration-200"
								aria-label="Remove from comparison"
								data-testid="comparison-item-remove"
							>
								<X class="w-4 h-4" />
							</button>
						</div>
					{/each}
				</div>
			</div>
			<div class="flex items-center space-x-3">
				<Button
					onclick={onClearAll}
					variant="outline"
					class="border-white/50 text-white hover:bg-white/20 backdrop-blur-md active:scale-[0.97] transition-transform duration-150"
					data-testid="comparison-clear-all"
				>
					Clear All
				</Button>
				<Button
					onclick={onCompare}
					variant="primary"
					class="bg-white text-ocean-600 hover:bg-ocean-50 shadow-lg font-semibold px-6 active:scale-[0.97] transition-transform duration-150"
					disabled={comparisonBoats.length < 2}
					data-testid="comparison-compare-btn"
				>
					Compare {comparisonBoats.length} Boats
				</Button>
			</div>
		</div>
	</div>
</div>
