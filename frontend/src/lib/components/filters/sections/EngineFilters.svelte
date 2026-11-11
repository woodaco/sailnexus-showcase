<script lang="ts">
	import { Gauge } from '@lucide/svelte';
	import { filterStore, FILTER_DEFAULTS } from '$lib/stores/filterStore.svelte';
	import * as Accordion from '$lib/components/ui/accordion';

	interface Props {
		onFilterChange?: () => void;
		compact?: boolean;
	}

	let { onFilterChange, compact = false }: Props = $props();

	// Local slider states
	let localEngineHoursRange = $state<[number, number]>([...FILTER_DEFAULTS.engineHoursRange]);
	let localEngineHPRange = $state<[number, number]>([...FILTER_DEFAULTS.engineHPRange]);

	// Sync from filterStore on init
	$effect(() => {
		const hoursValue = filterStore.state.engineHoursRange;
		const hpValue = filterStore.state.engineHPRange;
		if (hoursValue) localEngineHoursRange = [...hoursValue];
		if (hpValue) localEngineHPRange = [...hpValue];
	});

	function handleEngineHoursCommit() {
		filterStore.setFilter('engineHoursRange', [...localEngineHoursRange] as [number, number]);
		onFilterChange?.();
	}

	function handleEngineHPCommit() {
		filterStore.setFilter('engineHPRange', [...localEngineHPRange] as [number, number]);
		onFilterChange?.();
	}
</script>

<Accordion.Item value="engine" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-orange-500/10 rounded-lg">
				<Gauge class="w-4 h-4 text-orange-600 dark:text-orange-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Engine & Power</span>
				<div class="text-xs text-muted-foreground">Engine specifications</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<!-- Engine Hours -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Engine Hours</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="engine-hours-min">Minimum engine hours</label>
						<input
							id="engine-hours-min"
							type="number"
							min={0}
							max={localEngineHoursRange[1]}
							step={100}
							value={localEngineHoursRange[0]}
							oninput={(e) => {
								const val = parseInt(e.currentTarget.value) || 0;
								if (val >= 0 && val < localEngineHoursRange[1]) {
									localEngineHoursRange = [val, localEngineHoursRange[1]];
								}
							}}
							onchange={handleEngineHoursCommit}
							class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
							placeholder="Min"
						/>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="engine-hours-max">Maximum engine hours</label>
						<input
							id="engine-hours-max"
							type="number"
							min={localEngineHoursRange[0]}
							max={10000}
							step={100}
							value={localEngineHoursRange[1]}
							oninput={(e) => {
								const val = parseInt(e.currentTarget.value) || 10000;
								if (val > localEngineHoursRange[0] && val <= 10000) {
									localEngineHoursRange = [localEngineHoursRange[0], val];
								}
							}}
							onchange={handleEngineHoursCommit}
							class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
							placeholder="Max"
						/>
					</div>
				</div>
				<div class="flex gap-2 range-slider-track">
					<input
						type="range"
						min={0}
						max={10000}
						step={100}
						value={localEngineHoursRange[0]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val < localEngineHoursRange[1]) {
								localEngineHoursRange = [val, localEngineHoursRange[1]];
							}
						}}
						onchange={handleEngineHoursCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={10000}
						step={100}
						value={localEngineHoursRange[1]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val > localEngineHoursRange[0]) {
								localEngineHoursRange = [localEngineHoursRange[0], val];
							}
						}}
						onchange={handleEngineHoursCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
			</div>

			<!-- Engine Horsepower -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Engine HP</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="engine-hp-min">Minimum engine HP</label>
						<div class="relative">
							<input
								id="engine-hp-min"
								type="number"
								min={0}
								max={localEngineHPRange[1]}
								step={10}
								value={localEngineHPRange[0]}
								oninput={(e) => {
									const val = parseInt(e.currentTarget.value) || 0;
									if (val >= 0 && val < localEngineHPRange[1]) {
										localEngineHPRange = [val, localEngineHPRange[1]];
									}
								}}
								onchange={handleEngineHPCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Min"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>HP</span
							>
						</div>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="engine-hp-max">Maximum engine HP</label>
						<div class="relative">
							<input
								id="engine-hp-max"
								type="number"
								min={localEngineHPRange[0]}
								max={500}
								step={10}
								value={localEngineHPRange[1]}
								oninput={(e) => {
									const val = parseInt(e.currentTarget.value) || 500;
									if (val > localEngineHPRange[0] && val <= 500) {
										localEngineHPRange = [localEngineHPRange[0], val];
									}
								}}
								onchange={handleEngineHPCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Max"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>HP</span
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
						value={localEngineHPRange[0]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val < localEngineHPRange[1]) {
								localEngineHPRange = [val, localEngineHPRange[1]];
							}
						}}
						onchange={handleEngineHPCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={500}
						step={10}
						value={localEngineHPRange[1]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val > localEngineHPRange[0]) {
								localEngineHPRange = [localEngineHPRange[0], val];
							}
						}}
						onchange={handleEngineHPCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
			</div>
		</div>
	</Accordion.Content>
</Accordion.Item>
