<script lang="ts">
	import { goto } from '$app/navigation';
	import { Ship, Eye, ArrowRight, MapPin, Anchor } from '@lucide/svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { formatPrice } from '$lib/types/boat';
	import type { BoatListing } from '$lib/types/boat';

	interface Props {
		similarBoats?: BoatListing[];
		currentBoatPrice?: number;
		onSignupClick?: () => void;
		onViewBoat?: (boatId: number) => void;
	}

	let {
		similarBoats = [],
		currentBoatPrice,
		onSignupClick,
		onViewBoat
	}: Props = $props();

	let teaserBoats = $derived(similarBoats.slice(0, 2));
	let remainingCount = $derived(Math.max(0, similarBoats.length - 2));
	let totalCount = $derived(similarBoats.length);

	// Calculate average price of similar boats
	let avgPrice = $derived(
		similarBoats.length > 0
			? similarBoats.reduce((sum, b) => sum + (b.price || 0), 0) / similarBoats.length
			: 0
	);

	let priceDiff = $derived(
		currentBoatPrice && avgPrice > 0
			? Math.round(((currentBoatPrice - avgPrice) / avgPrice) * 100)
			: null
	);

	function handleCta() {
		if (onSignupClick) {
			onSignupClick();
		} else {
			goto('/register');
		}
	}

	function handleViewBoat(boatId: number) {
		if (onViewBoat) {
			onViewBoat(boatId);
		} else {
			goto(`/boat-listings/${boatId}`);
		}
	}
</script>

{#if totalCount > 0}
	<div class="bg-card dark:bg-neutral-800 rounded-xl border border-border dark:border-neutral-700 overflow-hidden">
		<!-- Header -->
		<div class="p-4 border-b border-neutral-100 dark:border-neutral-700">
			<div class="flex items-center justify-between">
				<div class="flex items-center gap-3">
					<div class="w-10 h-10 rounded-xl bg-gradient-to-br from-coral-500 to-coral-600 flex items-center justify-center">
						<Ship class="w-5 h-5 text-white" />
					</div>
					<div>
						<h3 class="font-semibold text-neutral-900 dark:text-white">Similar Boats</h3>
						<p class="text-sm text-neutral-500 dark:text-neutral-400">Compare with similar listings</p>
					</div>
				</div>
				<Badge variant="secondary" class="bg-coral-100 dark:bg-coral-900/30 text-coral-700 dark:text-coral-300 border-0">
					{totalCount} found
				</Badge>
			</div>
		</div>

		<!-- Price comparison hint -->
		{#if priceDiff !== null && priceDiff !== 0}
			<div class="px-4 pt-3">
				<div class="text-xs text-neutral-500 dark:text-neutral-400">
					This boat is
					<span class="{priceDiff < 0 ? 'text-seafoam-600 font-medium' : 'text-amber-600 font-medium'}">
						{priceDiff < 0 ? `${Math.abs(priceDiff)}% below` : `${priceDiff}% above`}
					</span>
					the average of similar boats
				</div>
			</div>
		{/if}

		<!-- Teaser boats - show first 2 fully -->
		<div class="p-4 space-y-3">
			{#each teaserBoats as boat}
				<button type="button"
					onclick={() => handleViewBoat(boat.id)}
					class="w-full flex items-start gap-3 p-3 bg-neutral-50 dark:bg-neutral-900/50 rounded-lg hover:bg-neutral-100 dark:hover:bg-neutral-900 transition-colors text-left"
				>
					<!-- Thumbnail -->
					<div class="w-16 h-12 rounded-lg overflow-hidden bg-neutral-200 dark:bg-neutral-700 flex-shrink-0">
						{#if boat.mainImageUrl || boat.images?.[0]?.url}
							<img
								src={boat.mainImageUrl || boat.images?.[0]?.url}
								alt="{boat.year} {boat.make} {boat.model}"
								class="w-full h-full object-cover"
							/>
						{:else}
							<div class="w-full h-full flex items-center justify-center">
								<Anchor class="w-6 h-6 text-neutral-400" />
							</div>
						{/if}
					</div>

					<!-- Info -->
					<div class="flex-1 min-w-0">
						<div class="font-medium text-sm text-neutral-900 dark:text-white truncate">
							{boat.year} {boat.make} {boat.model}
						</div>
						<div class="flex items-center gap-2 text-xs text-neutral-500 mt-0.5">
							<MapPin class="w-3 h-3" />
							<span class="truncate">{boat.city}, {boat.state}</span>
						</div>
					</div>

					<!-- Price -->
					<div class="text-right flex-shrink-0">
						<div class="font-semibold text-sm text-neutral-900 dark:text-white">
							{formatPrice(boat.price || 0)}
						</div>
						{#if boat.lengthOverall}
							<div class="text-xs text-neutral-500">
								{boat.lengthOverall}' LOA
							</div>
						{/if}
					</div>
				</button>
			{/each}
		</div>

		<!-- Blurred preview of more boats -->
		{#if remainingCount > 0}
			<div class="relative px-4 pb-2" aria-hidden="true">
				<div class="blur-sm select-none pointer-events-none space-y-3">
					{#each Array(Math.min(2, remainingCount)) as _}
						<div class="flex items-center gap-3 p-3 bg-neutral-50 dark:bg-neutral-900/50 rounded-lg">
							<div class="w-16 h-12 bg-neutral-200 dark:bg-neutral-700 rounded-lg"></div>
							<div class="flex-1 space-y-1">
								<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-3/4"></div>
								<div class="h-3 bg-neutral-200 dark:bg-neutral-700 rounded w-1/2"></div>
							</div>
							<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-16"></div>
						</div>
					{/each}
				</div>
				<div class="absolute inset-0 bg-gradient-to-b from-transparent to-white dark:to-neutral-800"></div>
			</div>
		{/if}

		<!-- CTA -->
		<div class="p-4 bg-neutral-50 dark:bg-neutral-900/50 border-t border-neutral-100 dark:border-neutral-700">
			<button type="button"
				onclick={handleCta}
				class="w-full flex items-center justify-center gap-2 py-2.5 px-4 rounded-lg text-sm font-medium bg-gradient-to-r from-coral-500 to-coral-600 hover:from-coral-600 hover:to-coral-700 text-white transition-all"
			>
				<Eye class="w-4 h-4" />
				{#if remainingCount > 0}
					See all {totalCount} similar boats
				{:else}
					Compare these boats
				{/if}
				<ArrowRight class="w-4 h-4" />
			</button>
		</div>
	</div>
{:else}
	<!-- Empty state -->
	<div class="bg-card dark:bg-neutral-800 rounded-xl border border-border dark:border-neutral-700 p-4">
		<div class="flex items-center gap-3 mb-3">
			<div class="w-10 h-10 rounded-xl bg-neutral-100 dark:bg-neutral-700 flex items-center justify-center">
				<Ship class="w-5 h-5 text-neutral-400" />
			</div>
			<div>
				<h3 class="font-semibold text-neutral-900 dark:text-white">Similar Boats</h3>
				<p class="text-sm text-neutral-500">No similar boats found yet</p>
			</div>
		</div>
		<button type="button"
			onclick={handleCta}
			class="w-full flex items-center justify-center gap-2 py-2 text-sm text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-900/30 rounded-lg transition-colors"
		>
			<Ship class="w-4 h-4" />
			Get notified when similar boats list
		</button>
	</div>
{/if}
