<script lang="ts">
	import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import type { BoatListing } from '$lib/types/boat';

	interface Props {
		boat: BoatListing;
	}

	let { boat }: Props = $props();

	let activeSpecTab = $state('Dimensions');

	const hasDimensions = $derived(
		!!(boat.lengthOverall || boat.lengthWaterline || boat.beam || boat.draft || boat.displacement || boat.ballast)
	);
	const hasConstruction = $derived(
		!!(boat.hullMaterial || boat.hullType || boat.keelType || boat.rigType || boat.designer || boat.builder)
	);
	const hasSystems = $derived(
		!!(boat.engineType || boat.engineMake || boat.engineHours || boat.fuelCapacity || boat.waterCapacity || boat.berths || boat.heads || boat.cabins)
	);
	const hasPerformance = $derived(!!(boat.sailArea || boat.mainSailArea || boat.phrfRating));

	const availableTabs = $derived(
		[
			hasDimensions ? 'Dimensions' : '',
			hasConstruction ? 'Construction' : '',
			hasSystems ? 'Systems' : '',
			hasPerformance ? 'Performance' : ''
		].filter(Boolean)
	);

	const effectiveTab = $derived(
		availableTabs.includes(activeSpecTab) ? activeSpecTab : availableTabs[0] || ''
	);
</script>

<section aria-labelledby="specs-heading">
	<Card>
		<div class="p-6">
			<h2 id="specs-heading" class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Specifications</h2>
		</div>
		{#if availableTabs.length === 0}
			<div class="p-6 pt-0">
				<p class="text-neutral-500 dark:text-neutral-400 italic">No specification data available for this listing.</p>
			</div>
		{:else}
			<div class="border-t border-border dark:border-neutral-800">
				<div class="flex flex-wrap justify-center sm:justify-start space-x-4 sm:space-x-8 px-4 sm:px-6 lg:px-8 overflow-x-auto pb-2">
					{#each availableTabs as tab}
						<button type="button" onclick={() => activeSpecTab = tab} class="py-3 border-b-2 text-sm sm:text-base {effectiveTab === tab ? 'border-ocean-500 text-ocean-600 dark:text-ocean-400 font-medium' : 'border-transparent text-neutral-500 hover:text-neutral-700 dark:hover:text-neutral-300'}">{tab}</button>
					{/each}
				</div>
			</div>
			<div class="p-6">
				{#if effectiveTab === 'Dimensions'}
					<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
						<div class="space-y-4">
							{#if boat.lengthOverall}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Length Overall (LOA)</span><span class="font-medium">{boat.lengthOverall} ft</span></div>
							{/if}
							{#if boat.lengthWaterline}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Length Waterline (LWL)</span><span class="font-medium">{boat.lengthWaterline} ft</span></div>
							{/if}
							{#if boat.beam}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Beam</span><span class="font-medium">{boat.beam} ft</span></div>
							{/if}
							{#if boat.draft}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Draft</span><span class="font-medium">{boat.draft} ft</span></div>
							{/if}
						</div>
						<div class="space-y-4">
							{#if boat.displacement}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Displacement</span><span class="font-medium">{boat.displacement.toLocaleString()} lbs</span></div>
							{/if}
							{#if boat.ballast}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Ballast</span><span class="font-medium">{boat.ballast.toLocaleString()} lbs</span></div>
							{/if}
						</div>
					</div>
				{:else if effectiveTab === 'Construction'}
					<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
						<div class="space-y-4">
							{#if boat.hullMaterial}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Hull Material</span><span class="font-medium"><GlossaryText text={boat.hullMaterial} /></span></div>
							{/if}
							{#if boat.hullType}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Hull Type</span><span class="font-medium"><GlossaryText text={boat.hullType} /></span></div>
							{/if}
							{#if boat.keelType}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Keel Type</span><span class="font-medium"><GlossaryText text={boat.keelType} /></span></div>
							{/if}
						</div>
						<div class="space-y-4">
							{#if boat.rigType}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Rig Type</span><span class="font-medium"><GlossaryText text={boat.rigType} /></span></div>
							{/if}
							{#if boat.designer}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Designer</span><span class="font-medium"><GlossaryText text={boat.designer} /></span></div>
							{/if}
							{#if boat.builder}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Builder</span><span class="font-medium"><GlossaryText text={boat.builder} /></span></div>
							{/if}
						</div>
					</div>
				{:else if effectiveTab === 'Systems'}
					<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
						<div class="space-y-4">
							{#if boat.engineType}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Engine Type</span><span class="font-medium"><GlossaryText text={boat.engineType} /></span></div>
							{/if}
							{#if boat.engineMake}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Engine Make</span><span class="font-medium"><GlossaryText text={boat.engineMake} /></span></div>
							{/if}
							{#if boat.engineHours}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Engine Hours</span><span class="font-medium">{boat.engineHours}</span></div>
							{/if}
							{#if boat.fuelCapacity}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Fuel Capacity</span><span class="font-medium">{boat.fuelCapacity} gal</span></div>
							{/if}
						</div>
						<div class="space-y-4">
							{#if boat.waterCapacity}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Water Capacity</span><span class="font-medium">{boat.waterCapacity} gal</span></div>
							{/if}
							{#if boat.berths}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Berths</span><span class="font-medium">{boat.berths}</span></div>
							{/if}
							{#if boat.heads}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Heads</span><span class="font-medium">{boat.heads}</span></div>
							{/if}
							{#if boat.cabins}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Cabins</span><span class="font-medium">{boat.cabins}</span></div>
							{/if}
						</div>
					</div>
				{:else if effectiveTab === 'Performance'}
					<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
						<div class="space-y-4">
							{#if boat.sailArea}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Sail Area</span><span class="font-medium">{boat.sailArea} sq ft</span></div>
							{/if}
							{#if boat.mainSailArea}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">Main Sail Area</span><span class="font-medium">{boat.mainSailArea} sq ft</span></div>
							{/if}
						</div>
						<div class="space-y-4">
							{#if boat.phrfRating}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800"><span class="text-neutral-600 dark:text-neutral-400">PHRF Rating</span><span class="font-medium">{boat.phrfRating}</span></div>
							{/if}
						</div>
					</div>
				{/if}
			</div>
		{/if}
	</Card>
</section>
