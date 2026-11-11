<script lang="ts">
	import { Settings2 } from '@lucide/svelte';
	import { filterStore, FILTER_DEFAULTS } from '$lib/stores/filterStore.svelte';
	import * as Accordion from '$lib/components/ui/accordion';

	interface Props {
		onFilterChange?: () => void;
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let { onFilterChange, mode = 'listings', compact = false }: Props = $props();

	// Local slider states
	let localDisplacementRange = $state<[number, number]>([...FILTER_DEFAULTS.displacementRange]);
	let localDraftRange = $state<[number, number]>([...FILTER_DEFAULTS.draftRange]);
	let localBeamRange = $state<[number, number]>([...FILTER_DEFAULTS.beamRange]);

	// Sync from filterStore on init
	$effect(() => {
		const displacementValue = filterStore.state.displacementRange;
		const draftValue = filterStore.state.draftRange;
		const beamValue = filterStore.state.beamRange;
		if (displacementValue) localDisplacementRange = [...displacementValue];
		if (draftValue) localDraftRange = [...draftValue];
		if (beamValue) localBeamRange = [...beamValue];
	});

	function handleDisplacementCommit() {
		filterStore.setFilter('displacementRange', [...localDisplacementRange] as [number, number]);
		onFilterChange?.();
	}

	function handleDraftCommit() {
		filterStore.setFilter('draftRange', [...localDraftRange] as [number, number]);
		onFilterChange?.();
	}

	function handleBeamCommit() {
		filterStore.setFilter('beamRange', [...localBeamRange] as [number, number]);
		onFilterChange?.();
	}
</script>

<Accordion.Item value="advanced" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-slate-500/10 rounded-lg">
				<Settings2 class="w-4 h-4 text-slate-600 dark:text-slate-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Advanced Specs</span>
				<div class="text-xs text-muted-foreground">Displacement, draft, beam</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<!-- Displacement -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Displacement (lbs)</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="displacement-min">Minimum displacement</label>
						<div class="relative">
							<input
								id="displacement-min"
								type="number"
								min={0}
								max={localDisplacementRange[1]}
								step={1000}
								value={localDisplacementRange[0]}
								oninput={(e) => {
									const val = parseInt(e.currentTarget.value) || 0;
									if (val >= 0 && val < localDisplacementRange[1]) {
										localDisplacementRange = [val, localDisplacementRange[1]];
									}
								}}
								onchange={handleDisplacementCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Min"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>lbs</span
							>
						</div>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="displacement-max">Maximum displacement</label>
						<div class="relative">
							<input
								id="displacement-max"
								type="number"
								min={localDisplacementRange[0]}
								max={100000}
								step={1000}
								value={localDisplacementRange[1]}
								oninput={(e) => {
									const val = parseInt(e.currentTarget.value) || 100000;
									if (val > localDisplacementRange[0] && val <= 100000) {
										localDisplacementRange = [localDisplacementRange[0], val];
									}
								}}
								onchange={handleDisplacementCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Max"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>lbs</span
							>
						</div>
					</div>
				</div>
				<div class="flex gap-2 range-slider-track">
					<input
						type="range"
						min={0}
						max={100000}
						step={1000}
						value={localDisplacementRange[0]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val < localDisplacementRange[1]) {
								localDisplacementRange = [val, localDisplacementRange[1]];
							}
						}}
						onchange={handleDisplacementCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={100000}
						step={1000}
						value={localDisplacementRange[1]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val > localDisplacementRange[0]) {
								localDisplacementRange = [localDisplacementRange[0], val];
							}
						}}
						onchange={handleDisplacementCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
			</div>

			<!-- Draft -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Draft (ft)</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="draft-min">Minimum draft</label>
						<div class="relative">
							<input
								id="draft-min"
								type="number"
								min={0}
								max={localDraftRange[1]}
								step={0.5}
								value={localDraftRange[0]}
								oninput={(e) => {
									const val = parseFloat(e.currentTarget.value) || 0;
									if (val >= 0 && val < localDraftRange[1]) {
										localDraftRange = [val, localDraftRange[1]];
									}
								}}
								onchange={handleDraftCommit}
								class="w-full px-2 py-1.5 pr-5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Min"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>ft</span
							>
						</div>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="draft-max">Maximum draft</label>
						<div class="relative">
							<input
								id="draft-max"
								type="number"
								min={localDraftRange[0]}
								max={15}
								step={0.5}
								value={localDraftRange[1]}
								oninput={(e) => {
									const val = parseFloat(e.currentTarget.value) || 15;
									if (val > localDraftRange[0] && val <= 15) {
										localDraftRange = [localDraftRange[0], val];
									}
								}}
								onchange={handleDraftCommit}
								class="w-full px-2 py-1.5 pr-5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Max"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>ft</span
							>
						</div>
					</div>
				</div>
				<div class="flex gap-2 range-slider-track">
					<input
						type="range"
						min={0}
						max={15}
						step={0.5}
						value={localDraftRange[0]}
						oninput={(e) => {
							const val = parseFloat(e.currentTarget.value);
							if (val < localDraftRange[1]) {
								localDraftRange = [val, localDraftRange[1]];
							}
						}}
						onchange={handleDraftCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={15}
						step={0.5}
						value={localDraftRange[1]}
						oninput={(e) => {
							const val = parseFloat(e.currentTarget.value);
							if (val > localDraftRange[0]) {
								localDraftRange = [localDraftRange[0], val];
							}
						}}
						onchange={handleDraftCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
			</div>

			<!-- Beam -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Beam (ft)</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="beam-min">Minimum beam</label>
						<div class="relative">
							<input
								id="beam-min"
								type="number"
								min={0}
								max={localBeamRange[1]}
								step={0.5}
								value={localBeamRange[0]}
								oninput={(e) => {
									const val = parseFloat(e.currentTarget.value) || 0;
									if (val >= 0 && val < localBeamRange[1]) {
										localBeamRange = [val, localBeamRange[1]];
									}
								}}
								onchange={handleBeamCommit}
								class="w-full px-2 py-1.5 pr-5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Min"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>ft</span
							>
						</div>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="beam-max">Maximum beam</label>
						<div class="relative">
							<input
								id="beam-max"
								type="number"
								min={localBeamRange[0]}
								max={30}
								step={0.5}
								value={localBeamRange[1]}
								oninput={(e) => {
									const val = parseFloat(e.currentTarget.value) || 30;
									if (val > localBeamRange[0] && val <= 30) {
										localBeamRange = [localBeamRange[0], val];
									}
								}}
								onchange={handleBeamCommit}
								class="w-full px-2 py-1.5 pr-5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Max"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>ft</span
							>
						</div>
					</div>
				</div>
				<div class="flex gap-2 range-slider-track">
					<input
						type="range"
						min={0}
						max={30}
						step={0.5}
						value={localBeamRange[0]}
						oninput={(e) => {
							const val = parseFloat(e.currentTarget.value);
							if (val < localBeamRange[1]) {
								localBeamRange = [val, localBeamRange[1]];
							}
						}}
						onchange={handleBeamCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={30}
						step={0.5}
						value={localBeamRange[1]}
						oninput={(e) => {
							const val = parseFloat(e.currentTarget.value);
							if (val > localBeamRange[0]) {
								localBeamRange = [localBeamRange[0], val];
							}
						}}
						onchange={handleBeamCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
			</div>
		</div>
	</Accordion.Content>
</Accordion.Item>
