<script lang="ts">
	import { Droplet } from '@lucide/svelte';
	import { filterStore, FILTER_DEFAULTS } from '$lib/stores/filterStore.svelte';
	import * as Accordion from '$lib/components/ui/accordion';

	interface Props {
		onFilterChange?: () => void;
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let { onFilterChange, mode = 'listings', compact = false }: Props = $props();

	// Local slider states
	let localFuelCapacityRange = $state<[number, number]>([...FILTER_DEFAULTS.fuelCapacityRange]);
	let localWaterCapacityRange = $state<[number, number]>([...FILTER_DEFAULTS.waterCapacityRange]);

	// Sync from filterStore on init
	$effect(() => {
		const fuelValue = filterStore.state.fuelCapacityRange;
		const waterValue = filterStore.state.waterCapacityRange;
		if (fuelValue) localFuelCapacityRange = [...fuelValue];
		if (waterValue) localWaterCapacityRange = [...waterValue];
	});

	function handleFuelCapacityCommit() {
		filterStore.setFilter('fuelCapacityRange', [...localFuelCapacityRange] as [number, number]);
		onFilterChange?.();
	}

	function handleWaterCapacityCommit() {
		filterStore.setFilter('waterCapacityRange', [...localWaterCapacityRange] as [number, number]);
		onFilterChange?.();
	}
</script>

<Accordion.Item value="capacities" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-blue-500/10 rounded-lg">
				<Droplet class="w-4 h-4 text-blue-600 dark:text-blue-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Capacities</span>
				<div class="text-xs text-muted-foreground">Fuel & water tanks</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<!-- Fuel Capacity -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Fuel Capacity (gal)</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="fuel-capacity-min">Minimum fuel capacity</label>
						<div class="relative">
							<input
								id="fuel-capacity-min"
								type="number"
								min={0}
								max={localFuelCapacityRange[1]}
								step={10}
								value={localFuelCapacityRange[0]}
								oninput={(e) => {
									const val = parseInt(e.currentTarget.value) || 0;
									if (val >= 0 && val < localFuelCapacityRange[1]) {
										localFuelCapacityRange = [val, localFuelCapacityRange[1]];
									}
								}}
								onchange={handleFuelCapacityCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Min"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>gal</span
							>
						</div>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="fuel-capacity-max">Maximum fuel capacity</label>
						<div class="relative">
							<input
								id="fuel-capacity-max"
								type="number"
								min={localFuelCapacityRange[0]}
								max={500}
								step={10}
								value={localFuelCapacityRange[1]}
								oninput={(e) => {
									const val = parseInt(e.currentTarget.value) || 500;
									if (val > localFuelCapacityRange[0] && val <= 500) {
										localFuelCapacityRange = [localFuelCapacityRange[0], val];
									}
								}}
								onchange={handleFuelCapacityCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Max"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>gal</span
							>
						</div>
					</div>
				</div>
				<div class="flex gap-2 range-slider-track">
					<input
						type="range"
						min={0}
						max={500}
						step={10}
						value={localFuelCapacityRange[0]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val < localFuelCapacityRange[1]) {
								localFuelCapacityRange = [val, localFuelCapacityRange[1]];
							}
						}}
						onchange={handleFuelCapacityCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={500}
						step={10}
						value={localFuelCapacityRange[1]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val > localFuelCapacityRange[0]) {
								localFuelCapacityRange = [localFuelCapacityRange[0], val];
							}
						}}
						onchange={handleFuelCapacityCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
			</div>

			<!-- Water Capacity -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Water Capacity (gal)</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="water-capacity-min">Minimum water capacity</label>
						<div class="relative">
							<input
								id="water-capacity-min"
								type="number"
								min={0}
								max={localWaterCapacityRange[1]}
								step={10}
								value={localWaterCapacityRange[0]}
								oninput={(e) => {
									const val = parseInt(e.currentTarget.value) || 0;
									if (val >= 0 && val < localWaterCapacityRange[1]) {
										localWaterCapacityRange = [val, localWaterCapacityRange[1]];
									}
								}}
								onchange={handleWaterCapacityCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Min"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>gal</span
							>
						</div>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="water-capacity-max">Maximum water capacity</label>
						<div class="relative">
							<input
								id="water-capacity-max"
								type="number"
								min={localWaterCapacityRange[0]}
								max={500}
								step={10}
								value={localWaterCapacityRange[1]}
								oninput={(e) => {
									const val = parseInt(e.currentTarget.value) || 500;
									if (val > localWaterCapacityRange[0] && val <= 500) {
										localWaterCapacityRange = [localWaterCapacityRange[0], val];
									}
								}}
								onchange={handleWaterCapacityCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Max"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>gal</span
							>
						</div>
					</div>
				</div>
				<div class="flex gap-2 range-slider-track">
					<input
						type="range"
						min={0}
						max={500}
						step={10}
						value={localWaterCapacityRange[0]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val < localWaterCapacityRange[1]) {
								localWaterCapacityRange = [val, localWaterCapacityRange[1]];
							}
						}}
						onchange={handleWaterCapacityCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={500}
						step={10}
						value={localWaterCapacityRange[1]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val > localWaterCapacityRange[0]) {
								localWaterCapacityRange = [localWaterCapacityRange[0], val];
							}
						}}
						onchange={handleWaterCapacityCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
			</div>
		</div>
	</Accordion.Content>
</Accordion.Item>
