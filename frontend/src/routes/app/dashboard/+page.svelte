<script lang="ts">
	import { pageEntrance } from '$lib/actions/pageEntrance';
	import { logger } from '$lib/utils/logger';
	import { formatDate } from '$lib/utils/dateUtils';
	import { formatPrice } from '$lib/utils/boat';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { favoritesStore } from '$lib/stores/favoritesStore.svelte';
	import { dashboardStore } from '$lib/stores/dashboardStore.svelte';
	import { apiService, type AlertSubscription } from '$lib/services/apiService';
	import type { BoatListing, FavoriteBoatDto, FavoriteBoatModelDto } from '$lib/types/boat';
	import { GitCompare, X } from '@lucide/svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import SaveSearchModal from '$lib/components/common/SaveSearchModal.svelte';
	import { fly } from 'svelte/transition';
	import { goto } from '$app/navigation';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type { SavedSearchDto } from '$lib/services/apiService';
	import type { RecommendationDto } from '$lib/types/dashboard';

	// Dashboard child components
	import DashboardStatsCards from '$lib/components/dashboard/DashboardStatsCards.svelte';
	import DashboardQuickActions from '$lib/components/dashboard/DashboardQuickActions.svelte';
	import DashboardModals from '$lib/components/dashboard/DashboardModals.svelte';
	import DashboardTabPanels from '$lib/components/dashboard/DashboardTabPanels.svelte';
	import DashboardHeader from '$lib/components/dashboard/DashboardHeader.svelte';
	import {
		runSavedSearch as runSavedSearchHelper,
		deleteSavedSearch as deleteSavedSearchHelper,
		duplicateSavedSearch as duplicateSavedSearchHelper,
		buildShareUrl,
		copyShareUrl as copyShareUrlHelper,
		formatSearchCriteria,
		type SavedSearchListMutator
	} from '$lib/components/dashboard/saved-search-actions';

	// All dashboard data flows through dashboardStore so independent widgets
	// (UserMenu in AppNavbar, SavedSearchesSidebar instances, the dashboard
	// page itself) cannot trigger duplicate fan-outs — the store's 30s TTL
	// + in-flight coalescing guarantees ONE round-trip per endpoint per
	// window. The 5s GET cache in apiService backs this up for unrelated
	// callers (e.g. UserMenu hitting getAlertSubscriptions independently).
	const savedSearchList: SavedSearchListMutator = {
		get: () => dashboardStore.savedSearches,
		set: (next) => {
			// The helper accepts the full new list (e.g. after a delete).
			// Reset the store's local snapshot to match.
			const current = dashboardStore.savedSearches;
			const removed = current.filter((s) => !next.some((n) => n.id === s.id));
			for (const r of removed) dashboardStore.removeSavedSearch(r.id);
			for (const n of next) {
				if (!current.some((c) => c.id === n.id)) dashboardStore.upsertSavedSearch(n);
			}
		}
	};

	// Derived snapshots subscribed to the store. Widgets read these via
	// props instead of fetching themselves — see the DashboardTabPanels
	// call below.
	const dashboardData = $derived({
		favoriteBoats: favoritesStore.listings as (BoatListing | FavoriteBoatDto)[],
		favoriteBoatModels: favoritesStore.models,
		savedSearches: dashboardStore.savedSearches,
		priceAlerts: dashboardStore.alertSubscriptions,
		recommendations: dashboardStore.recommendations
	});

	const recentViews = $derived(dashboardStore.recentViews);
	const recentViewsLoading = $derived(dashboardStore.recentViewsLoading);
	const favoritesTotalCount = $derived(favoritesStore.listingsTotal);
	const favoriteModelsTotalCount = $derived(favoritesStore.modelsTotal);

	// "loading" = no data yet AND auth hasn't told us we're unauthenticated.
	// The previous implementation started with `loading=true` and flipped
	// false once Promise.allSettled resolved. Mirror that here: show the
	// spinner whenever the store has never resolved a fetch (lastLoadedAt
	// null) UNLESS the user is unauthenticated (in which case the page
	// renders the empty/onboarding state instead of a permanent spinner).
	const loading = $derived(
		authStore.isAuthenticated &&
		dashboardStore.lastLoadedAt === null
	);
	const partialLoadError = $derived(dashboardStore.partialLoadError);
	let activeTab = $state<'overview' | 'favorites' | 'searches' | 'alerts'>('overview');

	// Saved search management state
	let expandedSearchId = $state<number | null>(null);
	let showEditSearchModal = $state(false);
	let editingSearch = $state<SavedSearchDto | null>(null);
	let showDeleteConfirm = $state(false);
	let deletingSearchId = $state<number | null>(null);
	let deletingSearchName = $state('');
	let runningSearchId = $state<number | null>(null);
	let searchFilterMode = $state<'all' | 'with-notifications' | 'without-notifications'>('all');
	let showShareModal = $state(false);
	let shareSearchUrl = $state('');
	let shareSearchName = $state('');

	const user = $derived(authStore.user);

	// Time-of-day greeting — recomputed on mount so a user who keeps the tab
	// open across noon/evening sees the next greeting on next dashboard load.
	const greeting = $derived.by(() => {
		const hour = new Date().getHours();
		if (hour < 12) return 'Good morning';
		if (hour < 18) return 'Good afternoon';
		return 'Good evening';
	});

	// First-time user onboarding banner — shown when the user has no
	// favorites, no saved searches, and no recent activity. Dismissible
	// per browser session via sessionStorage.
	const isFirstTimeUser = $derived(
		!loading
		&& favoritesTotalCount === 0
		&& favoriteModelsTotalCount === 0
		&& dashboardData.savedSearches.length === 0
		&& dashboardData.priceAlerts.length === 0
		&& recentViews.length === 0
	);
	let onboardingDismissed = $state(false);
	$effect(() => {
		if (typeof window !== 'undefined') {
			onboardingDismissed = sessionStorage.getItem('dashboard:onboardingDismissed') === '1';
		}
	});
	function dismissOnboarding() {
		onboardingDismissed = true;
		try {
			sessionStorage.setItem('dashboard:onboardingDismissed', '1');
		} catch {
			// sessionStorage can throw in private/locked-down contexts — the
			// banner will simply re-appear on next load, which is acceptable.
		}
	}

	// Filtered saved searches based on notification filter
	let filteredSavedSearches = $derived((() => {
		if (searchFilterMode === 'with-notifications') {
			return dashboardData.savedSearches.filter(s => s.alertEnabled);
		}
		if (searchFilterMode === 'without-notifications') {
			return dashboardData.savedSearches.filter(s => !s.alertEnabled);
		}
		return dashboardData.savedSearches;
	})());

	// Trigger the canonical dashboardStore fan-out once the auth state is
	// ready. The store handles TTL + in-flight coalescing internally so
	// remounts within 30s are no-ops.
	$effect(() => {
		if (authStore.isReady && authStore.isAuthenticated) {
			dashboardStore.load().catch((err) => {
				logger.error('Failed to load dashboard data:', err);
			});
		}
	});

	async function runSavedSearch(searchId: number) {
		runningSearchId = searchId;
		try {
			await runSavedSearchHelper(searchId, savedSearchList);
		} finally {
			runningSearchId = null;
		}
	}

	function startEditSearch(search: SavedSearchDto) {
		editingSearch = search;
		showEditSearchModal = true;
	}

	function handleEditSearchSuccess(updatedSearch: SavedSearchDto) {
		dashboardStore.upsertSavedSearch(updatedSearch);
		showEditSearchModal = false;
		editingSearch = null;
		// Note: SaveSearchModal.handleSave() already sends a success notification,
		// so we do not send a duplicate one here.
	}

	function startDeleteSearch(search: SavedSearchDto) {
		deletingSearchId = search.id;
		deletingSearchName = search.name;
		showDeleteConfirm = true;
	}

	async function confirmDeleteSearch() {
		if (!deletingSearchId) return;
		try {
			await deleteSavedSearchHelper(deletingSearchId, deletingSearchName, savedSearchList);
		} finally {
			showDeleteConfirm = false;
			deletingSearchId = null;
			deletingSearchName = '';
		}
	}

	function toggleSearchExpanded(searchId: number) {
		expandedSearchId = expandedSearchId === searchId ? null : searchId;
	}

	async function duplicateSearch(search: SavedSearchDto) {
		const created = await duplicateSavedSearchHelper(search, savedSearchList);
		if (created) {
			editingSearch = created;
			showEditSearchModal = true;
		}
	}

	function startShareSearch(search: SavedSearchDto) {
		shareSearchUrl = buildShareUrl(search);
		shareSearchName = search.name;
		showShareModal = true;
	}

	async function copyShareUrl() {
		await copyShareUrlHelper(shareSearchUrl);
	}

	async function deletePriceAlert(alertId: number) {
		try {
			const result = await apiService.deleteAlertSubscription(alertId);
			if (result.success) {
				dashboardStore.removeAlertSubscription(alertId);
			}
		} catch (error) {
			logger.error('Failed to delete alert subscription:', error);
		}
	}

	function openCreateAlertModal() {
		// Alerts are not created from a manual form — they're auto-created
		// when a user favorites a boat, watches a model, or saves a search.
		// Send the user to the listings browser where those gestures originate.
		goto('/app/boat-listings');
	}

	async function togglePriceAlertActive(alertId: number, isActive: boolean) {
		const alert = dashboardData.priceAlerts.find(a => a.id === alertId);
		if (!alert) return;

		// Optimistically update local state. The new alert system uses
		// pause/resume rather than a flat isActive flag — pausing sets
		// PausedUntil far in the future and the matcher skips it. The widget
		// badge derives Active/Paused from `pausedUntil`, so patch that too or
		// the badge won't reflect the change until the next refetch.
		const newIsActive = !isActive;
		const newPausedUntil = newIsActive
			? null
			: new Date(Date.now() + 100 * 365 * 24 * 60 * 60 * 1000).toISOString();
		const previousPausedUntil = alert.pausedUntil ?? null;
		dashboardStore.patchAlertSubscription(alertId, { isActive: newIsActive, pausedUntil: newPausedUntil });

		try {
			const result = newIsActive
				? await apiService.resumeAlertSubscription(alertId)
				: await apiService.pauseAlertSubscription(alertId);
			if (!result.success) {
				// Revert on failure
				dashboardStore.patchAlertSubscription(alertId, { isActive, pausedUntil: previousPausedUntil });
				notifications.add({
					type: 'error',
					title: 'Update Failed',
					message: result.error || 'Failed to update alert'
				});
			}
		} catch (error) {
			// Revert on error
			dashboardStore.patchAlertSubscription(alertId, { isActive, pausedUntil: previousPausedUntil });
			logger.error('Failed to toggle alert subscription:', error);
			notifications.add({
				type: 'error',
				title: 'Update Failed',
				message: 'An error occurred while updating the alert'
			});
		}
	}

	function handleViewBoatListing(boat: BoatListing | FavoriteBoatDto) {
		goto(`/app/boat-listings/${getBoatId(boat)}`);
	}

	// State for tracking comparison only (favorites handled by global boatStore)
	let comparisonBoatIds = $state<Set<number>>(new Set());

	// Helper to get the actual boat listing ID from either FavoriteBoatDto or BoatListing
	function getBoatId(boat: BoatListing | FavoriteBoatDto): number {
		return boat.boatId ?? boat.id;
	}

	// Favorites are populated by boatStore.loadFavoritePayloads() inside loadDashboardData
	// and mirrored into boatStore (IDs only) by the same call. No second fetch
	// here — the previous duplicate $effect was the source of the 3x/2x
	// duplicate /api/favorites and /api/favorites/models requests on first paint.

	// Check if a boat is favorited using the global store
	function isFavorited(boat: BoatListing | FavoriteBoatDto): boolean {
		const boatId = getBoatId(boat);
		return boatStore.favoriteBoats.includes(boatId.toString());
	}

	async function handleFavoriteBoat(boat: BoatListing | FavoriteBoatDto) {
		const boatId = getBoatId(boat);
		await boatStore.toggleFavorite(boatId);
	}

	// Boat model favorite handlers — used by the dashboard favorites tab and
	// the Recent Favorites overview widget when a user interacts with a model.
	function handleViewBoatModel(model: FavoriteBoatModelDto) {
		goto(`/app/boats/${model.boatId}`);
	}

	async function handleRemoveBoatModel(model: FavoriteBoatModelDto) {
		await boatStore.toggleBoatModelFavorite(model.boatId);
		// The model favorites list lives in favoritesStore (mirrored from
		// boatFavoritesBulkStore). toggleBoatModelFavorite already invalidates
		// that store's TTL on its next-tick refetch; force an immediate
		// refresh so the UI reflects the removal without waiting for the
		// 30s window to expire.
		favoritesStore.invalidate();
		await favoritesStore.load({ force: true });
	}

	function handleCompareBoat(boat: BoatListing | FavoriteBoatDto) {
		const boatId = getBoatId(boat);
		if (comparisonBoatIds.has(boatId)) {
			comparisonBoatIds.delete(boatId);
		} else {
			comparisonBoatIds.add(boatId);
		}
		comparisonBoatIds = new Set(comparisonBoatIds);
	}

	function goToComparison() {
		const ids = Array.from(comparisonBoatIds).join(',');
		// The comparison page hydrates from ?ids= — ?boats= was silently ignored.
		goto(`/app/comparison?ids=${ids}`);
	}

	function handleDiscoverBoat(boat: BoatListing | FavoriteBoatDto) {
		const params = new URLSearchParams();
		if (boat.make) params.append('make', boat.make);
		if (boat.model) params.append('model', boat.model);
		goto(`/app/boat-listings?${params.toString()}`);
	}

	// CLS / LCP optimization: defer below-the-fold tab content (everything
	// past the stats cards + quick actions strip) until the wrapper element
	// scrolls within ~400px of the viewport. The reserved min-height
	// prevents the page from collapsing while the deferred subtree mounts,
	// which is the root cause of the previous CLS regression on this route.
	let belowFoldEl = $state<HTMLDivElement | null>(null);
	let belowFoldVisible = $state(false);

	$effect(() => {
		if (!belowFoldEl || belowFoldVisible) return;
		if (typeof IntersectionObserver === 'undefined') {
			// SSR / very old browsers — render immediately, no shift risk.
			belowFoldVisible = true;
			return;
		}
		const observer = new IntersectionObserver(
			(entries) => {
				for (const entry of entries) {
					if (entry.isIntersecting) {
						belowFoldVisible = true;
						observer.disconnect();
						break;
					}
				}
			},
			{ rootMargin: '400px 0px' }
		);
		observer.observe(belowFoldEl);

		// Backstop: on tall layouts (especially narrow mobile viewports where
		// the stats cards stack into a 1-column strip well over 1200px tall)
		// the wrapper never enters the IntersectionObserver's extended root
		// without an explicit user scroll. Without this fallback, the below-
		// fold widgets stay permanently un-mounted for users who don't
		// scroll. After the initial paint settles, force-mount the deferred
		// subtree so widgets are always reachable.
		const fallback = window.setTimeout(() => {
			if (!belowFoldVisible) {
				belowFoldVisible = true;
				observer.disconnect();
			}
		}, 1500);

		return () => {
			observer.disconnect();
			window.clearTimeout(fallback);
		};
	});
</script>

<svelte:head>
	<title>Dashboard — SailNexus</title>
	<!-- LCP optimization: preconnect to the API origin so the dashboard
		bootstrap fetch (the data dependency of every above-the-fold widget,
		including the eventual LCP boat image inside the Overview tab) starts
		its TLS handshake before the JS bundle even parses. Same-origin in
		prod, but browsers still benefit from the early DNS/TCP hint. -->
	<link rel="preconnect" href="/" crossorigin="anonymous" />
</svelte:head>

<div class="container-wide py-8 flex-1" data-testid="dashboard-page" use:pageEntrance>
	<DashboardHeader
		{greeting}
		firstName={user?.firstName || 'Captain'}
		recommendationsCount={dashboardData.recommendations.length}
		showOnboarding={!loading && isFirstTimeUser && !onboardingDismissed}
		onDismissOnboarding={dismissOnboarding}
		partialLoadError={loading ? null : partialLoadError}
		onDismissPartialError={() => dashboardStore.clearPartialLoadError()}
	/>

	{#if loading}
		<div class="flex justify-center py-12" style="min-height: 600px;">
			<LoadingSpinner size="lg" message="Loading your dashboard..." />
		</div>
	{:else}
		<!-- Dashboard loaded content - data-testid indicates loading is complete -->
		<div data-testid="dashboard-loaded">
		<!-- Stats Cards -->
		<DashboardStatsCards
			favoriteListingsCount={favoritesTotalCount || dashboardData.favoriteBoats.length || user?.stats?.favoriteBoats || 0}
			favoriteModelsCount={favoriteModelsTotalCount || dashboardData.favoriteBoatModels.length || 0}
			savedSearchesCount={dashboardData.savedSearches.length}
			priceAlertsCount={dashboardData.priceAlerts.length}
			totalSearches={user?.stats?.totalSearches || 0}
		/>

		<!-- Tab Navigation -->
		<DashboardQuickActions
			{activeTab}
			onTabChange={(tab) => activeTab = tab}
		/>

		<!-- Tab Content — deferred until near the viewport to keep the
			LCP candidate (above-the-fold stats + quick actions) painting
			as fast as possible. The wrapper reserves vertical space via
			`contain-intrinsic-size` so deferred mount does not shift
			anything that already painted (CLS = 0 contribution). -->
		<div
			bind:this={belowFoldEl}
			class="dashboard-belowfold"
			style="contain-intrinsic-size: 1px 1200px;"
		>
		{#if belowFoldVisible}
			<DashboardTabPanels
				{activeTab}
				favoriteBoats={dashboardData.favoriteBoats}
				favoriteBoatModels={dashboardData.favoriteBoatModels}
				priceAlerts={dashboardData.priceAlerts}
				recommendations={dashboardData.recommendations}
				{recentViews}
				{recentViewsLoading}
				{filteredSavedSearches}
				{searchFilterMode}
				{expandedSearchId}
				{runningSearchId}
				{comparisonBoatIds}
				{formatPrice}
				{formatDate}
				{getBoatId}
				{isFavorited}
				{formatSearchCriteria}
				onSearchFilterModeChange={(mode) => searchFilterMode = mode}
				onRunSavedSearch={runSavedSearch}
				onStartEditSearch={startEditSearch}
				onStartShareSearch={startShareSearch}
				onStartDeleteSearch={startDeleteSearch}
				onDuplicateSearch={duplicateSearch}
				onToggleSearchExpanded={toggleSearchExpanded}
				onDeletePriceAlert={deletePriceAlert}
				onCreateAlert={openCreateAlertModal}
				onToggleAlertActive={togglePriceAlertActive}
				onViewBoatListing={handleViewBoatListing}
				onFavoriteBoat={handleFavoriteBoat}
				onCompareBoat={handleCompareBoat}
				onDiscoverBoat={handleDiscoverBoat}
				onViewBoatModel={handleViewBoatModel}
				onRemoveBoatModel={handleRemoveBoatModel}
			/>
		{/if}
		</div>
		</div>
	{/if}
</div>

<style>
	/* CLS guard: reserve the typical tab-content height before the
		IntersectionObserver flips `belowFoldVisible`. `content-visibility:
		auto` lets the browser skip layout/paint of this subtree until it's
		near the viewport, paired with `contain-intrinsic-size` (set inline
		so it can be tuned per-route without a stylesheet rebuild). */
	.dashboard-belowfold {
		content-visibility: auto;
		min-height: 600px;
	}
</style>

<!-- Floating Comparison Bar -->
{#if comparisonBoatIds.size > 0}
	<div class="fixed bottom-4 left-1/2 -translate-x-1/2 z-50 bg-card dark:bg-neutral-900 rounded-xl shadow-2xl border border-border dark:border-neutral-700 p-4 flex items-center gap-4" data-testid="comparison-bar" transition:fly={{ y: 100, duration: 300 }}>
		<div class="flex items-center gap-2 text-neutral-700 dark:text-neutral-300">
			<GitCompare class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
			<span class="font-medium">{comparisonBoatIds.size} boat{comparisonBoatIds.size > 1 ? 's' : ''} selected</span>
		</div>
		<Button onclick={goToComparison} class="bg-ocean-600 hover:bg-ocean-700 text-white">
			Compare Now
		</Button>
		<button type="button"
			onclick={() => comparisonBoatIds = new Set()}
			class="p-2 rounded-full hover:bg-neutral-100 dark:hover:bg-neutral-800 text-neutral-500 dark:text-neutral-400 transition-colors"
			title="Clear selection"
		>
			<X class="w-4 h-4" />
		</button>
	</div>
{/if}

<DashboardModals
	bind:showDeleteConfirm
	{deletingSearchName}
	onDeleteConfirm={confirmDeleteSearch}
	onDeleteCancel={() => { showDeleteConfirm = false; deletingSearchId = null; deletingSearchName = ''; }}
	bind:showShareModal
	{shareSearchUrl}
	{shareSearchName}
	onShareCopy={copyShareUrl}
	onShareClose={() => { showShareModal = false; shareSearchUrl = ''; shareSearchName = ''; }}
/>

<!-- Edit Search Modal - modal hydrates its own local snapshot from existingSearch -->
{#if editingSearch}
	<SaveSearchModal
		bind:open={showEditSearchModal}
		mode={editingSearch.searchType === 'models' ? 'models' : 'listings'}
		editMode={true}
		existingSearch={editingSearch}
		onclose={() => { showEditSearchModal = false; editingSearch = null; }}
		onsave={handleEditSearchSuccess}
	/>
{/if}

