<script lang="ts">
	import { fly } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import { formatPrice } from '$lib/utils/boat';
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import {
		X, Plus, Eye, ExternalLink, Sailboat, Compass, Award,
		Heart, MapPin, Replace
	} from '@lucide/svelte';
	import type { BoatListing } from '$lib/types/boat';
	import { getBlueWaterScore, getStaggerDelay } from './metrics';

	interface Props {
		comparisonBoats: BoatListing[];
		isFavorited: (boatId: number) => boolean;
		onToggleFavorite: (boatId: number) => void;
		onRemove: (boatId: number) => void;
		onOpenLightbox: (boat: BoatListing, index?: number) => void;
		onOpenReplace: (boat: BoatListing) => void;
	}

	const {
		comparisonBoats,
		isFavorited,
		onToggleFavorite,
		onRemove,
		onOpenLightbox,
		onOpenReplace,
	}: Props = $props();
</script>

<div
	class="grid gap-6 mb-8"
	style="grid-template-columns: repeat({Math.min(comparisonBoats.length + (comparisonBoats.length < 3 ? 1 : 0), 3)}, minmax(280px, 1fr))"
	in:fly={{ y: 20, duration: 400, delay: 100 }}
>
	{#each comparisonBoats as boat, i (boat.id)}
		<div in:fly={{ y: 30, duration: 500, delay: getStaggerDelay(i), easing: cubicOut }}>
			<Card.Root
				class="overflow-hidden bg-white dark:bg-neutral-800 border-neutral-200 dark:border-neutral-700 transition-all duration-300 hover:shadow-depth-3 hover:scale-[1.01]"
				data-testid="comparison-boat"
			>
				<div class="relative aspect-[16/10] overflow-hidden bg-neutral-100 dark:bg-neutral-900 cursor-pointer group" onclick={() => onOpenLightbox(boat)} onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') onOpenLightbox(boat); }} role="button" tabindex="0">
					{#if boat.mainImageUrl}
						<img
							src={boat.mainImageUrl}
							alt={boat.title || `${boat.year} ${boat.make} ${boat.model}`}
							class="w-full h-full object-cover transition-transform duration-500 group-hover:scale-110"
						/>
					{:else}
						<div class="w-full h-full flex items-center justify-center">
							<Sailboat class="w-20 h-20 text-neutral-300 dark:text-neutral-600" />
						</div>
					{/if}

					<div class="absolute top-3 left-3 flex flex-col gap-2">
						{#if boat.dealScore && boat.dealScore >= 7}
							<Badge class="bg-green-500 text-white border-0 shadow-lg">
								<Award class="w-3 h-3 mr-1" />
								Great Deal
							</Badge>
						{/if}
						{#if getBlueWaterScore(boat) >= 7}
							<Badge class="bg-ocean-500 text-white border-0 shadow-lg">
								<Compass class="w-3 h-3 mr-1" />
								Blue Water
							</Badge>
						{/if}
					</div>

					<button type="button"
						class="absolute top-3 right-3 p-2 bg-red-500/90 hover:bg-red-600 text-white rounded-full shadow-lg transition-all duration-200 opacity-0 group-hover:opacity-100 active:scale-[0.9]"
						onclick={(e) => { e.stopPropagation(); onRemove(boat.id); }}
						data-testid="remove-comparison-btn"
					>
						<X class="w-4 h-4" />
					</button>

					{#if boat.imageCount > 1}
						<div class="absolute bottom-3 right-3 px-2 py-1 bg-black/60 backdrop-blur-sm rounded-lg text-white text-xs">
							+{boat.imageCount - 1} photos
						</div>
					{/if}
				</div>

				<Card.Content class="p-4">
					<h3 class="font-bold text-lg text-neutral-900 dark:text-white line-clamp-2 mb-2" data-testid="boat-title">
						{boat.year || ''} {boat.make || ''} {boat.model || ''}
					</h3>

					<div class="flex items-center gap-1.5 text-sm text-neutral-500 dark:text-neutral-400 mb-3">
						<MapPin class="w-4 h-4 flex-shrink-0" />
						<span class="truncate">{boat.city || ''}{boat.city && boat.state ? ', ' : ''}{boat.state || ''}</span>
					</div>

					<div class="flex items-center justify-between mb-4">
						<span class="text-2xl font-bold text-indigo-600 dark:text-indigo-400" data-testid="boat-price">
							{formatPrice(boat.price)}
						</span>
						{#if boat.dealScore}
							<Badge variant="outline" class="text-sm">
								{boat.dealScore.toFixed(1)}/10
							</Badge>
						{/if}
					</div>

					<div class="grid grid-cols-3 gap-2 text-center text-sm">
						<div class="p-2 bg-neutral-50 dark:bg-neutral-900 rounded-lg">
							<div class="text-neutral-500 dark:text-neutral-400 text-xs mb-1">Length</div>
							<div class="font-semibold text-neutral-900 dark:text-white">{boat.lengthOverall || '-'}'</div>
						</div>
						<div class="p-2 bg-neutral-50 dark:bg-neutral-900 rounded-lg">
							<div class="text-neutral-500 dark:text-neutral-400 text-xs mb-1">Year</div>
							<div class="font-semibold text-neutral-900 dark:text-white">{boat.year || '-'}</div>
						</div>
						<div class="p-2 bg-neutral-50 dark:bg-neutral-900 rounded-lg">
							<div class="text-neutral-500 dark:text-neutral-400 text-xs mb-1">$/ft</div>
							<div class="font-semibold text-neutral-900 dark:text-white">${boat.pricePerFoot ? Math.round(boat.pricePerFoot).toLocaleString() : Math.round(boat.price / (boat.lengthOverall || 1)).toLocaleString()}</div>
						</div>
					</div>

					<div class="flex gap-2 mt-4">
						<Button.Root
							variant="outline"
							size="sm"
							href="/app/boat-listings/{boat.id}"
							class="flex-1 active:scale-[0.97] transition-transform duration-150"
							data-testid="view-details"
						>
							<Eye class="w-4 h-4 mr-2" />
							View Details
						</Button.Root>
						<Button.Root
							variant="ghost"
							size="sm"
							onclick={() => onOpenReplace(boat)}
							data-testid="replace-boat-btn"
							title="Replace this boat in the comparison"
							class="active:scale-[0.97] transition-transform duration-150 print:hidden"
						>
							<Replace class="w-4 h-4" />
						</Button.Root>
						<Button.Root
							variant="ghost"
							size="icon"
							onclick={() => onToggleFavorite(boat.id)}
							data-testid="favorite-button"
							title={isFavorited(boat.id) ? 'Remove from favorites' : 'Add to favorites'}
							class="hover:scale-110 active:scale-75 transition-all duration-200 {isFavorited(boat.id) ? 'text-coral-500 bg-coral-50 hover:bg-coral-100' : ''}"
						>
							<Heart class="w-4 h-4 {isFavorited(boat.id) ? 'fill-current' : ''}" />
						</Button.Root>
						{#if boat.sourceUrl}
							<Button.Root
								variant="ghost"
								size="sm"
								href={boat.sourceUrl}
								target="_blank"
							>
								<ExternalLink class="w-4 h-4" />
							</Button.Root>
						{/if}
					</div>
				</Card.Content>
			</Card.Root>
		</div>
	{/each}

	{#if comparisonBoats.length < 3}
		<a
			href="/app/boat-listings"
			class="flex flex-col items-center justify-center min-h-[300px] bg-white dark:bg-neutral-800 border-2 border-dashed border-neutral-300 dark:border-neutral-600 rounded-2xl hover:border-indigo-400 dark:hover:border-indigo-600 hover:bg-indigo-50 dark:hover:bg-indigo-950/30 hover:scale-[1.02] active:scale-[0.98] transition-all duration-300 group"
			data-testid="add-comparison-btn"
			in:fly={{ y: 30, duration: 500, delay: getStaggerDelay(comparisonBoats.length), easing: cubicOut }}
		>
			<div class="w-16 h-16 rounded-full bg-neutral-100 dark:bg-neutral-700 flex items-center justify-center mb-4 group-hover:bg-indigo-100 dark:group-hover:bg-indigo-900 transition-colors">
				<Plus class="w-8 h-8 text-neutral-400 group-hover:text-indigo-600 dark:group-hover:text-indigo-400" />
			</div>
			<span class="text-neutral-500 group-hover:text-indigo-600 dark:group-hover:text-indigo-400 font-medium">Add Another Boat</span>
			<span class="text-sm text-neutral-400 mt-1">{3 - comparisonBoats.length} slot{3 - comparisonBoats.length !== 1 ? 's' : ''} remaining</span>
		</a>
	{/if}
</div>
