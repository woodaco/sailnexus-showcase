<script lang="ts">
  /**
   * History Atlas — an immersive, game-like timeline of 2,500 years of
   * sailing history rendered on a dark nautical Leaflet map.
   */
  import { onMount, onDestroy } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import { ArrowLeft, Sparkles, Loader2, AlertTriangle } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import type {
    HistoryAtlasDataDto,
    HistoricalPortDto,
    FamousVoyageDto,
    VoyageWaypointDto
  } from '$lib/types/atlas';
  import { renderVoyage, type VoyageRenderHandle } from '$lib/components/atlas/history/VoyageRenderer';
  import type { LeafletNamespace } from '$lib/components/atlas/atlasLeafletUtils';
  import type * as LeafletTypes from 'leaflet';
  import VoyageDrawer from '$lib/components/atlas/history/VoyageDrawer.svelte';
  import PortInfoDrawer from '$lib/components/atlas/history/PortInfoDrawer.svelte';
  import EraContextPanel from '$lib/components/atlas/history/EraContextPanel.svelte';
  import EraTimelineSlider from '$lib/components/atlas/history/EraTimelineSlider.svelte';
  import {
    ERAS,
    ERA_MIN,
    ERA_MAX,
    TIMELINE_EVENTS,
    getEraForYear,
    getEraForPort,
    type EraDefinition
  } from '$lib/components/atlas/history/historyEras';
  import { logger } from '$lib/utils/logger';

  // Reactive state

  let loading = $state(true);
  let error = $state<string | null>(null);
  let data = $state<HistoryAtlasDataDto | null>(null);

  /** Era slider position: -500 to 2026. */
  let eraYear = $state(1500);

  let selectedPort = $state<HistoricalPortDto | null>(null);
  let selectedVoyage = $state<FamousVoyageDto | null>(null);

  let mapContainer: HTMLDivElement | undefined = $state();
  let timelineEl: HTMLDivElement | undefined = $state();

  let map: LeafletTypes.Map | null = null;
  let portMarkers: LeafletTypes.CircleMarker[] = [];
  let voyageHandles: VoyageRenderHandle[] = [];
  let L: LeafletNamespace | null = null;

  // Derived state

  const eraLabel = $derived(eraYear < 0 ? `${Math.abs(eraYear)} BC` : `${eraYear} AD`);

  const currentEra = $derived(getEraForYear(eraYear));

  /** Ports visible at the current era position. */
  const visiblePorts = $derived(
    data?.ports.filter((p) => eraYear >= p.eraStartYear && eraYear <= p.eraEndYear) ?? []
  );

  /** Visibility buffer in years — voyages within this distance of the
   *  slider position are shown. Keeps the map populated while ensuring
   *  the slider actually changes what's visible as it moves. */
  const VOYAGE_BUFFER = 50;

  const visibleVoyages = $derived(
    data?.voyages.filter((v) => {
      return eraYear >= v.startYear - VOYAGE_BUFFER && eraYear <= v.endYear + VOYAGE_BUFFER;
    }) ?? []
  );

  const sliderProgress = $derived(((eraYear - ERA_MIN) / (ERA_MAX - ERA_MIN)) * 100);

  const selectedPortEra = $derived(selectedPort ? getEraForPort(selectedPort) : ERAS[0]);

  const selectedVoyageEra = $derived(
    selectedVoyage ? getEraForYear(selectedVoyage.startYear) : ERAS[0]
  );

  /** Timeline events near the current slider year (within 40 years), sorted by proximity. */
  const nearbyEvents = $derived(
    TIMELINE_EVENTS
      .filter((e) => Math.abs(e.year - eraYear) <= 40)
      .sort((a, b) => Math.abs(a.year - eraYear) - Math.abs(b.year - eraYear))
      .slice(0, 3)
  );

  /**
   * Returns a proximity factor in [0, 1] indicating how close a voyage
   * is to the current slider year. 1.0 = slider is within the voyage's
   * actual date range, scaling down to 0 at the edge of the visibility
   * buffer.
   */
  function voyageProximity(voyage: FamousVoyageDto, year: number): number {
    if (year >= voyage.startYear && year <= voyage.endYear) return 1.0;
    const dist = year < voyage.startYear ? voyage.startYear - year : year - voyage.endYear;
    return Math.max(0, 1 - dist / VOYAGE_BUFFER);
  }

  // Data loading

  async function loadData() {
    loading = true;
    error = null;
    try {
      const resp = await apiService.getAtlasHistoryData();
      if (resp.success && resp.data) {
        data = resp.data;
      } else {
        throw new Error(resp.message ?? 'Failed to load history data');
      }
    } catch (err) {
      logger.error('History Atlas load failed', err);
      error = err instanceof Error ? err.message : 'Load failed';
    } finally {
      loading = false;
    }
  }

  // Map initialization

  async function initMap() {
    if (!mapContainer) return;

    L = await import('leaflet');
    await import('leaflet/dist/leaflet.css');

    mapContainer.style.backgroundColor = '#040816';

    map = L.map(mapContainer, {
      center: [30, 20],
      zoom: 3,
      minZoom: 2,
      maxZoom: 8,
      worldCopyJump: true,
      zoomControl: true
    });

    L.tileLayer('https://{s}.basemaps.cartocdn.com/dark_all/{z}/{x}/{y}{r}.png', {
      attribution: '&copy; <a href="https://carto.com/">CARTO</a>',
      subdomains: 'abcd',
      maxZoom: 19
    }).addTo(map);
  }

  // Port marker rendering

  function addPortMarker(port: HistoricalPortDto) {
    if (!map || !L) return;

    const era: EraDefinition = getEraForPort(port);
    const isCurrentEra = currentEra.name === era.name;

    const marker = L.circleMarker([port.latitude, port.longitude], {
      radius: isCurrentEra ? era.markerRadius + 1 : era.markerRadius,
      color: era.color,
      fillColor: era.fillColor,
      fillOpacity: isCurrentEra ? 0.9 : 0.6,
      weight: isCurrentEra ? 2.5 : 1.5,
      className: isCurrentEra ? 'port-pulse' : ''
    }).addTo(map);

    marker.bindTooltip(port.name, {
      direction: 'top',
      offset: [0, -10],
      className: 'history-tooltip'
    });

    marker.on('click', () => {
      selectedPort = port;
      selectedVoyage = null;
      void apiService.dockAtHistoricalPort(port.id);
    });

    portMarkers.push(marker);
  }

  // Map update orchestrator

  function clearMap() {
    if (map) {
      for (const m of portMarkers) {
        map.removeLayer(m);
      }
    }
    portMarkers = [];

    for (const h of voyageHandles) {
      h.destroy();
    }
    voyageHandles = [];
  }

  function updateMarkers() {
    if (!map || !L || !data) return;

    clearMap();

    for (const port of visiblePorts) {
      addPortMarker(port);
    }

    for (const voyage of visibleVoyages) {
      const prox = voyageProximity(voyage, eraYear);
      const era = getEraForYear(voyage.startYear);
      const handle = renderVoyage(map, L, voyage, era, {
        proximity: prox,
        isSelected: selectedVoyage?.id === voyage.id,
        onClick: () => {
          selectedVoyage = voyage;
          selectedPort = null;
          void apiService.exploreHistoricalVoyage(voyage.id);
        }
      });
      if (handle) voyageHandles.push(handle);
    }
  }

  // Lifecycle

  // Prevent Leaflet from stealing pointer events on the timeline slider.
  $effect(() => {
    if (L && timelineEl) {
      L.DomEvent.disableClickPropagation(timelineEl);
      L.DomEvent.disableScrollPropagation(timelineEl);
    }
  });

  // Update markers whenever era changes or data loads.
  // CRITICAL: Read all reactive dependencies BEFORE the conditional guard.
  // Svelte 5 $effect only tracks dependencies that are actually read during
  // execution. If eraYear is read inside `if (data && map && L)` and that
  // condition fails during early lifecycle (map is null), eraYear is never
  // tracked and the effect never re-runs when the slider moves.
  $effect(() => {
    const _year = eraYear;
    const _ports = visiblePorts.length;
    const _voyages = visibleVoyages.length;

    if (data && map && L) {
      updateMarkers();
    }
  });

  onMount(async () => {
    await loadData();
    await initMap();
    if (map) {
      requestAnimationFrame(() => map?.invalidateSize());
    }
    updateMarkers();
  });

  onDestroy(() => {
    for (const h of voyageHandles) {
      h.destroy();
    }
    voyageHandles = [];

    if (map) {
      map.remove();
      map = null;
    }
  });
</script>

<svelte:head>
  <title>History Atlas — SailNexus</title>
  <meta name="description" content="2,500 years of sail on a single interactive map — from Phoenician traders to foiling IMOCA 60s." />
</svelte:head>

<div class="flex flex-col bg-ocean-950 overflow-hidden" style="height: calc(100dvh - 5rem);">

  <!-- Top bar -->
  <div class="flex items-center justify-between gap-4 px-4 py-2.5 bg-ocean-950/95 backdrop-blur-md border-b border-ocean-800/40 flex-shrink-0 z-20">
    <a href="/app/atlas" class="inline-flex items-center gap-2 text-sm text-ocean-200 hover:text-white transition-colors">
      <ArrowLeft class="w-4 h-4" />
      <span class="hidden sm:inline">Back to the Atlas</span>
    </a>

    <div class="flex items-center gap-2">
      <Sparkles class="w-4 h-4 text-aqua-400" />
      <h1 class="text-lg font-bold text-white maritime-font">History of Sail</h1>
    </div>

    <div class="text-sm text-ocean-300 tabular-nums">
      {visiblePorts.length} port{visiblePorts.length !== 1 ? 's' : ''} &middot; {visibleVoyages.length} voyage{visibleVoyages.length !== 1 ? 's' : ''}
    </div>
  </div>

  <!-- Map area -->
  <div class="flex-1 relative min-h-0">
    <div bind:this={mapContainer} class="absolute inset-0 z-0"></div>

    {#if loading}
      <div
        class="absolute inset-0 z-10 flex flex-col items-center justify-center bg-ocean-950/80 gap-3"
        transition:fade={{ duration: 300 }}
      >
        <Loader2 class="w-8 h-8 text-aqua-400 animate-spin" />
        <span class="text-white text-sm">Charting the timeline...</span>
      </div>
    {/if}

    {#if error}
      <div
        class="absolute top-4 left-1/2 -translate-x-1/2 z-30 px-5 py-3 rounded-xl bg-coral-900/90 border border-coral-700 text-coral-100 text-sm flex items-center gap-2 shadow-xl"
        transition:fly={{ y: -12, duration: 250 }}
      >
        <AlertTriangle class="w-4 h-4 flex-shrink-0" />
        {error}
      </div>
    {/if}

    {#if !loading && data}
      <EraContextPanel
        {currentEra}
        {eraYear}
        {nearbyEvents}
        visiblePortsCount={visiblePorts.length}
        visibleVoyagesCount={visibleVoyages.length}
      />
    {/if}

    <EraTimelineSlider
      bind:eraYear
      {currentEra}
      {eraLabel}
      {sliderProgress}
      bind:timelineEl
    />

    {#if selectedPort}
      <PortInfoDrawer
        port={selectedPort}
        era={selectedPortEra}
        onClose={() => (selectedPort = null)}
      />
    {/if}

    {#if selectedVoyage}
      <VoyageDrawer
        voyage={selectedVoyage}
        era={selectedVoyageEra}
        onClose={() => (selectedVoyage = null)}
        onWaypointClick={(wp: VoyageWaypointDto) => {
          if (map) map.flyTo([wp.latitude, wp.longitude], 6, { duration: 0.6 });
        }}
      />
    {/if}
  </div>
</div>

<style>
  /* Leaflet container dark theme */
  :global(.leaflet-container) {
    background: #040816 !important;
  }
  :global(.leaflet-tile-pane) {
    background: #040816 !important;
  }

  :global(.leaflet-control-zoom a) {
    background: rgba(15, 23, 42, 0.9) !important;
    color: white !important;
    border-color: rgba(56, 189, 248, 0.2) !important;
  }
  :global(.leaflet-control-zoom a:hover) {
    background: rgba(30, 58, 95, 0.95) !important;
  }

  :global(.history-tooltip) {
    background: rgba(15, 23, 42, 0.95) !important;
    border: 1px solid rgba(56, 189, 248, 0.3) !important;
    color: white !important;
    font-size: 12px !important;
    line-height: 1.5 !important;
    border-radius: 8px !important;
    padding: 6px 10px !important;
    box-shadow: 0 4px 16px rgba(0, 0, 0, 0.5) !important;
  }

  :global(.port-pulse) {
    animation: port-pulse-anim 2s ease-in-out infinite;
  }

  @keyframes port-pulse-anim {
    0%, 100% { opacity: 0.85; }
    50% { opacity: 1; }
  }
</style>
