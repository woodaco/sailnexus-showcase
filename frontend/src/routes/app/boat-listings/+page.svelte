<script lang="ts">
	import { pageEntrance } from '$lib/actions/pageEntrance';
	import { onMount } from 'svelte';
	import { logger } from '$lib/utils/logger';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { filterStore, FILTER_DEFAULTS } from '$lib/stores/filterStore.svelte';
	import { goto, replaceState } from '$app/navigation';
	import { page } from '$app/stores';
	import { fade, fly } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import { X } from '@lucide/svelte';
	import SaveSearchModal from '$lib/components/common/SaveSearchModal.svelte';
	import SavedSearchesSidebar from '$lib/components/common/SavedSearchesSidebar.svelte';
	import FilterPanel from '$lib/components/common/FilterPanel.svelte';
	import AISearchInterpretation from '$lib/components/search/AISearchInterpretation.svelte';
	import { apiService, type HybridSearchResponse, type HybridSearchResultItem } from '$lib/services/apiService';
	import { recordListPath } from '$lib/utils/lastListPath';
	import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type { BoatListing, BoatListingSearchRequest, BoatModelSearchCriteria, BoatSearchRequest } from '$lib/types/boat';
	import type { LocationScoreDto } from '$lib/types/locationIntelligence';
	import { LocalStorageKeys } from '$lib/constants/localStorage';
	import { browser } from '$app/environment';
	import { Sparkles } from '@lucide/svelte';

	import ComparisonStickyBar from './sections/ComparisonStickyBar.svelte';
	import HeroHeader from './sections/HeroHeader.svelte';
	import SearchControls from './sections/SearchControls.svelte';
	import ResultsHeader from './sections/ResultsHeader.svelte';
	import ResultsGrid from './sections/ResultsGrid.svelte';
	import Pagination from './sections/Pagination.svelte';
	import EmptyState from './sections/EmptyState.svelte';
	import LoadingSkeleton from './sections/LoadingSkeleton.svelte';

	let searchQuery = $state('');
	let showFilters = $state(false);
	let isMobileViewport = $state(false);
	let filterPanelFlash = $state(false);
	// T-0451 I: tracks whether the first results fetch has completed, so the
	// hero subtitle can avoid the misleading "0 active listings" headline
	// during initial load.
	let hasCompletedFirstLoad = $state(false);

	/**
	 * Smart Filters button handler. On mobile, toggle the slide-in filter drawer
	 * (unchanged). On desktop, where the filter panel is always visible in the
	 * left sidebar, scrolling the panel into view + flashing it gives the button
	 * an observable effect (T-0451 B — previously a no-op on desktop).
	 */
	function handleSmartFiltersClick() {
		if (isMobileViewport) {
			showFilters = !showFilters;
			return;
		}
		const el = typeof document !== 'undefined' ? document.getElementById('filter-sidebar') : null;
		if (el) {
			el.scrollIntoView({ behavior: 'smooth', block: 'start' });
			filterPanelFlash = true;
			setTimeout(() => { filterPanelFlash = false; }, 1200);
		}
	}
	let showSaveSearchModal = $state(false);
	let viewMode = $state<'grid' | 'list' | 'map'>('grid');
	let selectedBoat = $state<BoatListing | null>(null);
	let isSearching = $state(false);
	let comparisonBoatIds = $state<Set<number>>(new Set());
	let userLocation = $state<{ lat: number; lon: number } | null>(null);
	let locationStatus = $state<'idle' | 'requesting' | 'granted' | 'denied' | 'unsupported'>('idle');

	let locationScoresByBoatId = $state<Record<number, LocationScoreDto>>({});
	let lastFetchedScoreKey = $state<string>('');

	$effect(() => {
		const ids = boatStore.boatListings
			.map((b) => b.id)
			.filter((id): id is number => typeof id === 'number');
		if (ids.length === 0) return;
		const key = ids.slice().sort((a, b) => a - b).join(',');
		if (key === lastFetchedScoreKey) return;
		const hasAuth = browser && !!localStorage.getItem(LocalStorageKeys.AuthToken);
		if (!hasAuth) return;
		lastFetchedScoreKey = key;
		void apiService.getLocationScores(ids).then((res) => {
			if (res.success && res.data) {
				locationScoresByBoatId = res.data;
			}
		});
	});

	let aiSearchEnabled = $state(false);
	let aiSearchActive = $state(false);
	let hybridSearchResult = $state<HybridSearchResponse | null>(null);
	let excludedExtractedFields = $state<Set<string>>(new Set());
	let excludedFieldsQueryContext = $state<string>('');

	let newBoatsCount = $state(0);
	let showRefreshBanner = $state(false);

	$effect(() => {
		if (typeof window === 'undefined') return;

		const handleNewBoat = () => {
			newBoatsCount++;
			if (newBoatsCount >= 3) {
				showRefreshBanner = true;
			}
		};

		window.addEventListener('newBoatListing', handleNewBoat as EventListener);

		return () => {
			window.removeEventListener('newBoatListing', handleNewBoat as EventListener);
		};
	});

	function handleRefreshNewBoats() {
		newBoatsCount = 0;
		showRefreshBanner = false;
		performSearch();
		window.scrollTo({ top: 0, behavior: 'smooth' });
	}

	let filters = $state({
		minPrice: '',
		maxPrice: '',
		minLength: '',
		maxLength: '',
		minYear: '',
		maxYear: '',
		make: '',
		model: '',
		location: '',
		hullMaterial: '',
		rigType: '',
		keelType: '',
		condition: '',
		maxDistance: '',
		sortBy: 'updated',
		sortDirection: 'desc' as 'asc' | 'desc'
	});

	let hasInitialized = false;
	let isUpdatingUrl = false;

	function readUrlParams() {
		const params = $page.url.searchParams;

		// Read the canonical SHORT keys emitted by the shared serializer
		// (urlFilterSync.filtersToUrlParams → savedSearchConversion), falling
		// back to the legacy LONG keys still produced by BoatCard and old
		// bookmarks. Previously this read only the long keys, so running a
		// listings saved search (which serializes short keys: minP/maxLen/cond/
		// hull/rig/dist…) dropped every range/material/distance filter and
		// landed the user on an unfiltered grid.
		const pick = (shortKey: string, longKey: string): string | null =>
			params.get(shortKey) ?? params.get(longKey);

		if (params.get('q')) searchQuery = params.get('q') || '';
		const minPrice = pick('minP', 'minPrice'); if (minPrice) filters.minPrice = minPrice;
		const maxPrice = pick('maxP', 'maxPrice'); if (maxPrice) filters.maxPrice = maxPrice;
		const minLength = pick('minLen', 'minLength'); if (minLength) filters.minLength = minLength;
		const maxLength = pick('maxLen', 'maxLength'); if (maxLength) filters.maxLength = maxLength;
		const minYear = pick('minYr', 'minYear'); if (minYear) filters.minYear = minYear;
		const maxYear = pick('maxYr', 'maxYear'); if (maxYear) filters.maxYear = maxYear;
		// make/model/q/view/location share the same key in both dialects.
		if (params.get('make')) filters.make = params.get('make') || '';
		if (params.get('model')) filters.model = params.get('model') || '';
		if (params.get('location')) filters.location = params.get('location') || '';
		const condition = pick('cond', 'condition'); if (condition) filters.condition = condition;
		const hullMaterial = pick('hull', 'hullMaterial'); if (hullMaterial) filters.hullMaterial = hullMaterial;
		const rigType = pick('rig', 'rigType'); if (rigType) filters.rigType = rigType;
		const sortBy = pick('sort', 'sortBy'); if (sortBy) filters.sortBy = sortBy;
		const sortDirection = pick('dir', 'sortDirection');
		if (sortDirection) filters.sortDirection = (sortDirection as 'asc' | 'desc');
		const maxDistance = pick('dist', 'maxDistance'); if (maxDistance) filters.maxDistance = maxDistance;
		if (params.get('view')) viewMode = (params.get('view') as 'grid' | 'list' | 'map') || 'grid';
		sortKey = getSortKey();
	}

	function updateUrlParams() {
		if (isUpdatingUrl) return;
		isUpdatingUrl = true;

		const params = new URLSearchParams();

		if (searchQuery) params.set('q', searchQuery);
		if (filters.minPrice) params.set('minPrice', filters.minPrice);
		if (filters.maxPrice) params.set('maxPrice', filters.maxPrice);
		if (filters.minLength) params.set('minLength', filters.minLength);
		if (filters.maxLength) params.set('maxLength', filters.maxLength);
		if (filters.minYear) params.set('minYear', filters.minYear);
		if (filters.maxYear) params.set('maxYear', filters.maxYear);
		if (filters.make) params.set('make', filters.make);
		if (filters.model) params.set('model', filters.model);
		if (filters.location) params.set('location', filters.location);
		if (filters.condition) params.set('condition', filters.condition);
		if (filters.hullMaterial) params.set('hullMaterial', filters.hullMaterial);
		if (filters.rigType) params.set('rigType', filters.rigType);
		if (filters.sortBy && filters.sortBy !== 'updated') params.set('sortBy', filters.sortBy);
		if (filters.sortDirection && filters.sortDirection !== 'desc') params.set('sortDirection', filters.sortDirection);
		if (filters.maxDistance) params.set('maxDistance', filters.maxDistance);
		if (viewMode !== 'grid') params.set('view', viewMode);

		const newUrl = params.toString() ? `?${params.toString()}` : window.location.pathname;
		replaceState(newUrl, {});
		recordListPath(window.location.pathname + window.location.search);

		isUpdatingUrl = false;
	}

	function syncUrlToFilterStore() {
		const updates: Record<string, unknown> = {};

		if (filters.make) updates.make = [filters.make];
		if (filters.condition) updates.condition = filters.condition.includes(',') ? filters.condition.split(',') : [filters.condition];
		if (filters.hullMaterial) updates.hullMaterial = [filters.hullMaterial];
		if (filters.rigType) updates.rigType = [filters.rigType];
		if (filters.keelType) updates.keelType = [filters.keelType];
		if (filters.model) updates.model = filters.model;
		if (filters.minPrice || filters.maxPrice) {
			updates.priceRange = [
				filters.minPrice ? parseInt(filters.minPrice) : FILTER_DEFAULTS.priceRange[0],
				filters.maxPrice ? parseInt(filters.maxPrice) : FILTER_DEFAULTS.priceRange[1]
			];
		}
		if (filters.minYear || filters.maxYear) {
			updates.yearRange = [
				filters.minYear ? parseInt(filters.minYear) : FILTER_DEFAULTS.yearRange[0],
				filters.maxYear ? parseInt(filters.maxYear) : FILTER_DEFAULTS.yearRange[1]
			];
		}
		if (filters.minLength || filters.maxLength) {
			updates.lengthRange = [
				filters.minLength ? parseInt(filters.minLength) : FILTER_DEFAULTS.lengthRange[0],
				filters.maxLength ? parseInt(filters.maxLength) : FILTER_DEFAULTS.lengthRange[1]
			];
		}
		if (searchQuery) updates.search = searchQuery;

		if (filters.maxDistance) {
			const parsed = parseInt(filters.maxDistance, 10);
			if (!Number.isNaN(parsed)) updates.maxDistance = parsed;
		}
		if (filters.sortBy) updates.sortBy = filters.sortBy;
		if (filters.sortDirection) updates.sortDirection = filters.sortDirection;

		if (Object.keys(updates).length > 0) {
			filterStore.setFilters(updates as Record<string, unknown> & { search?: string });
		}
	}

	onMount(() => {
		recordListPath(window.location.pathname + window.location.search);
		if (!hasInitialized) {
			hasInitialized = true;
			readUrlParams();
			syncUrlToFilterStore();
			loadUserPreferences();
			performSearch();
			boatStore.loadFavorites();
			subscriptionStore.fetchStatus();
		}
	});

	let urlUpdateTimeout: ReturnType<typeof setTimeout> | null = null;
	$effect(() => {
		const _ = [
			searchQuery, filters.minPrice, filters.maxPrice, filters.minLength, filters.maxLength,
			filters.minYear, filters.maxYear, filters.make, filters.model, filters.location,
			filters.condition, filters.hullMaterial, filters.rigType, filters.sortBy, filters.sortDirection, sortKey, viewMode
		];
		void _;

		if (hasInitialized) {
			if (urlUpdateTimeout) clearTimeout(urlUpdateTimeout);
			urlUpdateTimeout = setTimeout(updateUrlParams, 300);
		}
	});

	async function loadUserPreferences() {
		const savedLocation = localStorage.getItem('user_location_preferences');
		if (savedLocation && !userLocation) {
			try {
				const prefs = JSON.parse(savedLocation);
				if (prefs.lat && prefs.lon && Date.now() - prefs.timestamp < 24 * 60 * 60 * 1000) {
					userLocation = { lat: prefs.lat, lon: prefs.lon };
					locationStatus = 'granted';
				}
			} catch (error) {
				logger.warn('Failed to parse saved location preferences', { error: error instanceof Error ? error.message : String(error) });
			}
		}

		if (!userLocation && localStorage.getItem('nexus:geo-consent') === 'granted') {
			await getUserLocation();
		}
	}

	function saveUserLocationPreferences() {
		if (userLocation) {
			const prefs = {
				lat: userLocation.lat,
				lon: userLocation.lon,
				timestamp: Date.now()
			};
			localStorage.setItem('user_location_preferences', JSON.stringify(prefs));
		}
	}

	async function getUserLocation() {
		if (!('geolocation' in navigator)) {
			locationStatus = 'unsupported';
			return;
		}
		locationStatus = 'requesting';
		try {
			const position = await new Promise<GeolocationPosition>((resolve, reject) => {
				navigator.geolocation.getCurrentPosition(resolve, reject, {
					enableHighAccuracy: true,
					timeout: 10000,
					maximumAge: 300000
				});
			});
			userLocation = {
				lat: position.coords.latitude,
				lon: position.coords.longitude
			};
			locationStatus = 'granted';
			localStorage.setItem('nexus:geo-consent', 'granted');
			saveUserLocationPreferences();
		} catch {
			locationStatus = 'denied';
			localStorage.removeItem('nexus:geo-consent');
		}
	}

	let searchGeneration = 0;

	async function performSearch(pageOverride?: number) {
		const thisGeneration = ++searchGeneration;
		isSearching = true;
		aiSearchActive = false;
		hybridSearchResult = null;

		try {
			if (aiSearchEnabled && searchQuery.trim() && subscriptionStore.isPro) {
				await performHybridSearch(pageOverride);
				return;
			}

			const searchRequest = { ...filterStore.toListingSearchRequest };

			if (pageOverride) searchRequest.page = pageOverride;

			if (searchQuery) {
				searchRequest.query = searchQuery;
			} else {
				delete searchRequest.query;
			}

			if (userLocation?.lat && userLocation?.lon) {
				searchRequest.latitude = userLocation.lat;
				searchRequest.longitude = userLocation.lon;
			}

			searchRequest.sortBy = filters.sortBy;
			searchRequest.sortDirection = filters.sortDirection;

			const cleanFilters = Object.fromEntries(
				Object.entries(searchRequest).filter(([, v]) => v !== undefined && v !== null)
			);

			if (thisGeneration !== searchGeneration) return;

			await boatStore.searchBoatListings(cleanFilters);
		} catch (error) {
			logger.error('Search failed:', error);
		} finally {
			if (thisGeneration === searchGeneration) {
				isSearching = false;
				hasCompletedFirstLoad = true;
			}
		}
	}

	function handleRemoveInterpretationChip(field: string) {
		excludedExtractedFields = new Set([...excludedExtractedFields, field]);
		excludedFieldsQueryContext = searchQuery.trim();
		performHybridSearch(1);
	}

	/**
	 * T-0451 F: project the LLM's structured filter extraction back into the
	 * visible filter state so AI Search has observable effect on the UI and
	 * subsequent edits/refinements layer cleanly on top of what the AI
	 * inferred. Only fields the user has NOT explicitly excluded (via the
	 * interpretation chip X button) are projected, and only when the local
	 * field is still at defaults so we don't overwrite explicit user input.
	 */
	function applyExtractedFiltersToVisibleState(extracted: import('$lib/services/apiService').ExtractedSearchFiltersView | undefined) {
		if (!extracted) return;
		const isDefault = (v: string) => !v;

		if (extracted.minPrice != null && !excludedExtractedFields.has('minPrice') && isDefault(filters.minPrice)) {
			filters.minPrice = String(extracted.minPrice);
		}
		if (extracted.maxPrice != null && !excludedExtractedFields.has('maxPrice') && isDefault(filters.maxPrice)) {
			filters.maxPrice = String(extracted.maxPrice);
		}
		if (extracted.minLength != null && !excludedExtractedFields.has('minLength') && isDefault(filters.minLength)) {
			filters.minLength = String(extracted.minLength);
		}
		if (extracted.maxLength != null && !excludedExtractedFields.has('maxLength') && isDefault(filters.maxLength)) {
			filters.maxLength = String(extracted.maxLength);
		}
		if (extracted.minYear != null && !excludedExtractedFields.has('minYear') && isDefault(filters.minYear)) {
			filters.minYear = String(extracted.minYear);
		}
		if (extracted.maxYear != null && !excludedExtractedFields.has('maxYear') && isDefault(filters.maxYear)) {
			filters.maxYear = String(extracted.maxYear);
		}
		if (extracted.makes && extracted.makes.length > 0 && !excludedExtractedFields.has('makes') && isDefault(filters.make)) {
			filters.make = extracted.makes[0];
		}
		if (extracted.hullMaterials && extracted.hullMaterials.length > 0 && !excludedExtractedFields.has('hullMaterials') && isDefault(filters.hullMaterial)) {
			filters.hullMaterial = extracted.hullMaterials[0];
		}
		if (extracted.rigTypes && extracted.rigTypes.length > 0 && !excludedExtractedFields.has('rigTypes') && isDefault(filters.rigType)) {
			filters.rigType = extracted.rigTypes[0];
		}
		if (extracted.keelTypes && extracted.keelTypes.length > 0 && !excludedExtractedFields.has('keelTypes') && isDefault(filters.keelType)) {
			filters.keelType = extracted.keelTypes[0];
		}
		if (extracted.condition && extracted.condition.length > 0 && !excludedExtractedFields.has('condition') && isDefault(filters.condition)) {
			filters.condition = extracted.condition.join(',');
		}
	}

	async function performHybridSearch(pageOverride?: number) {
		try {
			const structuredFilters: Record<string, unknown> = {};
			if (filters.minPrice) structuredFilters.minPrice = parseInt(filters.minPrice);
			if (filters.maxPrice) structuredFilters.maxPrice = parseInt(filters.maxPrice);
			if (filters.minLength) structuredFilters.minLength = parseInt(filters.minLength);
			if (filters.maxLength) structuredFilters.maxLength = parseInt(filters.maxLength);
			if (filters.minYear) structuredFilters.minYear = parseInt(filters.minYear);
			if (filters.maxYear) structuredFilters.maxYear = parseInt(filters.maxYear);
			if (filters.make) structuredFilters.make = filters.make;
			if (filters.model) structuredFilters.model = filters.model;
			if (filters.location) structuredFilters.location = filters.location;
			if (filters.condition) structuredFilters.condition = filters.condition;
			if (filters.hullMaterial) structuredFilters.hullMaterial = filters.hullMaterial;

			const currentQuery = searchQuery.trim();
			if (excludedFieldsQueryContext !== currentQuery) {
				excludedExtractedFields = new Set();
				excludedFieldsQueryContext = currentQuery;
			}

			const response = await apiService.hybridSearch({
				query: currentQuery,
				structuredFilters: Object.keys(structuredFilters).length > 0 ? structuredFilters : undefined,
				excludedExtractedFields: excludedExtractedFields.size > 0 ? Array.from(excludedExtractedFields) : undefined,
				page: pageOverride || 1,
				pageSize: 24
			});

			if (response.success && response.data) {
				hybridSearchResult = response.data;
				aiSearchActive = true;

				// T-0451 F: lift the LLM's extracted filters into the visible
				// filter UI so AI Search actually narrows the result set in a
				// way the user can see and refine. Previously the chips
				// rendered but `filters` stayed at defaults, so the result
				// set was identical to "no query" and the user couldn't tell
				// whether the AI had understood them. The user can still
				// remove individual extracted fields via the chip "x" — that
				// flow funnels through `handleRemoveInterpretationChip`
				// which already gates re-fetches on `excludedExtractedFields`.
				applyExtractedFiltersToVisibleState(response.data.extractedFilters);

				const convertedListings: BoatListing[] = response.data.results.map((item: HybridSearchResultItem) => ({
					id: item.boatId,
					title: item.title || `${item.year || ''} ${item.make || ''} ${item.model || ''}`.trim(),
					make: item.make || '',
					model: item.model || '',
					year: item.year || 0,
					price: item.price || 0,
					lengthOverall: item.lengthOverall || 0,
					city: item.location?.split(',')[0]?.trim() || '',
					state: item.location?.split(',')[1]?.trim() || '',
					mainImageUrl: item.imageUrl || '',
					condition: item.condition || '',
					source: item.source || '',
					imageCount: 0,
					dealScore: 0,
					lastUpdatedDate: new Date().toISOString(),
					hasPriceReduction: false,
					imageUrls: item.imageUrl ? [item.imageUrl] : [],
				} as BoatListing));

				boatStore.setSearchResults({
					boats: convertedListings,
					totalCount: response.data.totalCount || response.data.totalResults || convertedListings.length,
					currentPage: response.data.page || 1,
					totalPages: Math.ceil((response.data.totalCount || response.data.totalResults || convertedListings.length) / (response.data.pageSize || 24)),
					pageSize: response.data.pageSize || 24
				});
			} else {
				throw new Error(response.error || 'Hybrid search failed');
			}
		} catch (error) {
			logger.error('Hybrid search failed, falling back to standard search:', error);
			notifications.add({
				type: 'warning',
				title: 'AI Search Unavailable',
				message: 'Falling back to standard search.',
				duration: 3000
			});
			aiSearchActive = false;
			aiSearchEnabled = false;
			const searchRequest = { ...filterStore.toListingSearchRequest };
			if (searchQuery) searchRequest.query = searchQuery;
			searchRequest.sortBy = filters.sortBy;
			searchRequest.sortDirection = filters.sortDirection;
			const cleanFilters = Object.fromEntries(
				Object.entries(searchRequest).filter(([, v]) => v !== undefined && v !== null)
			);
			await boatStore.searchBoatListings(cleanFilters);
		} finally {
			isSearching = false;
			hasCompletedFirstLoad = true;
		}
	}

	function clearFilters() {
		filterStore.resetFilters();
		searchQuery = '';
		filters = {
			minPrice: '',
			maxPrice: '',
			minLength: '',
			maxLength: '',
			minYear: '',
			maxYear: '',
			make: '',
			model: '',
			location: '',
			hullMaterial: '',
			rigType: '',
			keelType: '',
			condition: '',
			maxDistance: '',
			sortBy: 'updated',
			sortDirection: 'desc'
		};
		sortKey = 'updated-desc';
		performSearch();
	}

	function handleKeyPress(event: KeyboardEvent) {
		if (event.key === 'Enter') {
			performSearch();
		}
	}

	function handleViewDetails(boat: BoatListing) {
		goto(`/app/boat-listings/${boat.id}`);
	}

	async function handleFavorite(boat: BoatListing) {
		await boatStore.toggleFavorite(boat.id);
	}

	function isFavorited(boatId: number | string | undefined | null): boolean {
		if (boatId === undefined || boatId === null) return false;
		const boatIdStr = String(boatId);
		const favorites = boatStore.favoriteBoats;
		if (!favorites || !Array.isArray(favorites)) return false;
		return favorites.includes(boatIdStr);
	}

	function handleCompare(boat: BoatListing) {
		const isInComparison = boatStore.comparisonBoats.some(b => b.id === boat.id);

		if (isInComparison) {
			boatStore.removeFromComparison(boat.id);
			comparisonBoatIds.delete(boat.id);
		} else {
			if (boatStore.comparisonBoats.length >= 3) {
				notifications.add({
					type: 'warning',
					title: 'Comparison full',
					message: 'You can compare up to 3 boats at a time. Remove one first.',
					duration: 4000
				});
				return;
			}
			boatStore.addToComparison(boat);
			comparisonBoatIds.add(boat.id);
			const total = boatStore.comparisonBoats.length;
			notifications.add({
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
		comparisonBoatIds = new Set(comparisonBoatIds);
	}

	function handleDiscover(boat: BoatListing) {
		const searchParams = new URLSearchParams();
		if (boat.make) searchParams.set('make', boat.make);
		if (boat.model) searchParams.set('model', boat.model);
		if (boat.lengthOverall) {
			searchParams.set('minLength', Math.max(0, boat.lengthOverall - 5).toString());
			searchParams.set('maxLength', (boat.lengthOverall + 5).toString());
		}
		if (boat.year) {
			searchParams.set('minYear', Math.max(1900, boat.year - 10).toString());
			searchParams.set('maxYear', (boat.year + 10).toString());
		}
		const qs = searchParams.toString();
		goto(qs ? `/app/boats?${qs}` : '/app/boats');
	}

	const sortOptions = [
		{ value: 'updated-desc', label: 'Recently Updated' },
		{ value: 'newest-desc', label: 'Newest Listed' },
		{ value: 'price-asc', label: 'Price: Low to High' },
		{ value: 'price-desc', label: 'Price: High to Low' },
		{ value: 'year-desc', label: 'Year: Newest First' },
		{ value: 'year-asc', label: 'Year: Oldest First' },
		{ value: 'length-desc', label: 'Length: Longest First' },
		{ value: 'length-asc', label: 'Length: Shortest First' },
		{ value: 'dealScore-desc', label: 'Deal Score' },
		{ value: 'rating-desc', label: 'BlueWater Rating' },
		{ value: 'pricePerFoot-asc', label: 'Price per Foot' }
	];

	function getSortKey(): string {
		return `${filters.sortBy}-${filters.sortDirection}`;
	}

	function parseSortKey(key: string): { sortBy: string; sortDirection: 'asc' | 'desc' } {
		const lastDash = key.lastIndexOf('-');
		if (lastDash > 0) {
			const direction = key.substring(lastDash + 1);
			if (direction === 'asc' || direction === 'desc') {
				return { sortBy: key.substring(0, lastDash), sortDirection: direction };
			}
		}
		return { sortBy: key, sortDirection: 'desc' };
	}

	let sortKey = $state(getSortKey());

	$effect(() => {
		const comparisonIds = new Set(boatStore.comparisonBoats.map(b => b.id));
		comparisonBoatIds = comparisonIds;
	});

	$effect(() => {
		const state = filterStore.state;
		filters.make = state.make.length > 0 ? state.make[0] : '';
		filters.condition = state.condition.length > 0 ? state.condition.join(',') : '';
		filters.hullMaterial = state.hullMaterial.length > 0 ? state.hullMaterial[0] : '';
		filters.rigType = state.rigType.length > 0 ? state.rigType[0] : '';
		filters.keelType = state.keelType.length > 0 ? state.keelType[0] : '';
		filters.model = state.model || '';
		filters.minPrice = state.priceRange[0] > 0 && state.priceRange[0] !== FILTER_DEFAULTS.priceRange[0] ? String(state.priceRange[0]) : '';
		filters.maxPrice = state.priceRange[1] < FILTER_DEFAULTS.priceRange[1] ? String(state.priceRange[1]) : '';
		filters.minYear = state.yearRange[0] > FILTER_DEFAULTS.yearRange[0] ? String(state.yearRange[0]) : '';
		filters.maxYear = state.yearRange[1] < FILTER_DEFAULTS.yearRange[1] ? String(state.yearRange[1]) : '';
		filters.minLength = state.lengthRange[0] > FILTER_DEFAULTS.lengthRange[0] ? String(state.lengthRange[0]) : '';
		filters.maxLength = state.lengthRange[1] < FILTER_DEFAULTS.lengthRange[1] ? String(state.lengthRange[1]) : '';
		filters.maxDistance = state.maxDistance !== null ? String(state.maxDistance) : '';
	});

	function navigateToComparison() {
		goto('/app/comparison');
	}

	function handleFilterChange() {
		if (filterStore.state.search) searchQuery = filterStore.state.search;
		performSearch();
		if (isMobileViewport && showFilters) {
			showFilters = false;
		}
	}

	$effect(() => {
		if (typeof window === 'undefined') return;
		const mql = window.matchMedia('(max-width: 767px)');
		isMobileViewport = mql.matches;
		const handleChange = (e: MediaQueryListEvent) => {
			isMobileViewport = e.matches;
		};
		mql.addEventListener('change', handleChange);
		return () => mql.removeEventListener('change', handleChange);
	});

	let activeFilterCount = $derived(filterStore.filterCount);

	function handleSavedSearchSuccess(savedSearch: { name: string }) {
		notifications.add({
			type: 'success',
			title: 'Search Saved',
			message: `Your search "${savedSearch.name}" has been saved. View it in your dashboard.`,
			duration: 10000,
			action: {
				label: 'Go to Dashboard',
				handler: () => goto('/app/dashboard')
			}
		});
	}

	function handleApplySavedSearch(inputFilters: BoatListingSearchRequest | BoatModelSearchCriteria | BoatSearchRequest) {
		const criteria = inputFilters as BoatListingSearchRequest;
		searchQuery = criteria.query ?? '';
		filterStore.applyListingSearchRequest(criteria);
		performSearch();

		notifications.add({
			type: 'info',
			title: 'Search Applied',
			message: 'Saved search filters have been applied.'
		});
	}

	function handleSortChange(value: string) {
		const parsed = parseSortKey(value);
		filters.sortBy = parsed.sortBy;
		filters.sortDirection = parsed.sortDirection;
		sortKey = value;
		performSearch();
	}

	function handleSortDirectionToggle() {
		filters.sortDirection = filters.sortDirection === 'asc' ? 'desc' : 'asc';
		sortKey = getSortKey();
		performSearch();
	}

	function goToPage(targetPage: number) {
		boatStore.updateFilters({ page: targetPage });
		performSearch(targetPage);
	}
</script>

<svelte:head>
	<title>Boats For Sale — SailNexus</title>
</svelte:head>

<div class="min-h-screen bg-gradient-to-br from-slate-50 via-blue-50 to-cyan-50 dark:from-slate-900 dark:via-slate-800 dark:to-ocean-900" use:pageEntrance>
	{#if boatStore.comparisonBoats.length > 0}
		<ComparisonStickyBar
			comparisonBoats={boatStore.comparisonBoats as BoatListing[]}
			onRemove={handleCompare}
			onClearAll={() => boatStore.clearComparison()}
			onCompare={navigateToComparison}
		/>
	{/if}

	<HeroHeader
		totalCount={boatStore.searchResult?.totalCount || 0}
		comparisonCount={boatStore.comparisonBoats.length}
		{activeFilterCount}
		isInitialLoading={!hasCompletedFirstLoad}
		onBrowseModels={() => goto('/app/boats')}
		onCompare={navigateToComparison}
		onToggleFilters={handleSmartFiltersClick}
		onSaveSearch={() => (showSaveSearchModal = true)}
		onSubmitListing={() => goto('/app/submit-listing')}
	/>

	<div class="container-wide py-8 lg:py-12 -mt-8 relative z-10">
		<SearchControls
			bind:searchQuery
			{isSearching}
			{newBoatsCount}
			{locationStatus}
			isProUser={subscriptionStore.isPro}
			{aiSearchEnabled}
			{aiSearchActive}
			{viewMode}
			onSearch={() => performSearch()}
			onClearSearch={() => { searchQuery = ''; performSearch(); }}
			onKeyPress={handleKeyPress}
			onUseLocation={getUserLocation}
			onToggleAi={() => { aiSearchEnabled = !aiSearchEnabled; if (searchQuery.trim()) performSearch(); }}
			onChangeViewMode={(m) => (viewMode = m)}
			onRefreshNew={handleRefreshNewBoats}
		/>

		<div class="flex gap-6">
			<div id="filter-sidebar" class="hidden lg:block w-[340px] flex-shrink-0 space-y-4 scroll-mt-24 transition-shadow duration-500" class:filter-flash={filterPanelFlash}>
				<div class="bg-white/80 dark:bg-slate-800/80 backdrop-blur-md rounded-2xl border border-ocean-200/50 dark:border-ocean-700/50 shadow-lg overflow-hidden">
					<SavedSearchesSidebar
						searchType="listings"
						onApplySearch={handleApplySavedSearch}
					/>
				</div>

				<div class="sticky top-24 max-h-[calc(100vh-120px)] overflow-y-auto scrollbar-thin scrollbar-thumb-border scrollbar-track-transparent">
					<FilterPanel
						mode="listings"
						open={true}
						onFilterChange={handleFilterChange}
					/>
				</div>
			</div>

			{#if showFilters}
				<div
					class="lg:hidden fixed inset-0 z-50 bg-black/50"
					transition:fade={{ duration: 200 }}
				>
					<div
						class="absolute left-0 top-0 h-full w-[340px] bg-background shadow-xl overflow-y-auto"
						transition:fly={{ x: -300, duration: 300, easing: cubicOut }}
					>
						<div class="p-4 space-y-4">
							<div class="flex items-center justify-between">
								<h3 class="font-semibold">Filters</h3>
								<button type="button" onclick={() => (showFilters = false)} class="p-2 hover:bg-accent rounded-lg">
									<X class="w-5 h-5" />
								</button>
							</div>
							<SavedSearchesSidebar
								searchType="listings"
								onApplySearch={(filters) => { handleApplySavedSearch(filters); showFilters = false; }}
							/>
							<FilterPanel
								mode="listings"
								open={showFilters}
								onFilterChange={handleFilterChange}
								onclose={() => (showFilters = false)}
							/>
						</div>
					</div>
				</div>
			{/if}

			<div class="flex-1 min-w-0">
				<ResultsHeader
					searchResult={boatStore.searchResult}
					{aiSearchActive}
					{hybridSearchResult}
					bind:sortKey
					{sortOptions}
					sortDirection={filters.sortDirection}
					onSortChange={handleSortChange}
					onSortDirectionToggle={handleSortDirectionToggle}
				/>

				{#if aiSearchActive && hybridSearchResult?.extractedFilters}
					<div class="bg-white/60 dark:bg-slate-800/60 backdrop-blur-sm rounded-xl border border-purple-200/50 dark:border-purple-700/30 px-4 mb-4">
						<AISearchInterpretation
							extractedFilters={hybridSearchResult.extractedFilters}
							confidence={hybridSearchResult.interpretationConfidence ?? 0}
							onRemove={handleRemoveInterpretationChip}
						/>
					</div>
				{/if}

				{#if aiSearchActive && hybridSearchResult && !hybridSearchResult.semanticSearchAvailable}
					<div class="flex items-center gap-3 px-4 py-3 mb-4 rounded-xl bg-amber-50 dark:bg-amber-900/20 border border-amber-200 dark:border-amber-700/50 text-amber-800 dark:text-amber-200 text-sm">
						<Sparkles class="w-4 h-4 flex-shrink-0" />
						<span>AI search is temporarily unavailable — showing keyword-matched results only.</span>
					</div>
				{/if}

				{#if boatStore.loading}
					<LoadingSkeleton />
				{:else if boatStore.boatListings.length > 0}
					<ResultsGrid
						boats={boatStore.boatListings}
						{viewMode}
						{selectedBoat}
						{comparisonBoatIds}
						{isFavorited}
						{userLocation}
						{locationScoresByBoatId}
						{aiSearchActive}
						{hybridSearchResult}
						{showRefreshBanner}
						{newBoatsCount}
						onSelectBoat={(boat) => (selectedBoat = boat)}
						onViewDetails={handleViewDetails}
						onFavorite={handleFavorite}
						onCompare={handleCompare}
						onDiscover={handleDiscover}
						onRefreshNew={handleRefreshNewBoats}
					/>

					{#if boatStore.searchResult && boatStore.searchResult.totalPages > 1}
						<Pagination
							currentPage={boatStore.searchResult.currentPage}
							totalPages={boatStore.searchResult.totalPages}
							totalCount={boatStore.searchResult.totalCount}
							pageSize={boatStore.searchResult.pageSize ?? 24}
							onGoToPage={goToPage}
						/>
					{/if}
				{:else}
					<EmptyState
						onClearFilters={clearFilters}
						onBrowseModels={() => goto('/app/boats')}
					/>
				{/if}
			</div>
		</div>
	</div>
</div>

<SaveSearchModal
	bind:open={showSaveSearchModal}
	mode="listings"
	onsave={handleSavedSearchSuccess}
/>

<style>
	@keyframes shimmer {
		100% {
			transform: translateX(100%);
		}
	}

	/* T-0451 B: visible feedback when the Smart Filters button scrolls the
	   desktop filter panel into view. Pulses a ring so the user knows where
	   the filter UI lives. */
	:global(.filter-flash) {
		box-shadow:
			0 0 0 4px rgba(14, 165, 233, 0.35),
			0 0 24px 6px rgba(14, 165, 233, 0.25);
		border-radius: 1rem;
	}
</style>
