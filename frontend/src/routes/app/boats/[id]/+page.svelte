<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { page } from '$app/stores';
	import { goto } from '$app/navigation';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { startEnrichment } from '$lib/services/enrichmentService';
	import { EnrichmentScope, EnrichmentPriority } from '$lib/types/enrichment';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import ImageGallery from '$lib/components/common/ImageGallery.svelte';
	import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';
	import BoatDescription from '$lib/components/boats/BoatDescription.svelte';
	import BoatLoreTab from '$lib/components/atlas/BoatLoreTab.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import PriceTrendChart from '$lib/components/charts/PriceTrendChart.svelte';
	import type { PriceTrendDataPoint } from '$lib/types/charts';
	import type { Boat, BoatListing, BoatImage } from '$lib/types/boat';
	import { formatPrice } from '$lib/types/boat';
	import {
		ArrowLeft,
		Search,
		Sailboat,
		Heart,
		Map as MapIcon,
		Share2,
		GitCompare,
		RefreshCw,
		ExternalLink,
		Ship,
		TrendingUp,
		Award,
		Anchor,
		Info,
		Calendar,
		Ruler,
		Scale,
		Wind,
		Home,
		Gauge,
		Database,
		Link
	} from '@lucide/svelte';

	let boat = $state<Boat | null>(null);
	let loading = $state(true);
	let activeSpecTab = $state('Dimensions');
	let images = $state<BoatImage[]>([]);
	let imagesLoading = $state(false);
	let currentListings = $state<BoatListing[]>([]);
	let listingsLoading = $state(false);
	let priceTrends = $state<PriceTrendDataPoint[]>([]);
	let priceTrendsLoading = $state(false);
	let enriching = $state(false);

	const boatId = $derived.by(() => $page.params.id);
	const isAuthenticated = $derived.by(() => authStore.isAuthenticated);
	const isAdmin = $derived.by(() => authStore.user?.roles?.includes('Admin') || authStore.user?.roles?.includes('SuperAdmin'));
	const isFavorite = $derived.by(() => boat ? boatStore.favoriteBoatModels.includes(boat.id.toString()) : false);
	const isInComparison = $derived.by(() => boat ? boatStore.comparisonBoatModels.some(b => b.id === boat!.id) : false);

	// Load boat design details when component mounts or ID changes
	$effect(() => {
		const id = boatId;
		if (id) {
			loadBoatDesignDetails(parseInt(id));
		}
	});

	async function loadBoatDesignDetails(id: number) {
		loading = true;
		try {
			const loadedBoat = await boatStore.loadBoat(id);
			boat = loadedBoat;
			loading = false;

			// Load additional data in background (non-blocking)
			Promise.allSettled([
				loadBoatImages(id),
				loadCurrentListings(id),
				loadPriceTrends(loadedBoat)
			]);

			if (isAuthenticated) {
				boatStore.loadFavoriteBoatModels();
			}
		} catch (error) {
			logger.error('Failed to load boat design details:', error);
			notifications.add({
				type: 'error',
				title: 'Failed to Load Boat Design',
				message: 'Unable to load boat design details. Please try again.',
				duration: 5000
			});
			loading = false;
		}
	}

	async function loadPriceTrends(model: Boat | null) {
		if (!model?.make || !model?.model) return;
		priceTrendsLoading = true;
		try {
			const paged = await apiService.getPriceTrends(model.make, model.model, undefined, '1Y');
			priceTrends = (paged.items ?? []).map((point) => ({
				x: point.date,
				y: point.price,
				date: point.date
			}));
		} catch (error) {
			logger.error('Failed to load price trends:', error);
			priceTrends = [];
		} finally {
			priceTrendsLoading = false;
		}
	}

	async function loadBoatImages(id: number) {
		imagesLoading = true;
		try {
			const response = await apiService.getBoatModelImages(id);
			if (response.success && response.data) {
				images = response.data.items ?? [];
			}
		} catch (error) {
			logger.error('Failed to load boat images:', error);
		} finally {
			imagesLoading = false;
		}
	}

	async function loadCurrentListings(id: number) {
		listingsLoading = true;
		try {
			const response = await apiService.getBoatListings(id, 1, 6);
			if (response.success && response.data) {
				const items = response.data.items || [];
				currentListings = items;
			}
		} catch (error) {
			logger.error('Failed to load current listings:', error);
		} finally {
			listingsLoading = false;
		}
	}

	async function handleEnrich() {
		if (!boat || enriching) return;

		enriching = true;
		try {
			// Enrichment is a background job (no synchronous /api/boats/{id}/enrich
			// endpoint ever existed). Queue a real job-ticket run; the result lands
			// asynchronously via the enrichment pipeline, so we confirm it's queued
			// rather than pretending the boat was enriched in-line.
			const response = await startEnrichment({
				scope: EnrichmentScope.Model,
				boatId: boat.id,
				make: boat.make,
				model: boat.model,
				year: boat.yearIntroduced,
				priority: EnrichmentPriority.Normal,
				forceRefresh: false
			});
			if (response.success && response.data) {
				notifications.add({
					type: 'success',
					title: 'Enrichment queued',
					message: `We're enriching ${boat.make} ${boat.model} in the background — refresh in a bit to see updated data.`
				});
			} else {
				throw new Error(response.error || 'Failed to queue enrichment');
			}
		} catch (error) {
			logger.error('Failed to queue boat enrichment:', error);
			notifications.add({
				type: 'error',
				title: 'Enrichment Failed',
				message: 'Unable to queue enrichment. Please try again later.'
			});
		} finally {
			enriching = false;
		}
	}

	async function toggleFavorite() {
		if (!boat || !isAuthenticated) {
			notifications.add({
				type: 'warning',
				title: 'Sign In Required',
				message: 'Please sign in to save boats to your favorites.'
			});
			return;
		}
		await boatStore.toggleBoatModelFavorite(boat.id);
	}

	// Aggregate prices (average/median) span multiple listings and have no single
	// listing currency; default to USD until the backend reports a boat-level currency.
	function formatBoatStatPrice(price: number) {
		return formatPrice(price, 'USD');
	}

	function addToComparison() {
		if (!boat) return;
		const already = boatStore.comparisonBoatModels.some(b => b.id === boat!.id);
		if (already) {
			goto('/app/comparison?tab=models');
			return;
		}
		boatStore.addToBoatModelComparison(boat);
		const total = boatStore.comparisonBoatModels.length;
		notifications.add({
			type: 'success',
			title: 'Added to comparison',
			message: `${total} of 3 boat models selected.`,
			duration: 5000,
			action: {
				label: 'View comparison',
				handler: () => goto('/app/comparison?tab=models')
			}
		});
	}

	async function shareBoat() {
		if (!boat) return;

		const shareUrl = window.location.href;
		const shareTitle = `${boat.make} ${boat.model} - SailNexus`;
		const shareText = `Check out the ${boat.make} ${boat.model}${boat.lengthOverall ? ` (${boat.lengthOverall}')` : ''} on SailNexus`;

		if (navigator.share) {
			try {
				await navigator.share({
					title: shareTitle,
					text: shareText,
					url: shareUrl
				});
			} catch (error) {
				// User cancelled or share failed - fall back to clipboard
				await copyToClipboard(shareUrl);
			}
		} else {
			await copyToClipboard(shareUrl);
		}
	}

	async function copyToClipboard(text: string) {
		try {
			await navigator.clipboard.writeText(text);
			notifications.add({
				type: 'success',
				title: 'Link Copied',
				message: 'Boat link copied to clipboard!'
			});
		} catch (error) {
			notifications.add({
				type: 'error',
				title: 'Copy Failed',
				message: 'Unable to copy link. Please copy the URL manually.'
			});
		}
	}

	function findListingsForBoat() {
		if (boat) {
			window.location.href = `/app/boat-listings?make=${encodeURIComponent(boat.make)}&model=${encodeURIComponent(boat.model)}`;
		}
	}

	function getComfortRatingLabel(ratio: number): string {
		if (ratio >= 40) return 'Very Comfortable';
		if (ratio >= 30) return 'Comfortable';
		if (ratio >= 20) return 'Average';
		return 'Sport-oriented';
	}

	function getComfortRatingColor(ratio: number): string {
		if (ratio >= 40) return 'text-green-600 dark:text-green-400';
		if (ratio >= 30) return 'text-blue-600 dark:text-blue-400';
		if (ratio >= 20) return 'text-yellow-600 dark:text-yellow-400';
		return 'text-orange-600 dark:text-orange-400';
	}

	function getCapsizeRatingLabel(value: number): string {
		if (value < 2) return 'Offshore Capable';
		return 'Coastal/Inshore';
	}

	function getCapsizeRatingColor(value: number): string {
		if (value < 2) return 'text-green-600 dark:text-green-400';
		return 'text-amber-600 dark:text-amber-400';
	}

	function getSailboatDataUrl(make: string, model: string): string {
		const slug = `${make}-${model}`.toLowerCase().replace(/\s+/g, '-').replace(/[^a-z0-9-]/g, '');
		return `https://sailboatdata.com/sailboat/${slug}`;
	}

	function formatNumber(num: number | undefined | null): string | null {
		if (num === undefined || num === null) return null;
		return num.toLocaleString();
	}

	function formatDecimal(num: number | undefined | null, decimals: number = 2): string | null {
		if (num === undefined || num === null) return null;
		return num.toFixed(decimals);
	}

	// Helper to check if a value exists and is meaningful
	function hasValue(val: unknown): boolean {
		return val !== undefined && val !== null && val !== '' && val !== 0;
	}

	// Realistic validation functions for specific measurements
	// These thresholds accommodate various boat types from small dinghies to large cruisers
	function isRealisticDraft(val: number | null | undefined): boolean {
		// Draft: 0.5' (small dinghies) to 25' (large racing yachts/multihulls)
		return val != null && val >= 0.5 && val <= 25;
	}

	function isRealisticDisplacement(val: number | null | undefined): boolean {
		// Displacement: 50 lbs (small dinghies) to 500,000 lbs (large cruisers)
		return val != null && val >= 50;
	}

	function isRealisticLength(val: number | null | undefined): boolean {
		// Length: 8' (dinghies) to 200' (superyachts)
		return val != null && val >= 8 && val <= 200;
	}

	function isRealisticBeam(val: number | null | undefined): boolean {
		// Beam: 2' (narrow racing boats) to 50' (large catamarans)
		return val != null && val >= 2 && val <= 50;
	}

	function isValidRating(val: number | null | undefined): boolean {
		// Ratings must be positive and meaningful (>= 1 to avoid 0.001 garbage)
		return val != null && val >= 1;
	}

	// Build dynamic spec list - only includes rows with actual data
	type SpecItem = { label: string; value: string; unit?: string };

	function buildDimensionSpecs(b: Boat): SpecItem[] {
		const specs: SpecItem[] = [];

		// Primary dimensions (most important first)
		if (hasValue(b.lengthOverall)) specs.push({ label: 'Length Overall (LOA)', value: String(b.lengthOverall), unit: 'ft' });
		if (hasValue(b.lengthWaterline)) specs.push({ label: 'Length on Waterline (LWL)', value: String(b.lengthWaterline), unit: 'ft' });
		if (hasValue(b.beam)) specs.push({ label: 'Beam', value: String(b.beam), unit: 'ft' });
		if (isRealisticDraft(b.draft)) specs.push({ label: 'Draft', value: String(b.draft), unit: 'ft' });
		if (hasValue(b.draftMinimum) && hasValue(b.draftMaximum)) {
			specs.push({ label: 'Draft Range', value: `${b.draftMinimum} - ${b.draftMaximum}`, unit: 'ft' });
		}

		// Weight specs
		if (isRealisticDisplacement(b.displacement)) specs.push({ label: 'Displacement', value: formatNumber(b.displacement) || '', unit: 'lbs' });
		if (hasValue(b.ballast)) specs.push({ label: 'Ballast', value: formatNumber(b.ballast) || '', unit: 'lbs' });
		if (b.ballastType) specs.push({ label: 'Ballast Type', value: b.ballastType });
		if (hasValue(b.ballast) && hasValue(b.displacement)) {
			specs.push({ label: 'Ballast Ratio', value: ((b.ballast! / b.displacement!) * 100).toFixed(1), unit: '%' });
		}
		if (hasValue(b.displacementLengthRatio)) specs.push({ label: 'D/L Ratio', value: formatDecimal(b.displacementLengthRatio) || '' });

		return specs;
	}

	function buildConstructionSpecs(b: Boat): SpecItem[] {
		const specs: SpecItem[] = [];

		// Hull & Construction
		if (b.hullMaterial) specs.push({ label: 'Hull Material', value: b.hullMaterial });
		if (b.hullTypeDetailed) specs.push({ label: 'Hull Type', value: b.hullTypeDetailed });
		if (b.keelType) specs.push({ label: 'Keel Type', value: b.keelType });
		if (b.constructionMethod) specs.push({ label: 'Construction Method', value: b.constructionMethod });
		if (b.riggingTypeDetailed) specs.push({ label: 'Rig Type', value: b.riggingTypeDetailed });

		// Designer & Builder
		if (b.designer) specs.push({ label: 'Designer', value: b.designer });
		if (b.designerFull && b.designerFull !== b.designer) specs.push({ label: 'Designer (Full)', value: b.designerFull });
		if (b.builder) specs.push({ label: 'Builder', value: b.builder });
		if (b.builderHistory) specs.push({ label: 'Builder History', value: b.builderHistory });

		return specs;
	}

	function buildPerformanceSpecs(b: Boat): SpecItem[] {
		const specs: SpecItem[] = [];

		// Sail Area
		const totalSailArea = b.sailAreaTotal || b.sailArea;
		if (hasValue(totalSailArea)) specs.push({ label: 'Sail Area (Total)', value: formatNumber(totalSailArea) || '', unit: 'sq ft' });
		if (hasValue(b.sailAreaMain)) specs.push({ label: 'Main Sail Area', value: formatNumber(b.sailAreaMain) || '', unit: 'sq ft' });
		if (hasValue(b.sailAreaJib)) specs.push({ label: 'Jib Area', value: formatNumber(b.sailAreaJib) || '', unit: 'sq ft' });
		if (hasValue(b.sailAreaSpinnaker)) specs.push({ label: 'Spinnaker Area', value: formatNumber(b.sailAreaSpinnaker) || '', unit: 'sq ft' });
		if (hasValue(b.sailAreaDisplacementRatio)) specs.push({ label: 'SA/D Ratio', value: formatDecimal(b.sailAreaDisplacementRatio) || '' });

		// Performance metrics
		if (hasValue(b.comfortRatio)) specs.push({ label: 'Comfort Ratio', value: formatDecimal(b.comfortRatio) || '' });
		if (hasValue(b.capsizeScreeningFormula)) specs.push({ label: 'Capsize Screening', value: formatDecimal(b.capsizeScreeningFormula) || '' });
		if (hasValue(b.hullSpeed)) specs.push({ label: 'Hull Speed', value: formatDecimal(b.hullSpeed) || '', unit: 'knots' });
		if (hasValue(b.mastHeight)) specs.push({ label: 'Mast Height', value: String(b.mastHeight), unit: 'ft' });

		return specs;
	}

	function buildAccommodationSpecs(b: Boat): SpecItem[] {
		const specs: SpecItem[] = [];

		// Living quarters
		if (hasValue(b.cabins)) specs.push({ label: 'Cabins', value: String(b.cabins) });
		if (hasValue(b.berths)) specs.push({ label: 'Berths', value: String(b.berths) });
		if (hasValue(b.heads)) specs.push({ label: 'Heads', value: String(b.heads) });
		if (hasValue(b.showers)) specs.push({ label: 'Showers', value: String(b.showers) });
		if (b.galleyType) specs.push({ label: 'Galley Type', value: b.galleyType });

		// Capacities
		if (hasValue(b.waterCapacity)) specs.push({ label: 'Water Capacity', value: String(b.waterCapacity), unit: 'gal' });
		if (hasValue(b.fuelCapacity)) specs.push({ label: 'Fuel Capacity', value: String(b.fuelCapacity), unit: 'gal' });
		if (hasValue(b.holdingCapacity)) specs.push({ label: 'Holding Capacity', value: String(b.holdingCapacity), unit: 'gal' });

		return specs;
	}

	function buildPropulsionSpecs(b: Boat): SpecItem[] {
		const specs: SpecItem[] = [];

		if (b.engine) specs.push({ label: 'Engine', value: b.engine });
		if (b.engineType) specs.push({ label: 'Engine Type', value: b.engineType });
		if (hasValue(b.engineHP)) specs.push({ label: 'Engine HP', value: String(b.engineHP), unit: 'HP' });
		if (hasValue(b.fuelCapacity)) specs.push({ label: 'Fuel Capacity', value: String(b.fuelCapacity), unit: 'gal' });

		return specs;
	}

	function buildProductionSpecs(b: Boat): SpecItem[] {
		const specs: SpecItem[] = [];

		if (hasValue(b.yearIntroduced)) specs.push({ label: 'Year Introduced', value: String(b.yearIntroduced) });
		if (hasValue(b.yearDiscontinued)) {
			specs.push({ label: 'Year Discontinued', value: String(b.yearDiscontinued) });
		} else if (hasValue(b.yearIntroduced)) {
			specs.push({ label: 'Status', value: 'Still in Production' });
		}

		// Calculate production years if we have the data
		if (hasValue(b.yearIntroduced)) {
			if (hasValue(b.yearDiscontinued)) {
				specs.push({ label: 'Production Years', value: `${b.yearDiscontinued! - b.yearIntroduced!} years` });
			} else {
				specs.push({ label: 'Production Years', value: `${new Date().getFullYear() - b.yearIntroduced!}+ years` });
			}
		}

		if (hasValue(b.unitsBuilt)) specs.push({ label: 'Units Built', value: formatNumber(b.unitsBuilt) || '' });
		if (b.alternateName) specs.push({ label: 'Alternate Name', value: b.alternateName });

		return specs;
	}

	// Derived spec lists
	const dimensionSpecs = $derived.by(() => boat ? buildDimensionSpecs(boat) : []);
	const constructionSpecs = $derived.by(() => boat ? buildConstructionSpecs(boat) : []);
	const performanceSpecs = $derived.by(() => boat ? buildPerformanceSpecs(boat) : []);
	const accommodationSpecs = $derived.by(() => boat ? buildAccommodationSpecs(boat) : []);
	const propulsionSpecs = $derived.by(() => boat ? buildPropulsionSpecs(boat) : []);
	const productionSpecs = $derived.by(() => boat ? buildProductionSpecs(boat) : []);

	// Get available tabs (only tabs with data)
	const availableTabs = $derived.by(() => {
		const tabs: { name: string; count: number }[] = [];
		if (dimensionSpecs.length > 0) tabs.push({ name: 'Dimensions', count: dimensionSpecs.length });
		if (constructionSpecs.length > 0) tabs.push({ name: 'Construction', count: constructionSpecs.length });
		if (performanceSpecs.length > 0) tabs.push({ name: 'Performance', count: performanceSpecs.length });
		if (accommodationSpecs.length > 0) tabs.push({ name: 'Accommodations', count: accommodationSpecs.length });
		if (propulsionSpecs.length > 0) tabs.push({ name: 'Propulsion', count: propulsionSpecs.length });
		if (productionSpecs.length > 0) tabs.push({ name: 'Production', count: productionSpecs.length });
		return tabs;
	});

	// Set initial active tab to first available
	$effect(() => {
		const tabs = availableTabs;
		if (tabs.length > 0 && !tabs.find(t => t.name === activeSpecTab)) {
			activeSpecTab = tabs[0].name;
		}
	});

	const currentSpecs = $derived.by(() => {
		switch (activeSpecTab) {
			case 'Dimensions': return dimensionSpecs;
			case 'Construction': return constructionSpecs;
			case 'Performance': return performanceSpecs;
			case 'Accommodations': return accommodationSpecs;
			case 'Propulsion': return propulsionSpecs;
			case 'Production': return productionSpecs;
			default: return [];
		}
	});

	// Check if Design Details sidebar has any content
	const hasDesignDetails = $derived.by(() => {
		if (!boat) return false;
		return Boolean(boat.designer || boat.builder || boat.yearIntroduced || boat.yearDiscontinued || boat.unitsBuilt);
	});

	const galleryImages = $derived.by(() => {
		if (images.length > 0) {
			return images.map(img => ({
				id: img.id,
				url: img.url,
				altText: img.altText || `${boat?.make} ${boat?.model}`,
				width: img.width,
				height: img.height,
				sizeInBytes: img.sizeInBytes,
				isPrimary: img.isPrimary,
				displayOrder: img.displayOrder,
				processedSizes: img.processedSizes
			}));
		}
		// Fall back to boat's embedded images if separate API call returned nothing
		if (boat?.images && boat.images.length > 0) {
			return boat.images.map(img => ({
				id: img.id,
				url: img.url,
				altText: img.altText || `${boat?.make} ${boat?.model}`,
				width: img.width,
				height: img.height,
				sizeInBytes: img.sizeInBytes,
				isPrimary: img.isPrimary,
				displayOrder: img.displayOrder,
				processedSizes: img.processedSizes
			}));
		}
		return [];
	});
</script>

<svelte:head>
	<title>{boat ? `${boat.make} ${boat.model}` : 'Boat Design'} — SailNexus</title>
</svelte:head>

{#if loading}
	<div class="flex justify-center items-center min-h-screen" aria-busy="true">
		<LoadingSpinner size="lg" message="Loading boat design..." />
	</div>
{:else if boat}
	<div class="min-h-screen bg-neutral-50 dark:bg-neutral-900">
		<!-- Header -->
		<div class="bg-card dark:bg-neutral-900 border-b border-border dark:border-neutral-800 shadow-sm">
			<div class="container-wide py-4 sm:py-6">
				<div class="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
					<div class="flex items-center space-x-3">
						<a href="/app/boats" class="btn btn-ghost btn-icon" title="Back to Browse">
							<ArrowLeft class="w-6 h-6" />
						</a>
						<div>
							<h1 class="text-2xl sm:text-3xl font-bold text-neutral-900 dark:text-white maritime-font line-clamp-1">
								{boat.make} {boat.model}
							</h1>
							<div class="flex flex-wrap items-center gap-x-4 text-neutral-600 dark:text-neutral-300 mt-1 text-sm sm:text-base">
								{#if boat.designer}
									<div class="flex items-center space-x-1">
										<span>Designed by {boat.designer}</span>
									</div>
								{/if}
								{#if boat.yearIntroduced}
									<div class="flex items-center space-x-1">
										<Calendar class="w-4 h-4" />
										<span>First built {boat.yearIntroduced}</span>
									</div>
								{/if}
							</div>
						</div>
					</div>

					<!-- Action Buttons -->
					<div class="flex items-center space-x-2">
						<button type="button"
							onclick={toggleFavorite}
							class="btn btn-ghost btn-icon {isFavorite ? 'text-red-500' : ''}"
							title={isFavorite ? 'Remove from Favorites' : 'Save to Favorites'}
							aria-label={isFavorite ? 'Remove from Favorites' : 'Save to Favorites'}
							aria-pressed={isFavorite}
						>
							<Heart class="w-5 h-5" fill={isFavorite ? 'currentColor' : 'none'} />
						</button>
						<button type="button"
							onclick={addToComparison}
							class="btn btn-ghost btn-icon {isInComparison ? 'text-ocean-500' : ''}"
							title={isInComparison ? 'In Comparison' : 'Add to Comparison'}
							aria-label={isInComparison ? 'Already in comparison' : 'Add to Comparison'}
							disabled={isInComparison}
						>
							<GitCompare class="w-5 h-5" />
						</button>
						<a
							href={`/app/market-map?boat=${boat?.id ?? ''}`}
							data-testid="show-in-market-map"
							class="btn btn-ghost btn-icon"
							title="Show in Market Map"
							aria-label="Show this boat in the Market Map"
						>
							<MapIcon class="w-5 h-5" />
						</a>
						<button type="button"
							onclick={shareBoat}
							class="btn btn-ghost btn-icon"
							title="Share"
							aria-label="Share this boat"
						>
							<Share2 class="w-5 h-5" />
						</button>
						{#if isAdmin}
							<button type="button"
								onclick={handleEnrich}
								class="btn btn-ghost btn-icon {enriching ? 'animate-spin' : ''}"
								title="Enrich Data"
								aria-label={enriching ? 'Enriching data...' : 'Enrich boat data'}
								disabled={enriching}
							>
								<RefreshCw class="w-5 h-5" />
							</button>
						{/if}
						<Button
							onclick={findListingsForBoat}
							variant="primary"
							icon={Search}
						>
							Find Listings
						</Button>
					</div>
				</div>
			</div>
		</div>

		<div class="container-wide py-8">
			<div class="grid grid-cols-1 lg:grid-cols-3 gap-8">
				<!-- Main Content -->
				<div class="lg:col-span-2 space-y-8">
					<!-- Image Gallery -->
					<Card>
						<div role="region" aria-label="Image gallery">
						{#if imagesLoading}
							<div class="h-96 flex items-center justify-center" aria-busy="true">
								<LoadingSpinner size="md" message="Loading images..." />
							</div>
						{:else if galleryImages.length > 0}
							<div class="h-96 sm:h-[500px]">
								<ImageGallery
									images={galleryImages}
									showThumbnails={true}
									enableZoom={true}
									enableFullscreen={true}
								/>
							</div>
						{:else}
							<div class="h-64 flex flex-col items-center justify-center text-neutral-500 dark:text-neutral-400 bg-neutral-100 dark:bg-neutral-800 rounded-lg">
								<Ship class="w-12 h-12 mb-4 opacity-50" />
								<p class="text-lg">No images available</p>
								<p class="text-sm mt-1">Images for this model haven't been uploaded yet</p>
							</div>
						{/if}
						</div>
					</Card>

					<!-- About Section -->
					{#if boat.description || boat.historicalNotes}
						<Card>
							<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-4">About the {boat.make} {boat.model}</h2>
							{#if boat.description}
								<BoatDescription text={boat.description} class="mb-4" />
							{/if}
							{#if boat.historicalNotes}
								<div class="mt-4 pt-4 border-t border-border dark:border-neutral-700">
									<h3 class="text-lg font-medium text-neutral-800 dark:text-neutral-200 mb-2">Historical Notes</h3>
									<p class="text-neutral-600 dark:text-neutral-400 leading-relaxed"><GlossaryText text={boat.historicalNotes} /></p>
								</div>
							{/if}
						</Card>
					{/if}

					<!-- Complete Specifications -->
					{#if availableTabs.length > 0}
						<Card>
							<div class="p-6">
								<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-2">Design Specifications</h2>
								<p class="text-sm text-neutral-500 dark:text-neutral-400">Technical specifications for the {boat.make} {boat.model}</p>
							</div>

							<!-- Tabbed Specifications - only show tabs that have data -->
							<div class="border-t border-border dark:border-neutral-800">
								<div class="flex flex-wrap justify-start space-x-2 sm:space-x-4 px-4 sm:px-6 overflow-x-auto py-1" role="tablist" aria-label="Specification categories">
									{#each availableTabs as tab}
										<button type="button"
											onclick={() => activeSpecTab = tab.name}
											role="tab"
											aria-selected={activeSpecTab === tab.name}
											aria-controls="spec-tabpanel-{tab.name.toLowerCase()}"
											id="spec-tab-{tab.name.toLowerCase()}"
											class="py-3 px-2 border-b-2 text-sm transition-colors duration-200 ease-in-out whitespace-nowrap
												{activeSpecTab === tab.name
													? 'border-ocean-500 text-ocean-600 dark:text-ocean-400 font-medium'
													: 'border-transparent text-neutral-500 dark:text-neutral-400 hover:text-neutral-700 dark:hover:text-neutral-200'}"
										>
											{tab.name}
											<span class="ml-1 text-xs text-neutral-400">({tab.count})</span>
										</button>
									{/each}
								</div>
							</div>

							<div class="p-6" role="tabpanel" id="spec-tabpanel-{activeSpecTab.toLowerCase()}" aria-labelledby="spec-tab-{activeSpecTab.toLowerCase()}">
								{#if currentSpecs.length > 0}
									{@const specs = currentSpecs}
									{@const midpoint = Math.ceil(specs.length / 2)}
									{@const leftSpecs = specs.slice(0, midpoint)}
									{@const rightSpecs = specs.slice(midpoint)}

									<!-- Split specs into two columns for larger lists -->
									<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
										<div class="space-y-3">
											{#each leftSpecs as spec}
												<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800">
													<span class="text-neutral-600 dark:text-neutral-400">{spec.label}</span>
													<span class="font-medium text-neutral-900 dark:text-white text-right max-w-[200px]">
														<GlossaryText text={spec.value ?? ''} />{#if spec.unit} {spec.unit}{/if}
													</span>
												</div>
											{/each}
										</div>

										{#if rightSpecs.length > 0}
											<div class="space-y-3">
												{#each rightSpecs as spec}
													<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800">
														<span class="text-neutral-600 dark:text-neutral-400">{spec.label}</span>
														<span class="font-medium text-neutral-900 dark:text-white text-right max-w-[200px]">
															<GlossaryText text={spec.value ?? ''} />{#if spec.unit} {spec.unit}{/if}
														</span>
													</div>
												{/each}
											</div>
										{/if}
									</div>
								{:else}
									<p class="text-neutral-500 dark:text-neutral-400 text-center py-8">No specifications available for this section.</p>
								{/if}
							</div>
						</Card>
					{/if}

					<!-- Boat Lore -->
					{#if boat?.id}
						<BoatLoreTab boatId={boat.id} />
					{/if}

					<!-- Price Trends -->
					<Card>
						<div class="p-6">
							<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-4">
								{boat.make} {boat.model} Price Trends
							</h2>
							{#if priceTrendsLoading}
								<div class="flex items-center justify-center h-48">
									<LoadingSpinner size="md" message="Loading price trends..." />
								</div>
							{:else if priceTrends.length > 1}
								<PriceTrendChart data={priceTrends} title="" height={320} timeRange="1Y" />
								<p class="text-xs text-neutral-500 dark:text-neutral-400 mt-3">
									Average asking price across {boat.make} {boat.model} listings over the past year.
								</p>
							{:else}
								<div class="text-center py-8 bg-neutral-100 dark:bg-neutral-800 rounded-lg">
									<TrendingUp class="w-12 h-12 mx-auto text-neutral-400 mb-3" />
									<p class="text-neutral-600 dark:text-neutral-400">Not enough listing data yet for a price trend</p>
									<p class="text-sm text-neutral-500 dark:text-neutral-500 mt-1">Trends appear once this model has price history across listings</p>
								</div>
							{/if}
						</div>
					</Card>

					<!-- Current Listings Preview -->
					<Card>
						<div class="p-6">
							<div class="flex items-center justify-between mb-4">
								<h2 class="text-xl font-semibold text-neutral-900 dark:text-white">
									{boat.make} {boat.model} Boats For Sale
								</h2>
								{#if boat.listingCount > 0}
									<span class="px-3 py-1 bg-ocean-100 dark:bg-ocean-900 text-ocean-700 dark:text-ocean-300 rounded-full text-sm font-medium">
										{boat.listingCount} Available
									</span>
								{/if}
							</div>
						</div>

						{#if listingsLoading}
							<div class="p-6 pt-0">
								<div class="flex items-center justify-center h-32">
									<LoadingSpinner size="md" message="Loading listings..." />
								</div>
							</div>
						{:else if currentListings.length > 0}
							<div class="px-6 pb-6">
								<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
									{#each currentListings.slice(0, 6) as listing}
										<a
											href="/app/boat-listings/{listing.id}"
											class="block bg-neutral-50 dark:bg-neutral-800 rounded-lg overflow-hidden hover:shadow-md transition-shadow"
										>
											{#if listing.mainImageUrl}
												<img
													src={listing.mainImageUrl}
													alt="{listing.year} {listing.make} {listing.model}"
													class="w-full h-32 object-cover"
												/>
											{:else}
												<div class="w-full h-32 bg-neutral-200 dark:bg-neutral-700 flex items-center justify-center">
													<Sailboat class="w-8 h-8 text-neutral-400" />
												</div>
											{/if}
											<div class="p-3">
												<div class="font-medium text-neutral-900 dark:text-white text-sm truncate">
													{listing.year || ''} {listing.make} {listing.model}
												</div>
												<div class="text-ocean-600 dark:text-ocean-400 font-semibold mt-1">
													{formatPrice(listing.price, listing.currency)}
												</div>
												{#if listing.city || listing.state}
													<div class="text-neutral-500 dark:text-neutral-400 text-xs mt-1">
														{[listing.city, listing.state].filter(Boolean).join(', ')}
													</div>
												{/if}
											</div>
										</a>
									{/each}
								</div>
								{#if boat.listingCount > 6}
									<div class="mt-4 text-center">
										<Button onclick={findListingsForBoat} variant="secondary" icon={ArrowLeft}>
											View All {boat.listingCount} Listings
										</Button>
									</div>
								{/if}
							</div>
						{:else}
							<div class="px-6 pb-6">
								<div class="text-center py-8 bg-neutral-100 dark:bg-neutral-800 rounded-lg">
									<Sailboat class="w-12 h-12 mx-auto text-neutral-400 mb-3" />
									<p class="text-neutral-600 dark:text-neutral-400">No boats currently for sale</p>
									<p class="text-sm text-neutral-500 dark:text-neutral-500 mt-1">Check back later or set up an alert</p>
								</div>
							</div>
						{/if}
					</Card>
				</div>

				<!-- Sidebar -->
				<div class="space-y-6">
					<!-- Key Stats -->
					<Card>
						<div class="text-center p-6">
							<div class="text-3xl font-bold text-neutral-900 dark:text-white mb-2">
								{#if boat.lengthOverall}
									{boat.lengthOverall}' Sailboat
								{:else}
									{boat.make} {boat.model}
								{/if}
							</div>
							{#if boat.lengthOverall}
								<div class="text-neutral-600 dark:text-neutral-400 mb-4">
									{boat.make} {boat.model}
								</div>
							{/if}

							{#if boat.category}
								<div class="flex items-center justify-center space-x-2 p-3 bg-ocean-50 dark:bg-ocean-950 rounded-lg mt-4">
									<Sailboat class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
									<span class="text-lg font-semibold text-ocean-600 dark:text-ocean-400">
										<GlossaryText text={boat.category} />
									</span>
								</div>
							{/if}
						</div>
					</Card>

					<!-- Market Overview -->
					{#if boat.listingCount > 0 || boat.averageListingPrice || boat.medianListingPrice}
						<Card>
							<h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4 flex items-center">
								<TrendingUp class="w-5 h-5 mr-2 text-ocean-500" />
								Market Overview
							</h3>
							<div class="space-y-4">
								<div class="flex items-center justify-between p-3 bg-ocean-50 dark:bg-ocean-950 rounded-lg">
									<span class="text-neutral-600 dark:text-neutral-400">For Sale</span>
									<span class="text-2xl font-bold text-ocean-600 dark:text-ocean-400" aria-live="polite">{boat.listingCount}</span>
								</div>
								{#if boat.averageListingPrice}
									<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800">
										<span class="text-neutral-600 dark:text-neutral-400">Average Price</span>
										<span class="font-semibold text-neutral-900 dark:text-white">{formatBoatStatPrice(boat.averageListingPrice)}</span>
									</div>
								{/if}
								{#if boat.medianListingPrice}
									<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800">
										<span class="text-neutral-600 dark:text-neutral-400">Median Price</span>
										<span class="font-semibold text-neutral-900 dark:text-white">{formatBoatStatPrice(boat.medianListingPrice)}</span>
									</div>
								{/if}
							</div>
						</Card>
					{/if}

					<!-- Performance Ratings -->
					{#if isValidRating(boat.comfortRatio) || isValidRating(boat.capsizeScreeningFormula) || isValidRating(boat.hullSpeed)}
						<Card>
							<h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4 flex items-center">
								<Gauge class="w-5 h-5 mr-2 text-ocean-500" />
								Performance Ratings
							</h3>
							<div class="space-y-4">
								{#if isValidRating(boat.comfortRatio)}
									<div class="space-y-2">
										<div class="flex justify-between text-sm">
											<span class="text-neutral-600 dark:text-neutral-400">Comfort Ratio</span>
											<span class="font-medium {getComfortRatingColor(boat.comfortRatio!)}">
												{getComfortRatingLabel(boat.comfortRatio!)}
											</span>
										</div>
										<div class="w-full bg-neutral-200 dark:bg-neutral-700 rounded-full h-2.5">
											<div
												class="h-2.5 rounded-full transition-all duration-500 {boat.comfortRatio! >= 40 ? 'bg-green-500' : boat.comfortRatio! >= 30 ? 'bg-blue-500' : boat.comfortRatio! >= 20 ? 'bg-yellow-500' : 'bg-orange-500'}"
												style="width: {Math.min((boat.comfortRatio! / 60) * 100, 100)}%"
											></div>
										</div>
										<div class="text-xs text-neutral-500 dark:text-neutral-400 text-center">
											{formatDecimal(boat.comfortRatio)} (Scale: 0-60)
										</div>
									</div>
								{/if}

								{#if isValidRating(boat.capsizeScreeningFormula)}
									<div class="space-y-2">
										<div class="flex justify-between text-sm">
											<span class="text-neutral-600 dark:text-neutral-400">Capsize Screening</span>
											<span class="font-medium {getCapsizeRatingColor(boat.capsizeScreeningFormula!)}">
												{getCapsizeRatingLabel(boat.capsizeScreeningFormula!)}
											</span>
										</div>
										<div class="w-full bg-neutral-200 dark:bg-neutral-700 rounded-full h-2.5">
											<div
												class="h-2.5 rounded-full transition-all duration-500 {boat.capsizeScreeningFormula! < 2 ? 'bg-green-500' : 'bg-amber-500'}"
												style="width: {Math.min((boat.capsizeScreeningFormula! / 3) * 100, 100)}%"
											></div>
										</div>
										<div class="text-xs text-neutral-500 dark:text-neutral-400 text-center">
											{formatDecimal(boat.capsizeScreeningFormula)} (Lower is better, &lt;2 is offshore capable)
										</div>
									</div>
								{/if}

								{#if isValidRating(boat.hullSpeed)}
									<div class="flex justify-between py-2 border-t border-neutral-100 dark:border-neutral-800">
										<span class="text-neutral-600 dark:text-neutral-400">Hull Speed</span>
										<span class="font-semibold text-neutral-900 dark:text-white">{formatDecimal(boat.hullSpeed)} knots</span>
									</div>
								{/if}
							</div>
						</Card>
					{/if}

					<!-- Design Details - only show if there's data -->
					{#if hasDesignDetails}
						<Card>
							<h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4 flex items-center">
								<Info class="w-5 h-5 mr-2 text-ocean-500" />
								Design Details
							</h3>

							<div class="space-y-2 text-neutral-700 dark:text-neutral-300">
								{#if boat.designer}
									<div class="flex justify-between">
										<span class="text-neutral-600 dark:text-neutral-400">Designer:</span>
										<span class="font-medium"><GlossaryText text={boat.designer} /></span>
									</div>
								{/if}

								{#if boat.builder}
									<div class="flex justify-between">
										<span class="text-neutral-600 dark:text-neutral-400">Builder:</span>
										<span class="font-medium"><GlossaryText text={boat.builder} /></span>
									</div>
								{/if}

								{#if boat.yearIntroduced}
									<div class="flex justify-between">
										<span class="text-neutral-600 dark:text-neutral-400">First Built:</span>
										<span class="font-medium">{boat.yearIntroduced}</span>
									</div>
								{/if}

								{#if boat.yearDiscontinued}
									<div class="flex justify-between">
										<span class="text-neutral-600 dark:text-neutral-400">Last Built:</span>
										<span class="font-medium">{boat.yearDiscontinued}</span>
									</div>
								{/if}

								{#if boat.unitsBuilt}
									<div class="flex justify-between">
										<span class="text-neutral-600 dark:text-neutral-400">Units Built:</span>
										<span class="font-medium">{formatNumber(boat.unitsBuilt)}</span>
									</div>
								{/if}
							</div>
						</Card>
					{/if}

					<!-- External Resources -->
					<Card>
						<h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4 flex items-center">
							<Link class="w-5 h-5 mr-2 text-ocean-500" />
							External Resources
						</h3>
						<div class="space-y-2">
							<a
								href={getSailboatDataUrl(boat.make, boat.model)}
								target="_blank"
								rel="noopener noreferrer"
								class="flex items-center justify-between p-3 bg-neutral-50 dark:bg-neutral-800 rounded-lg hover:bg-neutral-100 dark:hover:bg-neutral-700 transition-colors"
							>
								<span class="text-neutral-700 dark:text-neutral-300">SailboatData.com</span>
								<ExternalLink class="w-4 h-4 text-neutral-400" />
							</a>
						</div>
					</Card>

					<!-- Data Quality - Admin Only -->
					{#if isAdmin}
						<Card>
							<h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4 flex items-center">
								<Database class="w-5 h-5 mr-2 text-ocean-500" />
								Data Quality
							</h3>
							<div class="space-y-3">
								{#if boat.lastUpdatedDate}
									<div class="flex justify-between text-sm">
										<span class="text-neutral-600 dark:text-neutral-400">Last Updated</span>
										<span class="font-medium text-neutral-900 dark:text-white">
											{new Date(boat.lastUpdatedDate).toLocaleDateString()}
										</span>
									</div>
								{/if}
								{#if boat.createdDate}
									<div class="flex justify-between text-sm">
										<span class="text-neutral-600 dark:text-neutral-400">Created</span>
										<span class="font-medium text-neutral-900 dark:text-white">
											{new Date(boat.createdDate).toLocaleDateString()}
										</span>
									</div>
								{/if}
								<div class="pt-3 border-t border-border dark:border-neutral-700">
									<Button
										onclick={handleEnrich}
										variant="secondary"
										class="w-full"
										disabled={enriching}
									>
										{#if enriching}
											<RefreshCw class="w-4 h-4 mr-2 animate-spin" />
											Enriching...
										{:else}
											<RefreshCw class="w-4 h-4 mr-2" />
											Enrich Data
										{/if}
									</Button>
								</div>
							</div>
						</Card>
					{/if}

					<!-- Find Listings CTA -->
					<Card class="bg-gradient-to-br from-ocean-500 to-ocean-700 text-white">
						<div class="p-6 text-center">
							<Anchor class="w-12 h-12 mx-auto mb-4 opacity-90" />
							<h3 class="text-xl font-bold mb-2">Find Your {boat.make} {boat.model}</h3>
							<p class="text-ocean-100 mb-4 text-sm">
								{boat.listingCount > 0
									? `Browse ${boat.listingCount} boats currently for sale`
									: 'Set up alerts to be notified when one becomes available'}
							</p>
							<Button
								onclick={findListingsForBoat}
								variant="secondary"
								class="w-full bg-white text-ocean-700 hover:bg-ocean-50"
							>
								<Search class="w-4 h-4 mr-2" />
								{boat.listingCount > 0 ? `View ${boat.listingCount} Listings` : 'Search Listings'}
							</Button>
						</div>
					</Card>
				</div>
			</div>
		</div>
	</div>
{:else}
	<div class="flex justify-center items-center min-h-screen px-4 text-center">
		<div class="max-w-md mx-auto p-6 bg-card dark:bg-neutral-900 rounded-xl shadow-lg">
			<h2 class="text-2xl font-bold text-neutral-900 dark:text-white mb-4">Boat Design Not Found</h2>
			<p class="text-neutral-600 dark:text-neutral-300 mb-6">The boat design you're looking for doesn't exist.</p>
			<Button href="/app/boats" variant="primary">
				Back to Browse
			</Button>
		</div>
	</div>
{/if}
