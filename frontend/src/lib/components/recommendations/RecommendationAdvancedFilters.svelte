<script lang="ts">
	import Input from '$lib/components/ui/input/input.svelte';
	import Label from '$lib/components/ui/label/label.svelte';
	import Checkbox from '$lib/components/ui/checkbox/checkbox.svelte';
	import * as Slider from '$lib/components/ui/slider';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { recommendationQueryState } from '$lib/stores/recommendationStore.svelte';
	import { popularMakes } from './recommendationFiltersUtil';
	import type { RecommendationFilters } from '$lib/types/recommendations';

	let {
		filters = $bindable(),
		onToggleMake,
		onMakeKeyDown,
	}: {
		filters: RecommendationFilters;
		onToggleMake: (make: string) => void;
		onMakeKeyDown: (event: KeyboardEvent, make: string) => void;
	} = $props();
</script>

<div class="space-y-6 pt-4 border-t">
	<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
		<div class="space-y-2">
			<Label>Min Year</Label>
			<Input type="number" placeholder="1970" bind:value={filters.minYear} />
		</div>
		<div class="space-y-2">
			<Label>Max Year</Label>
			<Input type="number" placeholder="2024" bind:value={filters.maxYear} />
		</div>
	</div>

	<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
		<div class="space-y-2">
			<Label>Min Length (ft)</Label>
			<Input type="number" placeholder="20" bind:value={filters.minLength} />
		</div>
		<div class="space-y-2">
			<Label>Max Length (ft)</Label>
			<Input type="number" placeholder="60" bind:value={filters.maxLength} />
		</div>
	</div>

	<div class="space-y-3">
		<Label for="travel-distance-slider">Max Travel Distance: {filters.maxDistance} miles</Label>
		<Slider.Root
			type="multiple"
			value={[filters.maxDistance]}
			onValueChange={(value: number[]) => (filters.maxDistance = value[0])}
			max={2000}
			min={50}
			step={50}
			class="w-full"
		/>
	</div>

	<div class="space-y-2">
		<Label>Max Travel Cost</Label>
		<Input type="number" placeholder="$1000" bind:value={filters.maxTravelCost} />
	</div>

	<div class="space-y-3">
		<Label id="preferred-makes-label">Preferred Makes</Label>
		<div class="flex flex-wrap gap-2" role="group" aria-labelledby="preferred-makes-label">
			{#each popularMakes as make}
				<Badge
					variant={recommendationQueryState.makes.includes(make) ? 'default' : 'outline'}
					class="cursor-pointer hover:bg-primary/20 transition-colors focus:outline-none focus:ring-2 focus:ring-primary focus:ring-offset-1"
					role="button"
					tabindex={0}
					aria-pressed={recommendationQueryState.makes.includes(make)}
					aria-label={`${recommendationQueryState.makes.includes(make) ? 'Remove' : 'Add'} ${make} to preferred makes`}
					onclick={() => onToggleMake(make)}
					onkeydown={(event) => onMakeKeyDown(event, make)}
				>
					{make}
				</Badge>
			{/each}
		</div>
	</div>

	<div class="flex flex-wrap gap-4">
		<div class="flex items-center space-x-2">
			<Checkbox id="seasonal" bind:checked={filters.includeSeasonalDeals} />
			<Label for="seasonal" class="text-sm">Seasonal Deals Only</Label>
		</div>

		<div class="flex items-center space-x-2">
			<Checkbox id="highRated" bind:checked={filters.onlyHighRated} />
			<Label for="highRated" class="text-sm">High Rated Only (80+)</Label>
		</div>
	</div>
</div>
