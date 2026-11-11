<script lang="ts">
	import { Star, Users, Waves } from '@lucide/svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import { Checkbox } from '$lib/components/ui/checkbox';
	import * as Accordion from '$lib/components/ui/accordion';

	interface Props {
		onFilterChange?: () => void;
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let { onFilterChange, mode = 'listings', compact = false }: Props = $props();

	// Local slider states
	let localComfortRange = $state<[number, number]>([1, 10]);

	// Sync from filterStore on init
	$effect(() => {
		const minComfort = filterStore.state.minComfortRating;
		const maxComfort = filterStore.state.maxComfortRating;
		localComfortRange = [minComfort ?? 1, maxComfort ?? 10];
	});

	function handleComfortCommit() {
		const min = localComfortRange[0] > 1 ? localComfortRange[0] : null;
		const max = localComfortRange[1] < 10 ? localComfortRange[1] : null;
		filterStore.setFilters({
			minComfortRating: min,
			maxComfortRating: max
		});
		onFilterChange?.();
	}

	function toggleBlueWater(checked: boolean) {
		filterStore.setFilter('blueWater', checked);
		onFilterChange?.();
	}

	function toggleDealsOnly(checked: boolean) {
		filterStore.setFilter('dealsOnly', checked);
		onFilterChange?.();
	}

	function toggleRecentlyReduced(checked: boolean) {
		filterStore.setFilter('recentlyReduced', checked);
		onFilterChange?.();
	}
</script>

<Accordion.Item value="ratings" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-yellow-500/10 rounded-lg">
				<Star class="w-4 h-4 text-yellow-600 dark:text-yellow-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Ratings & Features</span>
				<div class="text-xs text-muted-foreground">Quality & capabilities</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<!-- Comfort Rating -->
			<div class="space-y-2">
				<div class="text-sm font-medium flex items-center gap-2">
					<Users class="w-4 h-4 text-purple-600" />
					<span>Comfort Rating</span>
				</div>
				<!-- Manual input fields for min/max comfort rating -->
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="comfort-rating-min">Minimum comfort rating</label>
						<input
							id="comfort-rating-min"
							type="number"
							min={1}
							max={localComfortRange[1]}
							step={0.5}
							value={localComfortRange[0]}
							oninput={(e) => {
								const val = parseFloat(e.currentTarget.value) || 1;
								if (val >= 1 && val < localComfortRange[1]) {
									localComfortRange = [val, localComfortRange[1]];
								}
							}}
							onchange={handleComfortCommit}
							class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
							placeholder="Min"
						/>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="comfort-rating-max">Maximum comfort rating</label>
						<input
							id="comfort-rating-max"
							type="number"
							min={localComfortRange[0]}
							max={10}
							step={0.5}
							value={localComfortRange[1]}
							oninput={(e) => {
								const val = parseFloat(e.currentTarget.value) || 10;
								if (val > localComfortRange[0] && val <= 10) {
									localComfortRange = [localComfortRange[0], val];
								}
							}}
							onchange={handleComfortCommit}
							class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
							placeholder="Max"
						/>
					</div>
				</div>
				<div class="relative pt-1 range-slider-track">
					<div class="flex gap-2">
						<input
							type="range"
							min={1}
							max={10}
							step={0.5}
							value={localComfortRange[0]}
							oninput={(e) => {
								const val = parseFloat(e.currentTarget.value);
								if (val < localComfortRange[1]) {
									localComfortRange = [val, localComfortRange[1]];
								}
							}}
							onchange={handleComfortCommit}
							class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
						/>
						<input
							type="range"
							min={1}
							max={10}
							step={0.5}
							value={localComfortRange[1]}
							oninput={(e) => {
								const val = parseFloat(e.currentTarget.value);
								if (val > localComfortRange[0]) {
									localComfortRange = [localComfortRange[0], val];
								}
							}}
							onchange={handleComfortCommit}
							class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
						/>
					</div>
				</div>
			</div>

			<!-- Feature Filters -->
			<div class="space-y-2">
				<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
					<Checkbox
						checked={filterStore.state.blueWater}
						onCheckedChange={(checked) => toggleBlueWater(checked === true)}
					/>
					<Waves class="w-4 h-4 text-ocean-600" />
					<span class="text-sm">Blue Water Capable (7+)</span>
				</label>

				{#if mode === 'listings'}
					<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
						<Checkbox
							checked={filterStore.state.dealsOnly}
							onCheckedChange={(checked) => toggleDealsOnly(checked === true)}
						/>
						<Star class="w-4 h-4 text-yellow-600" />
						<span class="text-sm">Great Deals Only</span>
					</label>

					<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
						<Checkbox
							checked={filterStore.state.recentlyReduced}
							onCheckedChange={(checked) => toggleRecentlyReduced(checked === true)}
						/>
						<span class="text-sm">Recently Reduced</span>
					</label>
				{/if}
			</div>
		</div>
	</Accordion.Content>
</Accordion.Item>
