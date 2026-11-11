<script lang="ts">
	import { DollarSign } from '@lucide/svelte';
	import { formatPriceCompact } from '$lib/utils/boat';
	import { filterStore, FILTER_DEFAULTS } from '$lib/stores/filterStore.svelte';
	import * as Button from '$lib/components/ui/button';
	import * as Accordion from '$lib/components/ui/accordion';
	import Badge from '$lib/components/ui/badge/badge.svelte';

	interface Props {
		onFilterChange?: () => void;
		compact?: boolean;
	}

	let { onFilterChange, compact = false }: Props = $props();

	const PRICE_MIN = 0;
	const PRICE_MAX = 5_000_000;
	const PRICE_INPUT_STEP = 1_000;
	const PRICE_SLIDER_STEP = 10_000;

	// Local slider state (prevents infinite loops with range inputs)
	let localPriceRange = $state<[number, number]>([...FILTER_DEFAULTS.priceRange]);

	// Sync from filterStore on init
	$effect(() => {
		const storeValue = filterStore.state.priceRange;
		if (storeValue) {
			localPriceRange = [...storeValue];
		}
	});

	const formatCurrency = (value: number) => formatPriceCompact(value);

	function handleMinInput(e: Event) {
		const val = parseInt((e.target as HTMLInputElement).value) || 0;
		if (val >= 0 && val < localPriceRange[1]) {
			localPriceRange = [val, localPriceRange[1]];
		}
	}

	function handleMaxInput(e: Event) {
		const val = parseInt((e.target as HTMLInputElement).value) || 0;
		if (val > localPriceRange[0]) {
			localPriceRange = [localPriceRange[0], val];
		}
	}

	function handleCommit() {
		filterStore.setFilter('priceRange', [...localPriceRange] as [number, number]);
		onFilterChange?.();
	}

	function setQuickRange(min: number, max: number) {
		localPriceRange = [min, max];
		filterStore.setFilter('priceRange', [min, max] as [number, number]);
		onFilterChange?.();
	}

	// Check if price range is modified from default
	let isModified = $derived(
		localPriceRange[0] > FILTER_DEFAULTS.priceRange[0] ||
			localPriceRange[1] < FILTER_DEFAULTS.priceRange[1]
	);
</script>

<Accordion.Item value="price" class="border border-border/40 rounded-xl overflow-hidden" data-testid="filter-section-price">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-2.5">
			<div class="p-1.5 rounded-lg bg-green-500/10">
				<DollarSign class="w-4 h-4 text-green-600 dark:text-green-400" />
			</div>
			<div class="flex-1 text-left">
				<span class="font-medium text-sm">Price Range</span>
				<div class="text-xs text-muted-foreground">Set your budget</div>
			</div>
			{#if isModified}
				<Badge variant="secondary" class="ml-2 text-xs">
					{formatCurrency(localPriceRange[0])} - {formatCurrency(localPriceRange[1])}
				</Badge>
			{/if}
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<div class="space-y-2">
				<!-- Manual input fields for min/max price -->
				<div class="flex items-center gap-2 text-sm">
					<div class="flex-1">
						<label class="sr-only" for="price-min-input">Minimum price</label>
						<div class="relative">
							<span class="absolute left-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>$</span
							>
							<input
								id="price-min-input"
								type="number"
								min={PRICE_MIN}
								max={localPriceRange[1]}
								step={PRICE_INPUT_STEP}
								value={localPriceRange[0]}
								oninput={handleMinInput}
								onchange={handleCommit}
								class="w-full pl-5 pr-2 py-1.5 text-xs border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Min"
								data-testid="filter-price-min"
							/>
						</div>
					</div>
					<span class="text-muted-foreground">—</span>
					<div class="flex-1">
						<label class="sr-only" for="price-max-input">Maximum price</label>
						<div class="relative">
							<span class="absolute left-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs"
								>$</span
							>
							<input
								id="price-max-input"
								type="number"
								min={localPriceRange[0]}
								max={PRICE_MAX}
								step={PRICE_INPUT_STEP}
								value={localPriceRange[1]}
								oninput={handleMaxInput}
								onchange={handleCommit}
								class="w-full pl-5 pr-2 py-1.5 text-xs border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
								placeholder="Max"
								data-testid="filter-price-max"
							/>
						</div>
					</div>
				</div>

				<!-- Range sliders -->
				<div class="relative pt-1 range-slider-track">
					<div class="flex gap-2">
						<input
							type="range"
							min={PRICE_MIN}
							max={PRICE_MAX}
							step={PRICE_SLIDER_STEP}
							value={localPriceRange[0]}
							oninput={(e) => {
								const val = parseInt(e.currentTarget.value);
								if (val < localPriceRange[1]) {
									localPriceRange = [val, localPriceRange[1]];
								}
							}}
							onchange={handleCommit}
							class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
						/>
						<input
							type="range"
							min={PRICE_MIN}
							max={PRICE_MAX}
							step={PRICE_SLIDER_STEP}
							value={localPriceRange[1]}
							oninput={(e) => {
								const val = parseInt(e.currentTarget.value);
								if (val > localPriceRange[0]) {
									localPriceRange = [localPriceRange[0], val];
								}
							}}
							onchange={handleCommit}
							class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
						/>
					</div>
				</div>
			</div>

			<!-- Quick Price Ranges -->
			{#if !compact}
				<div class="grid grid-cols-2 gap-2">
					<Button.Root
						variant="outline"
						size="sm"
						onclick={() => setQuickRange(0, 100000)}
						class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
					>
						Under $100K
					</Button.Root>
					<Button.Root
						variant="outline"
						size="sm"
						onclick={() => setQuickRange(100000, 250000)}
						class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
					>
						$100K - $250K
					</Button.Root>
					<Button.Root
						variant="outline"
						size="sm"
						onclick={() => setQuickRange(250000, 500000)}
						class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
					>
						$250K - $500K
					</Button.Root>
					<Button.Root
						variant="outline"
						size="sm"
						onclick={() => setQuickRange(500000, 5000000)}
						class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
					>
						$500K+
					</Button.Root>
				</div>
			{/if}
		</div>
	</Accordion.Content>
</Accordion.Item>
