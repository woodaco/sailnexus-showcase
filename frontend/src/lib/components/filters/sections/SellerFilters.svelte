<script lang="ts">
	import { Store, Clock, Image, Database } from '@lucide/svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import { Checkbox } from '$lib/components/ui/checkbox';
	import * as Button from '$lib/components/ui/button';
	import * as Accordion from '$lib/components/ui/accordion';

	interface Props {
		onFilterChange?: () => void;
		compact?: boolean;
	}

	let { onFilterChange, compact = false }: Props = $props();

	// Filter options
	const sellerTypes = ['Private', 'Broker', 'Dealer'];
	const sources = [
		'YachtWorld',
		'Boats.com',
		'Sailboat Listings',
		'Cruiser Forum',
		'Facebook Marketplace'
	];
	const daysOnMarketOptions = [
		{ label: 'Any', value: null },
		{ label: 'New (< 7 days)', value: 7 },
		{ label: '< 30 days', value: 30 },
		{ label: '< 90 days', value: 90 },
		{ label: '< 180 days', value: 180 }
	];

	function toggleSellerType(seller: string, checked: boolean) {
		const current = [...filterStore.state.sellerType];
		if (checked) {
			filterStore.setFilter('sellerType', [...current, seller]);
		} else {
			filterStore.setFilter(
				'sellerType',
				current.filter((s) => s !== seller)
			);
		}
		onFilterChange?.();
	}

	function setDaysOnMarket(value: number | null) {
		filterStore.setFilter('daysOnMarket', value);
		onFilterChange?.();
	}

	function toggleHasImages(checked: boolean) {
		filterStore.setFilter('hasImages', checked ? true : null);
		onFilterChange?.();
	}

	function toggleSource(source: string, checked: boolean) {
		const current = [...filterStore.state.sources];
		if (checked) {
			filterStore.setFilter('sources', [...current, source]);
		} else {
			filterStore.setFilter(
				'sources',
				current.filter((s) => s !== source)
			);
		}
		onFilterChange?.();
	}
</script>

<Accordion.Item value="seller" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-cyan-500/10 rounded-lg">
				<Store class="w-4 h-4 text-cyan-600 dark:text-cyan-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Seller & Listing</span>
				<div class="text-xs text-muted-foreground">Seller type & freshness</div>
			</div>
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<!-- Seller Type -->
			<div class="space-y-2">
				<span class="text-sm font-medium" id="seller-type-label">Seller Type</span>
				<div class="space-y-2" role="group" aria-labelledby="seller-type-label">
					{#each sellerTypes as seller}
						<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
							<Checkbox
								checked={filterStore.state.sellerType.includes(seller)}
								onCheckedChange={(checked) => toggleSellerType(seller, checked === true)}
							/>
							<span class="text-sm">{seller}</span>
						</label>
					{/each}
				</div>
			</div>

			<!-- Days on Market -->
			<div class="space-y-2">
				<label class="text-sm font-medium flex items-center gap-2">
					<Clock class="w-4 h-4" />
					Days on Market
				</label>
				<div class="flex flex-wrap gap-2">
					{#each daysOnMarketOptions as option}
						<Button.Root
							variant={filterStore.state.daysOnMarket === option.value ? 'default' : 'outline'}
							size="sm"
							onclick={() => setDaysOnMarket(option.value)}
							class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
						>
							{option.label}
						</Button.Root>
					{/each}
				</div>
			</div>

			<!-- Has Images -->
			<div class="space-y-2">
				<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
					<Checkbox
						checked={filterStore.state.hasImages === true}
						onCheckedChange={(checked) => toggleHasImages(checked === true)}
					/>
					<Image class="w-4 h-4 text-green-600" />
					<span class="text-sm">Has Photos Only</span>
				</label>
			</div>

			<!-- Source -->
			{#if !compact}
				<div class="space-y-2">
					<label class="text-sm font-medium flex items-center gap-2">
						<Database class="w-4 h-4" />
						Source
					</label>
					<div class="space-y-2">
						{#each sources as source}
							<label class="flex items-center gap-2.5 py-1.5 px-2 -mx-2 rounded-lg cursor-pointer hover:bg-muted/50 transition-colors duration-150">
								<Checkbox
									checked={filterStore.state.sources.includes(source)}
									onCheckedChange={(checked) => toggleSource(source, checked === true)}
								/>
								<span class="text-sm">{source}</span>
							</label>
						{/each}
					</div>
				</div>
			{/if}
		</div>
	</Accordion.Content>
</Accordion.Item>
