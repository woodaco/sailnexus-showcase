<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, untrack } from 'svelte';
	import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';
	import BoatDescription from '$lib/components/boats/BoatDescription.svelte';
	import BoatSpecsTabs from './_components/BoatSpecsTabs.svelte';
	import { buildJsonLd } from './_components/seo';
	import { atlasStore } from '$lib/stores/atlasStore.svelte';
	import type { PageData } from './$types';
	/**
	 * Public Boat Listing Detail Page - Thin wrapper around shared components
	 *
	 * This page reuses the same components as /app/boat-listings/[id] but:
	 * - Shows signup prompts for auth-required actions (favorite, compare, contact, etc.)
	 * - Shows BlurredContent for Pro features (AI analysis)
	 * - Redirects authenticated users to /app/boat-listings/[id]
	 *
	 * Boat record + gallery images are pre-fetched in +page.ts so the
	 * initial HTML response carries the title, description, OG tags, and
	 * JSON-LD Product schema for crawlers.
	 */
	import { page } from '$app/stores';
	import { goto } from '$app/navigation';
	import { browser } from '$app/environment';
	import { LocalStorageKeys } from '$lib/constants/localStorage';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { imageService, type ListingImage } from '$lib/services/imageService';

	let { data }: { data: PageData } = $props();
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import ImageGallery from '$lib/components/common/ImageGallery.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import SignupPrompt from '$lib/components/common/SignupPrompt.svelte';
	import BlurredContent from '$lib/components/common/BlurredContent.svelte';
	import {
		PriceHistoryTeaser,
		SimilarBoatsTeaser,
		LocationScoreTeaser,
		TravelCostTeaser,
		MarketInsightsBadge,
		EngagementCTA,
		TrustIndicators
	} from '$lib/components/conversion';
	import type { BoatListing, PriceHistory } from '$lib/types/boat';
	import { formatPrice } from '$lib/types/boat';
	import { formatDealScore, dealScoreColorClass } from '$lib/utils/scoring/dealScore';
	import type { LocationScoreDto } from '$lib/types/locationIntelligence';

	type TravelTeaserData = {
		drivingCost?: number;
		flyingCost?: number;
		shippingCost?: number;
		distance?: number;
		recommendedMethod?: 'drive' | 'fly' | 'ship';
		drivingTime?: string;
	};
	import {
		Heart, Share2, MapPin, Calendar, Ruler, Anchor, Star, TrendingUp,
		ArrowLeft, Download, ExternalLink, CheckCircle, UserPlus, Ship,
		GitCompare, Phone, Mail, Eye
	} from '@lucide/svelte';

	// Seed local state from the load function's `data` prop. `untrack`
	// silences the "only captures initial value" warning — this is
	// intentional: we snapshot once and let an $effect keyed on `boatId`
	// re-hydrate when the user navigates to a different listing.
	let boat = $state<BoatListing | null>(untrack(() => data.boat ?? null));
	let loading = $state(untrack(() => data.boat == null));
	let images = $state<ListingImage[]>(untrack(() => data.images ?? []));
	let imagesLoading = $state(false);
	let showSignupPrompt = $state(false);
	let signupPromptFeature = $state('favorites');
	let userLocation = $state<{ lat: number; lon: number } | null>(null);

	// Teaser data for conversion components
	let similarBoats = $state<BoatListing[]>([]);
	let priceHistory = $state<PriceHistory[]>([]);
	let locationScoreData = $state<LocationScoreDto | undefined>(undefined);
	let travelData = $state<TravelTeaserData | undefined>(undefined);
	let marketAverage = $state<number | undefined>(undefined);

	const boatId = $derived($page.params.id);

	// Redirect authenticated users
	$effect(() => {
		if (browser && authStore.isAuthenticated && boatId) {
			goto(`/app/boat-listings/${boatId}`);
		}
	});

	// Load boat details — if +page.ts already supplied the record we skip
	// the round-trip and just hydrate the auxiliary data on mount. When
	// the user navigates between listing IDs, the `data` prop refreshes
	// from the load function, so we re-seed local state in lockstep.
	$effect(() => {
		const id = boatId;
		if (!id) return;
		const numericId = parseInt(id);
		const fromData = data.boat;
		if (fromData && fromData.id === numericId) {
			boat = fromData;
			loading = false;
			if (data.images?.length) images = data.images;
			loadAuxData(numericId);
		} else if (boat && boat.id === numericId) {
			loadAuxData(numericId);
		} else {
			loadBoatDetails(numericId);
		}
	});

	async function loadBoatDetails(id: number) {
		loading = true;
		try {
			boat = await boatStore.loadBoatListing(id);
			loading = false;
			loadAuxData(id);
		} catch (error) {
			logger.error('Failed to load boat:', error);
			loading = false;
		}
	}

	function loadAuxData(id: number) {
		// Already-prefetched images skip the network entirely; the rest run
		// in parallel as background hydration so the SSR'd HTML paints
		// immediately while supplementary data streams in.
		const tasks: Promise<unknown>[] = [
			getUserLocation(),
			loadSimilarBoats(id),
			loadPriceHistory(id)
		];
		if (images.length === 0) {
			tasks.push(loadImages(id));
		}
		// Auth-gated background fetches — only fire when we have a token so
		// unauthenticated visitors never trigger a guaranteed-401.
		const hasAuth = browser && !!localStorage.getItem(LocalStorageKeys.AuthToken);
		if (hasAuth) {
			tasks.push(loadDealAnalysis(id));
			tasks.push(loadLocationScore(id));
		}
		Promise.allSettled(tasks);
	}

	async function loadImages(boatId: number) {
		imagesLoading = true;
		try {
			const imagesData = await imageService.getListingImages(boatId);
			if (imagesData?.images) {
				images = imageService.sortImagesByPriority(imagesData.images);
				if (images.length > 0) imageService.preloadListingImages(boatId, 3);
			} else {
				images = [];
			}
		} catch (error) {
			logger.error('Failed to load images:', error);
			images = [];
		} finally {
			imagesLoading = false;
		}
	}

	async function loadDealAnalysis(boatId: number) {
		// Deal analysis is a Pro feature — gated server-side via [Authorize]
		// and the public page hides it behind a BlurredContent CTA. Skip
		// the request when unauthenticated to keep network errors at zero.
		if (!browser || !localStorage.getItem(LocalStorageKeys.AuthToken)) {
			return;
		}
		try {
			const response = await apiService.getDealAnalysis(boatId);
			if (response.success && response.data && boat) {
				boat.dealAnalysis = response.data;
			}
		} catch (error) {
			logger.warn('Failed to load deal analysis', {
				error: error instanceof Error ? error.message : String(error)
			});
		}
	}

	async function getUserLocation() {
		if ('geolocation' in navigator) {
			try {
				const position = await new Promise<GeolocationPosition>((resolve, reject) => {
					navigator.geolocation.getCurrentPosition(resolve, reject, { timeout: 10000, maximumAge: 300000 });
				});
				userLocation = { lat: position.coords.latitude, lon: position.coords.longitude };
				// Update travel data with user location
				if (boat) {
					loadTravelData(boat.id);
				}
			} catch (error) {
				logger.warn('Unable to get user location', { error: error instanceof Error ? error.message : String(error) });
			}
		}
	}

	async function loadSimilarBoats(boatId: number) {
		try {
			const response = await apiService.getSimilarBoats(boatId);
			if (response.success && response.data) {
				similarBoats = (response.data.items ?? []).slice(0, 8);
				if (similarBoats.length > 0) {
					marketAverage = similarBoats.reduce((sum, b) => sum + (b.price || 0), 0) / similarBoats.length;
				}
			}
		} catch (error) {
			logger.warn('Failed to load similar boats', { error: error instanceof Error ? error.message : String(error) });
		}
	}

	async function loadPriceHistory(boatId: number) {
		try {
			const response = await apiService.getPriceHistory(boatId);
			if (response.success && response.data) {
				priceHistory = response.data.items ?? [];
			}
		} catch (error) {
			logger.warn('Failed to load price history', { error: error instanceof Error ? error.message : String(error) });
		}
	}

	async function loadLocationScore(boatId: number) {
		// /api/locationintelligence/* requires auth (LocationIntelligenceController is
		// [Authorize]); skip outright for guests so the public detail page doesn't
		// fire a guaranteed-401 on every anon view (sister to commit 0d69a48f which
		// fixed the same pattern on listing-card components).
		if (!browser || !localStorage.getItem(LocalStorageKeys.AuthToken)) {
			return;
		}
		try {
			const response = await apiService.getLocationScores([boatId]);
			if (response.success && response.data && response.data[boatId]) {
				locationScoreData = response.data[boatId];
			}
		} catch (error) {
			// Location score may not be available for all listings
			logger.debug('Location score not available', { error: error instanceof Error ? error.message : String(error) });
		}
	}

	async function loadTravelData(boatId: number) {
		if (!userLocation) return;
		// Same auth gate as loadLocationScore — calculate-travel-cost is part of
		// the same [Authorize] LocationIntelligenceController.
		if (!browser || !localStorage.getItem(LocalStorageKeys.AuthToken)) {
			return;
		}
		try {
			const response = await apiService.calculateTravelCost(boatId, {
				boatId,
				userLatitude: userLocation.lat,
				userLongitude: userLocation.lon
			});
			if (response.success && response.data) {
				const dto = response.data;
				const method = dto.recommendedMethod;
				const normalizedMethod: 'drive' | 'fly' | 'ship' | undefined =
					method === 'drive' || method === 'fly' || method === 'ship' ? method : undefined;
				const driveHours = dto.drivingOption?.estimatedTimeHours;
				travelData = {
					drivingCost: dto.drivingOption?.totalCost,
					flyingCost: dto.flightOption?.totalCost,
					shippingCost: dto.boatShippingCosts?.overlandCost,
					distance: dto.distance,
					recommendedMethod: normalizedMethod,
					drivingTime: driveHours !== undefined ? `${driveHours.toFixed(1)}h` : undefined
				};
			}
		} catch (error) {
			logger.debug('Travel estimate not available', { error: error instanceof Error ? error.message : String(error) });
		}
	}

	// Prompt signup for gated features
	function promptSignup(feature: string) {
		signupPromptFeature = feature;
		showSignupPrompt = true;
	}

	async function shareBoat() {
		if (!boat) return;
		const url = window.location.href;
		if (navigator.share) {
			try { await navigator.share({ title: `${boat.year} ${boat.make} ${boat.model}`, url }); } catch { await navigator.clipboard.writeText(url); }
		} else { await navigator.clipboard.writeText(url); }
	}

	function findSimilar() {
		if (boat) goto(`/boat-listings?make=${encodeURIComponent(boat.make || '')}&model=${encodeURIComponent(boat.model || '')}`);
	}

	function viewBoatModel() {
		if (boat?.boatId) goto(`/boats/${boat.boatId}`);
	}

	onMount(() => {
		void atlasStore.loadGlossary();
	});

	// SEO metadata derivations
	const pageTitle = $derived(
		boat ? `${boat.year} ${boat.make} ${boat.model} for Sale — SailNexus` : 'Boat Listing — SailNexus'
	);
	const pageDescription = $derived(
		boat
			? `${boat.year} ${boat.make} ${boat.model} listed at ${formatPrice(boat.price)} in ${boat.city ?? ''}${boat.city && boat.state ? ', ' : ''}${boat.state ?? ''}. View specs, photos, and details on SailNexus.`
			: 'View boat listing details on SailNexus.'
	);
	const canonicalUrl = $derived(
		data.canonicalUrl
			?? (browser ? window.location.origin + `/boat-listings/${boatId}` : `/boat-listings/${boatId}`)
	);
	const primaryImage = $derived(
		images.length > 0 ? images[0]?.url ?? '' : ''
	);
	const absolutePrimaryImage = $derived.by(() => {
		if (!primaryImage) return '';
		if (primaryImage.startsWith('http://') || primaryImage.startsWith('https://')) return primaryImage;
		if (browser) return window.location.origin + primaryImage;
		return primaryImage;
	});

	const jsonLd = $derived(buildJsonLd(boat, canonicalUrl, absolutePrimaryImage, pageDescription));
</script>

<svelte:head>
	<title>{pageTitle}</title>
	<meta name="description" content={pageDescription} />
	<link rel="canonical" href={canonicalUrl} />

	<!-- Open Graph -->
	<meta property="og:type" content="product" />
	<meta property="og:title" content={pageTitle} />
	<meta property="og:description" content={pageDescription} />
	<meta property="og:url" content={canonicalUrl} />
	<meta property="og:site_name" content="SailNexus" />
	{#if absolutePrimaryImage}
		<meta property="og:image" content={absolutePrimaryImage} />
		<meta property="og:image:alt" content={boat ? `${boat.year} ${boat.make} ${boat.model}` : 'Boat listing'} />
	{/if}
	{#if boat?.price}
		<meta property="product:price:amount" content={String(boat.price)} />
		<meta property="product:price:currency" content="USD" />
	{/if}

	<!-- Twitter Card -->
	<meta name="twitter:card" content="summary_large_image" />
	<meta name="twitter:title" content={pageTitle} />
	<meta name="twitter:description" content={pageDescription} />
	{#if absolutePrimaryImage}
		<meta name="twitter:image" content={absolutePrimaryImage} />
		<meta name="twitter:image:alt" content={boat ? `${boat.year} ${boat.make} ${boat.model}` : 'Boat listing'} />
	{/if}

	<!-- JSON-LD Schema.org Product -->
	{#if boat && jsonLd}
		{@html `<script type="application/ld+json">${jsonLd}</script>`}
	{/if}
</svelte:head>

{#if loading}
	<div class="flex justify-center items-center min-h-screen">
		<LoadingSpinner size="lg" message="Loading listing..." />
	</div>
{:else if boat}
	<main class="min-h-screen bg-neutral-50 dark:bg-neutral-900">
		<!-- Header -->
		<header class="bg-card dark:bg-neutral-900 border-b border-border dark:border-neutral-800 shadow-sm">
			<div class="container-wide py-4 sm:py-6">
				<div class="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
					<div class="flex items-center gap-3">
						<a href="/boat-listings" class="btn btn-ghost btn-icon" aria-label="Back to listings"><ArrowLeft class="w-6 h-6" /></a>
						<div>
							<h1 class="text-2xl sm:text-3xl font-bold text-neutral-900 dark:text-white">{boat.year} {boat.make} {boat.model}</h1>
							<div class="flex flex-wrap items-center gap-x-4 text-sm text-neutral-600 dark:text-neutral-400 mt-1">
								<div class="flex items-center gap-1"><MapPin class="w-4 h-4" />{boat.city}, {boat.state}</div>
								<div class="flex items-center gap-1"><Calendar class="w-4 h-4" />Listed {new Date(boat.lastUpdatedDate).toLocaleDateString()}</div>
							</div>
						</div>
					</div>
					<div class="flex items-center gap-2">
						<button type="button" onclick={() => promptSignup('favorites')} class="btn btn-ghost btn-icon" title="Sign in to save" aria-label="Sign in to save listing to favorites"><Heart class="w-5 h-5" /></button>
						<button type="button" onclick={() => promptSignup('compare')} class="btn btn-ghost btn-icon" title="Sign in to compare" aria-label="Sign in to add listing to compare"><GitCompare class="w-5 h-5" /></button>
						<button type="button" onclick={shareBoat} class="btn btn-ghost btn-icon" title="Share" aria-label="Share listing"><Share2 class="w-5 h-5" /></button>
						<Button onclick={() => promptSignup('contact')} variant="primary" icon={Phone}>Sign in to Contact Broker</Button>
					</div>
				</div>
			</div>
		</header>

		<div class="container-wide py-8">
			<div class="grid grid-cols-1 lg:grid-cols-3 gap-8">
				<!-- Main Content -->
				<div class="lg:col-span-2 space-y-8">
					<!-- Image Gallery -->
					<section aria-labelledby="gallery-heading">
						<h2 id="gallery-heading" class="sr-only">Gallery</h2>
						<figure>
							<Card padding="none" class="h-[400px] sm:h-[500px] lg:h-[600px]">
								<ImageGallery {images} loading={imagesLoading} showThumbnails={true} enableZoom={true} enableFullscreen={true} className="w-full h-full" />
							</Card>
							<figcaption class="sr-only">Photos of {boat.year} {boat.make} {boat.model}</figcaption>
						</figure>
					</section>

					<!-- Description -->
					{#if boat.description}
						<section aria-labelledby="description-heading">
							<Card>
								<h2 id="description-heading" class="text-xl font-semibold text-neutral-900 dark:text-white mb-4">Description</h2>
								<BoatDescription text={boat.description} />
							</Card>
						</section>
					{/if}

					<!-- Specifications -->
					<BoatSpecsTabs {boat} />


					<!-- Equipment & Features -->
					{#if boat.equipment?.length || boat.electronics?.length || boat.safety?.length}
						<section aria-labelledby="equipment-heading">
						<Card>
							<h2 id="equipment-heading" class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Equipment & Features</h2>
							<div class="grid grid-cols-1 md:grid-cols-3 gap-6">
								{#if boat.equipment?.length}
									<div>
										<h3 class="text-lg font-medium mb-3">Equipment</h3>
										<div class="text-sm space-y-1">
											{#each boat.equipment as item}
												<div class="flex items-center"><CheckCircle class="w-4 h-4 text-seafoam-500 mr-2" /><GlossaryText text={item} /></div>
											{/each}
										</div>
									</div>
								{/if}
								{#if boat.electronics?.length}
									<div>
										<h3 class="text-lg font-medium mb-3">Electronics</h3>
										<div class="text-sm space-y-1">
											{#each boat.electronics as item}
												<div class="flex items-center"><CheckCircle class="w-4 h-4 text-seafoam-500 mr-2" /><GlossaryText text={item} /></div>
											{/each}
										</div>
									</div>
								{/if}
								{#if boat.safety?.length}
									<div>
										<h3 class="text-lg font-medium mb-3">Safety</h3>
										<div class="text-sm space-y-1">
											{#each boat.safety as item}
												<div class="flex items-center"><CheckCircle class="w-4 h-4 text-seafoam-500 mr-2" /><GlossaryText text={item} /></div>
											{/each}
										</div>
									</div>
								{/if}
							</div>
						</Card>
						</section>
					{/if}

					<!-- Price History Teaser -->
					<section aria-labelledby="price-history-heading">
						<h2 id="price-history-heading" class="sr-only">Pricing History</h2>
						<PriceHistoryTeaser
							priceHistory={priceHistory}
							currentPrice={boat.price}
							hasPriceReduction={boat.hasPriceReduction}
							onSignupClick={() => promptSignup('price-history')}
						/>
					</section>

					<!-- Similar Boats Teaser -->
					<section aria-labelledby="similar-heading">
						<h2 id="similar-heading" class="sr-only">Similar Boats</h2>
						<SimilarBoatsTeaser
							similarBoats={similarBoats}
							currentBoatPrice={boat.price}
							onSignupClick={() => promptSignup('similar-boats')}
							onViewBoat={(id) => goto(`/boat-listings/${id}`)}
						/>
					</section>

					<!-- AI Analysis (Blurred for Public - Pro Feature) -->
					<section aria-labelledby="ai-analysis-heading">
					<Card>
						<h2 id="ai-analysis-heading" class="text-xl font-semibold text-neutral-900 dark:text-white mb-4">AI Deal Analysis</h2>
						<BlurredContent
							tier="pro"
							title="Unlock AI Analysis"
							description="Upgrade to Pro to see AI-powered deal analysis, market insights, and recommendations."
						>
							<div class="p-6 bg-neutral-100 dark:bg-neutral-800 space-y-4">
								<div class="h-6 bg-neutral-200 dark:bg-neutral-700 rounded w-3/4"></div>
								<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-full"></div>
								<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-5/6"></div>
								<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-2/3"></div>
								<div class="grid grid-cols-2 gap-4 mt-6">
									<div class="h-20 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
									<div class="h-20 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
								</div>
							</div>
						</BlurredContent>
					</Card>
					</section>
				</div>

				<!-- Sidebar -->
				<div class="space-y-6">
					<!-- Price & Deal Score -->
					<Card>
						<div class="p-6">
							<div class="text-center mb-4">
								<div class="text-3xl font-bold text-neutral-900 dark:text-white mb-2">{formatPrice(boat.price)}</div>
								<div class="flex flex-wrap items-center justify-center gap-2">
									{#if boat.hasPriceReduction}
										<div class="inline-flex items-center px-2 py-1 bg-sunset-100 dark:bg-sunset-900/50 text-sunset-700 dark:text-sunset-300 rounded-full text-xs font-medium">
											<TrendingUp class="w-3 h-3 mr-1 rotate-180" />Price Reduced
										</div>
									{/if}
									<!-- Market Position Badge -->
									{#if marketAverage}
										<MarketInsightsBadge
											price={boat.price}
											{marketAverage}
											dealScore={boat.dealScore ?? undefined}
											similarBoatsCount={similarBoats.length}
											variant="badge"
											onSignupClick={() => promptSignup('market insights')}
										/>
									{/if}
								</div>
							</div>

							<!-- Deal Score (Basic - visible to all) -->
							{#if boat.dealScore}
								{@const score = boat.dealScore}
								<div class="mb-6">
									<div class="flex items-center justify-between mb-2">
										<span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Deal Score</span>
										<span class="text-lg font-bold {dealScoreColorClass(score)}">{formatDealScore(score)}</span>
									</div>
									<div class="relative h-3 bg-neutral-200 dark:bg-neutral-700 rounded-full overflow-hidden">
										<div class="absolute top-0 left-0 h-full rounded-full {score >= 80 ? 'bg-seafoam-500' : score >= 60 ? 'bg-ocean-500' : score >= 40 ? 'bg-amber-500' : 'bg-red-500'}" style="width: {Math.min(Math.max(score, 0), 100)}%"></div>
									</div>
								</div>
							{/if}

							<!-- Price Per Foot -->
							{#if boat.lengthOverall && boat.price}
								<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800">
									<span class="text-sm text-neutral-600 dark:text-neutral-400">Price per Foot</span>
									<span class="font-semibold">${Math.round(boat.price / boat.lengthOverall).toLocaleString()}/ft</span>
								</div>
							{/if}
						</div>
					</Card>

					<!-- Sign Up CTA -->
					<Card class="bg-gradient-to-br from-ocean-500 to-aqua-600 text-white">
						<div class="p-6 text-center">
							<UserPlus class="w-12 h-12 mx-auto mb-4 opacity-90" />
							<h3 class="text-xl font-bold mb-2">Create Free Account</h3>
							<p class="text-ocean-100 mb-4 text-sm">Save favorites, compare boats, contact brokers, and get price alerts.</p>
							<Button href="/register" class="w-full bg-white text-ocean-700 hover:bg-ocean-50">Sign Up Free</Button>
							<p class="mt-3 text-xs text-ocean-100">Already have an account? <a href="/login" class="underline">Sign In</a></p>
						</div>
					</Card>

					<!-- Broker Info -->
					{#if boat.brokerName || boat.brokerCompany}
						<Card>
							<h3 class="text-lg font-semibold mb-4">Broker Information</h3>
							<div class="space-y-2 text-sm">
								{#if boat.brokerName}<div class="flex justify-between"><span class="text-neutral-600 dark:text-neutral-400">Name:</span><span class="font-medium">{boat.brokerName}</span></div>{/if}
								{#if boat.brokerCompany}<div class="flex justify-between"><span class="text-neutral-600 dark:text-neutral-400">Company:</span><span class="font-medium">{boat.brokerCompany}</span></div>{/if}
							</div>
							<Button onclick={() => promptSignup('contact')} class="w-full mt-6" variant="primary">Contact Broker</Button>
						</Card>
					{/if}

					<!-- Location Score Teaser -->
					{#if boat.city || boat.state}
						<LocationScoreTeaser
							location="{boat.city || ''}{boat.city && boat.state ? ', ' : ''}{boat.state || ''}"
							locationData={locationScoreData}
							onSignupClick={() => promptSignup('location-score')}
						/>
					{/if}

					<!-- Travel Cost Teaser -->
					{#if userLocation && (boat.city || boat.state)}
						<TravelCostTeaser
							boatLocation="{boat.city || ''}{boat.city && boat.state ? ', ' : ''}{boat.state || ''}"
							{travelData}
							distance={boat.distanceFromSearch}
							onSignupClick={() => promptSignup('travel-analysis')}
						/>
					{/if}

					<!-- Quick Actions -->
					<Card>
						<h3 class="text-lg font-semibold mb-4">Quick Actions</h3>
						<div class="space-y-3">
							<Button onclick={() => promptSignup('contact')} class="w-full" variant="outline"><Phone class="w-4 h-4 mr-2" />Schedule Showing</Button>
							<Button onclick={() => promptSignup('survey')} class="w-full" variant="outline"><Eye class="w-4 h-4 mr-2" />Request Survey</Button>
							<Button onclick={() => promptSignup('financing')} class="w-full" variant="outline"><Star class="w-4 h-4 mr-2" />Get Financing Quote</Button>
							<Button onclick={() => promptSignup('pdf')} class="w-full" variant="outline"><Download class="w-4 h-4 mr-2" />Download PDF</Button>
						</div>
					</Card>

					<!-- Source Information -->
					<Card>
						<h3 class="text-lg font-semibold mb-4">Listing Information</h3>
						<div class="space-y-2 text-sm">
							<div class="flex justify-between"><span class="text-neutral-600 dark:text-neutral-400">Source:</span><span class="font-medium">{boat.source}</span></div>
							<div class="flex justify-between"><span class="text-neutral-600 dark:text-neutral-400">Last Updated:</span><span class="font-medium">{new Date(boat.lastUpdatedDate).toLocaleDateString()}</span></div>
							{#if boat.sourceUrl}
								<a href={boat.sourceUrl} target="_blank" rel="noopener noreferrer" class="flex items-center justify-center gap-2 mt-4 text-ocean-600 dark:text-ocean-400 hover:underline">
									View Original Listing <ExternalLink class="w-4 h-4" />
								</a>
							{/if}
						</div>
					</Card>

					<!-- CTA -->
					<Card class="bg-gradient-to-br from-coral-500 to-coral-700 text-white">
						<div class="p-6 text-center">
							<Anchor class="w-12 h-12 mx-auto mb-4 opacity-90" />
							<h3 class="text-xl font-bold mb-2">Find Similar Boats</h3>
							<p class="text-coral-100 mb-4 text-sm">Search for more {boat.make} {boat.model} listings</p>
							<Button onclick={findSimilar} class="w-full bg-white text-coral-700 hover:bg-coral-50"><Ship class="w-4 h-4 mr-2" />View Similar Listings</Button>
						</div>
					</Card>
				</div>
			</div>
		</div>

		<!-- Trust Indicators Footer -->
		<TrustIndicators variant="footer" />

		<!-- Engagement CTA (time/behavior-based) -->
		<EngagementCTA
			boatId={boat.id}
			boatTitle="{boat.year} {boat.make} {boat.model}"
			hasPriceReduction={boat.hasPriceReduction}
			onSignupClick={() => promptSignup('favorites')}
		/>
	</main>
{:else}
	<div class="flex justify-center items-center min-h-screen px-4 text-center">
		<div class="max-w-md mx-auto p-6 bg-card dark:bg-neutral-900 rounded-xl shadow-lg">
			<h2 class="text-2xl font-bold mb-4">Boat Not Found</h2>
			<p class="text-neutral-600 mb-6">The listing you're looking for doesn't exist or has been removed.</p>
			<Button href="/boat-listings" variant="primary">Back to Listings</Button>
		</div>
	</div>
{/if}

<SignupPrompt feature={signupPromptFeature} variant="modal" tier="free" isOpen={showSignupPrompt} onClose={() => showSignupPrompt = false} />
