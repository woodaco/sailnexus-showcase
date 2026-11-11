<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { MapPin, Anchor, Compass, Calendar, Navigation, ShieldCheck, X } from '@lucide/svelte';
	import { apiService } from '$lib/services/apiService';
	import { nearMeStore } from '$lib/stores/analytics/nearMeStore.svelte';
	import { formatPriceCompact } from '$lib/utils/boat';
	import ChartShell from '$lib/components/analytics/ChartShell.svelte';

	const hotspots = $derived(nearMeStore.hotspots);
	const nearbyBoats = $derived(nearMeStore.nearbyBoats);
	const seasonal = $derived(nearMeStore.seasonal);
	const hotspotState = $derived(nearMeStore.hotspotState);
	const nearbyState = $derived(nearMeStore.nearbyState);
	const seasonalState = $derived(nearMeStore.seasonalState);

	let radius = $state(nearMeStore.radiusMiles);
	let locationError = $state<string | null>(null);
	let permissionDenied = $state(false);
	let locationPrompted = $state(false);
	let showManualEntry = $state(false);
	// Banner dismissal persists across the analytics session via sessionStorage
	// so users who chose "Not now" aren't re-prompted on tab switch within
	// the same browser session. Cleared on a new tab/window.
	const NEARME_BANNER_DISMISS_KEY = 'analytics:nearme:banner-dismissed';
	let bannerDismissed = $state(false);
	function dismissBanner() {
		bannerDismissed = true;
		try {
			sessionStorage.setItem(NEARME_BANNER_DISMISS_KEY, '1');
		} catch {
			// sessionStorage may be unavailable (private mode, SSR) — silent fail is fine,
			// the banner stays dismissed for the lifetime of this component instance.
		}
	}
	let manualQuery = $state('');
	let manualLookupState = $state<{ loading: boolean; error: string | null }>({
		loading: false,
		error: null
	});

	function errorMessageFor(err: GeolocationPositionError): string {
		switch (err.code) {
			case err.PERMISSION_DENIED:
				return 'Location permission was denied for this site. Enable it in your browser settings, or enter a location manually.';
			case err.POSITION_UNAVAILABLE:
				return "Couldn't determine your location. Try again or enter a city/zip manually.";
			case err.TIMEOUT:
				return 'Location request timed out. Try again or enter a city/zip manually.';
			default:
				return err.message || 'Unable to read your location.';
		}
	}

	function requestLocation() {
		locationPrompted = true;
		locationError = null;
		permissionDenied = false;
		if (!('geolocation' in navigator)) {
			locationError = 'This browser does not support geolocation. Enter a city or zip below.';
			showManualEntry = true;
			return;
		}
		navigator.geolocation.getCurrentPosition(
			(pos) => {
				nearMeStore.setLocation(pos.coords.latitude, pos.coords.longitude);
				void nearMeStore.loadAll();
			},
			(err) => {
				if (err.code === err.PERMISSION_DENIED) {
					permissionDenied = true;
				}
				locationError = errorMessageFor(err);
				showManualEntry = true;
			},
			{ timeout: 15000, maximumAge: 600000, enableHighAccuracy: false }
		);
	}

	async function submitManual() {
		const query = manualQuery.trim();
		if (!query) return;
		manualLookupState = { loading: true, error: null };
		try {
			type Hit = { latitude?: number; longitude?: number };
			const res = await apiService.get<Hit[]>(
				`/api/locationintelligence/search-locations?query=${encodeURIComponent(query)}&limit=5`
			);
			if (!res.success) {
				throw new Error(res.error ?? 'Lookup failed');
			}
			const list = res.data ?? [];
			const hit = list.find((r) => r.latitude != null && r.longitude != null);
			if (!hit || hit.latitude == null || hit.longitude == null) {
				throw new Error('No matching city or marina. Try a different name.');
			}
			nearMeStore.setLocation(hit.latitude, hit.longitude);
			showManualEntry = false;
			manualLookupState = { loading: false, error: null };
			await nearMeStore.loadAll();
		} catch (e) {
			manualLookupState = {
				loading: false,
				error: e instanceof Error ? e.message : 'Lookup failed'
			};
		}
	}

	function changeRadius(value: number) {
		radius = value;
		nearMeStore.radiusMiles = value;
		void nearMeStore.loadAll();
	}

	const hasLocation = $derived(nearMeStore.userLat != null && nearMeStore.userLon != null);

	onMount(() => {
		// Don't auto-request location — let the user opt in for trust.
		try {
			bannerDismissed = sessionStorage.getItem(NEARME_BANNER_DISMISS_KEY) === '1';
		} catch {
			bannerDismissed = false;
		}
	});
</script>

<div class="space-y-6">
	{#if !hasLocation && !bannerDismissed}
		<!-- Opt-in banner: explicit consent before requesting location. Shown
		     in place of an empty-state once the user lands on the Near Me tab.
		     Dismissible — "Not now" persists in sessionStorage. -->
		<section
			aria-label="Location opt-in"
			data-testid="nearme-optin-banner"
			class="relative rounded-xl border border-ocean-200 dark:border-ocean-800/50 bg-gradient-to-br from-ocean-50 via-white to-sky-50 dark:from-ocean-950/40 dark:via-neutral-900 dark:to-sky-950/30 p-5 shadow-sm"
		>
			<button
				type="button"
				onclick={dismissBanner}
				aria-label="Dismiss location opt-in banner"
				data-testid="nearme-optin-dismiss"
				class="absolute top-2 right-2 p-1.5 rounded-md text-neutral-400 hover:text-neutral-600 dark:hover:text-neutral-200 hover:bg-neutral-100/60 dark:hover:bg-neutral-800/60 transition-colors"
			>
				<X class="w-4 h-4" />
			</button>
			<div class="flex items-start gap-4">
				<div class="w-12 h-12 rounded-full bg-ocean-100 dark:bg-ocean-900/40 flex items-center justify-center flex-shrink-0">
					<Navigation class="w-6 h-6 text-ocean-600 dark:text-ocean-400" />
				</div>
				<div class="min-w-0 flex-1">
					<h2 class="text-base font-semibold text-neutral-900 dark:text-white">
						See market activity near you
					</h2>
					<p class="text-sm text-neutral-600 dark:text-neutral-300 mt-1">
						Opt in to share your location and we'll surface local hotspots,
						nearby listings, and seasonal patterns scoped to your region.
					</p>
					<p class="mt-2 inline-flex items-center gap-1.5 text-xs text-ocean-700 dark:text-ocean-300">
						<ShieldCheck class="w-3.5 h-3.5" aria-hidden="true" />
						Your coordinates stay in this browser session — we don't store them server-side.
					</p>
					<div class="mt-3 flex flex-wrap items-center gap-2">
						<button
							type="button"
							onclick={requestLocation}
							class="inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-md bg-ocean-600 hover:bg-ocean-700 text-white transition-colors"
						>
							<MapPin class="w-4 h-4" /> Use my location
						</button>
						<button
							type="button"
							onclick={() => (showManualEntry = !showManualEntry)}
							class="inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-md border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-700 dark:text-neutral-200 hover:border-neutral-400 dark:hover:border-neutral-500 transition-colors"
						>
							Enter a city or zip instead
						</button>
						<button
							type="button"
							onclick={dismissBanner}
							data-testid="nearme-optin-not-now"
							class="inline-flex items-center px-3 py-2 text-sm font-medium text-neutral-500 dark:text-neutral-400 hover:text-neutral-700 dark:hover:text-neutral-200 transition-colors"
						>
							Not now
						</button>
					</div>
				</div>
			</div>
		</section>
	{/if}

	<!-- Location prompt / radius control. T-0450: when the opt-in banner is
	     showing AND no location is set yet, this second block was a near-
	     duplicate location prompt — two stacked "share your location" cards.
	     We render the radius control whenever a location is set, and only
	     render the secondary prompt UI when the user has dismissed the
	     opt-in banner (so they can still re-enable location from here). -->
	{#if hasLocation || bannerDismissed}
	<div class="bg-white dark:bg-neutral-800 rounded-lg p-5 border border-neutral-200 dark:border-neutral-700 shadow-sm">
		<div class="flex flex-col md:flex-row md:items-center md:justify-between gap-4">
			<div class="flex items-center gap-3">
				<div class="w-10 h-10 rounded-full bg-ocean-100 dark:bg-ocean-900/30 flex items-center justify-center">
					<Navigation class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
				</div>
				<div>
					<h2 class="text-base font-semibold text-neutral-900 dark:text-white">
						{hasLocation ? 'Showing markets near you' : 'Set a location to scope this view'}
					</h2>
					<p class="text-sm text-neutral-500 dark:text-neutral-400">
						{hasLocation
							? `Radius: ${radius} miles`
							: 'Share your location or enter a city/zip to see hotspots, nearby listings, and seasonal patterns.'}
					</p>
				</div>
			</div>

			{#if hasLocation}
				<div class="flex items-center gap-1 rounded-md border border-neutral-300 dark:border-neutral-600 p-0.5" role="group" aria-label="Search radius">
					{#each nearMeStore.radiusOptions as r (r)}
						<button
							type="button"
							onclick={() => changeRadius(r)}
							class="px-2.5 py-1 text-xs font-medium rounded transition-colors {radius === r
								? 'bg-ocean-600 text-white'
								: 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-700'}"
						>
							{r}mi
						</button>
					{/each}
				</div>
			{:else}
				<div class="flex items-center gap-2">
					<button
						type="button"
						onclick={requestLocation}
						class="inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-md bg-ocean-600 hover:bg-ocean-700 text-white transition-colors"
					>
						<MapPin class="w-4 h-4" /> Use my location
					</button>
					<button
						type="button"
						onclick={() => (showManualEntry = !showManualEntry)}
						class="inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-md border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-700 dark:text-neutral-200 hover:border-neutral-400 dark:hover:border-neutral-500 transition-colors"
					>
						Enter manually
					</button>
				</div>
			{/if}
		</div>
		{#if permissionDenied}
			<div
				role="alert"
				class="mt-3 p-3 rounded-md border border-red-300 dark:border-red-700 bg-red-50 dark:bg-red-900/20 text-sm text-red-800 dark:text-red-200"
			>
				<strong class="font-semibold">Location permission denied.</strong>
				<span class="ml-1">
					{locationError ?? 'Enable location access in your browser settings, or enter a city/zip manually below.'}
				</span>
			</div>
		{:else if locationError}
			<p class="mt-3 text-xs text-amber-600 dark:text-amber-400">{locationError}</p>
		{/if}
		{#if showManualEntry && !hasLocation}
			<div class="mt-4 flex flex-col sm:flex-row gap-2">
				<input
					type="text"
					bind:value={manualQuery}
					placeholder="City, state, or marina (e.g., Annapolis, MD)"
					onkeydown={(e) => e.key === 'Enter' && submitManual()}
					class="flex-1 px-3 py-2 text-sm border border-neutral-300 dark:border-neutral-600 rounded-md bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white focus:ring-2 focus:ring-ocean-500 focus:border-ocean-500"
				/>
				<button
					type="button"
					onclick={submitManual}
					disabled={!manualQuery.trim() || manualLookupState.loading}
					class="inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-md bg-ocean-600 hover:bg-ocean-700 disabled:bg-neutral-300 dark:disabled:bg-neutral-700 disabled:text-neutral-500 text-white transition-colors"
				>
					{manualLookupState.loading ? 'Looking up…' : 'Set location'}
				</button>
			</div>
			{#if manualLookupState.error}
				<p class="mt-2 text-xs text-red-600 dark:text-red-400">{manualLookupState.error}</p>
			{/if}
		{/if}
	</div>
	{/if}

	{#if hasLocation}
		<!-- Market Hotspots -->
		<ChartShell
			title="Market Hotspots"
			subtitle="Cities with concentrated inventory in your radius"
			height={320}
			loading={hotspotState.loading}
			error={hotspotState.error}
			empty={!hotspotState.loading && !hotspotState.error && hotspots.length === 0}
			emptyTitle="No hotspots in this radius"
			emptyBody="Try widening the radius — or your area may have low inventory density right now."
			emptyIcon={MapPin}
			onRetry={() => nearMeStore.loadHotspots()}
			attribution={{
				source: 'LocationIntelligenceManager.GetMarketHotspotsAsync',
				sampleSize: hotspots.length,
				computedAt: new Date()
			}}
		>
			<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-3">
				{#each hotspots as hot, i (hot.id ?? i)}
					<div class="p-4 rounded-lg bg-neutral-50 dark:bg-neutral-900 border border-neutral-200 dark:border-neutral-700">
						<div class="flex items-start justify-between gap-2">
							<div class="min-w-0">
								<div class="font-semibold text-neutral-900 dark:text-white truncate">
									{hot.location ?? `Hotspot ${i + 1}`}
								</div>
								{#if hot.marketType}
									<div class="text-xs text-neutral-500 dark:text-neutral-400">{hot.marketType}</div>
								{/if}
							</div>
							<MapPin class="w-4 h-4 text-ocean-500 flex-shrink-0" />
						</div>
						<div class="mt-3 grid grid-cols-2 gap-2 text-xs">
							<div>
								<div class="text-neutral-500 dark:text-neutral-400">Active</div>
								<div class="font-semibold text-neutral-900 dark:text-white tabular-nums">
									{hot.activeListings.toLocaleString()}
								</div>
							</div>
							<div>
								<div class="text-neutral-500 dark:text-neutral-400">Median</div>
								<div class="font-semibold text-neutral-900 dark:text-white tabular-nums">
									{formatPriceCompact(hot.medianPrice ?? hot.averagePrice ?? 0)}
								</div>
							</div>
							<div>
								<div class="text-neutral-500 dark:text-neutral-400">Avg DOM</div>
								<div class="font-semibold text-neutral-900 dark:text-white tabular-nums">
									{Math.round(hot.averageDaysOnMarket)}d
								</div>
							</div>
							<div>
								<div class="text-neutral-500 dark:text-neutral-400">Trend</div>
								<div class="font-semibold text-neutral-900 dark:text-white capitalize">
									{hot.marketTrend}
								</div>
							</div>
						</div>
					</div>
				{/each}
			</div>
		</ChartShell>

		<!-- Nearby Boats -->
		<ChartShell
			title="Nearby Listings"
			subtitle={`Active boats within ${radius} miles, sorted by distance`}
			height={340}
			loading={nearbyState.loading}
			error={nearbyState.error}
			empty={!nearbyState.loading && !nearbyState.error && nearbyBoats.length === 0}
			emptyTitle="No boats nearby"
			emptyBody="Widen your radius, or check the Deals tab for top deals nationwide."
			emptyIcon={Anchor}
			onRetry={() => nearMeStore.loadNearbyBoats()}
			attribution={{
				source: 'LocationIntelligenceManager.GetNearbyBoatsAsync',
				sampleSize: nearbyBoats.length,
				computedAt: new Date()
			}}
		>
			<div class="grid grid-cols-1 md:grid-cols-2 gap-3">
				{#each nearbyBoats.slice(0, 8) as boat (boat.boatListingId)}
					<button
						type="button"
						onclick={() => goto(`/app/boat-listings/${boat.boatListingId}`)}
						class="text-left flex gap-3 p-3 rounded-lg border border-neutral-200 dark:border-neutral-700 hover:border-ocean-400 dark:hover:border-ocean-500 hover:shadow-md transition-all bg-white dark:bg-neutral-800"
					>
						{#if boat.primaryImageUrl}
							<img
								src={boat.primaryImageUrl}
								alt=""
								class="w-20 h-16 rounded object-cover bg-neutral-100 dark:bg-neutral-700 flex-shrink-0"
								loading="lazy"
							/>
						{:else}
							<div class="w-20 h-16 rounded bg-neutral-100 dark:bg-neutral-700 flex items-center justify-center flex-shrink-0">
								<Anchor class="w-5 h-5 text-neutral-400" />
							</div>
						{/if}
						<div class="flex-1 min-w-0">
							<div class="text-sm font-semibold text-neutral-900 dark:text-white truncate">
								{[boat.year, boat.make, boat.model].filter(Boolean).join(' ') || boat.title}
							</div>
							<div class="text-xs text-neutral-500 dark:text-neutral-400 truncate">
								{boat.city ? `${boat.city}, ${boat.state ?? ''}` : ''}
								{#if boat.distanceMiles != null}
									<span class="inline-flex items-center gap-0.5">
										<Compass class="w-3 h-3" />
										{Math.round(boat.distanceMiles)}mi
									</span>
								{/if}
							</div>
							<div class="text-base font-bold text-neutral-900 dark:text-white tabular-nums mt-1">
								{formatPriceCompact(boat.price)}
							</div>
						</div>
					</button>
				{/each}
			</div>
		</ChartShell>

		<!-- Seasonal Insights -->
		<ChartShell
			title="Seasonal Patterns"
			subtitle="When listings peak and trough in your region"
			height={220}
			loading={seasonalState.loading}
			error={seasonalState.error}
			empty={!seasonalState.loading && !seasonalState.error && !seasonal}
			emptyTitle="Not enough seasonal data"
			emptyBody="Need at least 12 months of regional history to surface a seasonal pattern."
			emptyIcon={Calendar}
			onRetry={() => nearMeStore.loadSeasonal()}
			attribution={{
				source: 'LocationIntelligenceManager.GetSeasonalInsightsAsync',
				computedAt: new Date()
			}}
		>
			{#if seasonal}
				<div class="grid grid-cols-1 md:grid-cols-3 gap-3">
					<div class="p-3 rounded-lg bg-ocean-50 dark:bg-ocean-900/20 border border-ocean-200 dark:border-ocean-800/30">
						<div class="text-xs uppercase tracking-wide text-ocean-700 dark:text-ocean-300 mb-1">
							Current season
						</div>
						<div class="text-sm font-semibold text-ocean-900 dark:text-ocean-100 capitalize">
							{seasonal.currentSeason}
						</div>
						<div class="text-xs text-ocean-700 dark:text-ocean-300 mt-1">
							Demand ×{seasonal.seasonalDemandMultiplier.toFixed(2)}
						</div>
					</div>
					{#if seasonal.bestBuyingSeason}
						<div class="p-3 rounded-lg bg-green-50 dark:bg-green-900/20 border border-green-200 dark:border-green-800/30">
							<div class="text-xs uppercase tracking-wide text-green-700 dark:text-green-300 mb-1">
								Best buying season
							</div>
							<div class="text-sm font-semibold text-green-900 dark:text-green-100 capitalize">
								{seasonal.bestBuyingSeason}
							</div>
							{#if seasonal.bestBuyingMonths?.length}
								<div class="text-xs text-green-700 dark:text-green-300 mt-1">
									{seasonal.bestBuyingMonths.join(', ')}
								</div>
							{/if}
						</div>
					{/if}
					{#if seasonal.worstBuyingSeason}
						<div class="p-3 rounded-lg bg-amber-50 dark:bg-amber-900/20 border border-amber-200 dark:border-amber-800/30">
							<div class="text-xs uppercase tracking-wide text-amber-700 dark:text-amber-300 mb-1">
								Avoid
							</div>
							<div class="text-sm font-semibold text-amber-900 dark:text-amber-100 capitalize">
								{seasonal.worstBuyingSeason}
							</div>
						</div>
					{/if}
				</div>
				{#if seasonal.currentSeasonAdvice}
					<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-3">{seasonal.currentSeasonAdvice}</p>
				{/if}
			{/if}
		</ChartShell>
	{/if}
</div>
