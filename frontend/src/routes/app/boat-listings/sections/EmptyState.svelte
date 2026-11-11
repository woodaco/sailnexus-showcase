<script lang="ts">
	import Button from '$lib/components/ui/Button.svelte';
	import { Anchor, RefreshCw, Compass } from '@lucide/svelte';

	interface Props {
		onClearFilters: () => void;
		onBrowseModels: () => void;
	}

	const { onClearFilters, onBrowseModels }: Props = $props();
</script>

<div class="relative py-16 px-8" data-testid="no-results">
	<div class="absolute inset-0 bg-gradient-to-br from-ocean-50 via-aqua-50 to-coral-50 dark:from-ocean-950 dark:via-aqua-950 dark:to-coral-950 rounded-3xl overflow-hidden">
		<div class="absolute inset-0 bg-wave-pattern opacity-30"></div>
		<div class="absolute inset-0 bg-gradient-to-t from-white/80 dark:from-slate-900/80 to-transparent"></div>
	</div>

	<div class="relative text-center">
		<div class="mx-auto w-24 h-24 bg-gradient-to-br from-ocean-400 to-aqua-500 rounded-3xl flex items-center justify-center mb-8 shadow-ocean-lg">
			<Anchor class="w-12 h-12 text-white" />
		</div>

		<h3 class="text-3xl font-bold bg-gradient-to-r from-ocean-600 to-aqua-600 bg-clip-text text-transparent mb-4">
			No Boats Found
		</h3>
		<p class="text-lg text-muted-foreground mb-8 max-w-md mx-auto">
			We couldn't find any listings matching your criteria. Try adjusting your filters or explore our boat models.
		</p>

		<div class="flex flex-wrap justify-center gap-4">
			<Button
				onclick={onClearFilters}
				variant="outline"
				class="px-8 py-3 rounded-xl border-2 border-ocean-300 dark:border-ocean-700 hover:bg-ocean-50 dark:hover:bg-ocean-900/30 font-semibold"
				data-testid="no-results-clear-filters"
			>
				<RefreshCw class="w-5 h-5 mr-2" />
				Clear All Filters
			</Button>
			<Button
				onclick={onBrowseModels}
				class="px-8 py-3 rounded-xl bg-gradient-to-r from-ocean-600 to-aqua-600 hover:from-ocean-700 hover:to-aqua-700 text-white font-semibold shadow-ocean-lg"
			>
				<Compass class="w-5 h-5 mr-2" />
				Browse Boat Models
			</Button>
		</div>
	</div>
</div>
