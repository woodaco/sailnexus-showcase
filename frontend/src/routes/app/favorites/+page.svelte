<script lang="ts">
	import { pageEntrance } from '$lib/actions/pageEntrance';
	import { logger } from '$lib/utils/logger';
	import { formatDate } from '$lib/utils/dateUtils';
	import { formatPrice } from '$lib/utils/boat';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { apiService, ApiError, type WatchScrapeStatus } from '$lib/services/apiService';
	import { goto } from '$app/navigation';
	import { onMount } from 'svelte';
	import type { FavoriteBoatDto, FavoriteBoatModelDto, BoatListing } from '$lib/types/boat';

	import { InterestStatusNames, type InterestStatusValue } from '$lib/types/journey';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { recordListPath } from '$lib/utils/lastListPath';

	// Decomposed components
	import FavoritesHeader from '$lib/components/favorites/FavoritesHeader.svelte';
	import FavoritesListingsTab from '$lib/components/favorites/FavoritesListingsTab.svelte';
	import FavoritesModelsTab from '$lib/components/favorites/FavoritesModelsTab.svelte';

	// Page sections
	import StatusFilterPills from './sections/StatusFilterPills.svelte';
	import BulkFailureBanner from './sections/BulkFailureBanner.svelte';
	import BulkStatusActionBar from './sections/BulkStatusActionBar.svelte';
	import DeleteFavoriteDialog from './sections/DeleteFavoriteDialog.svelte';
	import DeleteModelDialog from './sections/DeleteModelDialog.svelte';
	import BatchDeleteDialog from './sections/BatchDeleteDialog.svelte';

	// State
	let viewMode = $state<'grid' | 'list'>('grid');
	let activeTab = $state<'listings' | 'models'>('listings');
	let favoriteBoats = $state<FavoriteBoatDto[]>([]);
	let favoriteBoatModels = $state<FavoriteBoatModelDto[]>([]);
	let loading = $state(true);
	let loadingModels = $state(true);
	let error = $state<string | null>(null);
	let page = $state(1);
	let totalPages = $state(1);
	let totalCount = $state(0);
	let totalModelsCount = $state(0);
	let searchQuery = $state('');
	let mounted = $state(false);

	let scrapeStatuses = $state(new Map<number, WatchScrapeStatus>());
	let rescrapingIds = $state(new Set<number>());

	// Auto-watch toggle state — server-backed via NotificationPreferences.
	// Hydrated on mount from GET /api/notifications/preferences. Flipping this
	// toggle calls PUT /api/notifications/preferences which updates the user's
	// stored preference AND backfills watch alerts for every existing favorite
	// when flipped from off to on (see BoatListingsManager.BackfillAutoWatchAlertsAsync).
	let autoWatchEnabled = $state<boolean>(false);
	let autoWatchHydrating = $state(true);

	// Sorting state - initialized from localStorage for persistence across page reloads
	let sortBy = $state<'dateAdded' | 'price' | 'name' | 'location'>(
		(typeof window !== 'undefined' && localStorage.getItem('favorites_sortBy') as 'dateAdded' | 'price' | 'name' | 'location') || 'dateAdded'
	);
	let sortDirection = $state<'asc' | 'desc'>(
		(typeof window !== 'undefined' && localStorage.getItem('favorites_sortDirection') as 'asc' | 'desc') || 'desc'
	);

	// Filtering state
	let filterType = $state<'all' | 'priceDropped' | 'recent'>('all');
	// Interest status filter — iteration 2 addition. Filters displayed
	// favorites by their InterestStatus value (0=Watching, 1=Pursuing, 2=Passed,
	// 3=Dream). Null = show all.
	let statusFilter = $state<number | null>(null);

	// Delete confirmation state
	let deleteDialogOpen = $state(false);
	let boatToDelete = $state<FavoriteBoatDto | null>(null);
	let isDeleting = $state(false);

	// Selection state for batch operations
	let selectedIds = $state<Set<number>>(new Set());
	let selectAll = $state(false);

	// Batch delete confirmation state
	let batchDeleteDialogOpen = $state(false);
	let isBatchDeleting = $state(false);

	// Bulk status update state — applies the same InterestStatus to every
	// selected favorite in one action. Used by the selection action bar.
	let isBulkStatusUpdating = $state(false);

	// Running totals across the initial bulk run + any number of manual
	// retries. Reset whenever a brand new bulk run starts (different ids
	// or a fresh selection). The total reflects the original attempted
	// set so "K of N succeeded" stays meaningful as K climbs across
	// retries.
	let bulkRunTotal = $state(0);
	let bulkRunSucceeded = $state(0);

	async function applyBulkStatusResult(
		status: InterestStatusValue,
		succeededIds: number[]
	) {
		const succeededSet = new Set(succeededIds);
		for (const b of favoriteBoats) {
			if (succeededSet.has(b.boatId)) {
				b.status = status;
				b.statusChangedAt = new Date().toISOString();
			}
		}
	}

	async function bulkUpdateStatus(status: InterestStatusValue) {
		if (selectedIds.size === 0 || isBulkStatusUpdating) return;
		isBulkStatusUpdating = true;
		try {
			const targets = favoriteBoats.filter((b) => selectedIds.has(b.id));
			const ids = targets.map((b) => b.boatId);

			// New run resets the running totals.
			bulkRunTotal = ids.length;
			bulkRunSucceeded = 0;

			const result = await boatStore.bulkUpdateStatus(ids, status);
			await applyBulkStatusResult(status, result.succeededIds);
			bulkRunSucceeded += result.succeeded;

			showBulkStatusToast(status, result.failed.length);
		} finally {
			isBulkStatusUpdating = false;
		}
	}

	async function retryFailedBulkStatus() {
		if (boatStore.bulkRunning) return;
		const status = boatStore.bulkStatus;
		if (status === null) return;
		isBulkStatusUpdating = true;
		try {
			const result = await boatStore.retryFailedBulk();
			await applyBulkStatusResult(status, result.succeededIds);
			// Accumulate so the running total reflects every successful
			// item across the original run + every retry round.
			bulkRunSucceeded += result.succeeded;
			showBulkStatusToast(status, result.failed.length);
		} finally {
			isBulkStatusUpdating = false;
		}
	}

	function showBulkStatusToast(status: InterestStatusValue, remainingFailed: number) {
		const statusLabel = InterestStatusNames[status] ?? String(status);
		if (remainingFailed === 0) {
			toastStore.success(
				`${bulkRunSucceeded} of ${bulkRunTotal} succeeded`,
				`All favorites set to ${statusLabel}.`
			);
		} else {
			toastStore.error(
				`${bulkRunSucceeded} of ${bulkRunTotal} succeeded`,
				`${remainingFailed} item${remainingFailed === 1 ? '' : 's'} still failed (status: ${statusLabel}).`,
				{
					duration: 0,
					action: {
						label: 'Retry failed',
						handler: () => {
							void retryFailedBulkStatus();
						}
					}
				}
			);
		}
	}

	function dismissBulkFailures() {
		boatStore.clearBulkFailed();
		bulkRunTotal = 0;
		bulkRunSucceeded = 0;
	}

	// Alert state for favorite price drop alerts.
	// `favoriteAlerts` is derived from `favoriteBoats` — the `/api/favorites`
	// payload already carries `hasAlert` + `alertId` per row, so there's no
	// need for a second `/api/favorites/with-alerts` round-trip. The map is
	// kept as the local source of truth so optimistic updates from
	// create/delete alert calls can mutate it without requiring a refetch.
	let alertLoadingIds = $state<Set<number>>(new Set());
	let favoriteAlerts = $state<Map<number, number>>(new Map());

	// Rebuild the alert map whenever the favorites list changes (e.g. after
	// loadFavorites). Optimistic mutations done by toggleFavoriteAlert are
	// preserved because we only seed entries from boats that came back with
	// alert data and we never clobber an entry that's already correct.
	$effect(() => {
		const next = new Map<number, number>();
		for (const b of favoriteBoats) {
			if (b.hasAlert && typeof b.alertId === 'number') {
				next.set(b.id, b.alertId);
			}
		}
		favoriteAlerts = next;
	});

	// BOAT MODELS STATE
	let modelsViewMode = $state<'grid' | 'list'>('grid');
	let modelsSearchQuery = $state('');
	let modelsSortBy = $state<'dateAdded' | 'name' | 'length' | 'listingCount' | 'avgPrice' | 'comfortRatio'>('dateAdded');
	let modelsSortDirection = $state<'asc' | 'desc'>('desc');
	let modelsFilterType = $state<'all' | 'hasListings' | 'recent' | 'byCategory' | 'byRigType'>('all');
	let modelsFilterCategory = $state<string>('');
	let modelsFilterRigType = $state<string>('');
	let modelsSelectedIds = $state<Set<number>>(new Set());
	let modelsSelectAll = $state(false);
	let modelsDeleteDialogOpen = $state(false);
	let modelToDelete = $state<FavoriteBoatModelDto | null>(null);
	let isModelDeleting = $state(false);

	// Stats computed
	let stats = $derived.by(() => {
		const total = favoriteBoats.length;
		const withPriceChanges = favoriteBoats.filter(b => b.hasRecentPriceChange).length;
		const avgPrice = total > 0
			? favoriteBoats.reduce((sum, b) => sum + (b.price || 0), 0) / total
			: 0;
		const recentlyAdded = favoriteBoats.filter(b => {
			const added = new Date(b.dateAdded || b.createdAt);
			const weekAgo = new Date();
			weekAgo.setDate(weekAgo.getDate() - 7);
			return added > weekAgo;
		}).length;
		return { total, withPriceChanges, avgPrice, recentlyAdded };
	});

	// Filtered and sorted boats
	let displayedBoats = $derived.by(() => {
		let result = [...favoriteBoats];

		if (searchQuery.trim()) {
			const query = searchQuery.toLowerCase();
			result = result.filter(boat =>
				boat.title?.toLowerCase().includes(query) ||
				boat.make?.toLowerCase().includes(query) ||
				boat.model?.toLowerCase().includes(query) ||
				boat.location?.toLowerCase().includes(query) ||
				boat.notes?.toLowerCase().includes(query)
			);
		}

		if (filterType === 'priceDropped') {
			result = result.filter(b => b.hasRecentPriceChange);
		} else if (filterType === 'recent') {
			const weekAgo = new Date();
			weekAgo.setDate(weekAgo.getDate() - 7);
			result = result.filter(b => new Date(b.dateAdded || b.createdAt) > weekAgo);
		}

		// Interest status filter. Normalize each boat's wire-format status
		// (could be string or number) before comparing.
		if (statusFilter != null) {
			result = result.filter((b) => {
				const s = b.status;
				const num = typeof s === 'number'
					? s
					: typeof s === 'string'
						? { Watching: 0, Pursuing: 1, Passed: 2, Dream: 3 }[s] ?? 0
						: 0;
				return num === statusFilter;
			});
		}

		result.sort((a, b) => {
			let comparison = 0;
			switch (sortBy) {
				case 'dateAdded':
					comparison = new Date(a.dateAdded || a.createdAt).getTime() -
						new Date(b.dateAdded || b.createdAt).getTime();
					break;
				case 'price':
					comparison = (a.price || 0) - (b.price || 0);
					break;
				case 'name':
					comparison = (a.title || '').localeCompare(b.title || '');
					break;
				case 'location':
					comparison = (a.location || '').localeCompare(b.location || '');
					break;
			}
			return sortDirection === 'asc' ? comparison : -comparison;
		});

		return result;
	});

	// BOAT MODELS DERIVED COMPUTATIONS
	let modelsStats = $derived.by(() => {
		const total = favoriteBoatModels.length;
		const withListings = favoriteBoatModels.filter(m => (m.listingCount || 0) > 0).length;
		const avgListingCount = total > 0
			? favoriteBoatModels.reduce((sum, m) => sum + (m.listingCount || 0), 0) / total
			: 0;
		const recentlyAdded = favoriteBoatModels.filter(m => {
			const added = new Date(m.dateAdded);
			const weekAgo = new Date();
			weekAgo.setDate(weekAgo.getDate() - 7);
			return added > weekAgo;
		}).length;
		return { total, withListings, avgListingCount, recentlyAdded };
	});

	let uniqueCategories = $derived.by(() => {
		const cats = favoriteBoatModels.map(m => m.category).filter((c): c is string => !!c);
		return [...new Set(cats)].sort();
	});

	let uniqueRigTypes = $derived.by(() => {
		const rigs = favoriteBoatModels.map(m => m.rigType).filter((r): r is string => !!r);
		return [...new Set(rigs)].sort();
	});

	let displayedModels = $derived.by(() => {
		let result = [...favoriteBoatModels];

		if (modelsSearchQuery.trim()) {
			const query = modelsSearchQuery.toLowerCase();
			result = result.filter(m =>
				m.make?.toLowerCase().includes(query) ||
				m.model?.toLowerCase().includes(query) ||
				m.designer?.toLowerCase().includes(query) ||
				m.notes?.toLowerCase().includes(query) ||
				m.category?.toLowerCase().includes(query)
			);
		}

		if (modelsFilterType === 'hasListings') {
			result = result.filter(m => (m.listingCount || 0) > 0);
		} else if (modelsFilterType === 'recent') {
			const weekAgo = new Date();
			weekAgo.setDate(weekAgo.getDate() - 7);
			result = result.filter(m => new Date(m.dateAdded) > weekAgo);
		} else if (modelsFilterType === 'byCategory' && modelsFilterCategory) {
			result = result.filter(m => m.category === modelsFilterCategory);
		} else if (modelsFilterType === 'byRigType' && modelsFilterRigType) {
			result = result.filter(m => m.rigType === modelsFilterRigType);
		}

		result.sort((a, b) => {
			let cmp = 0;
			switch (modelsSortBy) {
				case 'dateAdded':
					cmp = new Date(a.dateAdded).getTime() - new Date(b.dateAdded).getTime();
					break;
				case 'name':
					cmp = `${a.make || ''} ${a.model || ''}`.localeCompare(`${b.make || ''} ${b.model || ''}`);
					break;
				case 'length':
					cmp = (a.lengthOverall || 0) - (b.lengthOverall || 0);
					break;
				case 'listingCount':
					cmp = (a.listingCount || 0) - (b.listingCount || 0);
					break;
				case 'avgPrice':
					cmp = (a.averageListingPrice || 0) - (b.averageListingPrice || 0);
					break;
				case 'comfortRatio':
					cmp = (a.comfortRatio || 0) - (b.comfortRatio || 0);
					break;
			}
			return modelsSortDirection === 'asc' ? cmp : -cmp;
		});

		return result;
	});

	// Track whether initial data load has been triggered
	let hasTriggeredLoad = $state(false);

	// TTL window for short-circuiting redundant page-level fetches when
	// `loadFavorites` / `loadFavoriteBoatModels` are re-entered within the
	// window (e.g. via the page's refresh button or the $effect re-firing
	// on a transient authStore reference change). T-0417.
	const PAGE_LOAD_TTL_MS = 30_000;
	let favoritesLastLoadedAt: number | null = null;
	let favoriteModelsLastLoadedAt: number | null = null;
	// In-flight promise references so concurrent callers share a single
	// round-trip instead of stacking N parallel GETs of the same resource.
	let favoritesInflight: Promise<void> | null = null;
	let favoriteModelsInflight: Promise<void> | null = null;

	function triggerInitialLoad() {
		if (hasTriggeredLoad) return;
		hasTriggeredLoad = true;
		loadFavorites().then(() => loadScrapeStatuses());
		loadFavoriteBoatModels();
	}

	onMount(() => {
		mounted = true;
		recordListPath(window.location.pathname + window.location.search);
		// If auth is already ready (e.g. after client-side navigation), load immediately.
		if (authStore.isAuthenticated) {
			triggerInitialLoad();
			hydrateAutoWatchPreference();
		}
	});

	// Reactive auth watcher: handles the case where the page mounts before
	// authStore.initialize() completes (Svelte onMount fires bottom-up,
	// so the page's onMount runs before the root layout's onMount which
	// calls authStore.initialize()). Once isReady becomes true, load data.
	$effect(() => {
		if (mounted && authStore.isReady && authStore.isAuthenticated) {
			triggerInitialLoad();
			if (autoWatchHydrating) {
				hydrateAutoWatchPreference();
			}
		}
	});

	async function loadFavorites(options?: { force?: boolean }) {
		const force = options?.force === true;
		const now = Date.now();
		if (
			!force &&
			favoritesLastLoadedAt !== null &&
			now - favoritesLastLoadedAt < PAGE_LOAD_TTL_MS
		) {
			return;
		}
		if (favoritesInflight) {
			return favoritesInflight;
		}
		loading = true;
		error = null;

		const inflight = (async () => {
			try {
				const favoritesData = await apiService.getPaged<FavoriteBoatDto>(
					'/api/favorites',
					{ page, pageSize: 100 }
				);
				favoriteBoats = favoritesData.items ?? [];
				totalPages = favoritesData.totalPages ?? 1;
				totalCount = favoritesData.totalCount ?? 0;

				boatStore.setFavoriteBoats(
					favoriteBoats.map((boat: FavoriteBoatDto) => boat.boatId.toString())
				);
				favoritesLastLoadedAt = Date.now();
			} catch (err) {
				logger.error('Failed to load favorites:', err);
				error = err instanceof ApiError || err instanceof Error
					? err.message
					: 'Failed to load favorites';
				notifications.add({
					type: 'error',
					title: 'Load Failed',
					message: 'Unable to load your favorite boats',
					duration: 5000
				});
			} finally {
				loading = false;
			}
		})();
		favoritesInflight = inflight;
		try {
			await inflight;
		} finally {
			if (favoritesInflight === inflight) {
				favoritesInflight = null;
			}
		}
	}

	async function loadScrapeStatuses() {
		if (favoriteBoats.length === 0) return;
		const boatIds = favoriteBoats.map((b) => b.boatId);
		const newStatuses = new Map<number, WatchScrapeStatus>();
		// Load in parallel, ignore failures
		await Promise.allSettled(
			boatIds.map(async (id) => {
				try {
					const resp = await apiService.getWatchScrapeStatus(id);
					if (resp.success && resp.data) {
						newStatuses.set(id, resp.data);
					}
				} catch {
					// Non-critical
				}
			})
		);
		scrapeStatuses = newStatuses;
	}

	async function handleForceRescrape(boatId: number) {
		rescrapingIds = new Set([...rescrapingIds, boatId]);
		try {
			const resp = await apiService.forceRescrape(boatId);
			if (resp.success) {
				notifications.add({
					type: 'success',
					title: 'Refresh Queued',
					message: 'Price data will be refreshed shortly.',
					duration: 3000
				});
			} else {
				notifications.add({
					type: 'warning',
					title: 'Rate Limited',
					message: resp.error || 'Please wait before refreshing again.',
					duration: 4000
				});
			}
		} catch {
			notifications.add({
				type: 'error',
				title: 'Error',
				message: 'Could not queue refresh. Try again later.',
				duration: 4000
			});
		} finally {
			const updated = new Set(rescrapingIds);
			updated.delete(boatId);
			rescrapingIds = updated;
		}
	}

	async function loadFavoriteBoatModels(options?: { force?: boolean }) {
		const force = options?.force === true;
		const now = Date.now();
		if (
			!force &&
			favoriteModelsLastLoadedAt !== null &&
			now - favoriteModelsLastLoadedAt < PAGE_LOAD_TTL_MS
		) {
			return;
		}
		if (favoriteModelsInflight) {
			return favoriteModelsInflight;
		}
		loadingModels = true;

		const inflight = (async () => {
			try {
				const favoritesData = await apiService.getPaged<FavoriteBoatModelDto>(
					'/api/favorites/models',
					{ page: 1, pageSize: 100 }
				);
				favoriteBoatModels = favoritesData.items ?? [];
				totalModelsCount = favoritesData.totalCount ?? favoriteBoatModels.length;

				boatStore.setFavoriteBoatModels(
					favoriteBoatModels.map((boat: FavoriteBoatModelDto) => boat.boatId.toString())
				);
				favoriteModelsLastLoadedAt = Date.now();
			} catch (err) {
				logger.error('Failed to load favorite boat models:', err);
			} finally {
				loadingModels = false;
			}
		})();
		favoriteModelsInflight = inflight;
		try {
			await inflight;
		} finally {
			if (favoriteModelsInflight === inflight) {
				favoriteModelsInflight = null;
			}
		}
	}

	function openDeleteDialog(boat: FavoriteBoatDto) {
		boatToDelete = boat;
		deleteDialogOpen = true;
	}

	async function confirmDelete() {
		if (!boatToDelete) return;

		isDeleting = true;
		try {
			await boatStore.toggleFavorite(boatToDelete.boatId);
			favoriteBoats = favoriteBoats.filter(b => b.id !== boatToDelete!.id);
			totalCount--;
			// boatStore.toggleFavorite already sends success notification
		} catch (err) {
			logger.error('Failed to remove favorite:', err);
			notifications.add({
				type: 'error',
				title: 'Error',
				message: 'Failed to remove from favorites',
				duration: 5000
			});
		} finally {
			isDeleting = false;
			deleteDialogOpen = false;
			boatToDelete = null;
		}
	}

	function openBatchDeleteDialog() {
		if (selectedIds.size === 0) return;
		batchDeleteDialogOpen = true;
	}

	async function confirmBatchDelete() {
		if (selectedIds.size === 0) return;

		isBatchDeleting = true;
		const boatsToRemove = favoriteBoats.filter(b => selectedIds.has(b.id));
		const count = boatsToRemove.length;

		for (const boat of boatsToRemove) {
			try {
				await boatStore.toggleFavorite(boat.boatId);
			} catch (err) {
				logger.error(`Failed to remove favorite for boat ${boat.boatId}:`, err);
			}
		}

		favoriteBoats = favoriteBoats.filter(b => !selectedIds.has(b.id));
		totalCount -= count;
		selectedIds = new Set();
		selectAll = false;
		isBatchDeleting = false;
		batchDeleteDialogOpen = false;

		notifications.add({
			type: 'success',
			title: 'Removed from Favorites',
			message: `${count} boats have been removed from your favorites`,
			duration: 3000
		});
	}

	async function removeBatch() {
		openBatchDeleteDialog();
	}

	/**
	 * Hydrate auto-watch state from the server on mount. This replaces the
	 * old localStorage read — the preference now lives in
	 * NotificationPreferences so it's shared across devices and can actually
	 * trigger server-side side effects (watch alert creation).
	 */
	async function hydrateAutoWatchPreference() {
		try {
			const response = await apiService.getNotificationPreferences();
			if (response.success && response.data) {
				const prefs = response.data as { autoWatchFavorites?: boolean };
				autoWatchEnabled = Boolean(prefs.autoWatchFavorites);
			}
		} catch {
			// Fall through with default (false) — the user will see the
			// toggle in "off" state and can flip it on manually.
		} finally {
			autoWatchHydrating = false;
		}
	}

	/**
	 * Flip auto-watch on/off via PATCH preferences. On enable, the backend
	 * automatically backfills watch alerts for all existing favorites (see
	 * BoatListingsManager.BackfillAutoWatchAlertsAsync), so flipping ON
	 * retroactively watches the user's whole library.
	 */
	// "Boats similar to my favorites" alert (Pro+). Backend computes semantic similarity above
	// the chosen threshold; basic users get a 402 the UI turns into an upgrade nudge.
	let similarThreshold = $state(0.7);
	let creatingSimilarAlert = $state(false);

	async function createSimilarToFavoritesAlert() {
		if (creatingSimilarAlert) return;
		creatingSimilarAlert = true;
		try {
			const response = await apiService.createSimilarToFavoritesAlert(similarThreshold);
			if (!response.success) throw new Error(response.error || 'Failed to create alert');
			notifications.add({
				type: 'success',
				title: 'Similar-boats alert created',
				message: `We'll alert you to new listings at least ${Math.round(similarThreshold * 100)}% similar to your favorites.`,
				duration: 5000
			});
		} catch (e) {
			const locked = e instanceof ApiError && e.statusCode === 402;
			notifications.add({
				type: locked ? 'warning' : 'error',
				title: locked ? 'Pro feature' : 'Could not create alert',
				message: locked
					? 'Alerts for boats similar to your favorites are a Pro feature. Upgrade to enable them.'
					: e instanceof Error ? e.message : 'Could not create the alert. Please try again.',
				duration: 6000
			});
		} finally {
			creatingSimilarAlert = false;
		}
	}

	async function toggleAutoWatch(enabled: boolean) {
		// Optimistic update so the switch responds immediately
		const previous = autoWatchEnabled;
		autoWatchEnabled = enabled;

		try {
			const response = await apiService.updateNotificationPreferences({
				autoWatchFavorites: enabled
			});
			if (!response.success) {
				throw new Error(response.error || 'Preference update failed');
			}

			notifications.add({
				type: 'success',
				title: enabled ? 'Auto-watch enabled' : 'Auto-watch disabled',
				message: enabled
					? 'New favorites will be automatically watched for price drops — and we just backfilled your existing favorites too.'
					: 'Favoriting a boat will no longer create a watch alert automatically.',
				duration: 4000
			});
		} catch {
			// Revert optimistic update on failure
			autoWatchEnabled = previous;
			notifications.add({
				type: 'error',
				title: 'Could not update preference',
				message: 'Your auto-watch setting could not be saved. Please try again.',
				duration: 5000
			});
		}
	}

	function toggleSort(field: typeof sortBy) {
		if (sortBy === field) {
			sortDirection = sortDirection === 'asc' ? 'desc' : 'asc';
		} else {
			sortBy = field;
			sortDirection = field === 'dateAdded' ? 'desc' : 'asc';
		}
		// Persist sort preferences to localStorage for cross-reload persistence
		try {
			localStorage.setItem('favorites_sortBy', sortBy);
			localStorage.setItem('favorites_sortDirection', sortDirection);
		} catch {
			// localStorage may be unavailable in some contexts
		}
	}

	function toggleSelection(id: number) {
		const newSet = new Set(selectedIds);
		if (newSet.has(id)) {
			newSet.delete(id);
		} else {
			newSet.add(id);
		}
		selectedIds = newSet;
		selectAll = newSet.size === displayedBoats.length;
	}

	function toggleSelectAll() {
		if (selectAll) {
			selectedIds = new Set();
			selectAll = false;
		} else {
			selectedIds = new Set(displayedBoats.map(b => b.id));
			selectAll = true;
		}
	}

	function handleViewBoatListing(boat: FavoriteBoatDto) {
		goto(`/app/boat-listings/${boat.boatId}`);
	}

	function addToComparison(boat: FavoriteBoatDto) {
		const boatListing: BoatListing = {
			id: boat.boatId,
			title: boat.title,
			make: boat.make,
			model: boat.model,
			year: boat.year,
			price: boat.price,
			lengthOverall: boat.lengthOverall,
			mainImageUrl: boat.mainImageUrl,
			source: boat.source,
			sourceUrl: boat.sourceUrl,
			blueWaterRating: boat.blueWaterRating,
			imageCount: 0,
			dealScore: 0,
			hasPriceReduction: boat.hasRecentPriceChange,
			imageUrls: [],
			createdAt: boat.createdAt,
			updatedAt: boat.createdAt,
			lastUpdatedDate: boat.createdAt
		};
		boatStore.addToComparison(boatListing);
		notifications.add({
			type: 'success',
			title: 'Added to Comparison',
			message: `${boat.title || 'Boat'} added to comparison list`,
			duration: 2000
		});
	}

	function getStaggerDelay(index: number): number {
		return Math.min(index * 15, 150);
	}

	// FAVORITE ALERT FUNCTIONS
	async function toggleFavoriteAlert(favoriteId: number, boatId: number) {
		const newLoadingIds = new Set(alertLoadingIds);
		newLoadingIds.add(favoriteId);
		alertLoadingIds = newLoadingIds;

		try {
			const hasAlert = favoriteAlerts.has(favoriteId);

			if (hasAlert) {
				await apiService.deleteFavoriteAlert(favoriteId);
				const newAlerts = new Map(favoriteAlerts);
				newAlerts.delete(favoriteId);
				favoriteAlerts = newAlerts;
				notifications.add({
					type: 'success',
					title: 'Alert Removed',
					message: 'Price drop alert has been removed',
					duration: 3000
				});
			} else {
				const response = await apiService.createFavoriteAlert(favoriteId);
				if (response.success && response.data) {
					const newAlerts = new Map(favoriteAlerts);
					newAlerts.set(favoriteId, response.data.alertId);
					favoriteAlerts = newAlerts;
					notifications.add({
						type: 'success',
						title: 'Alert Created',
						message: 'You will be notified when the price drops',
						duration: 3000
					});
				}
			}
		} catch (error) {
			notifications.add({
				type: 'error',
				title: 'Failed',
				message: 'Could not update alert',
				duration: 5000
			});
		} finally {
			const newLoadingIds = new Set(alertLoadingIds);
			newLoadingIds.delete(favoriteId);
			alertLoadingIds = newLoadingIds;
		}
	}

	// BOAT MODELS HELPER FUNCTIONS
	function openModelDeleteDialog(model: FavoriteBoatModelDto) {
		modelToDelete = model;
		modelsDeleteDialogOpen = true;
	}

	async function confirmModelDelete() {
		if (!modelToDelete) return;
		isModelDeleting = true;
		try {
			await boatStore.toggleBoatModelFavorite(modelToDelete.boatId);
			favoriteBoatModels = favoriteBoatModels.filter(m => m.id !== modelToDelete!.id);
			totalModelsCount--;
			notifications.add({
				type: 'success',
				title: 'Removed from Favorites',
				message: `${modelToDelete.make} ${modelToDelete.model} has been removed`,
				duration: 3000
			});
		} catch (err) {
			logger.error('Failed to remove favorite model:', err);
			notifications.add({
				type: 'error',
				title: 'Error',
				message: 'Failed to remove from favorites',
				duration: 5000
			});
		} finally {
			isModelDeleting = false;
			modelsDeleteDialogOpen = false;
			modelToDelete = null;
		}
	}

	async function removeModelsBatch() {
		if (modelsSelectedIds.size === 0) return;
		const modelsToRemove = favoriteBoatModels.filter(m => modelsSelectedIds.has(m.id));
		for (const model of modelsToRemove) {
			try {
				await boatStore.toggleBoatModelFavorite(model.boatId);
			} catch (err) {
				logger.error(`Failed to remove favorite model ${model.id}:`, err);
			}
		}
		const count = modelsSelectedIds.size;
		favoriteBoatModels = favoriteBoatModels.filter(m => !modelsSelectedIds.has(m.id));
		totalModelsCount -= count;
		modelsSelectedIds = new Set();
		modelsSelectAll = false;
		notifications.add({
			type: 'success',
			title: 'Removed from Favorites',
			message: `${count} boat model${count > 1 ? 's' : ''} removed`,
			duration: 3000
		});
	}

	function toggleModelsSort(field: typeof modelsSortBy) {
		if (modelsSortBy === field) {
			modelsSortDirection = modelsSortDirection === 'asc' ? 'desc' : 'asc';
		} else {
			modelsSortBy = field;
			modelsSortDirection = field === 'dateAdded' ? 'desc' : 'asc';
		}
	}

	function toggleModelSelection(id: number) {
		const newSet = new Set(modelsSelectedIds);
		if (newSet.has(id)) {
			newSet.delete(id);
		} else {
			newSet.add(id);
		}
		modelsSelectedIds = newSet;
		modelsSelectAll = newSet.size === displayedModels.length;
	}

	function toggleModelsSelectAll() {
		if (modelsSelectAll) {
			modelsSelectedIds = new Set();
			modelsSelectAll = false;
		} else {
			modelsSelectedIds = new Set(displayedModels.map(m => m.id));
			modelsSelectAll = true;
		}
	}

	function clearModelsFilters() {
		modelsSearchQuery = '';
		modelsFilterType = 'all';
		modelsFilterCategory = '';
		modelsFilterRigType = '';
	}

	function handleViewBoatModel(model: FavoriteBoatModelDto) {
		goto(`/app/boats/${model.boatId}`);
	}

	function getModelsActiveFilterCount(): number {
		let count = 0;
		if (modelsSearchQuery.trim()) count++;
		if (modelsFilterType !== 'all') count++;
		return count;
	}
</script>

<svelte:head>
	<title>Favorite Boats — SailNexus</title>
	<meta name="description" content="View and manage your saved favorite sailboat listings." />
</svelte:head>

<div data-testid="favorites-page" class="w-full min-h-screen bg-gradient-to-br from-slate-50 via-rose-50 to-pink-50 dark:from-slate-900 dark:via-slate-800 dark:to-rose-950 flex flex-col" use:pageEntrance>
	<FavoritesHeader
		{activeTab}
		{totalCount}
		{totalModelsCount}
		{loading}
		{loadingModels}
		{favoriteBoats}
		{favoriteBoatModels}
		{selectedIds}
		{modelsSelectedIds}
		{stats}
		{modelsStats}
		{formatPrice}
		{autoWatchEnabled}
		onAutoWatchChange={toggleAutoWatch}
		onTabChange={(tab) => activeTab = tab}
		onRefreshListings={() => loadFavorites({ force: true })}
		onRefreshModels={() => loadFavoriteBoatModels({ force: true })}
		onRemoveBatch={removeBatch}
		onRemoveModelsBatch={removeModelsBatch}
	/>

	<!-- Main Content -->
	<div class="container-wide py-8 flex-1">
		{#if activeTab === 'listings' && favoriteBoats.length > 0}
			<div class="mb-4 rounded-lg border border-rose-200 dark:border-rose-900/40 bg-white/70 dark:bg-slate-800/50 p-4 flex flex-col sm:flex-row sm:items-center gap-3">
				<div class="flex-1">
					<p class="text-sm font-semibold text-neutral-900 dark:text-white">Alert me about boats similar to my favorites</p>
					<p class="text-xs text-neutral-500 dark:text-neutral-400">Pro — get notified when new listings match the style of the boats you've favorited.</p>
				</div>
				<label class="flex items-center gap-2 text-xs text-neutral-600 dark:text-neutral-300">
					Min. similarity
					<input
						type="range"
						min="0.5"
						max="0.95"
						step="0.05"
						bind:value={similarThreshold}
						class="w-28"
						aria-label="Minimum similarity threshold"
					/>
					<span class="w-10 tabular-nums font-medium">{Math.round(similarThreshold * 100)}%</span>
				</label>
				<button
					type="button"
					onclick={createSimilarToFavoritesAlert}
					disabled={creatingSimilarAlert}
					data-testid="create-similar-alert"
					class="px-3 py-2 rounded-md bg-rose-600 text-white text-sm font-medium hover:bg-rose-700 disabled:opacity-60"
				>
					{creatingSimilarAlert ? 'Creating…' : 'Create alert'}
				</button>
			</div>
			<StatusFilterPills bind:statusFilter />
		{/if}

		{#if activeTab === 'listings' && boatStore.bulkFailed.length > 0}
			<BulkFailureBanner
				failed={boatStore.bulkFailed}
				{isBulkStatusUpdating}
				bulkRunning={boatStore.bulkRunning}
				onRetry={retryFailedBulkStatus}
				onDismiss={dismissBulkFailures}
			/>
		{/if}

		{#if activeTab === 'listings' && selectedIds.size > 0}
			<BulkStatusActionBar
				selectedCount={selectedIds.size}
				{isBulkStatusUpdating}
				onBulkUpdate={bulkUpdateStatus}
			/>
		{/if}

		<!-- Boat Listings Tab Content -->
		{#if activeTab === 'listings'}
			<FavoritesListingsTab
				{loading}
				{error}
				{favoriteBoats}
				{displayedBoats}
				bind:viewMode
				bind:searchQuery
				bind:filterType
				{sortBy}
				{sortDirection}
				{selectAll}
				{selectedIds}
				{totalCount}
				{favoriteAlerts}
				{alertLoadingIds}
				{formatPrice}
				{formatDate}
				{getStaggerDelay}
				onToggleSort={toggleSort}
				onToggleSelectAll={toggleSelectAll}
				onToggleSelection={toggleSelection}
				onViewDetails={handleViewBoatListing}
				onAddToComparison={addToComparison}
				onToggleAlert={toggleFavoriteAlert}
				onRemove={openDeleteDialog}
				onRefresh={() => loadFavorites({ force: true })}
				{scrapeStatuses}
				{rescrapingIds}
				onForceRescrape={handleForceRescrape}
			/>
		{/if}

		<!-- Boat Models Tab Content -->
		{#if activeTab === 'models'}
			<FavoritesModelsTab
				{loadingModels}
				{favoriteBoatModels}
				{displayedModels}
				bind:modelsViewMode
				bind:modelsSearchQuery
				bind:modelsFilterType
				bind:modelsFilterCategory
				bind:modelsFilterRigType
				{modelsSortBy}
				{modelsSortDirection}
				{modelsSelectAll}
				{modelsSelectedIds}
				{totalModelsCount}
				{uniqueCategories}
				{uniqueRigTypes}
				{formatPrice}
				{formatDate}
				{getStaggerDelay}
				{getModelsActiveFilterCount}
				onToggleModelsSort={toggleModelsSort}
				onToggleModelsSelectAll={toggleModelsSelectAll}
				onToggleModelSelection={toggleModelSelection}
				onViewModelDetails={handleViewBoatModel}
				onRemoveModel={openModelDeleteDialog}
				onClearModelsFilters={clearModelsFilters}
			/>
		{/if}
	</div>
</div>

<DeleteFavoriteDialog
	bind:open={deleteDialogOpen}
	boat={boatToDelete}
	{isDeleting}
	{formatPrice}
	onCancel={() => {
		deleteDialogOpen = false;
		boatToDelete = null;
	}}
	onConfirm={confirmDelete}
/>

<DeleteModelDialog
	bind:open={modelsDeleteDialogOpen}
	model={modelToDelete}
	isDeleting={isModelDeleting}
	onCancel={() => {
		modelsDeleteDialogOpen = false;
		modelToDelete = null;
	}}
	onConfirm={confirmModelDelete}
/>

<BatchDeleteDialog
	bind:open={batchDeleteDialogOpen}
	count={selectedIds.size}
	isDeleting={isBatchDeleting}
	onCancel={() => (batchDeleteDialogOpen = false)}
	onConfirm={confirmBatchDelete}
/>

