<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { goto } from '$app/navigation';
  import { formatPriceCompact } from '$lib/utils/boat';
  import type L from 'leaflet';
  import { Globe, Filter, Search } from '@lucide/svelte';
  import { boatStore } from '../stores/boatStore.svelte';
  import { filterStore } from '../stores/filterStore.svelte';
  import { notifications } from '../stores/toastStore.svelte';
  import { apiService } from '../services/apiService';
  import type { BoatListing } from '../types/boat';
  import BoatPopup from './common/BoatPopup.svelte';
  import FilterPanel from './common/FilterPanel.svelte';
  import FilterChips from './filters/FilterChips.svelte';
  import MarketHotspotsOverlay from './location/MarketHotspotsOverlay.svelte';
  import LeafletMapView from './globe/LeafletMapView.svelte';
  import LocationBoatList from './globe/LocationBoatList.svelte';
  import PriceLegend from './globe/explorer/PriceLegend.svelte';
  import HoverTooltip from './globe/explorer/HoverTooltip.svelte';
  import MapControls from './globe/explorer/MapControls.svelte';

  let showBoatPins = $state(true);
  let showSettings = $state(false);
  let showLayers = $state(false);
  let filterPanelOpen = $state(false);

  let showMarketHotspots = $state(true);
  let selectedBoat = $state<BoatListing | null>(null);
  let hoveredBoat = $state<BoatListing | null>(null);

  // Location popup state (for 9+ boats at same location)
  let locationPopupOpen = $state(false);
  let locationPopupBoats = $state<BoatListing[]>([]);
  let locationPopupName = $state('');

  // Mouse position for hover tooltip
  let mouseX = $state(0);
  let mouseY = $state(0);

  // Clustering state
  let clusteringEnabled = $state(true);

  // Leaflet map state
  let leafletCameraPosition = $state({ lat: 20, lng: -40, zoom: 3 });
  let leafletMapInstance = $state<L.Map | null>(null);
  let leafletMapReady = $state(false);

  // Loading and error states
  let loading = $state(true);
  let error = $state<string | null>(null);

  // Controls visible when map is ready
  let controlsVisible = $derived(leafletMapReady || !loading);

  // Ensure filterStore is in listings mode for the globe explorer
  $effect(() => {
    if (filterStore.state.mode !== 'listings') {
      filterStore.setMode('listings');
    }
  });

  $effect(() => {
    let mounted = true;

    const init = async () => {
      try {
        await loadBoatData();
      } catch (err: unknown) {
        if (mounted) {
          error = err instanceof Error ? err.message : 'Unknown error occurred';
          logger.error('Map initialization error:', err);
        }
      }
    };

    init();

    return () => {
      mounted = false;
    };
  });

  async function loadBoatData() {
    try {
      loading = true;
      error = null;

      // Use filterStore's converted request format but override pageSize
      // to load all listings for the globe map (not just the default 20)
      const searchRequest = { ...filterStore.toListingSearchRequest, pageSize: 500 };
      const response = await apiService.searchBoatListings(searchRequest);

      if (response.success && response.data) {
        const items = (response.data as { items?: BoatListing[] }).items || [];
        boatStore.setBoats(items);
      } else {
        error = response.error || 'Failed to load boat data';
      }
    } catch (err) {
      logger.error('Failed to load boat data:', err);
      error = 'Failed to load boat data. Please try refreshing the page.';
    } finally {
      loading = false;
    }
  }

  function closeLocationPopup(): void {
    locationPopupOpen = false;
    locationPopupBoats = [];
    locationPopupName = '';
  }

  // Handle boat selection from location popup
  function handleLocationPopupBoatSelect(boat: BoatListing): void {
    closeLocationPopup();
    selectBoat(boat);
  }

  const formatPrice = (price: number) => formatPriceCompact(price);

  function selectBoat(boat: BoatListing): void {
    selectedBoat = boat;
    hoveredBoat = null;
  }

  function handleViewFullDetails(): void {
    if (selectedBoat) {
      boatStore.setSelectedBoat(selectedBoat);
      window.location.href = `/app/boat-listings/${selectedBoat.id}`;
    }
  }

  function handleToggleFavorite(): void {
    if (selectedBoat) {
      boatStore.toggleFavorite(selectedBoat.id);
    }
  }

  function handleAddToComparison(): void {
    if (!selectedBoat) return;
    const already = boatStore.comparisonBoats.some(b => b.id === selectedBoat!.id);
    if (already) {
      goto('/app/comparison');
      return;
    }
    boatStore.addToComparison(selectedBoat);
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

  function toggleBoatVisibility(): void {
    showBoatPins = !showBoatPins;
  }

  function resetView(): void {
    leafletCameraPosition = { lat: 20, lng: -40, zoom: 3 };
    selectedBoat = null;
  }

  function zoomIn(): void {
    leafletCameraPosition = {
      ...leafletCameraPosition,
      zoom: Math.min(18, leafletCameraPosition.zoom + 1)
    };
  }

  function zoomOut(): void {
    leafletCameraPosition = {
      ...leafletCameraPosition,
      zoom: Math.max(1, leafletCameraPosition.zoom - 1)
    };
  }

  function toggleSettings(): void {
    showSettings = !showSettings;
  }

  function toggleLayersPanel(): void {
    showLayers = !showLayers;
  }

  function handleLeafletCameraChange(pos: { lat: number; lng: number; zoom: number }) {
    leafletCameraPosition = pos;
  }

  function clearFilter(chipId: string) {
    filterStore.removeFilter(chipId);
    loadBoatData();
  }

  function clearAllFilters() {
    filterStore.resetFilters();
    loadBoatData();
  }

  // Filter by price range (for interactive legend)
  async function filterByPriceRange(min: number, max: number | null) {
    filterStore.setFilters({
      priceRange: [min, max || filterStore.defaults.priceRange[1]] as [number, number]
    });
    await loadBoatData();
  }

  function handleMouseMove(e: MouseEvent) {
    mouseX = e.clientX;
    mouseY = e.clientY;
  }

</script>

<div
  class="relative w-full h-full bg-gradient-to-b from-aqua-900 via-ocean-900 to-sunset-900 overflow-hidden"
  onmousemove={handleMouseMove}
  role="application"
>
  <!-- 2D Leaflet Map View -->
  <div class="absolute inset-0 z-[1]">
    <LeafletMapView
      boats={(boatStore.boatListings || []).filter(b => b.latitude != null && b.longitude != null)}
      {selectedBoat}
      {showBoatPins}
      {clusteringEnabled}
      cameraPosition={leafletCameraPosition}
      isDarkMode={typeof document !== 'undefined' && document.documentElement.classList.contains('dark')}
      onBoatSelect={selectBoat}
      onBoatHover={(boat) => { hoveredBoat = boat; }}
      onCameraChange={handleLeafletCameraChange}
      onReady={() => {
        leafletMapReady = true;
      }}
      onMapReady={(map) => {
        leafletMapInstance = map;
      }}
      onLocationGroupClick={(boats, name) => {
        locationPopupBoats = boats;
        locationPopupName = name;
        locationPopupOpen = true;
      }}
    />

    <!-- Market Hotspots Overlay -->
    {#if showMarketHotspots && leafletMapInstance}
      <MarketHotspotsOverlay
        mapInstance={leafletMapInstance}
        showControls={false}
        autoRefresh={true}
        refreshInterval={15}
      />
    {/if}
  </div>

  <!-- Floating Controls - top-24 to account for 80px navbar -->
  {#if controlsVisible}
    <MapControls
      showBoatPins={showBoatPins}
      showSettings={showSettings}
      showLayers={showLayers}
      showMarketHotspots={showMarketHotspots}
      clusteringEnabled={clusteringEnabled}
      zoom={leafletCameraPosition.zoom}
      onToggleBoats={toggleBoatVisibility}
      onResetView={resetView}
      onZoomIn={zoomIn}
      onZoomOut={zoomOut}
      onToggleSettings={toggleSettings}
      onToggleLayers={toggleLayersPanel}
      onToggleClustering={() => { clusteringEnabled = !clusteringEnabled; }}
      onToggleMarketHotspots={() => { showMarketHotspots = !showMarketHotspots; }}
    />
  {/if}
  <!-- Info Panel - top-24 to account for 80px navbar, hidden when filter panel is open -->
  {#if controlsVisible && !filterPanelOpen}
    <div class="fixed top-24 right-4 z-[200]">
      <div class="card-glass p-4 max-w-sm">
        <div class="flex items-center justify-between mb-3">
          <h3 class="text-lg font-semibold text-white maritime-font">
            <Globe class="inline w-5 h-5 mr-2" />
            Map Explorer
          </h3>
          <button type="button"
            onclick={() => filterPanelOpen = !filterPanelOpen}
            class="p-2 rounded-lg bg-ocean-800/40 hover:bg-ocean-700/60 transition-colors"
            aria-label="Toggle filter panel"
          >
            <Filter class="w-4 h-4 text-white" />
          </button>
        </div>

        <div class="space-y-2 text-sm text-white/90">
          <div class="flex justify-between">
            <span>Total Boats:</span>
            <span class="font-semibold text-ocean-300">{(boatStore.boatListings || []).length.toLocaleString()}</span>
          </div>
          <div class="flex justify-between">
            <span>On Map:</span>
            <span class="font-semibold text-ocean-300">
              {(boatStore.boatListings || []).filter(b => b.latitude != null && b.longitude != null).length.toLocaleString()}
            </span>
          </div>
          <div class="flex justify-between">
            <span>Markers:</span>
            <span class="font-semibold text-ocean-300">
              {showBoatPins ? 'Visible' : 'Hidden'}
            </span>
          </div>
          <div class="flex justify-between">
            <span>Zoom Level:</span>
            <span class="font-semibold text-ocean-300">{leafletCameraPosition.zoom}</span>
          </div>
        </div>

        {#if hoveredBoat}
          <div class="mt-4 pt-3 border-t border-white/20">
            <div class="text-sm text-white/90">
              <div class="font-semibold text-white">
                {hoveredBoat.year} {hoveredBoat.make} {hoveredBoat.model}
              </div>
              <div class="text-ocean-300">{formatPrice(hoveredBoat.price)}</div>
              <div class="text-xs text-white/70">
                {hoveredBoat.city}{hoveredBoat.state ? `, ${hoveredBoat.state}` : ''}{hoveredBoat.country ? `, ${hoveredBoat.country}` : ''}
              </div>
            </div>
          </div>
        {/if}
      </div>

      <!-- Active Filter Chips - inside the positioned container -->
      {#if filterStore.filterCount > 0}
        <div class="card-glass p-3 mt-3 max-w-sm">
          <div class="flex items-center justify-between mb-2">
            <h5 class="text-xs font-semibold text-white/70">Active Filters</h5>
            <button type="button"
              onclick={clearAllFilters}
              class="text-xs text-red-400 hover:text-red-300 transition-colors"
            >
              Clear All
            </button>
          </div>
          <FilterChips
            mode="listings"
            onRemove={(chipId) => { filterStore.removeFilter(chipId); loadBoatData(); }}
            onClearAll={clearAllFilters}
            showClearAll={false}
            size="sm"
          />
        </div>
      {/if}
    </div>
  {/if}

  <!-- Floating Hover Tooltip -->
  {#if hoveredBoat && controlsVisible}
    <HoverTooltip boat={hoveredBoat} {mouseX} {mouseY} />
  {/if}

  <!-- Legend -->
  {#if controlsVisible && showBoatPins}
    <PriceLegend onFilterByPrice={filterByPriceRange} />
  {/if}

  <!-- Boat Count -->
  {#if controlsVisible}
    <div class="fixed bottom-16 right-4 z-[200]">
      <div class="card-glass px-4 py-2">
        <div class="text-sm text-white/90">
          <span class="text-ocean-300 font-bold text-lg">{(boatStore.boatListings || []).length}</span>
          <span class="ml-1">sailboats worldwide</span>
        </div>
      </div>
    </div>
  {/if}

  <!-- Filter Panel - slides in from right -->
  {#if filterPanelOpen}
    <!-- Backdrop to close on click-outside -->
    <!-- svelte-ignore a11y_no_static_element_interactions -->
    <div
      class="fixed inset-0 z-[250]"
      onclick={() => filterPanelOpen = false}
      onkeydown={(e) => { if (e.key === 'Escape') filterPanelOpen = false; }}
    ></div>
  {/if}
  <div
    class="fixed top-20 bottom-0 right-0 w-80 z-[300] transition-transform duration-300 ease-out overflow-y-auto"
    style="transform: translateX({filterPanelOpen ? '0' : '100%'})"
  >
    <FilterPanel
      bind:open={filterPanelOpen}
      onFilterChange={() => loadBoatData()}
      onclose={() => filterPanelOpen = false}
    />
  </div>

  <!-- Boat Popup -->
  {#if selectedBoat}
    <div class="absolute inset-0 z-[500] pointer-events-none">
      <BoatPopup
        boat={selectedBoat}
        onclose={() => selectedBoat = null}
        onviewdetails={handleViewFullDetails}
        onaddtocomparison={handleAddToComparison}
        ontogglefavorite={handleToggleFavorite}
      />
    </div>
  {/if}

  <!-- Location Boat List Popup (for 9+ boats at same location) -->
  <LocationBoatList
    boats={locationPopupBoats}
    locationName={locationPopupName}
    isOpen={locationPopupOpen}
    onClose={closeLocationPopup}
    onBoatSelect={handleLocationPopupBoatSelect}
    onBoatHover={(boat) => { hoveredBoat = boat; }}
  />

  <!-- Loading overlay for data refresh -->
  {#if boatStore.boatListings && boatStore.boatListings.length === 0 && !loading}
    <div class="absolute inset-0 flex items-center justify-center bg-aqua-900/50 backdrop-blur-sm z-[50]">
      <div class="text-center text-white">
        <Search class="w-16 h-16 mx-auto mb-4 text-ocean-400" />
        <h3 class="text-xl font-semibold mb-2">No Boats Found</h3>
        <p class="text-aqua-300 mb-4">Try adjusting your search filters</p>
        <button type="button" 
          onclick={() => filterPanelOpen = true}
          class="btn-primary"
        >
          Open Filters
        </button>
      </div>
    </div>
  {/if}
</div>

<style>
  /* Card glass - glassmorphism effect for floating controls */
  .card-glass {
    background: rgba(15, 23, 42, 0.85);
    backdrop-filter: blur(12px);
    -webkit-backdrop-filter: blur(12px);
    border: 1px solid rgba(14, 165, 233, 0.2);
    border-radius: 12px;
    box-shadow: 0 8px 32px rgba(0, 0, 0, 0.3);
    pointer-events: auto;
  }

  .card-glass button {
    position: relative;
    z-index: 1;
  }

  .maritime-font {
    font-family: 'Cal Sans', 'Inter', sans-serif;
  }
</style>
