<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import type L from 'leaflet';
  import { TrendingUp, TrendingDown, MapPin, Eye, EyeOff, Settings, Filter, Info, Activity, Target, Zap, AlertCircle, RefreshCw } from '@lucide/svelte';
  import { onMount, onDestroy } from 'svelte';
  import apiService from '$lib/services/apiService';
  import type { MarketHotspotDto } from '$lib/types/locationIntelligence';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import * as Popover from '$lib/components/ui/popover';
  import * as Select from '$lib/components/ui/select';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import { cn } from '$lib/utils';
  import { formatPrice } from '$lib/types/boat';
  import { focusTrap } from '$lib/actions/focusTrap';

  interface Props {
    mapInstance?: L.Map; // Leaflet map instance
    userLocation?: { lat: number; lon: number } | null;
    showControls?: boolean;
    autoRefresh?: boolean;
    refreshInterval?: number; // minutes
  }

  let { 
    mapInstance, 
    userLocation = null, 
    showControls = true,
    autoRefresh = true,
    refreshInterval = 15 
  }: Props = $props();

  let hotspots = $state<MarketHotspotDto[]>([]);
  let isLoading = $state(false);
  let error = $state<string | null>(null);
  let isVisible = $state(true);
  let selectedHotspot = $state<MarketHotspotDto | null>(null);
  
  let filters = $state({
    maxDistance: 500,
    minDemandScore: 0,
    marketType: 'all', // 'all', 'hot', 'balanced', 'buyers'
    showOnlyNearby: false
  });

  let refreshTimer: number | undefined;
  let markers: (L.CircleMarker | { hotspot: MarketHotspotDto; addTo: () => void; remove: () => void })[] = [];
  let heatmapLayer: L.Layer | null = null;

  onMount(() => {
    loadMarketHotspots();
    if (autoRefresh && refreshInterval > 0) {
      startAutoRefresh();
    }
  });

  onDestroy(() => {
    clearAutoRefresh();
    clearMarkers();
  });

  function startAutoRefresh() {
    refreshTimer = window.setInterval(() => {
      loadMarketHotspots();
    }, refreshInterval * 60 * 1000);
  }

  function clearAutoRefresh() {
    if (refreshTimer) {
      clearInterval(refreshTimer);
      refreshTimer = undefined;
    }
  }

  async function loadMarketHotspots() {
    isLoading = true;
    error = null;

    try {
      // Keys must match GetMarketHotspotsRequest (latitude/longitude/radiusMiles)
      // — the old userLat/userLon/maxDistance keys were silently dropped, so the
      // backend never distance-filtered hotspots to the user.
      const params: { latitude?: number; longitude?: number; radiusMiles?: number } = {};
      if (userLocation) {
        params.latitude = userLocation.lat;
        params.longitude = userLocation.lon;
      }
      if (filters.maxDistance !== 500) {
        params.radiusMiles = filters.maxDistance;
      }

      const response = await apiService.getMarketHotspots(params);

      if (response.success && response.data) {
        hotspots = response.data.items ?? [];
        updateMapOverlay();
      } else {
        error = response.error || 'Failed to load market hotspots';
      }
    } catch (err) {
      logger.error('Error loading market hotspots:', err);
      error = err instanceof Error ? err.message : 'Failed to load market hotspots';
    } finally {
      isLoading = false;
    }
  }

  function updateMapOverlay() {
    if (!mapInstance || !isVisible) return;

    clearMarkers();
    
    const filteredHotspots = getFilteredHotspots();
    
    filteredHotspots.forEach(hotspot => {
      if (hotspot.latitude && hotspot.longitude) {
        const marker = createHotspotMarker(hotspot);
        markers.push(marker);
        marker.addTo(mapInstance);
      }
    });
  }

  function createHotspotMarker(hotspot: MarketHotspotDto) {
    // Get Leaflet from window (loaded by LeafletMapView)
    const L = window.L;
    if (!L || !mapInstance) {
      logger.warn('Leaflet not available for hotspot marker creation');
      return {
        hotspot,
        addTo: () => {},
        remove: () => {}
      };
    }

    const color = getHotspotColor(hotspot.marketType || 'standard');
    // Size by the real 0-100 demand score. The old code did
    // Number(hotspot.activityLevel) — but activityLevel is a string label
    // ("high"/"medium"/"low"), so it was always NaN → every marker the same size.
    const size = getHotspotSize(hotspot.demandScore);

    const marker = L.circleMarker([hotspot.latitude, hotspot.longitude], {
      radius: size,
      color: color,
      fillColor: color,
      fillOpacity: 0.6,
      weight: 2,
      className: 'hotspot-marker'
    });

    marker.bindPopup(createPopupContent(hotspot), {
      className: 'hotspot-popup',
      maxWidth: 280
    });

    marker.bindTooltip(`${hotspot.location}: ${hotspot.marketType}`, {
      permanent: false,
      direction: 'top',
      className: 'hotspot-tooltip'
    });

    // Click handler to show details modal
    marker.on('click', () => {
      selectedHotspot = hotspot;
    });

    return marker;
  }

  function createPopupContent(hotspot: MarketHotspotDto): string {
    const activity = hotspot.activityLevel
      ? hotspot.activityLevel.charAt(0).toUpperCase() + hotspot.activityLevel.slice(1)
      : '—';
    // No "View Details" button here: it used an inline onclick calling a
    // component-local function not in global scope (ReferenceError on click),
    // and was redundant — clicking the marker already opens the details modal.
    return `
      <div class="p-3 min-w-64">
        <h4 class="font-semibold mb-2">${hotspot.location}</h4>
        <div class="space-y-2 text-sm">
          <div class="flex justify-between">
            <span>Market Type:</span>
            <span class="font-medium">${hotspot.marketType ?? '—'}</span>
          </div>
          <div class="flex justify-between">
            <span>Activity:</span>
            <span class="font-medium">${activity}</span>
          </div>
          <div class="flex justify-between">
            <span>Demand:</span>
            <span class="font-medium">${Math.round(hotspot.demandScore)}/100</span>
          </div>
          <div class="flex justify-between">
            <span>Avg Price:</span>
            <span class="font-medium">${formatPrice(hotspot.averagePrice)}</span>
          </div>
          <div class="flex justify-between">
            <span>Listings:</span>
            <span class="font-medium">${hotspot.totalListings ?? hotspot.activeListings}</span>
          </div>
        </div>
      </div>
    `;
  }

  function getFilteredHotspots(): MarketHotspotDto[] {
    return hotspots.filter(hotspot => {
      if (hotspot.demandScore < filters.minDemandScore) return false;
      
      if (filters.marketType !== 'all') {
        if (filters.marketType === 'hot' && hotspot.marketType !== 'Hot Market') return false;
        if (filters.marketType === 'balanced' && hotspot.marketType !== 'Balanced Market') return false;
        if (filters.marketType === 'buyers' && hotspot.marketType !== 'Buyer\'s Market') return false;
      }

      if (filters.showOnlyNearby && userLocation && hotspot.distanceFromUser) {
        if (hotspot.distanceFromUser > filters.maxDistance) return false;
      }

      return true;
    });
  }

  function getHotspotColor(marketType: string): string {
    switch (marketType) {
      case 'Hot Market': return '#ef4444'; // red
      case 'Balanced Market': return '#f59e0b'; // yellow
      case 'Buyer\'s Market': return '#10b981'; // green
      default: return '#6b7280'; // gray
    }
  }

  function getHotspotSize(demandScore: number): number {
    // Demand 0-100 → marker radius 6-20px.
    const s = Number.isFinite(demandScore) ? demandScore : 50;
    return Math.max(6, Math.min(20, 6 + (s / 100) * 14));
  }

  function clearMarkers() {
    markers.forEach(marker => marker.remove && marker.remove());
    markers = [];
    
    if (heatmapLayer) {
      // heatmapLayer.remove();
      heatmapLayer = null;
    }
  }

  function toggleVisibility() {
    isVisible = !isVisible;
    if (isVisible) {
      updateMapOverlay();
    } else {
      clearMarkers();
    }
  }

  function getMarketTypeIcon(marketType: string) {
    switch (marketType) {
      case 'Hot Market': return TrendingUp;
      case 'Balanced Market': return Activity;
      case 'Buyer\'s Market': return TrendingDown;
      default: return Target;
    }
  }

  function getMarketTypeColor(marketType: string): string {
    switch (marketType) {
      case 'Hot Market': return 'text-red-600 bg-red-100 dark:text-red-400 dark:bg-red-950';
      case 'Balanced Market': return 'text-yellow-600 bg-yellow-100 dark:text-yellow-400 dark:bg-yellow-950';
      case 'Buyer\'s Market': return 'text-green-600 bg-green-100 dark:text-green-400 dark:bg-green-950';
      default: return 'text-gray-600 bg-gray-100 dark:text-gray-400 dark:bg-gray-950';
    }
  }

  // Reactive updates
  $effect(() => {
    if (mapInstance && isVisible) {
      updateMapOverlay();
    }
  });
</script>

{#if showControls}
  <!-- Control Panel -->
  <div class="absolute top-4 right-4 z-10 space-y-2">
    <!-- Visibility Toggle -->
    <Button.Root
      variant="outline"
      size="sm"
      onclick={toggleVisibility}
      class={cn(
        "bg-card shadow-md",
        isVisible ? "text-blue-600 border-blue-200" : "text-gray-600"
      )}
    >
      {#if isVisible}
        <Eye class="w-4 h-4 mr-2" />
        Hide Hotspots
      {:else}
        <EyeOff class="w-4 h-4 mr-2" />
        Show Hotspots
      {/if}
    </Button.Root>

    <!-- Settings Popover -->
    <Popover.Root>
      <Popover.Trigger>
        <Button.Root
          variant="outline"
          size="sm"
          class="bg-card shadow-md"
        >
          <Settings class="w-4 h-4" />
        </Button.Root>
      </Popover.Trigger>
      <Popover.Content class="w-80">
        <div class="space-y-4">
          <div>
            <h4 class="font-semibold mb-2">Market Hotspots Settings</h4>
            <p class="text-sm text-muted-foreground">
              Customize the display of market intelligence data
            </p>
          </div>

          <!-- Max Distance Filter -->
          <div class="space-y-2">
            <label for="max-distance-select" class="text-sm font-medium">Max Distance (miles)</label>
            <Select.Root value={filters.maxDistance.toString()} onValueChange={(value: string) => filters.maxDistance = parseInt(value)} type="single">
              <Select.Trigger>
                <Select.Value placeholder="Select distance" />
              </Select.Trigger>
              <Select.Content>
                <Select.Item value="100">100 miles</Select.Item>
                <Select.Item value="250">250 miles</Select.Item>
                <Select.Item value="500">500 miles</Select.Item>
                <Select.Item value="1000">1000 miles</Select.Item>
                <Select.Item value="0">No limit</Select.Item>
              </Select.Content>
            </Select.Root>
          </div>

          <!-- Market Type Filter -->
          <div class="space-y-2">
            <div class="text-sm font-medium">Market Type</div>
            <Select.Root bind:value={filters.marketType} type="single">
              <Select.Trigger>
                <Select.Value placeholder="All markets" />
              </Select.Trigger>
              <Select.Content>
                <Select.Item value="all">All Markets</Select.Item>
                <Select.Item value="hot">Hot Markets Only</Select.Item>
                <Select.Item value="balanced">Balanced Markets</Select.Item>
                <Select.Item value="buyers">Buyer's Markets</Select.Item>
              </Select.Content>
            </Select.Root>
          </div>

          <!-- Min Activity Level -->
          <div class="space-y-2">
            <label for="min-demand-input" class="text-sm font-medium">Min Demand Score</label>
            <input
              id="min-demand-input"
              type="range"
              min="0"
              max="100"
              step="5"
              bind:value={filters.minDemandScore}
              class="w-full"
            />
            <div class="flex justify-between text-xs text-muted-foreground">
              <span>0</span>
              <span class="font-medium">{filters.minDemandScore}</span>
              <span>100</span>
            </div>
          </div>

          <!-- Apply Filters -->
          <Button.Root onclick={updateMapOverlay} class="w-full">
            <Filter class="w-4 h-4 mr-2" />
            Apply Filters
          </Button.Root>
        </div>
      </Popover.Content>
    </Popover.Root>

    <!-- Refresh Button -->
    <Button.Root
      variant="outline"
      size="sm"
      onclick={loadMarketHotspots}
      disabled={isLoading}
      class="bg-card shadow-md"
    >
      {#if isLoading}
        <LoadingSpinner size="sm" />
      {:else}
        <RefreshCw class="w-4 h-4" />
      {/if}
    </Button.Root>
  </div>
{/if}

<!-- Legend -->
{#if isVisible && hotspots.length > 0}
  <div class="absolute bottom-4 left-4 z-10">
    <Card.Root class="bg-card/95 backdrop-blur-sm shadow-lg">
      <Card.Header class="pb-2">
        <Card.Title class="text-sm flex items-center gap-2">
          <Activity class="w-4 h-4" />
          Market Hotspots
        </Card.Title>
      </Card.Header>
      <Card.Content class="pt-0">
        <div class="space-y-2 text-xs">
          <!-- Market Type Legend -->
          <div class="space-y-1">
            {#each [
              { type: 'Hot Market', color: '#ef4444', description: 'High demand, rising prices' },
              { type: 'Balanced Market', color: '#f59e0b', description: 'Stable activity and pricing' },
              { type: 'Buyer\'s Market', color: '#10b981', description: 'Good deals, slower sales' }
            ] as market}
              <div class="flex items-center gap-2">
                <div 
                  class="w-3 h-3 rounded-full" 
                  style="background-color: {market.color}"
                ></div>
                <div class="flex-1">
                  <div class="font-medium">{market.type}</div>
                  <div class="text-muted-foreground text-[10px]">{market.description}</div>
                </div>
              </div>
            {/each}
          </div>
          
          <!-- Activity Level -->
          <div class="pt-2 border-t border-border">
            <div class="flex items-center gap-2 mb-1">
              <Zap class="w-3 h-3" />
              <span class="font-medium">Activity Level</span>
            </div>
            <div class="text-[10px] text-muted-foreground">
              Marker size indicates market activity (1-10)
            </div>
          </div>

          <!-- Stats -->
          <div class="pt-2 border-t border-border">
            <div class="grid grid-cols-2 gap-2 text-[10px]">
              <div>
                <span class="font-medium">{hotspots.length}</span> hotspots
              </div>
              <div>
                <span class="font-medium">{getFilteredHotspots().length}</span> visible
              </div>
            </div>
          </div>
        </div>
      </Card.Content>
    </Card.Root>
  </div>
{/if}

<!-- Loading Overlay -->
{#if isLoading && hotspots.length === 0}
  <div class="absolute inset-0 bg-black/20 flex items-center justify-center z-20">
    <div class="bg-card rounded-lg p-6 shadow-lg">
      <div class="flex items-center gap-3">
        <LoadingSpinner size="md" />
        <span>Loading market hotspots...</span>
      </div>
    </div>
  </div>
{/if}

<!-- Error Display -->
{#if error}
  <div class="absolute top-1/2 left-1/2 transform -translate-x-1/2 -translate-y-1/2 z-20">
    <Card.Root class="bg-red-50 border-red-200 shadow-lg max-w-sm">
      <Card.Content class="p-4">
        <div class="flex items-center gap-2 text-red-700 mb-2">
          <AlertCircle class="w-5 h-5" />
          <span class="font-medium">Error Loading Hotspots</span>
        </div>
        <p class="text-red-600 text-sm mb-3">{error}</p>
        <Button.Root onclick={loadMarketHotspots} size="sm" class="w-full">
          Try Again
        </Button.Root>
      </Card.Content>
    </Card.Root>
  </div>
{/if}

<!-- Hotspot Detail Modal -->
{#if selectedHotspot}
  <div class="fixed inset-0 bg-black/50 flex items-center justify-center z-50" role="dialog" aria-modal="true" tabindex="-1" onclick={() => selectedHotspot = null} onkeydown={(e) => { if (e.key === 'Escape') selectedHotspot = null; }} use:focusTrap={!!selectedHotspot}>
    <Card.Root class="bg-card max-w-md w-full mx-4" onclick={(e) => e.stopPropagation()}>
      <Card.Header>
        <Card.Title class="flex items-center gap-2">
          {@const MarketIcon = getMarketTypeIcon(selectedHotspot.marketType || 'standard')}
          <MarketIcon class="w-5 h-5" />
          {selectedHotspot.location}
        </Card.Title>
        <Card.Description>Market Intelligence Details</Card.Description>
      </Card.Header>
      <Card.Content class="space-y-4">
        <!-- Market Type Badge -->
        <div class="flex items-center gap-2">
          <Badge class={cn("px-3 py-1", getMarketTypeColor(selectedHotspot.marketType || 'standard'))}>
            {selectedHotspot.marketType}
          </Badge>
          <div class="text-sm text-muted-foreground">
            Activity: {selectedHotspot.activityLevel}/10
          </div>
        </div>

        <!-- Key Metrics -->
        <div class="grid grid-cols-2 gap-4">
          <div class="space-y-1">
            <div class="text-sm text-muted-foreground">Average Price</div>
            <div class="text-lg font-semibold">{formatPrice(selectedHotspot.averagePrice)}</div>
          </div>
          <div class="space-y-1">
            <div class="text-sm text-muted-foreground">Total Listings</div>
            <div class="text-lg font-semibold">{selectedHotspot.totalListings}</div>
          </div>
          {#if selectedHotspot.priceChange}
            <div class="space-y-1">
              <div class="text-sm text-muted-foreground">Price Change</div>
              <div class={cn(
                "text-lg font-semibold",
                selectedHotspot.priceChange > 0 ? "text-red-600" : "text-green-600"
              )}>
                {selectedHotspot.priceChange > 0 ? '+' : ''}{selectedHotspot.priceChange.toFixed(1)}%
              </div>
            </div>
          {/if}
          {#if selectedHotspot.averageDaysOnMarket}
            <div class="space-y-1">
              <div class="text-sm text-muted-foreground">Avg Days on Market</div>
              <div class="text-lg font-semibold">{selectedHotspot.averageDaysOnMarket}</div>
            </div>
          {/if}
        </div>

        <!-- Distance -->
        {#if selectedHotspot.distanceFromUser && userLocation}
          <div class="flex items-center gap-2 text-sm text-muted-foreground">
            <MapPin class="w-4 h-4" />
            {Math.round(selectedHotspot.distanceFromUser)} miles from your location
          </div>
        {/if}

        <!-- Market Insights -->
        {#if selectedHotspot.insights && selectedHotspot.insights.length > 0}
          <div>
            <h4 class="font-medium mb-2">Market Insights</h4>
            <ul class="space-y-1 text-sm">
              {#each selectedHotspot.insights as insight}
                <li class="flex items-start gap-2">
                  <Info class="w-4 h-4 text-blue-500 mt-0.5 flex-shrink-0" />
                  {insight}
                </li>
              {/each}
            </ul>
          </div>
        {/if}
      </Card.Content>
      <Card.Header class="pt-0">
        <Button.Root onclick={() => selectedHotspot = null} class="w-full">
          Close
        </Button.Root>
      </Card.Header>
    </Card.Root>
  </div>
{/if}