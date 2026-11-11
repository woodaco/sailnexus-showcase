<script lang="ts">
	import { logger } from '$lib/utils/logger';
	/**
	 * Public Boat Detail Page - Redirects to /app/boats/[id] if authenticated,
	 * otherwise shows boat details with signup prompts for auth-required actions.
	 */
	import { page } from '$app/stores';
	import { goto } from '$app/navigation';
	import { browser } from '$app/environment';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import ImageGallery from '$lib/components/common/ImageGallery.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import SignupPrompt from '$lib/components/common/SignupPrompt.svelte';
	import type { Boat, BoatListing, BoatImage } from '$lib/types/boat';
	import { formatPrice } from '$lib/types/boat';
	import { ArrowLeft, Search, Sailboat, Heart, Share2, GitCompare, Ship, TrendingUp, Anchor, Calendar, Gauge, UserPlus, ExternalLink, Link } from '@lucide/svelte';
	import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';
	import BoatDescription from '$lib/components/boats/BoatDescription.svelte';
	import { atlasStore } from '$lib/stores/atlasStore.svelte';
	import { onMount } from 'svelte';

	let boat = $state<Boat | null>(null);
	let loading = $state(true);
	let images = $state<BoatImage[]>([]);
	let imagesLoading = $state(false);
	let currentListings = $state<BoatListing[]>([]);
	let listingsLoading = $state(false);
	let similarBoats = $state<BoatListing[]>([]);
	let similarBoatsLoading = $state(false);
	let showSignupPrompt = $state(false);
	let signupPromptFeature = $state('favorites');
	let activeMainTab = $state('Overview');
	let activeSpecTab = $state('Dimensions');

	const boatId = $derived($page.params.id);

	onMount(() => {
		void atlasStore.loadGlossary();
	});

	// Redirect authenticated users
	$effect(() => {
		if (browser && authStore.isAuthenticated && boatId) {
			goto(`/app/boats/${boatId}`);
		}
	});

	// Load boat
	$effect(() => {
		const id = boatId;
		if (id) loadBoat(parseInt(id));
	});

	async function loadBoat(id: number) {
		loading = true;
		try {
			boat = await boatStore.loadBoat(id);
			loading = false;
			Promise.allSettled([loadImages(id), loadListings(id), loadSimilarBoats(id)]);
		} catch (err) {
			logger.error('Failed to load boat', err instanceof Error ? err : new Error(String(err)));
			loading = false;
		}
	}

	async function loadImages(id: number) {
		imagesLoading = true;
		try {
			const res = await apiService.getBoatModelImages(id);
			if (res.success && res.data) images = res.data.items ?? [];
		} catch (err) { logger.error('Failed to load boat images', err instanceof Error ? err : new Error(String(err))); }
		finally { imagesLoading = false; }
	}

	async function loadListings(id: number) {
		listingsLoading = true;
		try {
			const res = await apiService.getBoatListings(id, 1, 6);
			if (res.success && res.data) currentListings = res.data.items || [];
		} catch (err) { logger.error('Failed to load boat listings', err instanceof Error ? err : new Error(String(err))); }
		finally { listingsLoading = false; }
	}

	async function loadSimilarBoats(id: number) {
		similarBoatsLoading = true;
		try {
			const res = await apiService.getSimilarBoats(id);
			if (res.success && res.data) similarBoats = (res.data.items ?? []).slice(0, 6);
		} catch (err) { logger.error('Failed to load similar boats', err instanceof Error ? err : new Error(String(err))); }
		finally { similarBoatsLoading = false; }
	}

	function promptSignup(feature: string) {
		signupPromptFeature = feature;
		showSignupPrompt = true;
	}

	async function shareBoat() {
		if (!boat) return;
		const url = window.location.href;
		if (navigator.share) {
			try { await navigator.share({ title: `${boat.make} ${boat.model}`, url }); } catch { await navigator.clipboard.writeText(url); }
		} else { await navigator.clipboard.writeText(url); }
	}

	function findListings() {
		if (boat) goto(`/boat-listings?make=${encodeURIComponent(boat.make)}&model=${encodeURIComponent(boat.model)}`);
	}

	// Spec helpers (same as app version)
	function hasValue(v: unknown): boolean { return v !== undefined && v !== null && v !== '' && v !== 0; }
	function isValidRating(v: number | null | undefined): boolean { return v != null && v >= 1; }
	function formatNum(n: number | null | undefined): string | null { return n != null ? n.toLocaleString() : null; }
	function formatDec(n: number | null | undefined, d = 2): string | null { return n != null ? n.toFixed(d) : null; }

	type Spec = { label: string; value: string; unit?: string };
	function buildDimensionSpecs(b: Boat): Spec[] {
		const s: Spec[] = [];
		if (hasValue(b.lengthOverall)) s.push({ label: 'LOA', value: String(b.lengthOverall), unit: 'ft' });
		if (hasValue(b.lengthWaterline)) s.push({ label: 'LWL', value: String(b.lengthWaterline), unit: 'ft' });
		if (hasValue(b.beam)) s.push({ label: 'Beam', value: String(b.beam), unit: 'ft' });
		if (b.draft && b.draft >= 0.5) s.push({ label: 'Draft', value: String(b.draft), unit: 'ft' });
		if (b.displacement && b.displacement >= 50) s.push({ label: 'Displacement', value: formatNum(b.displacement) || '', unit: 'lbs' });
		if (hasValue(b.ballast)) s.push({ label: 'Ballast', value: formatNum(b.ballast) || '', unit: 'lbs' });
		return s;
	}
	function buildConstructionSpecs(b: Boat): Spec[] {
		const s: Spec[] = [];
		if (b.hullMaterial) s.push({ label: 'Hull Material', value: b.hullMaterial });
		if (b.keelType) s.push({ label: 'Keel Type', value: b.keelType });
		if (b.designer) s.push({ label: 'Designer', value: b.designer });
		if (b.builder) s.push({ label: 'Builder', value: b.builder });
		return s;
	}
	function buildPerformanceSpecs(b: Boat): Spec[] {
		const s: Spec[] = [];
		const sa = b.sailAreaTotal || b.sailArea;
		if (hasValue(sa)) s.push({ label: 'Sail Area', value: formatNum(sa) || '', unit: 'sq ft' });
		if (hasValue(b.comfortRatio)) s.push({ label: 'Comfort Ratio', value: formatDec(b.comfortRatio) || '' });
		if (hasValue(b.hullSpeed)) s.push({ label: 'Hull Speed', value: formatDec(b.hullSpeed) || '', unit: 'kts' });
		return s;
	}
	function buildProductionSpecs(b: Boat): Spec[] {
		const s: Spec[] = [];
		if (hasValue(b.yearIntroduced)) s.push({ label: 'Year Introduced', value: String(b.yearIntroduced) });
		if (hasValue(b.unitsBuilt)) s.push({ label: 'Units Built', value: formatNum(b.unitsBuilt) || '' });
		return s;
	}

	const dimSpecs = $derived(boat ? buildDimensionSpecs(boat) : []);
	const conSpecs = $derived(boat ? buildConstructionSpecs(boat) : []);
	const perfSpecs = $derived(boat ? buildPerformanceSpecs(boat) : []);
	const prodSpecs = $derived(boat ? buildProductionSpecs(boat) : []);

	const tabs = $derived.by(() => {
		const t: { name: string; specs: Spec[] }[] = [];
		if (dimSpecs.length) t.push({ name: 'Dimensions', specs: dimSpecs });
		if (conSpecs.length) t.push({ name: 'Construction', specs: conSpecs });
		if (perfSpecs.length) t.push({ name: 'Performance', specs: perfSpecs });
		if (prodSpecs.length) t.push({ name: 'Production', specs: prodSpecs });
		return t;
	});

	const currentSpecs = $derived(tabs.find(t => t.name === activeSpecTab)?.specs || []);
	const galleryImages = $derived(images.length > 0 ? images : boat?.images || []);

	function getComfortLabel(r: number): string { return r >= 40 ? 'Very Comfortable' : r >= 30 ? 'Comfortable' : r >= 20 ? 'Average' : 'Sport'; }
	function getComfortColor(r: number): string { return r >= 40 ? 'bg-green-500' : r >= 30 ? 'bg-blue-500' : r >= 20 ? 'bg-yellow-500' : 'bg-orange-500'; }
	function getSailboatDataUrl(make: string, model: string): string { return `https://sailboatdata.com/sailboat/${make}-${model}`.toLowerCase().replace(/\s+/g, '-'); }
</script>

<svelte:head><title>{boat ? `${boat.make} ${boat.model}` : 'Boat'} — SailNexus</title></svelte:head>

{#if loading}
	<div class="flex justify-center items-center min-h-screen"><LoadingSpinner size="lg" message="Loading..." /></div>
{:else if boat}
	<div class="min-h-screen bg-neutral-50 dark:bg-neutral-900">
		<!-- Header -->
		<div class="bg-card dark:bg-neutral-900 border-b border-border dark:border-neutral-800 shadow-sm">
			<div class="container-wide py-4 sm:py-6">
				<div class="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
					<div class="flex items-center gap-3">
						<a href="/boats" class="btn btn-ghost btn-icon"><ArrowLeft class="w-6 h-6" /></a>
						<div>
							<h1 class="text-2xl sm:text-3xl font-bold text-neutral-900 dark:text-white">{boat.make} {boat.model}</h1>
							<div class="flex items-center gap-4 text-sm text-neutral-600 dark:text-neutral-400 mt-1">
								{#if boat.designer}<span>By {boat.designer}</span>{/if}
								{#if boat.yearIntroduced}<span class="flex items-center gap-1"><Calendar class="w-4 h-4" />First built {boat.yearIntroduced}</span>{/if}
							</div>
						</div>
					</div>
					<div class="flex items-center gap-2">
						<button type="button" onclick={() => promptSignup('favorites')} class="btn btn-ghost btn-icon" title="Save" aria-label="Save boat to favorites"><Heart class="w-5 h-5" /></button>
						<button type="button" onclick={() => promptSignup('compare')} class="btn btn-ghost btn-icon" title="Compare" aria-label="Add boat to compare"><GitCompare class="w-5 h-5" /></button>
						<button type="button" onclick={shareBoat} class="btn btn-ghost btn-icon" title="Share" aria-label="Share boat"><Share2 class="w-5 h-5" /></button>
						<Button onclick={findListings} variant="primary" icon={Search}>Find Listings</Button>
					</div>
				</div>
			</div>
		</div>

		<div class="container-wide py-8">
			<div class="grid grid-cols-1 lg:grid-cols-3 gap-8">
				<!-- Main -->
				<div class="lg:col-span-2 space-y-8">
					<!-- Images -->
					<Card>
						{#if imagesLoading}<div class="h-96 flex items-center justify-center"><LoadingSpinner size="md" /></div>
						{:else if galleryImages.length > 0}<div class="h-96 sm:h-[500px]"><ImageGallery images={galleryImages} showThumbnails={true} enableZoom={true} enableFullscreen={true} /></div>
						{:else}<div class="h-64 flex flex-col items-center justify-center text-neutral-400 bg-neutral-100 dark:bg-neutral-800 rounded-lg"><Ship class="w-12 h-12 mb-4 opacity-50" /><p>No images available</p></div>{/if}
					</Card>

					<!-- Main Tabs -->
					<Card>
						<div class="border-b border-border dark:border-neutral-800">
							<div class="flex gap-2 px-6 overflow-x-auto py-1" role="tablist">
								{#each ['Overview', 'Specs', 'Performance', 'Listings', 'Similar', 'History'] as tab}
									<button type="button"
										onclick={() => activeMainTab = tab}
										role="tab"
										aria-selected={activeMainTab === tab}
										class="py-3 px-3 border-b-2 text-sm whitespace-nowrap transition-colors {activeMainTab === tab ? 'border-ocean-500 text-ocean-600 dark:text-ocean-400 font-medium' : 'border-transparent text-neutral-500 hover:text-neutral-700 dark:hover:text-neutral-300'}"
									>
										{tab}
									</button>
								{/each}
							</div>
						</div>

						<!-- Overview Tab -->
						{#if activeMainTab === 'Overview'}
							<div class="p-6">
								{#if boat.description}
									<h3 class="text-lg font-semibold mb-4">About the {boat.make} {boat.model}</h3>
									<BoatDescription text={boat.description} />
								{:else}
									<p class="text-neutral-500 dark:text-neutral-400">No description available for this boat.</p>
								{/if}
							</div>
						{/if}

						<!-- Specs Tab -->
						{#if activeMainTab === 'Specs'}
							{#if tabs.length > 0}
								<div class="border-t border-border dark:border-neutral-800">
									<div class="flex gap-4 px-6 overflow-x-auto py-1">
										{#each tabs as tab}
											<button type="button" onclick={() => activeSpecTab = tab.name} class="py-3 px-2 border-b-2 text-sm whitespace-nowrap {activeSpecTab === tab.name ? 'border-ocean-500 text-ocean-600 dark:text-ocean-400 font-medium' : 'border-transparent text-neutral-500 hover:text-neutral-700 dark:hover:text-neutral-300'}">{tab.name}</button>
										{/each}
									</div>
								</div>
								<div class="p-6 grid grid-cols-1 md:grid-cols-2 gap-4">
									{#each currentSpecs as spec}
										<div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800">
											<span class="text-neutral-600 dark:text-neutral-400">{spec.label}</span>
											<span class="font-medium"><GlossaryText text={spec.value ?? ''} />{#if spec.unit} {spec.unit}{/if}</span>
										</div>
									{/each}
								</div>
							{:else}
								<div class="p-6 text-center text-neutral-500">No specifications available</div>
							{/if}
						{/if}

						<!-- Performance Tab -->
						{#if activeMainTab === 'Performance'}
							<div class="p-6">
								{#if boat.comfortRatio || boat.hullSpeed}
									<h3 class="text-lg font-semibold mb-4">Performance Characteristics</h3>
									<div class="space-y-4">
										{#if boat.comfortRatio}
											<div>
												<div class="flex justify-between text-sm mb-2">
													<span class="text-neutral-600 dark:text-neutral-400">Comfort Ratio</span>
													<span class="font-medium">{getComfortLabel(boat.comfortRatio)}</span>
												</div>
												<div class="w-full bg-neutral-200 dark:bg-neutral-700 rounded-full h-2.5">
													<div class="h-2.5 rounded-full {getComfortColor(boat.comfortRatio)}" style="width: {Math.min((boat.comfortRatio / 60) * 100, 100)}%"></div>
												</div>
											</div>
										{/if}
										{#if boat.hullSpeed}
											<div class="flex justify-between py-2 border-t border-neutral-100 dark:border-neutral-800">
												<span class="text-neutral-600 dark:text-neutral-400">Hull Speed</span>
												<span class="font-semibold">{boat.hullSpeed.toFixed(2)} knots</span>
											</div>
										{/if}
										{#if boat.sailAreaTotal || boat.sailArea}
											<div class="flex justify-between py-2 border-t border-neutral-100 dark:border-neutral-800">
												<span class="text-neutral-600 dark:text-neutral-400">Sail Area</span>
												<span class="font-semibold">{(boat.sailAreaTotal || boat.sailArea)?.toLocaleString()} sq ft</span>
											</div>
										{/if}
									</div>
								{:else}
									<p class="text-neutral-500 dark:text-neutral-400">No performance data available</p>
								{/if}
							</div>
						{/if}

						<!-- Listings Tab -->
						{#if activeMainTab === 'Listings'}
							<div class="p-6">
								<div class="flex justify-between items-center mb-4">
									<h3 class="text-lg font-semibold">{boat.make} {boat.model} For Sale</h3>
									{#if boat.listingCount > 0}<span class="px-3 py-1 bg-ocean-100 dark:bg-ocean-900 text-ocean-700 dark:text-ocean-300 rounded-full text-sm">{boat.listingCount} Available</span>{/if}
								</div>
								{#if listingsLoading}
									<div class="flex justify-center py-8"><LoadingSpinner size="md" /></div>
								{:else if currentListings.length > 0}
									<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
										{#each currentListings.slice(0, 6) as listing}
											<a href="/boat-listings/{listing.id}" class="block bg-neutral-50 dark:bg-neutral-800 rounded-lg overflow-hidden hover:shadow-md transition-shadow">
												{#if listing.mainImageUrl}<img src={listing.mainImageUrl} alt="{listing.year} {listing.make}" class="w-full h-32 object-cover" />
												{:else}<div class="w-full h-32 bg-neutral-200 dark:bg-neutral-700 flex items-center justify-center"><Sailboat class="w-8 h-8 text-neutral-400" /></div>{/if}
												<div class="p-3">
													<div class="font-medium text-sm truncate">{listing.year || ''} {listing.make} {listing.model}</div>
													<div class="text-ocean-600 dark:text-ocean-400 font-semibold mt-1">{formatPrice(listing.price)}</div>
												</div>
											</a>
										{/each}
									</div>
									{#if boat.listingCount > 6}<div class="mt-4 text-center"><Button onclick={findListings} variant="secondary">View All {boat.listingCount} Listings</Button></div>{/if}
								{:else}
									<div class="text-center py-8 bg-neutral-100 dark:bg-neutral-800 rounded-lg">
										<Sailboat class="w-12 h-12 mx-auto text-neutral-400 mb-3" />
										<p class="text-neutral-600 dark:text-neutral-400">No boats currently for sale</p>
										<button type="button" onclick={() => promptSignup('alerts')} class="text-ocean-600 dark:text-ocean-400 hover:underline text-sm mt-2">Sign up for alerts</button>
									</div>
								{/if}
							</div>
						{/if}

						<!-- Similar Tab -->
						{#if activeMainTab === 'Similar'}
							<div class="p-6">
								<h3 class="text-lg font-semibold mb-4">Similar Boats</h3>
								{#if similarBoatsLoading}
									<div class="flex justify-center py-8"><LoadingSpinner size="md" /></div>
								{:else if similarBoats.length > 0}
									<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
										{#each similarBoats as boat}
											<a href="/boat-listings/{boat.id}" class="block bg-neutral-50 dark:bg-neutral-800 rounded-lg overflow-hidden hover:shadow-md transition-shadow">
												{#if boat.mainImageUrl}<img src={boat.mainImageUrl} alt="{boat.year} {boat.make}" class="w-full h-32 object-cover" />
												{:else}<div class="w-full h-32 bg-neutral-200 dark:bg-neutral-700 flex items-center justify-center"><Sailboat class="w-8 h-8 text-neutral-400" /></div>{/if}
												<div class="p-3">
													<div class="font-medium text-sm truncate">{boat.year || ''} {boat.make} {boat.model}</div>
													<div class="text-ocean-600 dark:text-ocean-400 font-semibold mt-1">{formatPrice(boat.price)}</div>
												</div>
											</a>
										{/each}
									</div>
								{:else}
									<div class="text-center py-8 bg-neutral-100 dark:bg-neutral-800 rounded-lg">
										<Sailboat class="w-12 h-12 mx-auto text-neutral-400 mb-3" />
										<p class="text-neutral-600 dark:text-neutral-400">No similar boats found</p>
									</div>
								{/if}
							</div>
						{/if}

						<!-- History Tab -->
						{#if activeMainTab === 'History'}
							<div class="p-6">
								<h3 class="text-lg font-semibold mb-4">Price History</h3>
								<div class="text-center py-8 bg-neutral-100 dark:bg-neutral-800 rounded-lg">
									<TrendingUp class="w-12 h-12 mx-auto text-neutral-400 mb-3" />
									<p class="text-neutral-600 dark:text-neutral-400">
										Price trends for the {boat.make} {boat.model} are available to members
									</p>
									<button
										type="button"
										onclick={() => promptSignup('price history')}
										class="text-ocean-600 dark:text-ocean-400 hover:underline text-sm mt-2"
									>
										Sign up to view price trends
									</button>
								</div>
							</div>
						{/if}
					</Card>
				</div>

				<!-- Sidebar -->
				<div class="space-y-6">
					<!-- Key Stats -->
					<Card><div class="text-center p-6">
						<div class="text-3xl font-bold">{#if boat.lengthOverall}{boat.lengthOverall}' Sailboat{:else}{boat.make} {boat.model}{/if}</div>
						{#if boat.category}<div class="mt-4 p-3 bg-ocean-50 dark:bg-ocean-950 rounded-lg flex items-center justify-center gap-2"><Sailboat class="w-5 h-5 text-ocean-600 dark:text-ocean-400" /><span class="font-semibold text-ocean-600 dark:text-ocean-400"><GlossaryText text={boat.category} /></span></div>{/if}
					</div></Card>

					<!-- Sign Up CTA -->
					<Card class="bg-gradient-to-br from-ocean-500 to-aqua-600 text-white">
						<div class="p-6 text-center">
							<UserPlus class="w-12 h-12 mx-auto mb-4 opacity-90" />
							<h3 class="text-xl font-bold mb-2">Create Free Account</h3>
							<p class="text-ocean-100 mb-4 text-sm">Save favorites, compare boats, and set price alerts.</p>
							<Button href="/register" class="w-full bg-white text-ocean-700 hover:bg-ocean-50">Sign Up Free</Button>
							<p class="mt-3 text-xs text-ocean-100">Already have an account? <a href="/login" class="underline">Sign In</a></p>
						</div>
					</Card>

					<!-- Market Overview -->
					{#if boat.listingCount > 0 || boat.averageListingPrice}
						<Card>
							<h3 class="text-lg font-semibold mb-4 flex items-center gap-2"><TrendingUp class="w-5 h-5 text-ocean-500" />Market Overview</h3>
							<div class="space-y-3">
								<div class="flex justify-between p-3 bg-ocean-50 dark:bg-ocean-950 rounded-lg"><span>For Sale</span><span class="text-2xl font-bold text-ocean-600 dark:text-ocean-400">{boat.listingCount}</span></div>
								{#if boat.averageListingPrice}<div class="flex justify-between py-2 border-b"><span class="text-neutral-600">Avg Price</span><span class="font-semibold">{formatPrice(boat.averageListingPrice)}</span></div>{/if}
								{#if boat.medianListingPrice}<div class="flex justify-between py-2 border-b"><span class="text-neutral-600">Median Price</span><span class="font-semibold">{formatPrice(boat.medianListingPrice)}</span></div>{/if}
							</div>
						</Card>
					{/if}

					<!-- Performance -->
					{#if isValidRating(boat.comfortRatio) || isValidRating(boat.hullSpeed)}
						<Card>
							<h3 class="text-lg font-semibold mb-4 flex items-center gap-2"><Gauge class="w-5 h-5 text-ocean-500" />Performance</h3>
							<div class="space-y-4">
								{#if isValidRating(boat.comfortRatio)}
									<div><div class="flex justify-between text-sm mb-1"><span>Comfort Ratio</span><span class="font-medium">{getComfortLabel(boat.comfortRatio!)}</span></div>
									<div class="w-full bg-neutral-200 dark:bg-neutral-700 rounded-full h-2.5"><div class="h-2.5 rounded-full {getComfortColor(boat.comfortRatio!)}" style="width: {Math.min((boat.comfortRatio! / 60) * 100, 100)}%"></div></div></div>
								{/if}
								{#if isValidRating(boat.hullSpeed)}<div class="flex justify-between py-2 border-t"><span class="text-neutral-600">Hull Speed</span><span class="font-semibold">{formatDec(boat.hullSpeed)} kts</span></div>{/if}
							</div>
						</Card>
					{/if}

					<!-- External Links -->
					<Card>
						<h3 class="text-lg font-semibold mb-4 flex items-center gap-2"><Link class="w-5 h-5 text-ocean-500" />Resources</h3>
						<a href={getSailboatDataUrl(boat.make, boat.model)} target="_blank" rel="noopener" class="flex justify-between p-3 bg-neutral-50 dark:bg-neutral-800 rounded-lg hover:bg-neutral-100 dark:hover:bg-neutral-700"><span>SailboatData.com</span><ExternalLink class="w-4 h-4 text-neutral-400" /></a>
					</Card>

					<!-- CTA -->
					<Card class="bg-gradient-to-br from-coral-500 to-coral-700 text-white">
						<div class="p-6 text-center">
							<Anchor class="w-12 h-12 mx-auto mb-4 opacity-90" />
							<h3 class="text-xl font-bold mb-2">Find Your {boat.make} {boat.model}</h3>
							<p class="text-coral-100 mb-4 text-sm">{boat.listingCount > 0 ? `Browse ${boat.listingCount} boats for sale` : 'Search listings from trusted brokers'}</p>
							<Button onclick={findListings} class="w-full bg-white text-coral-700 hover:bg-coral-50"><Search class="w-4 h-4 mr-2" />{boat.listingCount > 0 ? `View Listings` : 'Search Listings'}</Button>
						</div>
					</Card>
				</div>
			</div>
		</div>
	</div>
{:else}
	<div class="flex justify-center items-center min-h-screen">
		<div class="max-w-md p-6 bg-card dark:bg-neutral-900 rounded-xl shadow-lg text-center">
			<h2 class="text-2xl font-bold mb-4">Boat Not Found</h2>
			<p class="text-neutral-600 mb-6">The boat design you're looking for doesn't exist.</p>
			<Button href="/boats" variant="primary">Back to Browse</Button>
		</div>
	</div>
{/if}

<SignupPrompt feature={signupPromptFeature} variant="modal" tier="free" isOpen={showSignupPrompt} onClose={() => showSignupPrompt = false} />
