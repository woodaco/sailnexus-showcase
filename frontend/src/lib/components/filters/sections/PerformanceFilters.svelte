<script lang="ts">
	import { Activity, Target } from '@lucide/svelte';
	import { filterStore, FILTER_DEFAULTS } from '$lib/stores/filterStore.svelte';
	import { enumStore } from '$lib/stores/enumStore.svelte';
	import { Checkbox } from '$lib/components/ui/checkbox';
	import * as Accordion from '$lib/components/ui/accordion';
	import { onMount } from 'svelte';

	interface Props {
		onFilterChange?: () => void;
		compact?: boolean;
	}

	let { onFilterChange, compact = false }: Props = $props();

	// Local slider states
	let localPHRFRange = $state<[number, number]>([...FILTER_DEFAULTS.phrfRange]);
	let localHullSpeedRange = $state<[number, number]>([...FILTER_DEFAULTS.hullSpeedRange]);
	let localCapsizeScreeningRange = $state<[number, number]>([
		...FILTER_DEFAULTS.capsizeScreeningRange
	]);
	let localSailAreaRange = $state<[number, number]>([...FILTER_DEFAULTS.sailAreaRange]);

	// Filter options. Backend EnumMetadata is the source of truth for
	// HullMaterial / CECategory / BuildQuality; the hard-coded defaults below
	// keep the UI usable during the very first render before enumStore loads.
	onMount(() => {
		void enumStore.loadEnums();
	});
	const ceCategories = $derived(
		enumStore.getValues('CECategory').length > 0
			? enumStore.getValues('CECategory')
			: ['A (Ocean)', 'B (Offshore)', 'C (Inshore)', 'D (Sheltered)']
	);
	const buildQualities = $derived(
		enumStore.getValues('BuildQuality').length > 0
			? enumStore.getValues('BuildQuality')
			: ['Production', 'Semi-Custom', 'Custom']
	);
	const hullMaterials = $derived(
		enumStore.getValues('HullMaterial').length > 0
			? enumStore.getValues('HullMaterial')
			: ['Fiberglass', 'Steel', 'Aluminum', 'Wood', 'Composite', 'Ferro-cement', 'Carbon Fiber']
	);

	// Sync from filterStore on init
	$effect(() => {
		const phrfValue = filterStore.state.phrfRange;
		const hullSpeedValue = filterStore.state.hullSpeedRange;
		const capsizeValue = filterStore.state.capsizeScreeningRange;
		const sailAreaValue = filterStore.state.sailAreaRange;
		if (phrfValue) localPHRFRange = [...phrfValue];
		if (hullSpeedValue) localHullSpeedRange = [...hullSpeedValue];
		if (capsizeValue) localCapsizeScreeningRange = [...capsizeValue];
		if (sailAreaValue) localSailAreaRange = [...sailAreaValue];
	});

	function handlePHRFCommit() {
		filterStore.setFilter('phrfRange', [...localPHRFRange] as [number, number]);
		onFilterChange?.();
	}

	function handleHullSpeedCommit() {
		filterStore.setFilter('hullSpeedRange', [...localHullSpeedRange] as [number, number]);
		onFilterChange?.();
	}

	function handleCapsizeScreeningCommit() {
		filterStore.setFilter(
			'capsizeScreeningRange',
			[...localCapsizeScreeningRange] as [number, number]
		);
		onFilterChange?.();
	}

	function handleSailAreaCommit() {
		filterStore.setFilter('sailAreaRange', [...localSailAreaRange] as [number, number]);
		onFilterChange?.();
	}

	function toggleCECategory(category: string, checked: boolean) {
		const current = [...filterStore.state.ceCategory];
		if (checked) {
			filterStore.setFilter('ceCategory', [...current, category]);
		} else {
			filterStore.setFilter(
				'ceCategory',
				current.filter((c) => c !== category)
			);
		}
		onFilterChange?.();
	}

	function toggleBuildQuality(quality: string, checked: boolean) {
		const current = [...filterStore.state.buildQuality];
		if (checked) {
			filterStore.setFilter('buildQuality', [...current, quality]);
		} else {
			filterStore.setFilter(
				'buildQuality',
				current.filter((q) => q !== quality)
			);
		}
		onFilterChange?.();
	}

	function toggleHullMaterial(material: string, checked: boolean) {
		const current = [...filterStore.state.hullMaterial];
		if (checked) {
			filterStore.setFilter('hullMaterial', [...current, material]);
		} else {
			filterStore.setFilter(
				'hullMaterial',
				current.filter((m) => m !== material)
			);
		}
		onFilterChange?.();
	}
</script>

<!-- Performance Metrics -->
<Accordion.Item value="performance" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-pink-500/10 rounded-lg">
				<Activity class="w-4 h-4 text-pink-600 dark:text-pink-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Performance</span>
				<div class="text-xs text-muted-foreground">PHRF, speed & safety</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<!-- PHRF Rating -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>PHRF Rating</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="phrf-min">Minimum PHRF rating</label>
						<input
							id="phrf-min"
							type="number"
							min={0}
							max={localPHRFRange[1]}
							step={5}
							value={localPHRFRange[0]}
							oninput={(e) => {
								const val = parseInt(e.currentTarget.value) || 0;
								if (val >= 0 && val < localPHRFRange[1]) {
									localPHRFRange = [val, localPHRFRange[1]];
								}
							}}
							onchange={handlePHRFCommit}
							class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
							placeholder="Min"
						/>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="phrf-max">Maximum PHRF rating</label>
						<input
							id="phrf-max"
							type="number"
							min={localPHRFRange[0]}
							max={300}
							step={5}
							value={localPHRFRange[1]}
							oninput={(e) => {
								const val = parseInt(e.currentTarget.value) || 300;
								if (val > localPHRFRange[0] && val <= 300) {
									localPHRFRange = [localPHRFRange[0], val];
								}
							}}
							onchange={handlePHRFCommit}
							class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
							placeholder="Max"
						/>
					</div>
				</div>
				<div class="flex gap-2 range-slider-track">
					<input
						type="range"
						min={0}
						max={300}
						step={5}
						value={localPHRFRange[0]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val < localPHRFRange[1]) {
								localPHRFRange = [val, localPHRFRange[1]];
							}
						}}
						onchange={handlePHRFCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={300}
						step={5}
						value={localPHRFRange[1]}
						oninput={(e) => {
							const val = parseInt(e.currentTarget.value);
							if (val > localPHRFRange[0]) {
								localPHRFRange = [localPHRFRange[0], val];
							}
						}}
						onchange={handlePHRFCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
				<p class="text-xs text-muted-foreground">Lower = faster</p>
			</div>

			<!-- Hull Speed -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Hull Speed (knots)</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="hull-speed-min">Minimum hull speed</label>
						<div class="relative">
							<input
								id="hull-speed-min"
								type="number"
								min={0}
								max={localHullSpeedRange[1]}
								step={0.5}
								value={localHullSpeedRange[0]}
								oninput={(e) => {
									const val = parseFloat(e.currentTarget.value) || 0;
									if (val >= 0 && val < localHullSpeedRange[1]) {
										localHullSpeedRange = [val, localHullSpeedRange[1]];
									}
								}}
								onchange={handleHullSpeedCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Min"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>kts</span
							>
						</div>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="hull-speed-max">Maximum hull speed</label>
						<div class="relative">
							<input
								id="hull-speed-max"
								type="number"
								min={localHullSpeedRange[0]}
								max={15}
								step={0.5}
								value={localHullSpeedRange[1]}
								oninput={(e) => {
									const val = parseFloat(e.currentTarget.value) || 15;
									if (val > localHullSpeedRange[0] && val <= 15) {
										localHullSpeedRange = [localHullSpeedRange[0], val];
									}
								}}
								onchange={handleHullSpeedCommit}
								class="w-full px-2 py-1.5 pr-7 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Max"
							/>
							<span
								class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>kts</span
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
						value={localHullSpeedRange[0]}
						oninput={(e) => {
							const val = parseFloat(e.currentTarget.value);
							if (val < localHullSpeedRange[1]) {
								localHullSpeedRange = [val, localHullSpeedRange[1]];
							}
						}}
						onchange={handleHullSpeedCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={15}
						step={0.5}
						value={localHullSpeedRange[1]}
						oninput={(e) => {
							const val = parseFloat(e.currentTarget.value);
							if (val > localHullSpeedRange[0]) {
								localHullSpeedRange = [localHullSpeedRange[0], val];
							}
						}}
						onchange={handleHullSpeedCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
			</div>

			<!-- Capsize Screening -->
			<div class="space-y-2">
				<div class="text-sm font-medium">
					<span>Capsize Screening</span>
				</div>
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="capsize-min">Minimum capsize screening</label>
						<input
							id="capsize-min"
							type="number"
							min={0}
							max={localCapsizeScreeningRange[1]}
							step={0.1}
							value={localCapsizeScreeningRange[0]}
							oninput={(e) => {
								const val = parseFloat(e.currentTarget.value) || 0;
								if (val >= 0 && val < localCapsizeScreeningRange[1]) {
									localCapsizeScreeningRange = [val, localCapsizeScreeningRange[1]];
								}
							}}
							onchange={handleCapsizeScreeningCommit}
							class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
							placeholder="Min"
						/>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="capsize-max">Maximum capsize screening</label>
						<input
							id="capsize-max"
							type="number"
							min={localCapsizeScreeningRange[0]}
							max={3}
							step={0.1}
							value={localCapsizeScreeningRange[1]}
							oninput={(e) => {
								const val = parseFloat(e.currentTarget.value) || 3;
								if (val > localCapsizeScreeningRange[0] && val <= 3) {
									localCapsizeScreeningRange = [localCapsizeScreeningRange[0], val];
								}
							}}
							onchange={handleCapsizeScreeningCommit}
							class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
							placeholder="Max"
						/>
					</div>
				</div>
				<div class="flex gap-2 range-slider-track">
					<input
						type="range"
						min={0}
						max={3}
						step={0.1}
						value={localCapsizeScreeningRange[0]}
						oninput={(e) => {
							const val = parseFloat(e.currentTarget.value);
							if (val < localCapsizeScreeningRange[1]) {
								localCapsizeScreeningRange = [val, localCapsizeScreeningRange[1]];
							}
						}}
						onchange={handleCapsizeScreeningCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
					<input
						type="range"
						min={0}
						max={3}
						step={0.1}
						value={localCapsizeScreeningRange[1]}
						oninput={(e) => {
							const val = parseFloat(e.currentTarget.value);
							if (val > localCapsizeScreeningRange[0]) {
								localCapsizeScreeningRange = [localCapsizeScreeningRange[0], val];
							}
						}}
						onchange={handleCapsizeScreeningCommit}
						class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
					/>
				</div>
				<p class="text-xs text-muted-foreground">Lower = safer (&lt;2.0 recommended for offshore)</p>
			</div>

			<!-- Sail Area -->
			{#if !compact}
				<div class="space-y-2">
					<div class="text-sm font-medium">
						<span>Sail Area (sq ft)</span>
					</div>
					<div class="flex items-center gap-2 text-sm">
						<div class="flex-1">
							<label class="sr-only" for="sail-area-min">Minimum sail area</label>
							<div class="relative">
								<input
									id="sail-area-min"
									type="number"
									min={0}
									max={localSailAreaRange[1]}
									step={50}
									value={localSailAreaRange[0]}
									oninput={(e) => {
										const val = parseInt(e.currentTarget.value) || 0;
										if (val >= 0 && val < localSailAreaRange[1]) {
											localSailAreaRange = [val, localSailAreaRange[1]];
										}
									}}
									onchange={handleSailAreaCommit}
									class="w-full px-2 py-1.5 pr-8 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
									placeholder="Min"
								/>
								<span
									class="absolute right-1 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
									>ft²</span
								>
							</div>
						</div>
						<span class="text-muted-foreground">—</span>
						<div class="flex-1">
							<label class="sr-only" for="sail-area-max">Maximum sail area</label>
							<div class="relative">
								<input
									id="sail-area-max"
									type="number"
									min={localSailAreaRange[0]}
									max={2000}
									step={50}
									value={localSailAreaRange[1]}
									oninput={(e) => {
										const val = parseInt(e.currentTarget.value) || 2000;
										if (val > localSailAreaRange[0] && val <= 2000) {
											localSailAreaRange = [localSailAreaRange[0], val];
										}
									}}
									onchange={handleSailAreaCommit}
									class="w-full px-2 py-1.5 pr-8 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
									placeholder="Max"
								/>
								<span
									class="absolute right-1 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
									>ft²</span
								>
							</div>
						</div>
					</div>
					<div class="flex gap-2 range-slider-track">
						<input
							type="range"
							min={0}
							max={2000}
							step={50}
							value={localSailAreaRange[0]}
							oninput={(e) => {
								const val = parseInt(e.currentTarget.value);
								if (val < localSailAreaRange[1]) {
									localSailAreaRange = [val, localSailAreaRange[1]];
								}
							}}
							onchange={handleSailAreaCommit}
							class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
						/>
						<input
							type="range"
							min={0}
							max={2000}
							step={50}
							value={localSailAreaRange[1]}
							oninput={(e) => {
								const val = parseInt(e.currentTarget.value);
								if (val > localSailAreaRange[0]) {
									localSailAreaRange = [localSailAreaRange[0], val];
								}
							}}
							onchange={handleSailAreaCommit}
							class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
						/>
					</div>
				</div>
			{/if}

			<!-- CE Category -->
			<div class="space-y-2">
				<span class="text-sm font-medium" id="ce-category-label">CE Category</span>
				<div class="space-y-2" role="group" aria-labelledby="ce-category-label">
					{#each ceCategories as category}
						<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
							<Checkbox
								checked={filterStore.state.ceCategory.includes(category)}
								onCheckedChange={(checked) => toggleCECategory(category, checked === true)}
							/>
							<span class="text-sm">{category}</span>
						</label>
					{/each}
				</div>
			</div>

			<!-- Build Quality -->
			<div class="space-y-2">
				<span class="text-sm font-medium" id="build-quality-label">Build Quality</span>
				<div class="space-y-2" role="group" aria-labelledby="build-quality-label">
					{#each buildQualities as quality}
						<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
							<Checkbox
								checked={filterStore.state.buildQuality.includes(quality)}
								onCheckedChange={(checked) => toggleBuildQuality(quality, checked === true)}
							/>
							<span class="text-sm">{quality}</span>
						</label>
					{/each}
				</div>
			</div>
		</div>
	</Accordion.Content>
</Accordion.Item>

<!-- Hull Material (Specifications only) -->
<Accordion.Item value="hull-material-specs" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-amber-500/10 rounded-lg">
				<Target class="w-4 h-4 text-amber-600 dark:text-amber-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Hull Material</span>
				<div class="text-xs text-muted-foreground">Construction material</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-2">
			{#each hullMaterials as material}
				<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
					<Checkbox
						checked={filterStore.state.hullMaterial.includes(material)}
						onCheckedChange={(checked) => toggleHullMaterial(material, checked === true)}
					/>
					<span class="text-sm">{material}</span>
				</label>
			{/each}
		</div>
	</Accordion.Content>
</Accordion.Item>
