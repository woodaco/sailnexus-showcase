<script lang="ts">
	import { page } from '$app/stores';
	import { browser } from '$app/environment';
	import { goto } from '$app/navigation';
	import { getLastListPath } from '$lib/utils/lastListPath';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications as toastNotifications } from '$lib/stores/toastStore.svelte';
	import { userLocationStore } from '$lib/stores/userLocationStore.svelte';
	import apiService, {
		AlertSubscriptionKind,
		parseCriteria,
		type BoatWatchCriteria,
		type SimilarBoatWatchCriteria
	} from '$lib/services/apiService';
	import { startEnrichment } from '$lib/services/enrichmentService';
	import { EnrichmentScope, EnrichmentPriority } from '$lib/types/enrichment';
	import { imageService, type ListingImage } from '$lib/services/imageService';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import HeroGallery from '$lib/components/boat-detail/HeroGallery.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import LocationScoreCard from '$lib/components/location/LocationScoreCard.svelte';
	import TravelCostAnalyzer from '$lib/components/location/TravelCostAnalyzer.svelte';
	import TravelOptionsModal from '$lib/components/location/TravelOptionsModal.svelte';
	import ContactBrokerModal from '$lib/components/listings/ContactBrokerModal.svelte';
	import ScheduleShowingModal from '$lib/components/listings/ScheduleShowingModal.svelte';
	import RequestSurveyModal from '$lib/components/listings/RequestSurveyModal.svelte';
	import FinancingCalculatorModal from '$lib/components/listings/FinancingCalculatorModal.svelte';
	import type { BoatListing, PriceHistory } from '$lib/types/boat';
	import { logger } from '$lib/utils/logger';
	import { getUnitPreference, type UnitPreference } from '$lib/utils/unitFormat';
	import { AIInsightsSummary, AIAnalysisSection, createAIAnalysisStore } from '$lib/components/ai';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
	import { notificationManagementStore } from '$lib/stores/notificationManagementStore.svelte';
	import { InterestStatus, type InterestStatusValue } from '$lib/types/journey';
	import BoatDescription from '$lib/components/boats/BoatDescription.svelte';
	import BoatLoreTab from '$lib/components/atlas/BoatLoreTab.svelte';
	import SimilarBoats from '$lib/components/boat-detail/SimilarBoats.svelte';
	import SimilarBoatsPanel from '$lib/components/discovery/SimilarBoatsPanel.svelte';

	import ListingHeader from '$lib/components/listings/detail/ListingHeader.svelte';
	import ListingSpecsTabs from '$lib/components/listings/detail/ListingSpecsTabs.svelte';
	import ListingBlueWaterCard from '$lib/components/listings/detail/ListingBlueWaterCard.svelte';
	import ListingEquipmentCard from '$lib/components/listings/detail/ListingEquipmentCard.svelte';
	import ListingPriceHistoryCard from '$lib/components/listings/detail/ListingPriceHistoryCard.svelte';
	import ListingPricingPanel from '$lib/components/listings/detail/ListingPricingPanel.svelte';
	import ListingBrokerCard from '$lib/components/listings/detail/ListingBrokerCard.svelte';
	import ListingQuickActionsCard from '$lib/components/listings/detail/ListingQuickActionsCard.svelte';
	import ListingSourceInfoCard from '$lib/components/listings/detail/ListingSourceInfoCard.svelte';

	let boat = $state<BoatListing | null>(null);
	let loading = $state(true);
	let images = $state<ListingImage[]>([]);
	let imagesLoading = $state(false);
	let similarBoatsLoading = $state(false);
	let selectedImageIndex = $state(0);
	let activeSpecTab = $state('Dimensions');
	let unitPref = $state<UnitPreference>('imperial');
	$effect(() => {
		unitPref = getUnitPreference();
	});

	let showTravelModal = $state(false);
	let showFullAnalysis = $state(false);

	let localLocation = $state<{ lat: number; lon: number } | null>(null);
	let userLocation = $derived(userLocationStore.coords ?? localLocation);
	let showContactBrokerModal = $state(false);
	let showScheduleShowingModal = $state(false);
	let showRequestSurveyModal = $state(false);
	let showFinancingModal = $state(false);
	let returnPath = $state('/app/boat-listings');

	const interestStatus = $derived<InterestStatusValue>(
		boat ? (boatStore.getFavoriteStatus(boat.id) ?? InterestStatus.Watching) : InterestStatus.Watching
	);
	const boatId = $derived($page.params.id);

	let aiStore = $state<ReturnType<typeof createAIAnalysisStore> | null>(null);

	$effect(() => {
		if (browser) {
			returnPath = getLastListPath('/app/boat-listings');
		}
	});

	$effect(() => {
		if (boatId) {
			loadBoatDetails(parseInt(boatId));
		}
	});

	$effect(() => {
		if (authStore.isAuthenticated) {
			boatStore.loadFavorites();
			notificationManagementStore.loadPriceAlerts();
		}
	});

	$effect(() => {
		const id = boat?.id;
		if (id != null) {
			const store = createAIAnalysisStore(id);
			aiStore = store;
			signalrService.registerAIAnalysisStore(id, store);
			// Load any EXISTING analysis on mount, but do not fire the LLM —
				// the user triggers a fresh run via the "Run AI analysis" button.
				void store.loadSummary();

			return () => {
				signalrService.unregisterAIAnalysisStore(id);
			};
		} else {
			aiStore = null;
		}
	});

	function scrollToAiAnalysis() {
		document.getElementById('ai-analysis-detail')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
	}

	async function loadBoatDetails(id: number) {
		loading = true;
		try {
			const loadedBoat = await boatStore.loadBoatListing(id);
			boat = loadedBoat;
			selectedImageIndex = 0;

			if (authStore.isAuthenticated) {
				apiService.recordBoatView(id).catch(err => {
					logger.debug('Failed to record boat view:', err);
				});
			}

			const tasks: Promise<unknown>[] = [
				loadImages(id),
				loadSimilarBoats(id),
				getUserLocation()
			];
			if (subscriptionStore.isPremium) {
				tasks.push(loadDealAnalysis(id));
				tasks.push(loadPriceHistory(id));
			}
			void Promise.allSettled(tasks).then((results) => {
				for (const r of results) {
					if (r.status === 'rejected') {
						logger.error('Failed loading additional boat data:', r.reason);
					}
				}
			});
		} catch (error) {
			logger.error('Failed to load boat details:', error);
			toastNotifications.add({
				type: 'error',
				title: 'Failed to Load Boat',
				message: 'Unable to load boat details. Please try again.',
				duration: 5000
			});
		} finally {
			loading = false;
		}
	}

	async function loadImages(boatId: number) {
		imagesLoading = true;
		try {
			const imagesData = await imageService.getListingImages(boatId);
			if (imagesData?.images) {
				images = imageService.sortImagesByPriority(imagesData.images);
				if (images.length > 0) {
					imageService.preloadListingImages(boatId, 3);
				}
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

	async function getUserLocation() {
		if ('geolocation' in navigator) {
			try {
				const position = await new Promise<GeolocationPosition>((resolve, reject) => {
					navigator.geolocation.getCurrentPosition(resolve, reject, {
						enableHighAccuracy: true,
						timeout: 10000,
						maximumAge: 300000
					});
				});
				localLocation = {
					lat: position.coords.latitude,
					lon: position.coords.longitude
				};
			} catch (error) {
				logger.warn('Unable to get user location', { error: error instanceof Error ? error.message : String(error) });
			}
		}
	}

	async function loadDealAnalysis(boatId: number) {
		try {
			const response = await apiService.getDealAnalysis(boatId);
			if (response.success && response.data && boat) {
				boat.dealAnalysis = response.data;
			}
		} catch (error) {
			logger.error('Failed to load deal analysis:', error);
		}
	}

	async function loadPriceHistory(boatId: number) {
		// Per T-0677 the backend returns the canonical
		// ApiResponse<PagedResult<PriceHistory>> envelope — getPaged() unwraps
		// it and throws on failure, so the success/data check collapses to a
		// simple try/catch.
		try {
			const paged = await apiService.getPaged<PriceHistory>(`/api/listings/${boatId}/price-history`);
			if (boat) {
				boat.priceHistory = paged.items ?? [];
			}
		} catch (error) {
			logger.error('Failed to load price history:', error);
		}
	}

	async function loadSimilarBoats(boatId: number) {
		similarBoatsLoading = true;
		try {
			const paged = await apiService.getPaged<BoatListing>(`/api/listings/${boatId}/similar`);
			if (boat) {
				boat.similarBoats = paged.items ?? [];
			}
		} catch (error) {
			logger.error('Failed to load similar boats:', error);
			if (boat) {
				boat.similarBoats = [];
			}
		} finally {
			similarBoatsLoading = false;
		}
	}

	async function toggleFavorite() {
		if (!boat) return;
		if (!authStore.isAuthenticated) {
			toastNotifications.add({
				type: 'warning',
				title: 'Sign In Required',
				message: 'Please sign in to save boats to your favorites.',
				duration: 5000
			});
			return;
		}
		await boatStore.toggleFavorite(boat.id);
	}

	function addToComparison() {
		if (!boat) return;
		const target = boat;
		const alreadyAdded = boatStore.comparisonBoats.some(b => b.id === target.id);
		if (alreadyAdded) {
			goto('/app/comparison');
			return;
		}
		boatStore.addToComparison(target);
		const total = boatStore.comparisonBoats.length;
		toastNotifications.add({
			type: 'success',
			title: 'Added to comparison',
			message: `${total} of 3 selected.`,
			duration: 5000,
			action: {
				label: 'View comparison',
				handler: () => goto('/app/comparison')
			}
		});
	}

	const isFavorite = $derived(boat ? boatStore.favoriteBoats.includes(boat.id.toString()) : false);

	const isInComparison = $derived.by(() => {
		const b = boat;
		return b ? boatStore.comparisonBoats.some(x => x.id === b.id) : false;
	});
	const comparisonCount = $derived(boatStore.comparisonBoats.length);

	const existingWatchAlert = $derived.by(() => {
		const b = boat;
		if (!b) return null;
		return notificationManagementStore.watchedBoats.find((a) => {
			const c = parseCriteria<BoatWatchCriteria>(a);
			return c?.boatListingId === b.id;
		}) ?? null;
	});
	const isWatching = $derived(!!existingWatchAlert);
	const existingWatchAlertId = $derived(existingWatchAlert?.id ?? null);

	const existingSimilarAlert = $derived.by(() => {
		const b = boat;
		if (!b) return null;
		return notificationManagementStore.smartDiscoveryAlerts.find((a) => {
			if (a.kind !== AlertSubscriptionKind.SimilarBoatWatch) return false;
			const c = parseCriteria<SimilarBoatWatchCriteria>(a);
			return c?.seed?.$type === 'single' && c.seed.boatListingId === b.id;
		}) ?? null;
	});
	const isFindingSimilar = $derived(!!existingSimilarAlert);
	const existingSimilarAlertId = $derived(existingSimilarAlert?.id ?? null);

	const isAdmin = $derived(
		!!authStore.user?.roles?.includes('Admin') || !!authStore.user?.roles?.includes('SuperAdmin')
	);

	function goBack(event: MouseEvent) {
		if (!browser) return;
		event.preventDefault();
		void goto(returnPath);
	}

	function copyToClipboardFallback(text: string): boolean {
		try {
			const textarea = document.createElement('textarea');
			textarea.value = text;
			textarea.style.position = 'fixed';
			textarea.style.left = '-9999px';
			textarea.style.top = '-9999px';
			textarea.style.opacity = '0';
			document.body.appendChild(textarea);
			textarea.focus();
			textarea.select();
			const success = document.execCommand('copy');
			document.body.removeChild(textarea);
			return success;
		} catch {
			return false;
		}
	}

	function copyUrlToClipboard() {
		const url = window.location.href;
		if (navigator.clipboard?.writeText) {
			navigator.clipboard.writeText(url).then(() => {
				toastNotifications.add({
					type: 'success',
					title: 'Link Copied',
					message: 'Boat listing URL copied to clipboard',
					duration: 3000
				});
			}).catch(() => {
				const copied = copyToClipboardFallback(url);
				toastNotifications.add({
					type: 'success',
					title: copied ? 'Link Copied' : 'Share Link',
					message: copied ? 'Boat listing URL copied to clipboard' : url,
					duration: copied ? 3000 : 5000
				});
			});
		} else {
			const copied = copyToClipboardFallback(url);
			toastNotifications.add({
				type: 'success',
				title: copied ? 'Link Copied' : 'Share Link',
				message: copied ? 'Boat listing URL copied to clipboard' : url,
				duration: copied ? 3000 : 5000
			});
		}
	}

	function shareBoat() {
		if (navigator.share && boat) {
			navigator.share({
				title: `${boat.year} ${boat.make} ${boat.model}`,
				text: `Check out this ${boat.year} ${boat.make} ${boat.model} for $${boat.price?.toLocaleString() || 'Price on request'}`,
				url: window.location.href
			}).catch(() => {
				copyUrlToClipboard();
			});
		} else if (boat) {
			copyUrlToClipboard();
		}
	}

	function contactBroker() {
		showContactBrokerModal = true;
	}

	function scheduleShowing() {
		showScheduleShowingModal = true;
	}

	function requestSurvey() {
		showRequestSurveyModal = true;
	}

	function getFinancingQuote() {
		showFinancingModal = true;
	}

	function downloadPDF() {
		if (!boat) return;
		window.print();
	}

	async function handleEnrich() {
		if (!boat) return;

		try {
			// Enrichment is a background job (there is no synchronous enrich
			// endpoint). Queue a real job-ticket run scoped to this listing; the
			// result lands asynchronously, so confirm it's queued.
			const response = await startEnrichment({
				scope: EnrichmentScope.Listing,
				boatListingId: boat.id,
				make: boat.make ?? undefined,
				model: boat.model ?? undefined,
				year: boat.year ?? undefined,
				priority: EnrichmentPriority.Normal,
				forceRefresh: false
			});
			if (response.success && response.data) {
				toastNotifications.add({
					type: 'success',
					title: 'Enrichment queued',
					message: "We're enriching this listing in the background — refresh in a bit to see updated data.",
					duration: 5000
				});
			} else if (response.statusCode === 403 || response.statusCode === 401) {
				toastNotifications.add({
					type: 'warning',
					title: 'Enrichment requires the Admin role',
					message:
						'Manual enrichment is restricted to admin users. Contact an administrator if you need this listing refreshed.',
					duration: 6000
				});
				return;
			} else {
				throw new Error(response.error ?? 'Failed to queue enrichment.');
			}
		} catch (error) {
			logger.error('Failed to queue enrichment:', error);
			const message = error instanceof Error ? error.message : '';
			if (/\b40[13]\b|forbidden|admin role/i.test(message)) {
				toastNotifications.add({
					type: 'warning',
					title: 'Enrichment requires the Admin role',
					message:
						'Manual enrichment is restricted to admin users. Contact an administrator if you need this listing refreshed.',
					duration: 6000
				});
				return;
			}
			toastNotifications.add({
				type: 'error',
				title: 'Enrichment Failed',
				message: 'Could not queue enrichment. Please try again later.',
				duration: 5000
			});
		}
	}
</script>

<svelte:head>
	<title>{boat ? `${boat.year} ${boat.make} ${boat.model}` : 'Boat Details'} — SailNexus</title>
</svelte:head>

{#if loading}
	<div class="flex justify-center items-center min-h-screen">
		<LoadingSpinner size="lg" message="Loading boat details..." />
	</div>
{:else if boat}
	<div class="min-h-screen bg-neutral-50 dark:bg-neutral-900">
		<ListingHeader
			{boat}
			{returnPath}
			{isFavorite}
			{isInComparison}
			{comparisonCount}
			{isWatching}
			{existingWatchAlertId}
			{isFindingSimilar}
			{existingSimilarAlertId}
			{interestStatus}
			isPro={subscriptionStore.isPro}
			{isAdmin}
			onBack={goBack}
			onToggleFavorite={toggleFavorite}
			onAddToComparison={addToComparison}
			onShare={shareBoat}
			onEnrich={handleEnrich}
			onInterestStatusChange={(s) => boat && boatStore.setFavoriteStatus(boat.id, s)}
		/>

		<div class="container-wide py-8">
			<div class="grid grid-cols-1 lg:grid-cols-3 4xl:grid-cols-4 gap-8 4xl:gap-10">
				<!-- Main Content -->
				<div class="lg:col-span-2 4xl:col-span-3 space-y-8">
					<Card padding="none" class="h-[400px] sm:h-[500px] lg:h-[600px] 4xl:h-[700px] 5xl:h-[800px]" data-testid="image-gallery">
						<HeroGallery
							{images}
							loading={imagesLoading}
							className="w-full h-full"
							onImageChanged={(data) => {
								selectedImageIndex = data.index;
							}}
							onImageError={(data) => {
								logger.error('Image failed to load:', data);
								toastNotifications.add({
									type: 'warning',
									title: 'Image Load Failed',
									message: 'Some images could not be loaded',
									duration: 3000
								});
							}}
						/>
					</Card>

					<Card data-testid="description" class="hover:shadow-md transition-shadow duration-300">
						<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-4">Description</h2>
						{#if boat.description}
							<BoatDescription text={boat.description} />
						{:else}
							<p class="text-neutral-500 dark:text-neutral-400 italic">No description available for this listing.</p>
						{/if}
					</Card>

					{#if aiStore}
						<AIInsightsSummary
							store={aiStore}
							dealAnalysis={boat.dealAnalysis}
							isPremium={subscriptionStore.isPremium}
							onViewFull={scrollToAiAnalysis}
						/>
					{/if}

					<ListingSpecsTabs
						{boat}
						activeTab={activeSpecTab}
						{unitPref}
						onTabChange={(tab) => activeSpecTab = tab}
					/>

					{#if boat?.boatId}
						<section class="mt-8">
							<BoatLoreTab boatId={boat.boatId} />
						</section>
					{/if}

					{#if boat.blueWaterRating}
						<ListingBlueWaterCard blueWaterRating={boat.blueWaterRating} />
					{/if}

					{#if boat.equipment?.length || boat.electronics?.length || boat.safety?.length}
						<ListingEquipmentCard
							equipment={boat.equipment}
							electronics={boat.electronics}
							safety={boat.safety}
						/>
					{/if}

					{#if aiStore}
						<div id="ai-analysis-detail">
							<AIAnalysisSection
								store={aiStore}
								boatId={boat.id}
								boatPrice={boat.price ?? 0}
								isPremium={subscriptionStore.isPremium}
							/>
						</div>
					{/if}

					<ListingPriceHistoryCard
						priceHistory={boat.priceHistory}
						currency={boat.currency ?? 'USD'}
					/>

					<SimilarBoats boats={boat.similarBoats} loading={similarBoatsLoading} />

					<!-- Cluster-driven "boats like this" panel — fetches from the
					     active clustering analysis, surfaces price-residual deal pills.
					     Hides itself if the boat isn't in any active cluster. -->
					<SimilarBoatsPanel boatListingId={boat.id} limit={6} hideOnEmpty={true} />
				</div>

				<!-- Sidebar -->
				<div class="space-y-6">
					<ListingPricingPanel
						{boat}
						{showFullAnalysis}
						onToggleAnalysis={() => showFullAnalysis = !showFullAnalysis}
					/>

					<ListingBrokerCard {boat} onContact={contactBroker} />

					<LocationScoreCard boatId={boat.id} compact={true} />

					<TravelCostAnalyzer
						boatId={boat.id}
						userLatitude={userLocation?.lat}
						userLongitude={userLocation?.lon}
						compact={true}
						showShipping={true}
					/>

					<ListingQuickActionsCard
						onScheduleShowing={scheduleShowing}
						onRequestSurvey={requestSurvey}
						onFinancingQuote={getFinancingQuote}
						onTravelOptions={() => showTravelModal = true}
						onDownloadPDF={downloadPDF}
					/>

					<ListingSourceInfoCard {boat} />
				</div>
			</div>
		</div>
	</div>

	<!-- Modals -->
	{#if showTravelModal && boat}
		<TravelOptionsModal
			isOpen={showTravelModal}
			onClose={() => showTravelModal = false}
			boatId={boat.id}
			boatTitle="{boat.year} {boat.make} {boat.model}"
			boatLocation="{boat.city}, {boat.state}"
			userLocation={userLocation}
		/>
	{/if}

	{#if boat}
		<ContactBrokerModal
			bind:isOpen={showContactBrokerModal}
			onClose={() => showContactBrokerModal = false}
			boatId={boat.id}
			boatTitle="{boat.year} {boat.make} {boat.model}"
			brokerName={boat.brokerName || ''}
		/>
	{/if}

	{#if boat}
		<ScheduleShowingModal
			bind:isOpen={showScheduleShowingModal}
			onClose={() => showScheduleShowingModal = false}
			boatId={boat.id}
			boatTitle="{boat.year} {boat.make} {boat.model}"
			boatLocation="{boat.city}, {boat.state}"
		/>
	{/if}

	{#if boat}
		<RequestSurveyModal
			bind:isOpen={showRequestSurveyModal}
			onClose={() => showRequestSurveyModal = false}
			boatId={boat.id}
			boatTitle="{boat.year} {boat.make} {boat.model}"
		/>
	{/if}

	{#if boat}
		<FinancingCalculatorModal
			bind:isOpen={showFinancingModal}
			onClose={() => showFinancingModal = false}
			boatId={boat.id}
			boatTitle="{boat.year} {boat.make} {boat.model}"
			boatPrice={boat.price}
		/>
	{/if}

{:else}
	<div class="flex justify-center items-center min-h-screen px-4 text-center">
		<div class="max-w-md mx-auto p-6 bg-card dark:bg-neutral-900 rounded-xl shadow-lg">
			<h2 class="text-2xl font-bold text-neutral-900 dark:text-white mb-4">Boat Not Found</h2>
			<p class="text-neutral-600 dark:text-neutral-300 mb-6">The boat you're looking for doesn't exist or has been removed.</p>
			<Button href={returnPath} variant="primary">
				Back to Listings
			</Button>
		</div>
	</div>
{/if}

<style>
	@media print {
		:global(nav),
		:global(.sidebar),
		:global(footer),
		:global([data-print-hide]),
		:global(.print\:hidden) {
			display: none !important;
		}

		:global(body) {
			background: white !important;
		}

		:global(*) {
			transform: none !important;
			transition: none !important;
			animation: none !important;
		}

		:global(img) {
			max-width: 100% !important;
			break-inside: avoid;
		}

		:global(.shadow-lg),
		:global(.shadow-md),
		:global(.shadow-sm) {
			box-shadow: none !important;
		}
	}
</style>
