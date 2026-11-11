<script lang="ts">
	import { Waves } from '@lucide/svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import { Checkbox } from '$lib/components/ui/checkbox';
	import * as Slider from '$lib/components/ui/slider';
	import * as Accordion from '$lib/components/ui/accordion';
	import Badge from '$lib/components/ui/badge/badge.svelte';

	interface Props {
		onFilterChange?: () => void;
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let { onFilterChange, mode = 'listings', compact = false }: Props = $props();

	// Rating score labels
	function getScoreLabel(score: number): string {
		if (score >= 9) return 'Exceptional';
		if (score >= 7) return 'Excellent';
		if (score >= 5) return 'Good';
		if (score >= 3) return 'Fair';
		return 'Any';
	}

	// Local slider states
	let localMinBlueWaterRating = $state<number>(filterStore.state.minBlueWaterRating ?? 0);

	// Sync from filterStore on init and when it changes externally
	$effect(() => {
		const storeValue = filterStore.state.minBlueWaterRating;
		localMinBlueWaterRating = storeValue ?? 0;
	});

	function handleBlueWaterRatingChange(value: number[]) {
		localMinBlueWaterRating = value[0];
	}

	function handleBlueWaterRatingCommit() {
		filterStore.setFilter('minBlueWaterRating', localMinBlueWaterRating > 0 ? localMinBlueWaterRating : null);
		onFilterChange?.();
	}

	function toggleBlueWater() {
		filterStore.setFilter('blueWater', !filterStore.state.blueWater);
		onFilterChange?.();
	}

	// Count active blue water filters
	let activeFilterCount = $derived.by(() => {
		let count = 0;
		if (filterStore.state.blueWater) count++;
		if (filterStore.state.minBlueWaterRating !== null) count++;
		return count;
	});
</script>

<Accordion.Item value="bluewater" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-blue-500/10 rounded-lg">
				<Waves class="w-4 h-4 text-blue-600 dark:text-blue-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Blue Water</span>
				<div class="text-xs text-muted-foreground">Ocean-worthy capabilities</div>
			</div>
			{#if activeFilterCount > 0}
				<Badge variant="secondary" class="ml-2 text-xs">
					{activeFilterCount} active
				</Badge>
			{/if}
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-4">
			<!-- Blue Water Quick Toggle -->
			<div class="flex items-center justify-between p-3 rounded-lg bg-blue-50 dark:bg-blue-950/30 border border-blue-200 dark:border-blue-800">
				<div class="flex items-center gap-3">
					<div class="p-2 rounded-full bg-blue-100 dark:bg-blue-900">
						<Waves class="h-4 w-4 text-blue-600 dark:text-blue-400" />
					</div>
					<div>
						<div class="font-medium text-sm">Blue Water Capable</div>
						<div class="text-xs text-muted-foreground">Rating 7.0 or higher</div>
					</div>
				</div>
				<Checkbox
					checked={filterStore.state.blueWater}
					onCheckedChange={toggleBlueWater}
				/>
			</div>

			<!-- Minimum Rating Slider -->
			<div class="space-y-3">
				<div class="flex items-center justify-between">
					<span class="text-sm font-medium" id="bluewater-rating-label">Minimum Blue Water Rating</span>
					<Badge variant="secondary" class="font-mono">
						{localMinBlueWaterRating > 0 ? `${localMinBlueWaterRating}+ (${getScoreLabel(localMinBlueWaterRating)})` : 'Any'}
					</Badge>
				</div>
				<Slider.Root
					type="multiple"
					value={[localMinBlueWaterRating]}
					min={0}
					max={10}
					step={1}
					onValueChange={handleBlueWaterRatingChange}
					onValueCommit={handleBlueWaterRatingCommit}
					class="w-full"
				/>
				<div class="flex justify-between text-xs text-muted-foreground">
					<span>Any</span>
					<span>5 (Good)</span>
					<span>10 (Best)</span>
				</div>
			</div>
		</div>
	</Accordion.Content>
</Accordion.Item>
