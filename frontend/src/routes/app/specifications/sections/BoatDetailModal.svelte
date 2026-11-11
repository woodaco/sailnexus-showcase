<script lang="ts">
	import type { Boat } from '$lib/types/boat';
	import { formatPriceCompact } from '$lib/utils/boat';
	import { X, Info } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';

	interface Props {
		boat: Boat;
		onClose: () => void;
		onNavigate: (boatId: number) => void;
	}

	let { boat, onClose, onNavigate }: Props = $props();

	function formatLength(length: number | undefined | null): string {
		if (length == null) return '--';
		return `${length.toFixed(1)}'`;
	}

	function formatYearRange(introduced: number | undefined | null, discontinued: number | undefined | null): string {
		if (!introduced && !discontinued) return '--';
		if (introduced && discontinued) return `${introduced}-${discontinued}`;
		if (introduced) return `${introduced}-present`;
		return `?-${discontinued}`;
	}
</script>

<!-- svelte-ignore a11y_no_static_element_interactions -->
<div
	class="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/50 backdrop-blur-sm"
	onclick={(e) => { if (e.target === e.currentTarget) onClose(); }}
	onkeydown={(e) => { if (e.key === 'Escape') onClose(); }}
>
	<div class="bg-white dark:bg-neutral-800 rounded-xl shadow-2xl max-w-3xl w-full max-h-[85vh] overflow-y-auto">
		<!-- Modal Header -->
		<div class="sticky top-0 bg-white dark:bg-neutral-800 border-b border-neutral-200 dark:border-neutral-700 px-6 py-4 flex items-center justify-between z-10">
			<div>
				<h2 class="text-xl font-bold text-neutral-900 dark:text-white">
					{boat.make} {boat.model}
				</h2>
				{#if boat.alternateName}
					<p class="text-sm text-neutral-500 dark:text-neutral-400">Also known as: {boat.alternateName}</p>
				{/if}
			</div>
			<div class="flex items-center space-x-2">
				<Button onclick={() => onNavigate(boat.id)} variant="outline" size="sm">
					<Info class="w-4 h-4 mr-1" />
					Full Page
				</Button>
				<button type="button" onclick={onClose} class="p-2 hover:bg-neutral-100 dark:hover:bg-neutral-700 rounded-lg transition-colors" aria-label="Close specification details">
					<X class="w-5 h-5 text-neutral-500" />
				</button>
			</div>
		</div>

		<!-- Modal Body -->
		<div class="px-6 py-6 space-y-6">
			<!-- Primary Image -->
			{#if boat.primaryImageUrl}
				<div class="rounded-lg overflow-hidden">
					<img
						src={boat.primaryImageUrl}
						alt="{boat.make} {boat.model}"
						class="w-full h-48 object-cover"
					/>
				</div>
			{/if}

			<!-- Key Specs Grid -->
			<div class="grid grid-cols-2 sm:grid-cols-3 gap-4">
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Length Overall</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{formatLength(boat.lengthOverall)}</div>
				</div>
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Beam</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{boat.beam ? `${boat.beam.toFixed(1)}'` : '--'}</div>
				</div>
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Draft</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{boat.draft ? `${boat.draft.toFixed(1)}'` : '--'}</div>
				</div>
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Displacement</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{boat.displacement ? `${boat.displacement.toLocaleString()} lbs` : '--'}</div>
				</div>
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Ballast</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{boat.ballast ? `${boat.ballast.toLocaleString()} lbs` : '--'}</div>
				</div>
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Sail Area</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{boat.sailArea ? `${boat.sailArea.toLocaleString()} sq ft` : '--'}</div>
				</div>
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Years Built</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{formatYearRange(boat.yearIntroduced, boat.yearDiscontinued)}</div>
				</div>
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Avg Listing Price</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{formatPriceCompact(boat.averageListingPrice)}</div>
				</div>
				<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
					<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Active Listings</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{boat.listingCount}</div>
				</div>
			</div>

			<!-- Classification -->
			<div>
				<h3 class="text-sm font-semibold text-neutral-900 dark:text-white mb-3">Classification</h3>
				<div class="flex flex-wrap gap-2">
					{#if boat.hullType}
						<span class="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-medium bg-blue-100 text-blue-800 dark:bg-blue-900/30 dark:text-blue-300">
							Hull: {boat.hullType}
						</span>
					{/if}
					{#if boat.hullMaterial}
						<span class="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-medium bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-300">
							Material: {boat.hullMaterial}
						</span>
					{/if}
					{#if boat.rigType}
						<span class="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-medium bg-purple-100 text-purple-800 dark:bg-purple-900/30 dark:text-purple-300">
							Rig: {boat.rigType}
						</span>
					{/if}
					{#if boat.keelType}
						<span class="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-medium bg-yellow-100 text-yellow-800 dark:bg-yellow-900/30 dark:text-yellow-300">
							Keel: {boat.keelType}
						</span>
					{/if}
					{#if boat.category}
						<span class="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-medium bg-neutral-200 text-neutral-800 dark:bg-neutral-700 dark:text-neutral-200">
							{boat.category}
						</span>
					{/if}
				</div>
			</div>

			<!-- Performance Ratios -->
			{#if boat.displacementLengthRatio || boat.sailAreaDisplacementRatio || boat.comfortRatio || boat.capsizeScreeningFormula || boat.hullSpeed}
				<div>
					<h3 class="text-sm font-semibold text-neutral-900 dark:text-white mb-3">Performance Ratios</h3>
					<div class="grid grid-cols-2 sm:grid-cols-3 gap-3">
						{#if boat.displacementLengthRatio}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">D/L Ratio</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.displacementLengthRatio.toFixed(0)}</div>
							</div>
						{/if}
						{#if boat.sailAreaDisplacementRatio}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">SA/D Ratio</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.sailAreaDisplacementRatio.toFixed(1)}</div>
							</div>
						{/if}
						{#if boat.comfortRatio}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Comfort Ratio</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.comfortRatio.toFixed(1)}</div>
							</div>
						{/if}
						{#if boat.capsizeScreeningFormula}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Capsize Screening</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.capsizeScreeningFormula.toFixed(2)}</div>
							</div>
						{/if}
						{#if boat.hullSpeed}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Hull Speed</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.hullSpeed.toFixed(1)} kts</div>
							</div>
						{/if}
						{#if boat.phrfRating}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">PHRF Rating</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.phrfRating}</div>
							</div>
						{/if}
					</div>
				</div>
			{/if}

			<!-- Accommodations -->
			{#if boat.cabins || boat.berths || boat.heads}
				<div>
					<h3 class="text-sm font-semibold text-neutral-900 dark:text-white mb-3">Accommodations</h3>
					<div class="grid grid-cols-2 sm:grid-cols-4 gap-3">
						{#if boat.cabins}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Cabins</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.cabins}</div>
							</div>
						{/if}
						{#if boat.berths}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Berths</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.berths}</div>
							</div>
						{/if}
						{#if boat.heads}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Heads</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.heads}</div>
							</div>
						{/if}
						{#if boat.showers}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Showers</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.showers}</div>
							</div>
						{/if}
					</div>
				</div>
			{/if}

			<!-- Engine / Tankage -->
			{#if boat.engine || boat.engineHP || boat.fuelCapacity || boat.waterCapacity}
				<div>
					<h3 class="text-sm font-semibold text-neutral-900 dark:text-white mb-3">Engine & Tankage</h3>
					<div class="grid grid-cols-2 sm:grid-cols-3 gap-3">
						{#if boat.engine || boat.engineMakeModel}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Engine</div>
								<div class="font-semibold text-neutral-900 dark:text-white text-sm">{boat.engineMakeModel || boat.engine || '--'}</div>
							</div>
						{/if}
						{#if boat.engineHP}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Horsepower</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.engineHP} HP</div>
							</div>
						{/if}
						{#if boat.fuelCapacity}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Fuel Capacity</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.fuelCapacity} gal</div>
							</div>
						{/if}
						{#if boat.waterCapacity}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Water Capacity</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.waterCapacity} gal</div>
							</div>
						{/if}
						{#if boat.holdingTankCapacity}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Holding Tank</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.holdingTankCapacity} gal</div>
							</div>
						{/if}
					</div>
				</div>
			{/if}

			<!-- Designer / Builder -->
			{#if boat.designer || boat.builder}
				<div>
					<h3 class="text-sm font-semibold text-neutral-900 dark:text-white mb-3">Designer & Builder</h3>
					<div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
						{#if boat.designer}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Designer</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.designerFull || boat.designer}</div>
							</div>
						{/if}
						{#if boat.builder}
							<div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
								<div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">Builder</div>
								<div class="font-semibold text-neutral-900 dark:text-white">{boat.builder}</div>
							</div>
						{/if}
					</div>
				</div>
			{/if}

			<!-- Description -->
			{#if boat.description}
				<div>
					<h3 class="text-sm font-semibold text-neutral-900 dark:text-white mb-2">Description</h3>
					<p class="text-sm text-neutral-600 dark:text-neutral-300 leading-relaxed">{boat.description}</p>
				</div>
			{/if}
		</div>
	</div>
</div>
