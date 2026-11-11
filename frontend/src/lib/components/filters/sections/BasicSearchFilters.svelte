<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { Search, Anchor, Ship } from '@lucide/svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import { Input } from '$lib/components/ui/input';
	import { Checkbox } from '$lib/components/ui/checkbox';
	import * as Accordion from '$lib/components/ui/accordion';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { getBoatSpecificationFilterOptions } from '$lib/services/filterOptionsService';

	interface Props {
		onFilterChange?: () => void;
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let { onFilterChange, mode = 'listings', compact = false }: Props = $props();

	// Available makes loaded from API
	let makes = $state<string[]>([]);

	// Load filter options
	onMount(async () => {
		try {
			if (mode === 'listings') {
				const response = await apiService.getBoatListingFilterOptions();
				if (response.success && response.data) {
					makes = response.data.makes || [];
				}
			} else {
				const data = await getBoatSpecificationFilterOptions();
				makes = data.makes ?? [];
			}
		} catch (error) {
			logger.error('Failed to load filter options:', error);
			makes = ['Catalina', 'Hunter', 'Beneteau', 'Jeanneau', 'Bavaria', 'Pearson'];
		}
	});

	function handleSearchChange(value: string) {
		filterStore.setFilter('search', value);
		onFilterChange?.();
	}

	function handleModelChange(value: string) {
		filterStore.setFilter('model', value);
		onFilterChange?.();
	}

	function toggleMake(make: string, checked: boolean) {
		const currentMakes = [...filterStore.state.make];
		if (checked) {
			filterStore.setFilter('make', [...currentMakes, make]);
		} else {
			filterStore.setFilter('make', currentMakes.filter((m) => m !== make));
		}
		onFilterChange?.();
	}
</script>

<Accordion.Item value="basic" class="border border-border/40 rounded-xl overflow-hidden" data-testid="filter-section-make">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-2">
			<Search class="w-4 h-4" />
			<span>Basic Search</span>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<!-- Search -->
			<div class="space-y-3">
				<label for="search" class="text-sm font-semibold text-foreground flex items-center gap-2">
					<Search class="w-4 h-4 text-primary" />
					Quick Search
				</label>
				<div class="relative">
					<Search
						class="w-4 h-4 absolute left-3 top-1/2 transform -translate-y-1/2 text-muted-foreground"
					/>
					<Input
						id="search"
						type="text"
						placeholder="Make, model, or keywords..."
						value={filterStore.state.search}
						oninput={(e) => handleSearchChange(e.currentTarget.value)}
						class="pl-10 border border-border hover:border-primary/30 focus:border-primary focus-visible:ring-2 focus-visible:ring-primary/20 focus-visible:ring-offset-1 transition-colors duration-200"
					/>
				</div>
			</div>

			<!-- Make Selection -->
			<div class="space-y-3">
				<span
					id="boat-make-group-label"
					class="text-sm font-semibold text-foreground flex items-center gap-2"
				>
					<Anchor class="w-4 h-4 text-primary" />
					Boat Make
				</span>
				<div
					class="space-y-1 p-3 border-2 border-border/50 rounded-xl bg-gradient-to-br from-muted/30 to-muted/50 hover:border-primary/30 transition-all duration-300 {compact
						? 'max-h-40 overflow-y-auto'
						: ''}"
					role="group"
					aria-labelledby="boat-make-group-label"
					data-testid="filter-make"
				>
					{#each makes as make}
						<label
							class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150"
						>
							<Checkbox
								checked={filterStore.state.make.includes(make)}
								onCheckedChange={(checked) => toggleMake(make, checked === true)}
							/>
							<span class="text-sm select-none">{make}</span>
						</label>
					{/each}
				</div>
			</div>

			<!-- Model -->
			<div class="space-y-3">
				<label for="model" class="text-sm font-semibold text-foreground flex items-center gap-2">
					<Ship class="w-4 h-4 text-primary" />
					Model
				</label>
				<Input
					id="model"
					type="text"
					placeholder="Enter model..."
					value={filterStore.state.model}
					oninput={(e) => handleModelChange(e.currentTarget.value)}
					class="border border-border hover:border-primary/30 focus:border-primary focus-visible:ring-2 focus-visible:ring-primary/20 focus-visible:ring-offset-1 transition-colors duration-200"
					data-testid="model-filter"
				/>
			</div>
		</div>
	</Accordion.Content>
</Accordion.Item>
