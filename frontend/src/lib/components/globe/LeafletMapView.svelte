<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { formatPriceCompact } from '$lib/utils/boat';
  import { onMount } from 'svelte';
  import { browser } from '$app/environment';
  import type { BoatListing } from '$lib/types/boat';
  import {
    processCoordinates,
    getJitterRadiusForZoom,
    type ProcessedMarker
  } from '$lib/utils/coordinateJitter';
  import { colorForPrice } from './priceColor';
  import MapStatusOverlays from './leaflet-map/MapStatusOverlays.svelte';
  import MapExplorerPanel from './leaflet-map/MapExplorerPanel.svelte';
  import {
    buildBoatMarkerHtml,
    buildBoatPopupHtml,
    buildClusterIconHtml,
    buildLocationGroupMarkerHtml
  } from './leaflet-map/markerIcons';

  // Props
  interface Props {
    boats: BoatListing[];
    selectedBoat: BoatListing | null;
    showBoatPins: boolean;
    clusteringEnabled: boolean;
    cameraPosition: { lat: number; lng: number; zoom: number };
    isDarkMode?: boolean;
    slideOffset?: string;
    onBoatSelect: (boat: BoatListing) => void;
    onBoatHover: (boat: BoatListing | null) => void;
    onCameraChange: (pos: { lat: number; lng: number; zoom: number }) => void;
    onReady?: () => void;
    onMapReady?: (map: L.Map) => void;
    onLocationGroupClick?: (boats: BoatListing[], locationName: string) => void;
  }

  let {
    boats = [],
    selectedBoat = null,
    showBoatPins = true,
    clusteringEnabled = true,
    cameraPosition = { lat: 0, lng: 0, zoom: 3 },
    isDarkMode = true,
    slideOffset = '0px',
    onBoatSelect,
    onBoatHover,
    onCameraChange,
    onReady,
    onMapReady,
    onLocationGroupClick
  }: Props = $props();

  // State
  let mapContainer: HTMLDivElement;
  let map: L.Map | null = null;
  let L: typeof import('leaflet') | null = null;
  let tileLayer: L.TileLayer | null = null;
  let markerClusterGroup: L.LayerGroup | null = null;
  let markers: L.Marker[] = [];
  let mapReady = $state(false);
  let loading = $state(true);
  let tileError = $state(false);
  let initFailed = $state(false);
  let isProgrammaticMove = false;

  // User-controllable clustering override (Map Explorer panel toggle).
  // Initialized from the prop; once the user interacts, this drives behavior.
  // svelte-ignore state_referenced_locally
  let clusterToggle = $state(clusteringEnabled === true);
  // Maximum number of individual markers we will render when clustering is off.
  const INDIVIDUAL_MARKER_CAP = 500;
  // Effective clustering state used by all marker logic
  let effectiveClustering = $derived(clusteringEnabled && clusterToggle);
  // Number of boats with valid coords (for warning UI)
  let plottableCount = $derived(
    boats.filter(
      (b) =>
        b.latitude != null &&
        b.longitude != null &&
        Math.abs(b.latitude) <= 90 &&
        Math.abs(b.longitude) <= 180
    ).length
  );
  let showCapWarning = $derived(!effectiveClustering && plottableCount > INDIVIDUAL_MARKER_CAP);
  // Track the position used during initialization - don't copy cameraPosition here
  // as it might not have the updated value yet
  let lastExternalPosition: { lat: number; lng: number; zoom: number } | null = null;

  // React to external camera position changes (zoom buttons, reset)
  $effect(() => {
    if (mapReady && map && lastExternalPosition) {
      const posChanged =
        cameraPosition.lat !== lastExternalPosition.lat ||
        cameraPosition.lng !== lastExternalPosition.lng ||
        cameraPosition.zoom !== lastExternalPosition.zoom;

      if (posChanged) {
        isProgrammaticMove = true;
        map.setView([cameraPosition.lat, cameraPosition.lng], cameraPosition.zoom, {
          animate: true,
          duration: 0.5
        });
        lastExternalPosition = { ...cameraPosition };
        // Reset flag after animation
        setTimeout(() => {
          isProgrammaticMove = false;
        }, 600);
      }
    }
  });

  // React to theme changes - swap tile layer URL
  $effect(() => {
    if (mapReady && map && tileLayer) {
      const newUrl = isDarkMode
        ? 'https://{s}.basemaps.cartocdn.com/dark_all/{z}/{x}/{y}{r}.png'
        : 'https://{s}.basemaps.cartocdn.com/light_all/{z}/{x}/{y}{r}.png';
      tileLayer.setUrl(newUrl);
    }
  });

  onMount(() => {
    if (browser) {
      // Reset state for fresh mount
      mapReady = false;
      loading = true;
      tileError = false;
      initFailed = false;

      // Wait for next frame to ensure CSS is applied and layout is stable
      requestAnimationFrame(() => {
        // Additional delay for fixed positioning to settle
        setTimeout(() => {
          initializeMap();
        }, 150);
      });
    }

    return () => {
      if (map) {
        map.remove();
        map = null;
      }
      mapReady = false;
    };
  });

  async function initializeMap() {
    try {
      loading = true;
      tileError = false;

      // If container still has no dimensions, use viewport size
      if (!mapContainer) {
        logger.error('LeafletMapView: No mapContainer element');
        loading = false;
        initFailed = true;
        return;
      }

      let width = mapContainer.offsetWidth;
      let height = mapContainer.offsetHeight;

      // With fixed positioning, if dimensions are 0, force them using window
      if (width < 10 || height < 10) {
        const navbarHeight = 80;  // 5rem
        width = window.innerWidth;
        height = window.innerHeight - navbarHeight;

        // Set explicit dimensions on wrapper and container
        const wrapper = mapContainer.parentElement;
        if (wrapper) {
          wrapper.style.width = `${width}px`;
          wrapper.style.height = `${height}px`;
        }
        mapContainer.style.width = `${width}px`;
        mapContainer.style.height = `${height}px`;
      }

      // Dynamically import Leaflet (JS + CSS bundled by Vite, served under 'self' so CSP passes)
      const [leafletModule] = await Promise.all([
        import('leaflet'),
        import('leaflet/dist/leaflet.css'),
      ]);
      L = leafletModule.default;

      if (clusteringEnabled) {
        await Promise.all([
          import('leaflet.markercluster'),
          import('leaflet.markercluster/dist/MarkerCluster.css'),
          import('leaflet.markercluster/dist/MarkerCluster.Default.css'),
        ]);
      }

      // Clean up existing map if present
      if (map) {
        map.remove();
        map = null;
      }

      // Use the camera position from props
      const initLat = cameraPosition.lat;
      const initLng = cameraPosition.lng;
      const initZoom = cameraPosition.zoom;

      // Initialize map with camera position from parent
      map = L.map(mapContainer, {
        center: [initLat, initLng],
        zoom: initZoom,
        zoomControl: true,
        preferCanvas: true
      });

      // Track the initial position
      lastExternalPosition = { lat: initLat, lng: initLng, zoom: initZoom };

      // Add tile layer - use CARTO dark/light based on theme
      const tileUrl = isDarkMode
        ? 'https://{s}.basemaps.cartocdn.com/dark_all/{z}/{x}/{y}{r}.png'
        : 'https://{s}.basemaps.cartocdn.com/light_all/{z}/{x}/{y}{r}.png';

      tileLayer = L.tileLayer(tileUrl, {
        attribution: '&copy; <a href="https://carto.com/">CARTO</a>',
        maxZoom: 19,
        subdomains: 'abcd',
        crossOrigin: ''
      });

      tileLayer.on('tileerror', () => {
        tileError = true;
      });

      tileLayer.on('load', () => {
        tileError = false;
      });

      tileLayer.addTo(map);

      // Force map to recalculate size and redraw tiles
      requestAnimationFrame(() => {
        map?.invalidateSize(true);
      });

      // Initialize marker cluster group if enabled
      // Using zoom-based approach (no spiderfy) - industry standard UX
      if (clusteringEnabled && L.markerClusterGroup) {
        markerClusterGroup = L.markerClusterGroup({
          chunkedLoading: true,
          spiderfyOnMaxZoom: false,           // DISABLED - no spiderfy
          showCoverageOnHover: false,
          zoomToBoundsOnClick: true,          // ENABLED - native Leaflet zoom behavior
          maxClusterRadius: 40,               // Tighter radius — breaks dense clusters earlier
          disableClusteringAtZoom: 14,        // Show individual markers at zoom 14+
          animate: true,
          animateAddingMarkers: false,        // Don't animate adding to prevent conflicts
          removeOutsideVisibleBounds: true,   // Performance optimization
          iconCreateFunction: (cluster: { getChildCount: () => number; getAllChildMarkers: () => L.Marker[] }) => {
            const count = cluster.getChildCount();
            const childBoats = cluster.getAllChildMarkers().map((m: L.Marker) => (m.options as L.MarkerOptions & { boat: BoatListing }).boat);
            const avgPrice = childBoats.reduce((s: number, b: BoatListing) => s + (b.price || 0), 0) / childBoats.length;
            const { html, size } = buildClusterIconHtml(count, avgPrice, formatPrice);
            return L!.divIcon({
              html,
              className: 'leaflet-cluster-icon',
              iconSize: L!.point(size, size),
              iconAnchor: L!.point(size / 2, size / 2)
            });
          }
        });

        // No spiderfy event handlers needed - using native zoomToBoundsOnClick
        // Leaflet's markerCluster handles zoom automatically on cluster click

        map.addLayer(markerClusterGroup);
      }

      // Track camera changes (only for user-initiated moves)
      map.on('moveend', () => {
        if (!isProgrammaticMove) {
          const center = map!.getCenter();
          const zoom = map!.getZoom();
          const newPos = { lat: center.lat, lng: center.lng, zoom };
          lastExternalPosition = newPos;
          onCameraChange?.(newPos);
        }
      });

      // Listen for zoom changes to re-apply jittering when crossing threshold
      let lastZoom = initZoom;
      map.on('zoomend', () => {
        const newZoom = map!.getZoom();
        const disableClusteringZoom = 14;

        // Check if we crossed the clustering threshold
        const crossedThreshold =
          (lastZoom < disableClusteringZoom && newZoom >= disableClusteringZoom) ||
          (lastZoom >= disableClusteringZoom && newZoom < disableClusteringZoom);

        // Also update when zooming within the jittering zone (zoom affects jitter radius)
        const withinJitterZone = newZoom >= disableClusteringZoom && lastZoom >= disableClusteringZoom;
        const significantZoomChange = Math.abs(newZoom - lastZoom) >= 1;

        if (crossedThreshold || (withinJitterZone && significantZoomChange)) {
          updateMarkers();
        }

        lastZoom = newZoom;
      });

      mapReady = true;
      loading = false;

      // Force map to recalculate its size after container is fully rendered
      setTimeout(() => map?.invalidateSize(true), 100);
      setTimeout(() => map?.invalidateSize(true), 500);

      // Verify map is at correct position - if prop differs from where we initialized,
      // fly to the correct position (handles timing issues with props)
      setTimeout(() => {
        if (map && mapReady) {
          const currentCenter = map.getCenter();
          const currentZoom = map.getZoom();
          const targetLat = cameraPosition.lat;
          const targetLng = cameraPosition.lng;
          const targetZoom = cameraPosition.zoom;

          // Check if we're at the wrong position (using a small tolerance for floating point)
          const latDiff = Math.abs(currentCenter.lat - targetLat);
          const lngDiff = Math.abs(currentCenter.lng - targetLng);
          const zoomDiff = Math.abs(currentZoom - targetZoom);

          if (latDiff > 0.01 || lngDiff > 0.01 || zoomDiff > 0.5) {
            isProgrammaticMove = true;
            map.flyTo([targetLat, targetLng], targetZoom, { duration: 0.5 });
            lastExternalPosition = { lat: targetLat, lng: targetLng, zoom: targetZoom };
            setTimeout(() => { isProgrammaticMove = false; }, 600);
          }
        }
      }, 200);

      updateMarkers();

      // Notify parent that map is ready (for mode switching coordination)
      onReady?.();
      onMapReady?.(map);
    } catch (err) {
      logger.error('Failed to initialize Leaflet map:', err);
      loading = false;
      initFailed = true;
    }
  }

  // React to boats changes - uses deferred update pattern
  $effect(() => {
    if (mapReady && boats) {
      updateMarkers();
    }
  });

  // React to clustering toggle changes
  $effect(() => {
    // Track effectiveClustering reactively
    void effectiveClustering;
    if (mapReady) {
      updateMarkers();
    }
  });

  // React to showBoatPins changes
  $effect(() => {
    if (mapReady) {
      if (showBoatPins) {
        updateMarkers();
      } else {
        clearMarkers();
      }
    }
  });

  // ResizeObserver to handle container size changes - debounced
  $effect(() => {
    if (mapReady && map && mapContainer) {
      let resizeTimeout: ReturnType<typeof setTimeout> | null = null;

      const debouncedResize = () => {
        if (resizeTimeout) {
          clearTimeout(resizeTimeout);
        }
        resizeTimeout = setTimeout(() => {
          map?.invalidateSize(true);
        }, 200);
      };

      const observer = new ResizeObserver(() => {
        debouncedResize();
      });
      observer.observe(mapContainer);

      return () => {
        observer.disconnect();
        if (resizeTimeout) {
          clearTimeout(resizeTimeout);
        }
      };
    }
  });

  function clearMarkers() {
    if (markerClusterGroup) {
      markerClusterGroup.clearLayers();
    }
    // Also remove any markers added directly to map (when zoom >= 14)
    markers.forEach((marker) => {
      if (map?.hasLayer(marker)) {
        map.removeLayer(marker);
      }
    });
    markers = [];
  }

  // Marker update with jittering support for co-located boats
  // When zoom is high enough (14+), apply jittering to separate overlapping markers
  function updateMarkers() {
    if (!map || !L || !mapReady || !showBoatPins) return;

    clearMarkers();

    const boatsWithCoords = boats.filter((boat) =>
      boat.latitude != null && boat.longitude != null &&
      Math.abs(boat.latitude) <= 90 && Math.abs(boat.longitude) <= 180
    );

    if (boatsWithCoords.length === 0) return;

    const currentZoom = map.getZoom();
    const disableClusteringZoom = 14;

    // If user has toggled clustering off, render individual markers up to the cap.
    if (!effectiveClustering) {
      const capped = boatsWithCoords.slice(0, INDIVIDUAL_MARKER_CAP);
      capped.forEach((boat) => {
        const marker = createBoatMarker(boat);
        markers.push(marker);
        marker.addTo(map!);
      });
      return;
    }

    // If zoom is high enough (clustering disabled), apply jittering for co-located boats
    if (currentZoom >= disableClusteringZoom) {
      // Convert zoom to altitude-like value for the jitter algorithm
      const altitude = 49 / (currentZoom * currentZoom);
      const processedMarkers = processCoordinates(boatsWithCoords, altitude, true);

      processedMarkers.forEach((pm: ProcessedMarker) => {
        if (pm.type === 'location-group') {
          const marker = createLocationGroupMarker(pm);
          markers.push(marker);
          marker.addTo(map!);
        } else {
          // Individual or jittered boat
          const marker = createBoatMarker(pm.boat!, pm.lat, pm.lng);
          markers.push(marker);
          marker.addTo(map!);
        }
      });
    } else {
      // Normal clustering mode - pass boats directly to cluster group
      boatsWithCoords.forEach((boat) => {
        const marker = createBoatMarker(boat);
        markers.push(marker);

        if (markerClusterGroup && effectiveClustering) {
          markerClusterGroup.addLayer(marker);
        } else {
          marker.addTo(map!);
        }
      });
    }
  }

  // Create a location group marker for 9+ boats at same location
  function createLocationGroupMarker(pm: ProcessedMarker): L.Marker {
    if (!L) throw new Error('Leaflet not loaded');
    const { html, size } = buildLocationGroupMarkerHtml(pm);
    const firstBoat = pm.boats?.[0];

    const markerIcon = L.divIcon({
      className: 'leaflet-location-group-icon',
      html,
      iconSize: L.point(size, size),
      iconAnchor: L.point(size / 2, size / 2)
    });

    const marker = L.marker([pm.lat, pm.lng], {
      icon: markerIcon,
      boats: pm.boats
    } as L.MarkerOptions & { boats: BoatListing[] });

    marker.on('click', () => {
      if (pm.boats && onLocationGroupClick) {
        const locName = firstBoat?.city
          ? `${firstBoat.city}${firstBoat.country ? `, ${firstBoat.country}` : ''}`
          : 'This Location';
        onLocationGroupClick(pm.boats, locName);
      }
    });

    return marker;
  }

  // Create a boat marker with optional jittered position
  function createBoatMarker(boat: BoatListing, jitteredLat?: number, jitteredLng?: number): L.Marker {
    if (!L) throw new Error('Leaflet not loaded');
    const isSelected = selectedBoat?.id === boat.id;
    const { html, size } = buildBoatMarkerHtml(boat, isSelected);

    const markerIcon = L.divIcon({
      className: 'leaflet-boat-icon',
      html,
      iconSize: L.point(size, size),
      iconAnchor: L.point(size / 2, size / 2)
    });

    const lat = jitteredLat ?? boat.latitude!;
    const lng = jitteredLng ?? boat.longitude!;

    const marker = L.marker([lat, lng], {
      icon: markerIcon,
      boat
    } as L.MarkerOptions & { boat: BoatListing });

    marker.bindPopup(buildBoatPopupHtml(boat, formatPrice), { className: 'custom-popup' });

    marker.on('click', () => onBoatSelect?.(boat));
    marker.on('mouseover', () => onBoatHover?.(boat));
    marker.on('mouseout', () => onBoatHover?.(null));

    return marker;
  }

  const formatPrice = (price: number) => formatPriceCompact(price);
</script>

<div class="leaflet-map-wrapper">
  <div bind:this={mapContainer} class="leaflet-map-container"></div>

  {#if clusteringEnabled && mapReady}
    <MapExplorerPanel
      {clusterToggle}
      {showCapWarning}
      individualMarkerCap={INDIVIDUAL_MARKER_CAP}
      {plottableCount}
      onClusterToggleChange={(next) => (clusterToggle = next)}
    />
  {/if}

  <MapStatusOverlays
    {loading}
    {initFailed}
    {tileError}
    onRetry={() => {
      initFailed = false;
      tileError = false;
      loading = false;
    }}
  />
</div>

<style>
  .leaflet-map-wrapper {
    /* Use fixed positioning to guarantee full coverage below navbar (80px / 5rem) */
    position: fixed;
    top: 5rem;  /* 80px navbar height */
    left: 0;
    right: 0;
    bottom: 0;
    z-index: 1;
  }

  /* Map container fills wrapper */
  .leaflet-map-container {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    background: radial-gradient(ellipse at center, hsl(210 40% 96%) 0%, hsl(210 40% 90%) 100%);
  }

  /* Dark mode background */
  :global(.dark) .leaflet-map-container {
    background: radial-gradient(ellipse at center, #1e293b 0%, #0f172a 100%);
  }

  /* Leaflet marker overrides */
  :global(.leaflet-boat-icon) {
    background: transparent !important;
    border: none !important;
  }

  :global(.leaflet-cluster-icon) {
    background: transparent !important;
    border: none !important;
  }

  /* Popup styling - Light mode */
  :global(.custom-popup .leaflet-popup-content-wrapper) {
    background: hsl(var(--popover) / 0.98);
    backdrop-filter: blur(12px);
    border-radius: 12px;
    padding: 0;
    box-shadow: 0 8px 32px rgba(0, 0, 0, 0.15), 0 0 0 1px hsl(var(--border));
  }

  /* Popup styling - Dark mode */
  :global(.dark .custom-popup .leaflet-popup-content-wrapper) {
    background: rgba(15, 23, 42, 0.95);
    box-shadow: 0 8px 32px rgba(0, 0, 0, 0.4), 0 0 0 1px rgba(14, 165, 233, 0.2);
  }

  :global(.custom-popup .leaflet-popup-content) {
    margin: 0;
  }

  :global(.custom-popup .leaflet-popup-tip) {
    background: hsl(var(--popover));
  }

  :global(.dark .custom-popup .leaflet-popup-tip) {
    background: rgba(15, 23, 42, 0.95);
  }

  :global(.leaflet-boat-popup) {
    min-width: 180px;
  }

  :global(.leaflet-boat-popup img) {
    width: 100%;
    height: 80px;
    object-fit: cover;
    border-radius: 12px 12px 0 0;
  }

  :global(.leaflet-boat-popup .popup-content) {
    padding: 10px;
  }

  /* Light mode popup text */
  :global(.leaflet-boat-popup .boat-title) {
    color: hsl(var(--foreground));
    font-weight: 600;
    font-size: 13px;
    margin-bottom: 4px;
  }

  :global(.leaflet-boat-popup .boat-price) {
    color: hsl(var(--primary));
    font-weight: 700;
    font-size: 15px;
  }

  :global(.leaflet-boat-popup .boat-location) {
    color: hsl(var(--muted-foreground));
    font-size: 11px;
    margin-top: 4px;
  }

  /* Cluster marker styling */
  :global(.cluster-marker) {
    cursor: pointer;
    position: relative;
    display: flex;
    align-items: center;
    justify-content: center;
  }

  :global(.cluster-circle) {
    width: 100%;
    height: 100%;
    border-radius: 50%;
    display: flex;
    align-items: center;
    justify-content: center;
    box-shadow: 0 4px 12px rgba(0, 0, 0, 0.3);
    border: 2px solid rgba(255, 255, 255, 0.8);
    transition: transform 0.2s ease, box-shadow 0.2s ease;
  }

  :global(.cluster-marker:hover .cluster-circle) {
    transform: scale(1.15);
    box-shadow: 0 0 20px rgba(255, 255, 255, 0.5);
  }

  :global(.cluster-count) {
    color: white;
    font-weight: 700;
    font-size: 12px;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.5);
  }

  :global(.cluster-ring) {
    position: absolute;
    inset: -3px;
    border: 2px solid currentColor;
    border-radius: 50%;
    opacity: 0.4;
  }

  :global(.pulse-ring) {
    animation: pulse 2s ease-in-out infinite;
  }

  @keyframes pulse {
    0%, 100% { transform: scale(1); opacity: 0.4; }
    50% { transform: scale(1.15); opacity: 0.15; }
  }

  /* Cluster tooltip - Light mode */
  :global(.cluster-tooltip) {
    position: absolute;
    bottom: 100%;
    left: 50%;
    transform: translateX(-50%) translateY(-8px) scale(0.9);
    background: hsl(var(--popover));
    color: hsl(var(--popover-foreground));
    padding: 6px 10px;
    border-radius: 6px;
    font-size: 11px;
    white-space: nowrap;
    opacity: 0;
    transition: all 0.2s ease;
    pointer-events: none;
    z-index: 1000;
    box-shadow: 0 4px 12px rgba(0, 0, 0, 0.15);
  }

  /* Cluster tooltip - Dark mode */
  :global(.dark .cluster-tooltip) {
    background: rgba(0, 0, 0, 0.9);
    color: white;
    box-shadow: 0 4px 12px rgba(0, 0, 0, 0.4);
  }

  :global(.cluster-marker:hover .cluster-tooltip) {
    opacity: 1;
    transform: translateX(-50%) translateY(-8px) scale(1);
  }

  /* Location group marker styles (9+ boats at same location) */
  :global(.leaflet-location-group-icon) {
    background: transparent !important;
    border: none !important;
  }

  :global(.location-group-marker) {
    position: relative;
    cursor: pointer;
    display: flex;
    align-items: center;
    justify-content: center;
  }

  :global(.location-group-icon) {
    width: 100%;
    height: 100%;
    border-radius: 12px;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 2px;
    box-shadow: 0 4px 16px rgba(0, 0, 0, 0.4);
    border: 2px solid rgba(255, 255, 255, 0.9);
    transition: transform 0.2s ease, box-shadow 0.2s ease;
  }

  :global(.location-group-marker:hover .location-group-icon) {
    transform: scale(1.1);
    box-shadow: 0 0 24px rgba(255, 255, 255, 0.5);
  }

  :global(.location-group-icon .pin-icon) {
    width: 16px;
    height: 16px;
  }

  :global(.location-group-icon .location-count) {
    color: white;
    font-weight: 700;
    font-size: 11px;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.5);
  }

  :global(.location-pulse-ring) {
    position: absolute;
    inset: -4px;
    border: 2px solid rgba(255, 255, 255, 0.4);
    border-radius: 16px;
    animation: location-pulse 2.5s ease-in-out infinite;
  }

  @keyframes location-pulse {
    0%, 100% { transform: scale(1); opacity: 0.4; }
    50% { transform: scale(1.2); opacity: 0.1; }
  }

  :global(.location-tooltip) {
    position: absolute;
    bottom: 100%;
    left: 50%;
    transform: translateX(-50%) translateY(-10px) scale(0.9);
    background: rgba(0, 0, 0, 0.95);
    color: white;
    padding: 8px 12px;
    border-radius: 8px;
    font-size: 12px;
    white-space: nowrap;
    opacity: 0;
    transition: all 0.2s ease;
    pointer-events: none;
    z-index: 1000;
    box-shadow: 0 4px 16px rgba(0, 0, 0, 0.5);
    text-align: center;
    line-height: 1.4;
  }

  :global(.location-tooltip .tap-hint) {
    color: rgba(255, 255, 255, 0.5);
    font-size: 10px;
  }

  :global(.location-group-marker:hover .location-tooltip) {
    opacity: 1;
    transform: translateX(-50%) translateY(-10px) scale(1);
  }

  /* Boat marker styles */
  :global(.boat-marker) {
    position: relative;
    cursor: pointer;
    transition: transform 0.2s ease;
    filter: drop-shadow(0 2px 4px rgba(0, 0, 0, 0.3));
  }

  :global(.boat-marker:hover) {
    transform: scale(1.15);
    filter: drop-shadow(0 4px 8px rgba(0, 0, 0, 0.4));
    z-index: 300 !important;
  }

  :global(.boat-marker.selected) {
    transform: scale(1.2);
    z-index: 350 !important;
  }

  :global(.boat-marker .marker-icon) {
    display: block;
  }

  :global(.boat-marker.marker-premium) {
    filter: drop-shadow(0 0 8px rgba(234, 179, 8, 0.6));
  }

  :global(.boat-marker .premium-ring) {
    position: absolute;
    inset: -4px;
    border: 2px solid #eab308;
    border-radius: 50%;
    animation: premium-pulse 2s ease-in-out infinite;
  }

  @keyframes premium-pulse {
    0%, 100% { opacity: 0.6; transform: scale(1); }
    50% { opacity: 0.3; transform: scale(1.1); }
  }

  :global(.boat-marker .price-drop-badge) {
    position: absolute;
    top: -4px;
    right: -4px;
    background: #22c55e;
    color: white;
    font-size: 8px;
    font-weight: bold;
    padding: 1px 3px;
    border-radius: 4px;
    box-shadow: 0 1px 2px rgba(0, 0, 0, 0.3);
  }
</style>
