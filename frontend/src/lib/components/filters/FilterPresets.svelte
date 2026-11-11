<script lang="ts">
	import { Anchor, Ship, Compass, Home, DollarSign, Waves, Zap, Heart } from '@lucide/svelte';
	import { filterStore, type FilterState } from '$lib/stores/filterStore.svelte';

	interface Preset {
		id: string;
		name: string;
		description: string;
		icon: typeof Anchor;
		filters: Partial<FilterState>;
		mode?: 'listings' | 'specifications';
	}

	interface Props {
		mode?: 'listings' | 'specifications';
		onApply?: (preset: Preset) => void;
		onFilterChange?: () => void;
		compact?: boolean;
	}

	let {
		mode = 'listings',
		onApply,
		onFilterChange
	}: Props = $props();

	// Preset configurations
	const listingsPresets: Preset[] = [
		{
			id: 'cruising',
			name: 'Cruising Boats',
			description: 'Blue water capable, comfortable for extended voyages',
			icon: Compass,
			filters: {
				blueWater: true,
				lengthRange: [35, 55] as [number, number],
				minComfortRating: 6,
			},
		},
		{
			id: 'racing',
			name: 'Racing Boats',
			description: 'Performance-oriented sailboats for racing',
			icon: Zap,
			filters: {
				category: ['Racer', 'Racer-Cruiser'],
				lengthRange: [25, 45] as [number, number],
			},
		},
		{
			id: 'liveaboard',
			name: 'Live-aboard',
			description: 'Spacious boats suitable for living aboard',
			icon: Home,
			filters: {
				lengthRange: [38, 60] as [number, number],
				minBerths: 4,
				minCabins: 2,
				minHeads: 1,
			},
		},
		{
			id: 'budget',
			name: 'Budget Friendly',
			description: 'Great deals under $75,000',
			icon: DollarSign,
			filters: {
				priceRange: [0, 75000] as [number, number],
				dealsOnly: true,
			},
		},
		{
			id: 'bluewater',
			name: 'Blue Water Ready',
			description: 'Ocean-capable with high safety ratings',
			icon: Waves,
			filters: {
				blueWater: true,
				minBlueWaterRating: 7,
			},
		},
		{
			id: 'family',
			name: 'Family Cruiser',
			description: 'Comfortable and safe for family sailing',
			icon: Heart,
			filters: {
				lengthRange: [32, 48] as [number, number],
				minBerths: 4,
				minCabins: 2,
				minComfortRating: 5,
			},
		},
		{
			id: 'deals',
			name: 'Hot Deals',
			description: 'Recently reduced prices and great values',
			icon: DollarSign,
			filters: {
				recentlyReduced: true,
				minDealScore: 70,
			},
		},
		{
			id: 'new-listings',
			name: 'New Listings',
			description: 'Just listed in the past week',
			icon: Ship,
			filters: {
				daysOnMarket: 7,
				sortBy: 'newest',
			},
		},
	];

	const specificationsPresets: Preset[] = [
		{
			id: 'classic-cruisers',
			name: 'Classic Cruisers',
			description: 'Proven designs from renowned builders',
			icon: Anchor,
			filters: {
				category: ['Cruiser'],
				yearRange: [1970, 1995] as [number, number],
				hullMaterial: ['Fiberglass'],
			},
		},
		{
			id: 'modern-performance',
			name: 'Modern Performance',
			description: 'Contemporary designs with high SA/D ratios',
			icon: Zap,
			filters: {
				yearRange: [2010, new Date().getFullYear()] as [number, number],
			},
		},
		{
			id: 'pocket-cruisers',
			name: 'Pocket Cruisers',
			description: 'Compact but capable boats under 30 feet',
			icon: Ship,
			filters: {
				lengthRange: [22, 30] as [number, number],
				minBerths: 2,
			},
		},
		{
			id: 'offshore',
			name: 'Offshore Designs',
			description: 'Built for extended blue water passages',
			icon: Compass,
			filters: {
				blueWater: true,
				lengthRange: [36, 60] as [number, number],
			},
		},
		{
			id: 'multihull',
			name: 'Multihulls',
			description: 'Catamarans and trimarans',
			icon: Waves,
			filters: {
				hullType: ['Catamaran', 'Trimaran'],
			},
		},
	];

	let presets = $derived(mode === 'listings' ? listingsPresets : specificationsPresets);

	function handleApply(preset: Preset) {
		// Toggle behavior: clicking the currently-active preset clears it instead
		// of re-applying. Fixes "Hot Deals doesn't toggle off" (T-0451 A) — without
		// this, an active preset becomes a one-way switch that strands the user
		// at "0 listings" with no obvious reset path.
		if (activePresetId === preset.id) {
			filterStore.resetFilters();
		} else {
			filterStore.applyPreset(preset.filters);
		}
		onApply?.(preset);
		onFilterChange?.();
	}

	let activePresetId = $derived.by(() => {
		const state = filterStore.state;

		// Check each preset to see if it matches current filters
		for (const preset of presets) {
			let matches = true;

			for (const [key, value] of Object.entries(preset.filters)) {
				const stateValue = state[key as keyof FilterState];

				if (Array.isArray(value) && Array.isArray(stateValue)) {
					// Compare arrays
					if (value.length !== stateValue.length || !value.every((v, i) => v === stateValue[i])) {
						matches = false;
						break;
					}
				} else if (value !== stateValue) {
					matches = false;
					break;
				}
			}

			if (matches && filterStore.filterCount > 0) {
				return preset.id;
			}
		}

		return null;
	});
</script>

<!-- Filter Presets - Vertical Stack Layout for 340px Sidebar -->
<div class="space-y-2">
	<div class="text-xs font-medium text-muted-foreground uppercase tracking-wide">
		Quick Filters
	</div>
	<div class="flex flex-col gap-1.5">
		{#each presets as preset (preset.id)}
			{@const isActive = activePresetId === preset.id}
			{@const PresetIcon = preset.icon}
			<button
				type="button"
				class="flex items-center gap-2.5 w-full px-3 py-2 rounded-lg text-left text-sm
					border transition-colors duration-150
					{isActive
						? 'bg-primary text-primary-foreground border-primary shadow-sm'
						: 'bg-card/50 border-border/40 hover:bg-primary/10 hover:border-primary/40'}"
				onclick={() => handleApply(preset)}
				title={preset.description}
				aria-label={`Apply filter preset: ${preset.name}`}
				aria-pressed={isActive}
			>
				<div class="flex-shrink-0 {isActive ? '' : 'text-primary'}">
					<PresetIcon class="h-4 w-4" />
				</div>
				<span class="font-medium">{preset.name}</span>
			</button>
		{/each}
	</div>
</div>
