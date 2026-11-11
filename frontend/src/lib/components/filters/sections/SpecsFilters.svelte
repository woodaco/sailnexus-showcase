<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { Ruler } from '@lucide/svelte';
	import { filterStore, FILTER_DEFAULTS } from '$lib/stores/filterStore.svelte';
	import { enumStore } from '$lib/stores/enumStore.svelte';
	import * as Accordion from '$lib/components/ui/accordion';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { getBoatSpecificationFilterOptions } from '$lib/services/filterOptionsService';
	import DualRangeSlider from './specs/DualRangeSlider.svelte';
	import CheckboxGroup from './specs/CheckboxGroup.svelte';

	interface Props {
		onFilterChange?: () => void;
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let { onFilterChange, mode = 'listings' }: Props = $props();

	const STANDARD_CONDITIONS = ['New', 'Excellent', 'Good', 'Fair', 'Poor'];

	// Canonical enum option lists come from the backend EnumMetadata endpoint
	// via enumStore (W6-4). Defaulting to derived values keeps the dropdowns
	// non-empty during the first paint while enumStore.loadEnums() resolves.
	// Free-form fields (Designer / Builder) stay listing-driven via the
	// FilterOptions API since they have no fixed enum on the backend.
	let categories = $derived(
		enumStore.getValues('BoatCategory').length > 0
			? enumStore.getValues('BoatCategory')
			: ['Cruiser', 'Racer', 'Catamaran', 'Trimaran', 'Motor Sailer']
	);
	let conditions = $state<string[]>(['New', 'Excellent', 'Good', 'Fair', 'Poor']);
	let hullTypes = $derived(
		enumStore.getValues('HullType').length > 0
			? enumStore.getValues('HullType')
			: ['Monohull', 'Catamaran', 'Trimaran']
	);
	let hullMaterials = $derived(
		enumStore.getValues('HullMaterial').length > 0
			? enumStore.getValues('HullMaterial')
			: ['Fiberglass', 'Steel', 'Aluminum', 'Wood', 'Composite', 'Ferro-cement', 'Carbon Fiber']
	);
	let rigTypes = $derived(
		enumStore.getValues('RigType').length > 0
			? enumStore.getValues('RigType')
			: ['Sloop', 'Cutter', 'Ketch', 'Yawl', 'Schooner', 'Gaff', 'Cat']
	);
	let keelTypes = $derived(
		enumStore.getValues('KeelType').length > 0
			? enumStore.getValues('KeelType')
			: [
				'Full Keel',
				'Fin Keel',
				'Wing Keel',
				'Bilge Keel',
				'Centerboard',
				'Swing Keel',
				'Bulb Keel',
				'Lifting Keel'
			]
	);
	let fuelTypes = $derived(
		enumStore.getValues('FuelType').length > 0
			? enumStore.getValues('FuelType')
			: ['Diesel', 'Gasoline', 'Electric', 'Hybrid', 'None (Sail Only)']
	);
	let designers = $state<string[]>([]);
	let builders = $state<string[]>([]);

	let localYearRange = $state<[number, number]>([...FILTER_DEFAULTS.yearRange]);
	let localLengthRange = $state<[number, number]>([...FILTER_DEFAULTS.lengthRange]);

	const currentYear = new Date().getFullYear();

	$effect(() => {
		const yearValue = filterStore.state.yearRange;
		const lengthValue = filterStore.state.lengthRange;
		if (yearValue) localYearRange = [...yearValue];
		if (lengthValue) localLengthRange = [...lengthValue];
	});

	onMount(async () => {
		// Warm the enum metadata cache so the $derived option lists above
		// switch from defaults to the canonical backend enum values.
		void enumStore.loadEnums();

		try {
			if (mode === 'listings') {
				const response = await apiService.getBoatListingFilterOptions();
				if (response.success && response.data) {
					if (response.data.conditions?.length) {
						const apiConditions = response.data.conditions;
						const normalized = apiConditions.filter((c: string) =>
							STANDARD_CONDITIONS.some((sc) => sc.toLowerCase() === c.toLowerCase())
						);
						conditions = normalized.length > 0 ? normalized : STANDARD_CONDITIONS;
					}
					if (response.data.designers?.length) designers = response.data.designers;
					if (response.data.builders?.length) builders = response.data.builders;
				}
			} else {
				const data = await getBoatSpecificationFilterOptions();
				if (data.designers) designers = data.designers;
				if (data.builders) builders = data.builders;
			}
		} catch (error) {
			logger.error('Failed to load filter options:', error);
		}
	});

	function handleYearCommit() {
		filterStore.setFilter('yearRange', [...localYearRange] as [number, number]);
		onFilterChange?.();
	}

	function handleLengthCommit() {
		filterStore.setFilter('lengthRange', [...localLengthRange] as [number, number]);
		onFilterChange?.();
	}

	type ArrayKey =
		| 'category'
		| 'condition'
		| 'hullMaterial'
		| 'rigType'
		| 'keelType'
		| 'fuelType'
		| 'hullType'
		| 'designer'
		| 'builder';

	function makeToggle(key: ArrayKey) {
		return (value: string, checked: boolean) => {
			const current = [...(filterStore.state[key] || [])];
			if (checked) {
				filterStore.setFilter(key, [...current, value]);
			} else {
				filterStore.setFilter(
					key,
					current.filter((v) => v !== value)
				);
			}
			onFilterChange?.();
		};
	}
</script>

<Accordion.Item
	value="specs"
	class="border border-border/40 rounded-xl overflow-hidden"
	data-testid="filter-section-specs"
>
	<Accordion.Trigger
		class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30"
	>
		<div class="flex items-center gap-2.5">
			<div class="p-1.5 rounded-lg bg-blue-500/10">
				<Ruler class="w-4 h-4 text-blue-600 dark:text-blue-400" />
			</div>
			<div class="flex-1 text-left">
				<span class="font-medium text-sm">Specifications</span>
				<div class="text-xs text-muted-foreground">Size & build details</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<DualRangeSlider
				label="Year Built"
				idPrefix="specs-year"
				min={1960}
				max={currentYear}
				bind:value={localYearRange}
				minPlaceholder="From"
				maxPlaceholder="To"
				minTestId="filter-year-min"
				maxTestId="filter-year-max"
				onCommit={handleYearCommit}
			/>

			<DualRangeSlider
				label="Length (ft)"
				idPrefix="specs-length"
				min={20}
				max={80}
				bind:value={localLengthRange}
				unit="ft"
				minTestId="filter-length-min"
				maxTestId="filter-length-max"
				onCommit={handleLengthCommit}
			/>

			<CheckboxGroup
				label="Category"
				labelId="category-group-label"
				options={categories}
				selected={filterStore.state.category}
				onToggle={makeToggle('category')}
				grid
			/>

			{#if mode === 'listings'}
				<CheckboxGroup
					label="Condition"
					labelId="condition-group-label"
					options={conditions}
					selected={filterStore.state.condition}
					onToggle={makeToggle('condition')}
				/>

				<CheckboxGroup
					label="Hull Material"
					labelId="hull-material-listings-label"
					options={hullMaterials}
					selected={filterStore.state.hullMaterial}
					onToggle={makeToggle('hullMaterial')}
					collapsible
					testId="filter-hull-material"
				/>

				<CheckboxGroup
					label="Rig Type"
					labelId="rig-type-listings-label"
					options={rigTypes}
					selected={filterStore.state.rigType}
					onToggle={makeToggle('rigType')}
					collapsible
					testId="filter-rig-type"
				/>

				<CheckboxGroup
					label="Keel Type"
					labelId="keel-type-listings-label"
					options={keelTypes}
					selected={filterStore.state.keelType}
					onToggle={makeToggle('keelType')}
					collapsible
				/>

				<CheckboxGroup
					label="Fuel Type"
					labelId="fuel-type-listings-label"
					options={fuelTypes}
					selected={filterStore.state.fuelType}
					onToggle={makeToggle('fuelType')}
				/>
			{/if}

			{#if mode === 'specifications'}
				<CheckboxGroup
					label="Hull Type"
					labelId="hull-type-group-label"
					options={hullTypes}
					selected={filterStore.state.hullType}
					onToggle={makeToggle('hullType')}
				/>

				<CheckboxGroup
					label="Hull Material"
					labelId="hull-material-specs-label"
					options={hullMaterials}
					selected={filterStore.state.hullMaterial}
					onToggle={makeToggle('hullMaterial')}
				/>

				<CheckboxGroup
					label="Rig Type"
					labelId="rig-type-group-label"
					options={rigTypes}
					selected={filterStore.state.rigType}
					onToggle={makeToggle('rigType')}
				/>

				<CheckboxGroup
					label="Keel Type"
					labelId="keel-type-group-label"
					options={keelTypes}
					selected={filterStore.state.keelType}
					onToggle={makeToggle('keelType')}
				/>

				{#if designers.length > 0}
					<CheckboxGroup
						label="Designer"
						labelId="designer-group-label"
						options={designers}
						selected={filterStore.state.designer}
						onToggle={makeToggle('designer')}
						collapsible
					/>
				{/if}

				{#if builders.length > 0}
					<CheckboxGroup
						label="Builder"
						labelId="builder-group-label"
						options={builders}
						selected={filterStore.state.builder}
						onToggle={makeToggle('builder')}
						collapsible
					/>
				{/if}
			{/if}
		</div>
	</Accordion.Content>
</Accordion.Item>
