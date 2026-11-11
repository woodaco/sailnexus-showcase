<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { LocalStorageKeys } from '$lib/constants/localStorage';
	import { formatPriceCompact } from '$lib/utils/boat';
	import { onMount } from 'svelte';
	import { browser } from '$app/environment';
	import { goto } from '$app/navigation';
	import type { BoatListing } from '$lib/types/boat';
	import { Maximize2, Minimize2, Filter, Target, Zap } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import BoatCard from '$lib/components/common/BoatCard.svelte';
	import LocationIntelligenceCard from '../location/LocationIntelligenceCard.svelte';
	import TravelOptionsModal from '../location/TravelOptionsModal.svelte';
	import apiService from '$lib/services/apiService';
	import type { MarketHotspotDto, LocationScoreDto } from '$lib/types/locationIntelligence';
	import { mapFilterStore, type MapBounds } from '$lib/stores/mapFilterStore.svelte';

	// Props
	interface Props {
		boats: BoatListing[];
		selectedBoat?: BoatListing | null;
		onBoatSelect?: (boat: BoatListing) => void;
		onBoatHover?: (boat: BoatListing | null) => void;
		height?: string;
		showControls?: boolean;
		clustered?: boolean;
		showLocationIntelligence?: boolean;
		userLocation?: { lat: number; lon: number } | null;
		// Viewport tracking props
		enableViewportTracking?: boolean;
		onViewportChange?: (bounds: MapBounds) => void;
		onSearchArea?: (bounds: MapBounds) => void;
		syncWithFilters?: boolean;
	}

	let {
		boats = [],
		selectedBoat = null,
		onBoatSelect,
		onBoatHover,
		height = '400px',
		showControls = true,
		clustered = true,
		showLocationIntelligence = true,
		userLocation = null,
		enableViewportTracking = false,
		onViewportChange,
		onSearchArea,
		syncWithFilters = false
	}: Props = $props();

	// State
	let mapContainer: HTMLDivElement;
	// Leaflet types are dynamic imports - use explicit interface for runtime variables
	let map: import('leaflet').Map | null = null;
	let L: typeof import('leaflet') | null = null;
	let markers: import('leaflet').Marker[] = [];
	let markerClusterGroup: import('leaflet').MarkerClusterGroup | null = null;
	let isFullscreen = $state(false);
	let showBoatDetails = $state(false);
	let hoveredBoat = $state<BoatListing | null>(null);
	let mapReady = $state(false);
	let showMarketHotspots = $state(true);
	let showLocationScores = $state(true);
	let selectedBoatForTravel = $state<BoatListing | null>(null);
	let showTravelModal = $state(false);
	let marketHotspots = $state<MarketHotspotDto[]>([]);
	let locationScores = $state<Map<number, LocationScoreDto>>(new Map());

	// Count of listings the map cannot place because they have missing or
	// out-of-range coordinates. Surfaced as a badge so users understand why
	// the marker count is lower than the listing count.
	const missingCoordinatesCount = $derived(
		boats.filter(
			(b) =>
				b.latitude == null ||
				b.longitude == null ||
				b.latitude < -90 ||
				b.latitude > 90 ||
				b.longitude < -180 ||
				b.longitude > 180
		).length
	);

	let mapLayers = $state({
		satellite: false,
		terrain: false,
		dark: false
	});

	// Location intelligence settings
	let locationIntelligenceMode = $state<'hotspots' | 'scores' | 'both'>('both');

	onMount(() => {
		if (browser) {
			initializeMap();
		}

		return () => {
			if (map) {
				map.remove();
			}
		};
	});

	async function initializeMap() {
		try {
			// Dynamically import Leaflet and plugins
			// Bundle Leaflet JS + CSS via Vite (served under 'self' so CSP passes)
			const [leafletModule] = await Promise.all([
				import('leaflet'),
				import('leaflet/dist/leaflet.css'),
			]);
			L = leafletModule.default;

			if (clustered) {
				await Promise.all([
					import('leaflet.markercluster'),
					import('leaflet.markercluster/dist/MarkerCluster.css'),
					import('leaflet.markercluster/dist/MarkerCluster.Default.css'),
				]);
			}

			// Initialize map
			map = L.map(mapContainer, {
				center: [25.0, -30.0], // Atlantic Ocean center
				zoom: 3,
				zoomControl: false,
				preferCanvas: true
			});

			const baseLayers = {
				'OpenStreetMap': L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
					attribution: '© OpenStreetMap contributors',
					maxZoom: 19
				}),
				'Satellite': L.tileLayer('https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}', {
					attribution: '© Esri',
					maxZoom: 19
				}),
				'Dark': L.tileLayer('https://{s}.basemaps.cartocdn.com/dark_all/{z}/{x}/{y}{r}.png', {
					attribution: '© CARTO',
					maxZoom: 19
				})
			};

			// Set default layer
			baseLayers['OpenStreetMap'].addTo(map);

			// Add layer control if controls are enabled
			if (showControls) {
				L.control.layers(baseLayers).addTo(map);
				L.control.zoom({ position: 'topright' }).addTo(map);
			}

			// Initialize marker cluster group if clustering is enabled
			if (clustered && L.markerClusterGroup) {
				markerClusterGroup = L.markerClusterGroup({
					chunkedLoading: true,
					spiderfyOnMaxZoom: true,
					showCoverageOnHover: false,
					zoomToBoundsOnClick: true,
					maxClusterRadius: 80,
					iconCreateFunction: (cluster: { getChildCount: () => number }) => {
						const count = cluster.getChildCount();
						let className = 'marker-cluster marker-cluster-';
						
						if (count < 10) {
							className += 'small';
						} else if (count < 100) {
							className += 'medium';
						} else {
							className += 'large';
						}

						return new L!.DivIcon({
							html: `<div><span>${count}</span></div>`,
							className: className,
							iconSize: new L!.Point(40, 40)
						});
					}
				});
				
				map.addLayer(markerClusterGroup);
			}

			mapReady = true;
			updateMarkers();
			if (showLocationIntelligence) {
				loadLocationIntelligence();
			}

			if (enableViewportTracking) {
				setupViewportTracking();
			}
		} catch (error) {
			logger.error('Failed to initialize map:', error);
		}
	}

	/**
	 * Set up viewport change tracking
	 */
	function setupViewportTracking() {
		if (!map) return;

		const handleViewportChange = () => {
			const bounds = map!.getBounds();
			const mapBounds: MapBounds = {
				north: bounds.getNorth(),
				south: bounds.getSouth(),
				east: bounds.getEast(),
				west: bounds.getWest()
			};

			mapFilterStore.setViewport(mapBounds);

			// Call the onViewportChange callback if provided
			onViewportChange?.(mapBounds);

			// If sync is enabled, automatically trigger search
			if (syncWithFilters && mapFilterStore.syncViewportWithSearch) {
				onSearchArea?.(mapBounds);
			}
		};

		map.on('moveend', handleViewportChange);
		map.on('zoomend', handleViewportChange);

		// Initial viewport update
		handleViewportChange();
	}

	/**
	 * Get current map bounds
	 */
	export function getCurrentBounds(): MapBounds | null {
		if (!map) return null;
		const bounds = map.getBounds();
		return {
			north: bounds.getNorth(),
			south: bounds.getSouth(),
			east: bounds.getEast(),
			west: bounds.getWest()
		};
	}

	/**
	 * Fit map to show specific bounds
	 */
	export function fitBounds(bounds: MapBounds, options?: { maxZoom?: number; padding?: number }) {
		if (!map || !L) return;
		const leafletBounds = L.latLngBounds(
			[bounds.south, bounds.west],
			[bounds.north, bounds.east]
		);
		map.fitBounds(leafletBounds, {
			maxZoom: options?.maxZoom ?? 12,
			padding: [options?.padding ?? 50, options?.padding ?? 50]
		});
	}

	async function loadLocationIntelligence() {
		if (!showLocationIntelligence) return;
		// Skip if user is not authenticated (endpoints require auth)
		if (typeof window !== 'undefined' && !localStorage.getItem(LocalStorageKeys.AuthToken)) return;

		try {
			// Load market hotspots
			const hotspotParams: Record<string, number> = {};
			if (userLocation) {
				hotspotParams.userLat = userLocation.lat;
				hotspotParams.userLon = userLocation.lon;
			}
			const hotspotsResponse = await apiService.getMarketHotspots(hotspotParams);
			if (hotspotsResponse.success && hotspotsResponse.data) {
				marketHotspots = hotspotsResponse.data.items ?? [];
				addHotspotMarkers();
			}

			const visibleBoats = boats.filter(boat =>
				boat.latitude != null && boat.longitude != null
			).slice(0, 20); // Limit for performance

			if (visibleBoats.length > 0) {
				try {
					const boatIds = visibleBoats.map(b => b.id);
					const batchResponse = await apiService.getLocationScores(boatIds);
					if (batchResponse.success && batchResponse.data) {
						for (const [boatIdStr, score] of Object.entries(batchResponse.data)) {
							locationScores.set(Number(boatIdStr), score);
						}
					}
				} catch (error) {
					logger.warn('Failed to load batch location scores', { error: error instanceof Error ? error.message : String(error) });
				}
			}
			locationScores = locationScores; // Trigger reactivity
		} catch (error) {
			logger.error('Failed to load location intelligence:', error);
		}
	}

	function addHotspotMarkers() {
		if (!map || !L || !showMarketHotspots) return;

		marketHotspots.forEach(hotspot => {
			if (hotspot.latitude && hotspot.longitude) {
				const hotspotMarker = createHotspotMarker(hotspot);
				hotspotMarker.addTo(map!);
			}
		});
	}

	function createHotspotMarker(hotspot: MarketHotspotDto) {
		const intensity = hotspot.demandScore / 100;
		const size = Math.max(20, Math.min(50, (hotspot.demandScore / 100) * 50));
		const color = getHotspotColor(hotspot.marketType || 'Unknown');

		const hotspotIcon = L!.divIcon({
			className: 'hotspot-marker',
			html: `
				<div class="hotspot-pin" style="background-color: ${color}; width: ${size}px; height: ${size}px; opacity: ${0.3 + intensity * 0.7}">
					<div class="hotspot-pulse"></div>
					<div class="hotspot-label">${Math.round(hotspot.demandScore)}</div>
				</div>
			`,
			iconSize: [size, size],
			iconAnchor: [size / 2, size / 2]
		});

		const marker = L!.marker([hotspot.latitude!, hotspot.longitude!], {
			icon: hotspotIcon
		});

		const popupContent = `
			<div class="hotspot-popup">
				<h3>${hotspot.location}</h3>
				<div class="hotspot-type">${hotspot.marketType}</div>
				<div class="hotspot-stats">
					<div>Demand: ${Math.round(hotspot.demandScore)}/100</div>
					<div>Listings: ${hotspot.activeListings}</div>
					<div>Avg Price: ${formatPrice(hotspot.averagePrice)}</div>
				</div>
				${hotspot.insights && hotspot.insights.length > 0 ? `<div class="hotspot-insight">${hotspot.insights[0]}</div>` : ''}
			</div>
		`;

		marker.bindPopup(popupContent);
		return marker;
	}

	function getHotspotColor(marketType: string): string {
		switch (marketType) {
			case 'Hot Market': return '#ef4444';
			case 'Balanced Market': return '#f59e0b';
			case 'Buyer\'s Market': return '#10b981';
			default: return '#6b7280';
		}
	}

	function updateMarkers() {
		if (!map || !L || !mapReady) return;

		// Clear existing markers
		if (markerClusterGroup) {
			markerClusterGroup.clearLayers();
		} else {
			markers.forEach((marker) => map!.removeLayer(marker));
		}
		markers = [];

		const boatsWithCoords = boats.filter((boat) =>
			boat.latitude != null && boat.longitude != null &&
			boat.latitude >= -90 && boat.latitude <= 90 &&
			boat.longitude >= -180 && boat.longitude <= 180
		);

		if (boatsWithCoords.length === 0) return;

		boatsWithCoords.forEach((boat) => {
			const marker = createBoatMarker(boat);
			markers.push(marker);
			
			if (markerClusterGroup) {
				markerClusterGroup.addLayer(marker);
			} else {
				marker.addTo(map!);
			}
		});

		// Fit map to show all markers if there are markers
		if (markers.length > 0) {
			const group = L!.featureGroup(markers);
			map!.fitBounds(group.getBounds().pad(0.1), {
				maxZoom: 10,
				animate: true
			});
		}
	}

	function createBoatMarker(boat: BoatListing) {
		const price = formatPrice(boat.price);
		const isSelected = selectedBoat?.id === boat.id;
		const locationScore = locationScores.get(boat.id);
		
		// Create custom icon based on price range, selection state, and location intelligence
		const iconColor = showLocationIntelligence && locationScore
			? getLocationScoreColor(locationScore.overallScore)
			: getMarkerColor(boat.price);
		const iconSize = isSelected ? [35, 35] : [25, 25];
		const hasLocationIntel = locationScore !== undefined;
		
		const markerIcon = L!.divIcon({
			className: 'custom-marker',
			html: `
				<div class="marker-pin ${isSelected ? 'selected' : ''} ${hasLocationIntel ? 'has-intelligence' : ''}" style="background-color: ${iconColor}">
					<div class="marker-price">${price}</div>
					${hasLocationIntel ? `<div class="marker-score">${Math.round(locationScore.overallScore)}</div>` : ''}
					<div class="marker-anchor"></div>
				</div>
			`,
			iconSize: iconSize as [number, number],
			iconAnchor: [iconSize[0] / 2, iconSize[1]],
			popupAnchor: [0, -iconSize[1]]
		});

		const marker = L!.marker([boat.latitude!, boat.longitude!], {
			icon: markerIcon
		});

		// Add popup with boat info and location intelligence
		const popupContent = `
			<div class="boat-popup">
				<h3>${boat.year || ''} ${boat.make || ''} ${boat.model || ''}</h3>
				<p class="price">${formatPrice(boat.price)}</p>
				<p class="location">${formatLocation(boat)}</p>
				${boat.lengthOverall ? `<p class="length">${boat.lengthOverall} ft</p>` : ''}
				${locationScore ? `
					<div class="location-intelligence">
						<div class="location-score">Location Score: <strong>${Math.round(locationScore.overallScore)}/100</strong></div>
						${locationScore.primaryFactors && locationScore.primaryFactors.length > 0 ? `<div class="location-strength">${locationScore.primaryFactors[0]}</div>` : ''}
					</div>
				` : ''}
				<div class="popup-buttons">
					<button type="button" class="view-details-btn" data-boat-id="${boat.id}">View Details</button>
					${showLocationIntelligence ? `<button type="button" class="travel-options-btn" data-boat-id="${boat.id}">Travel Options</button>` : ''}
				</div>
			</div>
		`;
		
		marker.bindPopup(popupContent);

		marker.on('popupopen', () => {
			setTimeout(() => {
				const viewDetailsBtn = document.querySelector(`.view-details-btn[data-boat-id="${boat.id}"]`);
				if (viewDetailsBtn) {
					viewDetailsBtn.addEventListener('click', (e) => {
						e.preventDefault();
						e.stopPropagation();
						handleViewBoatListing(boat);
					});
				}

				const travelBtn = document.querySelector(`.travel-options-btn[data-boat-id="${boat.id}"]`);
				if (travelBtn) {
					travelBtn.addEventListener('click', (e) => {
						e.preventDefault();
						e.stopPropagation();
						selectedBoatForTravel = boat;
						showTravelModal = true;
					});
				}
			}, 10);
		});

		// Event handlers
		marker.on('click', () => {
			if (onBoatSelect) {
				onBoatSelect(boat);
			}
		});

		marker.on('mouseover', () => {
			hoveredBoat = boat;
			if (onBoatHover) {
				onBoatHover(boat);
			}
		});

		marker.on('mouseout', () => {
			hoveredBoat = null;
			if (onBoatHover) {
				onBoatHover(null);
			}
		});

		return marker;
	}

	function getMarkerColor(price: number): string {
		if (price < 50000) return '#10b981'; // Green - affordable
		if (price < 200000) return '#3b82f6'; // Blue - moderate  
		if (price < 500000) return '#f59e0b'; // Orange - expensive
		return '#ef4444'; // Red - luxury
	}

	function getLocationScoreColor(score: number): string {
		if (score >= 80) return '#10b981'; // Green - excellent
		if (score >= 60) return '#3b82f6'; // Blue - good
		if (score >= 40) return '#f59e0b'; // Orange - fair
		return '#ef4444'; // Red - poor
	}

	function toggleLocationIntelligence() {
		showLocationIntelligence = !showLocationIntelligence;
		if (showLocationIntelligence) {
			loadLocationIntelligence();
		}
		updateMarkers();
	}

	function toggleMarketHotspots() {
		showMarketHotspots = !showMarketHotspots;
		updateMarkers();
		if (showMarketHotspots) {
			addHotspotMarkers();
		}
	}

	const formatPrice = (price: number) => formatPriceCompact(price);

	function formatLocation(boat: BoatListing): string {
		const parts = [boat.city, boat.state, boat.country].filter(Boolean);
		return parts.join(', ');
	}

	function toggleFullscreen() {
		isFullscreen = !isFullscreen;
		
		// Trigger map resize after DOM update
		setTimeout(() => {
			if (map) {
				map.invalidateSize();
			}
		}, 100);
	}

	function centerOnBoat(boat: BoatListing) {
		if (map && boat.latitude && boat.longitude) {
			map.setView([boat.latitude, boat.longitude], 12, {
				animate: true
			});
		}
	}

	function handleViewBoatListing(boat: BoatListing) {
		goto(`/app/boat-listings/${boat.id}`);
	}

	// Reactive updates
	$effect(() => {
		if (mapReady) {
			updateMarkers();
			if (showLocationIntelligence) {
				loadLocationIntelligence();
			}
		}
	});

	$effect(() => {
		if (selectedBoat && selectedBoat.latitude && selectedBoat.longitude) {
			centerOnBoat(selectedBoat);
		}
	});
</script>

<div 
	class="map-container {isFullscreen ? 'fullscreen' : ''}"
	style="height: {isFullscreen ? '100vh' : height}"
>
	<!-- Map Controls -->
	{#if showControls}
		<div class="map-controls">
			<Button
				onclick={toggleFullscreen}
				variant="outline"
				size="icon"
				class="map-control-btn"
				title={isFullscreen ? 'Exit fullscreen' : 'Enter fullscreen'}
			>
				{#if isFullscreen}
					<Minimize2 class="w-4 h-4" />
				{:else}
					<Maximize2 class="w-4 h-4" />
				{/if}
			</Button>

			<Button
				onclick={() => showBoatDetails = !showBoatDetails}
				variant="outline"
				size="icon"
				class="map-control-btn"
				title="Toggle boat details"
			>
				<Filter class="w-4 h-4" />
			</Button>

			{#if showLocationIntelligence}
				<Button
					onclick={toggleLocationIntelligence}
					variant="outline"
					size="icon"
					class="map-control-btn {showLocationIntelligence ? 'active' : ''}"
					title="Toggle location intelligence"
				>
					<Target class="w-4 h-4" />
				</Button>

				<Button
					onclick={toggleMarketHotspots}
					variant="outline"
					size="icon"
					class="map-control-btn {showMarketHotspots ? 'active' : ''}"
					title="Toggle market hotspots"
				>
					<Zap class="w-4 h-4" />
				</Button>
			{/if}
		</div>
	{/if}

	<!-- Map -->
	<div bind:this={mapContainer} class="map-element"></div>

	<!-- Listings without coordinates badge -->
	{#if missingCoordinatesCount > 0}
		<div
			class="missing-coords-badge"
			role="status"
			aria-live="polite"
			title="These listings are missing or have invalid coordinates and cannot be plotted on the map."
		>
			{missingCoordinatesCount} listing{missingCoordinatesCount === 1 ? '' : 's'} not shown on map
		</div>
	{/if}

	<!-- Boat Details Panel -->
	{#if showBoatDetails && hoveredBoat}
		<div class="boat-details-panel">
			<BoatCard
				boat={hoveredBoat}
				viewMode="list"
				onDetail={() => hoveredBoat && handleViewBoatListing(hoveredBoat)}
				locationScore={hoveredBoat.id != null ? locationScores.get(hoveredBoat.id) : undefined}
			/>
		</div>
	{/if}

	<!-- Loading State -->
	{#if !mapReady}
		<div class="map-loading">
			<div class="loading-spinner"></div>
			<p>Loading map...</p>
		</div>
	{/if}
</div>

<!-- Travel Options Modal -->
{#if showTravelModal && selectedBoatForTravel}
	<TravelOptionsModal
		isOpen={showTravelModal}
		onClose={() => {
			showTravelModal = false;
			selectedBoatForTravel = null;
		}}
		boatId={selectedBoatForTravel.id}
		boatTitle="{selectedBoatForTravel.year} {selectedBoatForTravel.make} {selectedBoatForTravel.model}"
		boatLocation={formatLocation(selectedBoatForTravel)}
		userLocation={userLocation}
	/>
{/if}

<style>
  @import './styles/interactive-map.css';
</style>
