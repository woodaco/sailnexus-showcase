<script lang="ts">
	import { Card, CardContent } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Button } from '$lib/components/ui/button';
	import { ExternalLink, Star, MapPin, DollarSign, Ruler, Calendar, Image, SortAsc, SortDesc } from '@lucide/svelte';
	import type { SemanticClusterItemDto } from '$lib/types/semanticIntelligence';

	interface Props {
		items: SemanticClusterItemDto[];
		loading?: boolean;
		onSelectItem?: (item: SemanticClusterItemDto) => void;
	}

	let { items, loading = false, onSelectItem }: Props = $props();

	let sortBy = $state<'similarity' | 'price' | 'year'>('similarity');
	let sortOrder = $state<'asc' | 'desc'>('desc');

	const sortedItems = $derived.by(() => {
		if (!items || items.length === 0) return [];

		return [...items].sort((a, b) => {
			let aVal: number;
			let bVal: number;

			switch (sortBy) {
				case 'similarity':
					aVal = a.similarityScore ?? 0;
					bVal = b.similarityScore ?? 0;
					break;
				case 'price':
					aVal = a.itemContent?.price ?? a.boatListing?.price ?? 0;
					bVal = b.itemContent?.price ?? b.boatListing?.price ?? 0;
					break;
				case 'year':
					aVal = a.itemContent?.year ?? a.boatListing?.year ?? 0;
					bVal = b.itemContent?.year ?? b.boatListing?.year ?? 0;
					break;
				default:
					aVal = 0;
					bVal = 0;
			}

			return sortOrder === 'desc' ? bVal - aVal : aVal - bVal;
		});
	});

	const formatPrice = (value: number | undefined) => {
		if (!value) return 'N/A';
		return new Intl.NumberFormat('en-US', {
			style: 'currency',
			currency: 'USD',
			maximumFractionDigits: 0
		}).format(value);
	};

	const getSimilarityColor = (score: number) => {
		if (score >= 0.9) return 'bg-green-100 text-green-800 border-green-300';
		if (score >= 0.7) return 'bg-blue-100 text-blue-800 border-blue-300';
		if (score >= 0.5) return 'bg-yellow-100 text-yellow-800 border-yellow-300';
		return 'bg-gray-100 text-gray-800 border-gray-300';
	};

	const toggleSort = (field: 'similarity' | 'price' | 'year') => {
		if (sortBy === field) {
			sortOrder = sortOrder === 'desc' ? 'asc' : 'desc';
		} else {
			sortBy = field;
			sortOrder = 'desc';
		}
	};

	const getItemTitle = (item: SemanticClusterItemDto): string => {
		if (item.boatListing) {
			return `${item.boatListing.year} ${item.boatListing.make} ${item.boatListing.model}`;
		}
		if (item.itemContent?.make && item.itemContent?.model) {
			const year = item.itemContent.year ? `${item.itemContent.year} ` : '';
			return `${year}${item.itemContent.make} ${item.itemContent.model}`;
		}
		return item.itemTitle || 'Unknown Boat';
	};

	const getItemPrice = (item: SemanticClusterItemDto): number | undefined => {
		return item.boatListing?.price ?? item.itemContent?.price;
	};

	const getItemLocation = (item: SemanticClusterItemDto): string | undefined => {
		if (item.boatListing?.city && item.boatListing?.state) {
			return `${item.boatListing.city}, ${item.boatListing.state}`;
		}
		return item.itemContent?.location;
	};

	const getItemLength = (item: SemanticClusterItemDto): number | undefined => {
		return item.boatListing?.lengthOverall ?? item.itemContent?.length;
	};

	const getItemYear = (item: SemanticClusterItemDto): number | undefined => {
		return item.boatListing?.year ?? item.itemContent?.year;
	};

	const getItemImage = (item: SemanticClusterItemDto): string | undefined => {
		return item.boatListing?.mainImageUrl ?? item.itemContent?.images?.[0];
	};

	const getItemUrl = (item: SemanticClusterItemDto): string | undefined => {
		if (item.boatListing?.id) {
			return `/app/boat-listings/${item.boatListing.id}`;
		}
		return item.itemUrl ?? item.boatListing?.sourceUrl;
	};
</script>

<div class="space-y-4">
	<!-- Sort Controls -->
	<div class="flex items-center gap-2 flex-wrap">
		<span class="text-sm text-muted-foreground">Sort by:</span>
		<Button
			variant={sortBy === 'similarity' ? 'default' : 'outline'}
			size="sm"
			class="active:scale-[0.97]"
			onclick={() => toggleSort('similarity')}
		>
			<Star class="h-3 w-3 mr-1" />
			Similarity
			{#if sortBy === 'similarity'}
				{#if sortOrder === 'desc'}
					<SortDesc class="h-3 w-3 ml-1" />
				{:else}
					<SortAsc class="h-3 w-3 ml-1" />
				{/if}
			{/if}
		</Button>
		<Button
			variant={sortBy === 'price' ? 'default' : 'outline'}
			size="sm"
			class="active:scale-[0.97]"
			onclick={() => toggleSort('price')}
		>
			<DollarSign class="h-3 w-3 mr-1" />
			Price
			{#if sortBy === 'price'}
				{#if sortOrder === 'desc'}
					<SortDesc class="h-3 w-3 ml-1" />
				{:else}
					<SortAsc class="h-3 w-3 ml-1" />
				{/if}
			{/if}
		</Button>
		<Button
			variant={sortBy === 'year' ? 'default' : 'outline'}
			size="sm"
			class="active:scale-[0.97]"
			onclick={() => toggleSort('year')}
		>
			<Calendar class="h-3 w-3 mr-1" />
			Year
			{#if sortBy === 'year'}
				{#if sortOrder === 'desc'}
					<SortDesc class="h-3 w-3 ml-1" />
				{:else}
					<SortAsc class="h-3 w-3 ml-1" />
				{/if}
			{/if}
		</Button>
		<span class="text-sm text-muted-foreground ml-auto">
			{items.length} items
		</span>
	</div>

	{#if loading}
		<div class="flex items-center justify-center h-48">
			<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-primary"></div>
		</div>
	{:else if sortedItems.length === 0}
		<div class="text-center py-12 text-muted-foreground">
			<p>No items in this cluster</p>
		</div>
	{:else}
		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
			{#each sortedItems as item (item.id)}
				{@const itemUrl = getItemUrl(item)}
				{@const itemImage = getItemImage(item)}
				<Card class="overflow-hidden hover:-translate-y-0.5 hover:shadow-md transition-all duration-200 cursor-pointer" onclick={() => onSelectItem?.(item)}>
					<!-- Image -->
					<div class="relative aspect-video bg-muted">
						{#if itemImage}
							<img
								src={itemImage}
								alt={getItemTitle(item)}
								class="w-full h-full object-cover"
							/>
						{:else}
							<div class="w-full h-full flex items-center justify-center">
								<Image class="h-12 w-12 text-muted-foreground/50" />
							</div>
						{/if}

						<!-- Similarity Badge -->
						<div class="absolute top-2 right-2">
							<Badge class={getSimilarityColor(item.similarityScore ?? 0)}>
								<Star class="h-3 w-3 mr-1" />
								{((item.similarityScore ?? 0) * 100).toFixed(0)}% match
							</Badge>
						</div>

						{#if item.isRepresentative}
							<div class="absolute top-2 left-2">
								<Badge variant="default">Representative</Badge>
							</div>
						{/if}
					</div>

					<CardContent class="p-4 space-y-3">
						<!-- Title -->
						<h4 class="font-semibold line-clamp-1">{getItemTitle(item)}</h4>

						<!-- Price and Year -->
						<div class="flex items-center justify-between">
							<div class="flex items-center gap-1 text-lg font-bold text-green-600">
								<DollarSign class="h-4 w-4" />
								{formatPrice(getItemPrice(item))}
							</div>
							{#if getItemYear(item)}
								<Badge variant="outline">
									<Calendar class="h-3 w-3 mr-1" />
									{getItemYear(item)}
								</Badge>
							{/if}
						</div>

						<!-- Details Row -->
						<div class="flex items-center gap-4 text-sm text-muted-foreground">
							{#if getItemLength(item)}
								<div class="flex items-center gap-1">
									<Ruler class="h-3 w-3" />
									{getItemLength(item)}' LOA
								</div>
							{/if}
							{#if getItemLocation(item)}
								<div class="flex items-center gap-1 flex-1 truncate">
									<MapPin class="h-3 w-3 flex-shrink-0" />
									<span class="truncate">{getItemLocation(item)}</span>
								</div>
							{/if}
						</div>

						<!-- Features -->
						{#if item.itemContent?.features && item.itemContent.features.length > 0}
							<div class="flex flex-wrap gap-1">
								{#each item.itemContent.features.slice(0, 3) as feature}
									<Badge variant="secondary" class="text-xs">{feature}</Badge>
								{/each}
								{#if item.itemContent.features.length > 3}
									<Badge variant="secondary" class="text-xs">+{item.itemContent.features.length - 3}</Badge>
								{/if}
							</div>
						{/if}

						<!-- View Link -->
						{#if itemUrl}
							<a
								href={itemUrl}
								target={itemUrl.startsWith('/') ? undefined : '_blank'}
								rel={itemUrl.startsWith('/') ? undefined : 'noopener'}
								class="flex items-center gap-1 text-sm text-blue-600 hover:underline"
								onclick={(e) => e.stopPropagation()}
							>
								<ExternalLink class="h-3 w-3" />
								View Listing
							</a>
						{/if}
					</CardContent>
				</Card>
			{/each}
		</div>
	{/if}
</div>
