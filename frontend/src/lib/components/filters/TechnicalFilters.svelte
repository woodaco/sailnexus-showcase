<script lang="ts">
	import { Gauge, Activity, Waves, TrendingUp, Scale, Settings } from '@lucide/svelte';
	import { filterStore, FILTER_DEFAULTS, type FilterState } from '$lib/stores/filterStore.svelte';
	import * as Slider from '$lib/components/ui/slider';
	import * as Accordion from '$lib/components/ui/accordion';
	import Badge from '$lib/components/ui/badge/badge.svelte';

	interface Props {
		onFilterChange?: () => void;
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let { onFilterChange, mode = 'listings', compact = false }: Props = $props();

	// Technical filter definitions
	const technicalFilters = [
		{
			key: 'hullSpeedRange',
			label: 'Hull Speed',
			description: 'Theoretical maximum speed (knots)',
			icon: Gauge,
			min: 0,
			max: 15,
			step: 0.5,
			unit: 'kt',
			defaultRange: FILTER_DEFAULTS.hullSpeedRange,
		},
		{
			key: 'capsizeScreeningRange',
			label: 'Capsize Screening Value',
			description: 'Lower is safer (< 2.0 for offshore)',
			icon: Waves,
			min: 0,
			max: 3,
			step: 0.1,
			unit: '',
			defaultRange: FILTER_DEFAULTS.capsizeScreeningRange,
			inverted: true, // Lower is better
		},
		{
			key: 'displacementRange',
			label: 'Displacement',
			description: 'Boat weight in pounds',
			icon: Scale,
			min: 0,
			max: 100000,
			step: 1000,
			unit: 'lbs',
			defaultRange: FILTER_DEFAULTS.displacementRange,
			format: (v: number) => v >= 1000 ? `${(v / 1000).toFixed(0)}k` : v.toString(),
		}
	];

	// Specs-only filters (PHRF, SA/D ratio)
	const specsOnlyFilters = [
		{
			key: 'phrfRange',
			label: 'PHRF Rating',
			description: 'Performance handicap (lower = faster)',
			icon: TrendingUp,
			min: 0,
			max: 300,
			step: 5,
			unit: '',
			defaultRange: FILTER_DEFAULTS.phrfRange,
			inverted: true,
		},
		{
			key: 'saDisplacementRatioRange',
			label: 'SA/D Ratio',
			description: 'Sail area to displacement (higher = faster)',
			icon: Activity,
			min: 0,
			max: 30,
			step: 0.5,
			unit: '',
			defaultRange: FILTER_DEFAULTS.saDisplacementRatioRange,
		},
	];

	// Combine filters based on mode
	let activeFilters = $derived(
		mode === 'specifications'
			? [...technicalFilters, ...specsOnlyFilters]
			: technicalFilters
	);

	// Local slider states
	let localValues = $state<Record<string, [number, number]>>({});

	// Initialize local values from filterStore
	$effect(() => {
		const newValues: Record<string, [number, number]> = {};
		for (const filter of activeFilters) {
			const storeValue = filterStore.state[filter.key as keyof typeof filterStore.state] as [number, number] | undefined;
			newValues[filter.key] = storeValue ? [...storeValue] : [...filter.defaultRange as [number, number]];
		}
		localValues = newValues;
	});

	function handleSliderChange(key: string, value: number[]) {
		localValues = {
			...localValues,
			[key]: [value[0], value[1]] as [number, number]
		};
	}

	function handleSliderCommit(key: string) {
		const filter = activeFilters.find(f => f.key === key);
		if (!filter) return;

		const value = localValues[key];
		const defaultRange = filter.defaultRange as [number, number];
		const filterKey = key as keyof FilterState;

		// Only set if changed from default
		if (value[0] !== defaultRange[0] || value[1] !== defaultRange[1]) {
			filterStore.setFilter(filterKey, value as FilterState[typeof filterKey]);
		} else {
			filterStore.setFilter(filterKey, [...defaultRange] as FilterState[typeof filterKey]);
		}
		onFilterChange?.();
	}

	function isRangeModified(key: string, defaultRange: [number, number]): boolean {
		const value = localValues[key];
		if (!value) return false;
		return value[0] !== defaultRange[0] || value[1] !== defaultRange[1];
	}

	function formatValue(value: number, filter: typeof technicalFilters[0]): string {
		if (filter.format) {
			return filter.format(value);
		}
		return filter.step < 1 ? value.toFixed(1) : value.toString();
	}
</script>

<Accordion.Item value="technical" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-indigo-500/10 rounded-lg">
				<Settings class="w-4 h-4 text-indigo-600 dark:text-indigo-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Technical Specs</span>
				<div class="text-xs text-muted-foreground">Performance metrics</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-6">
			{#each activeFilters as filter (filter.key)}
				{@const value = localValues[filter.key] || filter.defaultRange}
				{@const isModified = isRangeModified(filter.key, filter.defaultRange as [number, number])}
				{@const FilterIcon = filter.icon}
				<div class="space-y-3">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-2">
							<FilterIcon class="h-4 w-4 text-muted-foreground" />
							<div>
								<span class="text-sm font-medium" id="tech-filter-{filter.key}">{filter.label}</span>
								<p class="text-xs text-muted-foreground">{filter.description}</p>
							</div>
						</div>
						<Badge variant={isModified ? 'default' : 'secondary'} class="font-mono text-xs">
							{formatValue(value[0], filter)}{filter.unit} - {formatValue(value[1], filter)}{filter.unit}
						</Badge>
					</div>

					<Slider.Root
						type="multiple"
						value={[value[0], value[1]]}
						min={filter.min}
						max={filter.max}
						step={filter.step}
						onValueChange={(v: number[]) => handleSliderChange(filter.key, v)}
						onValueCommit={() => handleSliderCommit(filter.key)}
						class="w-full"
					/>

					<div class="flex justify-between text-xs text-muted-foreground">
						<span>{filter.min}{filter.unit}</span>
						{#if filter.inverted}
							<span class="text-green-600 dark:text-green-400">Lower is better</span>
						{:else}
							<span>{filter.max}{filter.unit}</span>
						{/if}
					</div>
				</div>
			{/each}

			<!-- Helpful tips -->
			{#if !compact}
				<div class="p-3 rounded-lg bg-muted/50 text-xs space-y-1">
					<div class="font-medium">Performance Guide:</div>
					<ul class="space-y-0.5 text-muted-foreground">
						<li><strong>Hull Speed:</strong> Cruisers typically 6-7kt, racers 7-8kt+</li>
						<li><strong>Capsize Screening:</strong> Under 2.0 for ocean sailing</li>
						{#if mode === 'specifications'}
							<li><strong>PHRF:</strong> Lower = faster boat, typically 80-200</li>
							<li><strong>SA/D Ratio:</strong> Higher = more sail power, 15-20 typical</li>
						{/if}
					</ul>
				</div>
			{/if}
		</div>
	</Accordion.Content>
</Accordion.Item>
