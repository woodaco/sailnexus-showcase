<script lang="ts">
  /**
   * Cruising Ground Map Card — Interactive Leaflet Region Maps
   *
   * Renders a real Leaflet map with CARTO dark tiles for a given cruising
   * region, with port markers, wind arrows, and season indicators.
   * Regions: caribbean, mediterranean, pacific-nw.
   */
  import { onMount, onDestroy } from 'svelte';
  import type * as LTypes from 'leaflet';
  import { initAtlasMap, createPortMarker, createWindArrow, disableMapInteraction, type LeafletNamespace } from '../atlasLeafletUtils';

  interface Props {
    region: 'caribbean' | 'mediterranean' | 'pacific-nw';
  }
  let { region }: Props = $props();

  let selectedMonth = $state(0); // 0 = Jan, 11 = Dec
  const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

  type SeasonStatus = 'prime' | 'marginal' | 'avoid';

  // Month-by-month season data for each region
  // 0=Jan ... 11=Dec
  const SEASON_DATA: Record<string, SeasonStatus[]> = {
    // Caribbean: Dec-May prime, Jun marginal, Jul-Nov hurricane season
    caribbean: ['prime', 'prime', 'prime', 'prime', 'prime', 'marginal', 'avoid', 'avoid', 'avoid', 'avoid', 'avoid', 'prime'],
    // Mediterranean: May-Oct prime, Nov-Mar avoid, Apr marginal
    mediterranean: ['avoid', 'avoid', 'avoid', 'marginal', 'prime', 'prime', 'prime', 'prime', 'prime', 'prime', 'marginal', 'avoid'],
    // Pacific NW: Jun-Sep prime, May/Oct marginal, Nov-Apr avoid
    'pacific-nw': ['avoid', 'avoid', 'avoid', 'avoid', 'marginal', 'prime', 'prime', 'prime', 'prime', 'marginal', 'avoid', 'avoid'],
  };

  function seasonColor(status: SeasonStatus): string {
    switch (status) {
      case 'prime': return '#22c55e';
      case 'marginal': return '#eab308';
      case 'avoid': return '#ef4444';
    }
  }

  function seasonLabel(status: SeasonStatus): string {
    switch (status) {
      case 'prime': return 'Prime Season';
      case 'marginal': return 'Marginal / Shoulder';
      case 'avoid': return 'Avoid (storms/cyclones)';
    }
  }

  const currentSeason = $derived(SEASON_DATA[region]?.[selectedMonth] ?? 'marginal');

  // Geo data types

  interface GeoPort {
    lat: number;
    lng: number;
    name: string;
    type: 'port' | 'anchorage' | 'capital';
  }

  interface GeoWindArrow {
    lat: number;
    lng: number;
    direction: number; // degrees, meteorological (direction FROM)
    speed: number;     // knots
    label?: string;
  }

  interface GeoRegionData {
    title: string;
    center: [number, number];
    zoom: number;
    ports: GeoPort[];
    winds: GeoWindArrow[];
    bestMonths: string;
    avoidMonths: string;
    notes: string;
  }

  const GEO_REGIONS: Record<string, GeoRegionData> = {
    caribbean: {
      title: 'Caribbean Cruising Grounds',
      center: [17.5, -64.0],
      zoom: 6,
      ports: [
        { lat: 18.43, lng: -64.62, name: 'Road Town', type: 'capital' },
        { lat: 18.47, lng: -66.12, name: 'San Juan', type: 'port' },
        { lat: 17.00, lng: -61.76, name: 'English Harbour', type: 'anchorage' },
        { lat: 14.60, lng: -61.07, name: 'Fort-de-France', type: 'port' },
        { lat: 14.08, lng: -60.95, name: 'Rodney Bay', type: 'anchorage' },
        { lat: 12.05, lng: -61.75, name: "St. George's", type: 'port' },
        { lat: 18.07, lng: -63.08, name: 'Marigot', type: 'anchorage' },
      ],
      winds: [
        { lat: 16.0, lng: -58.0, direction: 45, speed: 15, label: 'NE Trades' },
        { lat: 14.0, lng: -56.0, direction: 45, speed: 15 },
        { lat: 12.5, lng: -57.0, direction: 45, speed: 15 },
      ],
      bestMonths: 'December -- May (dry season, steady trades)',
      avoidMonths: 'June -- November (hurricane season)',
      notes: 'The classic trade-wind route runs south along the Leeward and Windward Islands. Most boats start in the BVI or St. Martin and work downwind.',
    },
    mediterranean: {
      title: 'Mediterranean Cruising Grounds',
      center: [38.0, 15.0],
      zoom: 5,
      ports: [
        { lat: 41.39, lng: 2.17, name: 'Barcelona', type: 'port' },
        { lat: 43.70, lng: 7.27, name: 'Nice', type: 'port' },
        { lat: 38.12, lng: 13.36, name: 'Palermo', type: 'port' },
        { lat: 43.51, lng: 16.44, name: 'Split', type: 'port' },
        { lat: 37.94, lng: 23.65, name: 'Athens', type: 'capital' },
        { lat: 35.34, lng: 25.13, name: 'Heraklion', type: 'port' },
        { lat: 42.65, lng: 18.09, name: 'Dubrovnik', type: 'anchorage' },
        { lat: 39.57, lng: 2.65, name: 'Palma', type: 'port' },
      ],
      winds: [
        { lat: 37.5, lng: 25.5, direction: 360, speed: 20, label: 'Meltemi' },
        { lat: 36.0, lng: 26.0, direction: 360, speed: 20 },
        { lat: 42.5, lng: 5.0, direction: 340, speed: 25, label: 'Mistral' },
      ],
      bestMonths: 'May -- October (stable weather, warm seas)',
      avoidMonths: 'November -- March (winter gales, short days)',
      notes: 'Three distinct cruising areas: the western Med (Balearics, Corsica, Sardinia), the Adriatic (Croatia), and the Aegean (Greek islands). Each has its own wind regime.',
    },
    'pacific-nw': {
      title: 'Pacific Northwest Cruising Grounds',
      center: [49.0, -124.5],
      zoom: 7,
      ports: [
        { lat: 48.43, lng: -123.37, name: 'Victoria', type: 'capital' },
        { lat: 49.17, lng: -123.94, name: 'Nanaimo', type: 'port' },
        { lat: 50.02, lng: -125.25, name: 'Campbell River', type: 'port' },
        { lat: 48.54, lng: -123.02, name: 'Friday Harbor', type: 'anchorage' },
        { lat: 47.61, lng: -122.34, name: 'Seattle', type: 'port' },
        { lat: 48.51, lng: -122.61, name: 'Anacortes', type: 'port' },
        { lat: 50.07, lng: -124.67, name: 'Desolation Sound', type: 'anchorage' },
      ],
      winds: [
        { lat: 48.5, lng: -126.0, direction: 315, speed: 10, label: 'NW Summer' },
        { lat: 47.5, lng: -123.0, direction: 135, speed: 15, label: 'SE Winter' },
      ],
      bestMonths: 'June -- September (dry, calm, long days)',
      avoidMonths: 'November -- February (storms, rain, cold)',
      notes: 'The Inside Passage offers protected waters from the San Juans through Desolation Sound. Strong currents in narrow passages require careful tide planning.',
    },
  };

  const data = $derived(GEO_REGIONS[region]);

  // Leaflet state

  let mapContainer: HTMLDivElement | undefined = $state();
  let map: LTypes.Map | null = null;
  let L: LeafletNamespace | null = null;
  let portMarkers: LTypes.CircleMarker[] = [];
  let windMarkers: LTypes.Marker[] = [];
  let seasonControl: LTypes.Control | null = null;
  let legendControl: LTypes.Control | null = null;
  let mounted = false;

  function clearMarkers() {
    for (const m of portMarkers) {
      if (map) map.removeLayer(m);
    }
    portMarkers = [];
    for (const m of windMarkers) {
      if (map) map.removeLayer(m);
    }
    windMarkers = [];
    if (seasonControl && map) {
      map.removeControl(seasonControl);
      seasonControl = null;
    }
    if (legendControl && map) {
      map.removeControl(legendControl);
      legendControl = null;
    }
  }

  function addMarkers() {
    if (!map || !L || !data) return;

    // Port markers
    for (const port of data.ports) {
      const marker = createPortMarker(L, port.lat, port.lng, port.name, port.type, map);
      portMarkers.push(marker);
    }

    // Wind arrows
    for (const wind of data.winds) {
      const marker = createWindArrow(L, wind.lat, wind.lng, wind.direction, wind.speed, map, wind.label);
      windMarkers.push(marker);
    }

    // Scale control
    L.control.scale({ imperial: true, metric: false, position: 'bottomleft' }).addTo(map);

    // Season overlay (top-left)
    addSeasonOverlay();

    // Port legend (bottom-right)
    addLegendOverlay();
  }

  // DOM builder helpers (safe — no innerHTML)

  function el(tag: string, styles: Record<string, string>, children?: (HTMLElement | SVGElement | Text)[]): HTMLElement {
    const node = document.createElement(tag);
    Object.assign(node.style, styles);
    if (children) for (const c of children) node.appendChild(c);
    return node;
  }

  function txt(text: string): Text {
    return document.createTextNode(text);
  }

  function dot(bg: string, border: string, size: string): HTMLElement {
    return el('span', {
      width: size, height: size, borderRadius: '50%',
      background: bg, border: `1.5px solid ${border}`, flexShrink: '0',
      display: 'inline-block',
    });
  }

  function label(text: string): HTMLElement {
    const s = el('span', { fontSize: '10px', color: '#94a3b8' });
    s.appendChild(txt(text));
    return s;
  }

  function row(children: (HTMLElement | SVGElement | Text)[]): HTMLElement {
    return el('div', { display: 'flex', alignItems: 'center', gap: '6px' }, children);
  }

  function addSeasonOverlay() {
    if (!L || !map) return;

    const color = seasonColor(currentSeason);
    const monthText = MONTHS[selectedMonth];
    const statusText = seasonLabel(currentSeason);

    const SeasonControl = L.Control.extend({
      options: { position: 'topleft' },
      onAdd() {
        const indicator = el('span', {
          width: '8px', height: '8px', borderRadius: '50%',
          background: color, flexShrink: '0', display: 'inline-block',
        });

        const text = el('span', {
          fontSize: '11px', fontWeight: '700',
          color: color, whiteSpace: 'nowrap',
        });
        text.appendChild(txt(`${monthText}: ${statusText}`));

        const wrapper = el('div', {
          display: 'flex', alignItems: 'center', gap: '6px',
          padding: '6px 12px', borderRadius: '8px',
          background: 'rgba(15, 23, 42, 0.9)',
          border: `1px solid ${color}40`,
          backdropFilter: 'blur(8px)',
        }, [indicator, text]);

        const container = el('div', {}, [wrapper]);
        disableMapInteraction(container, L!);
        return container;
      },
    });
    seasonControl = new SeasonControl();
    seasonControl.addTo(map);
  }

  function createWindSvg(): SVGElement {
    const ns = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(ns, 'svg');
    svg.setAttribute('width', '18');
    svg.setAttribute('height', '12');
    svg.setAttribute('viewBox', '0 0 24 16');
    svg.style.flexShrink = '0';

    const line = document.createElementNS(ns, 'line');
    line.setAttribute('x1', '4');
    line.setAttribute('y1', '12');
    line.setAttribute('x2', '12');
    line.setAttribute('y2', '4');
    line.setAttribute('stroke', '#38bdf8');
    line.setAttribute('stroke-width', '2');
    line.setAttribute('stroke-linecap', 'round');
    svg.appendChild(line);

    const poly = document.createElementNS(ns, 'polygon');
    poly.setAttribute('points', '8,2 14,2 12,6');
    poly.setAttribute('fill', '#38bdf8');
    poly.setAttribute('opacity', '0.7');
    svg.appendChild(poly);

    return svg;
  }

  function addLegendOverlay() {
    if (!L || !map) return;

    const LegendControl = L.Control.extend({
      options: { position: 'bottomright' },
      onAdd() {
        const wrapper = el('div', {
          padding: '8px 12px', borderRadius: '8px',
          background: 'rgba(15, 23, 42, 0.9)',
          border: '1px solid rgba(56, 189, 248, 0.15)',
          backdropFilter: 'blur(8px)',
          display: 'flex', flexDirection: 'column', gap: '5px',
        }, [
          row([dot('#f59e0b', '#fde68a', '10px'), label('Capital / Major port')]),
          row([dot('#e2e8f0', '#94a3b8', '9px'), label('Port')]),
          row([dot('#22c55e', '#86efac', '8px'), label('Anchorage')]),
          row([createWindSvg(), label('Prevailing wind')]),
        ]);

        const container = el('div', {}, [wrapper]);
        disableMapInteraction(container, L!);
        return container;
      },
    });
    legendControl = new LegendControl();
    legendControl.addTo(map);
  }

  function destroyMap() {
    clearMarkers();
    if (map) {
      map.remove();
      map = null;
    }
  }

  async function initMap() {
    if (!mapContainer || !L) return;

    const handle = initAtlasMap(mapContainer, L, {
      center: data.center,
      zoom: data.zoom,
      scrollWheelZoom: false,
      zoomControl: true,
    });
    map = handle.map;

    addMarkers();

    // Ensure tiles settle
    requestAnimationFrame(() => map?.invalidateSize());
  }

  // Reactivity: reinitialize map when region or season changes

  $effect(() => {
    // Read reactive deps before the guard
    const _region = region;
    const _data = data;
    const _month = selectedMonth;
    const _season = currentSeason;

    if (!mounted || !L || !mapContainer) return;

    // Destroy and reinit on region or season change
    destroyMap();
    initMap();
  });

  // Lifecycle

  onMount(async () => {
    if (!mapContainer) return;
    L = await import('leaflet');
    await import('leaflet/dist/leaflet.css');
    await initMap();
    mounted = true;
  });

  onDestroy(() => {
    mounted = false;
    destroyMap();
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <!-- Month selector -->
  <div class="space-y-2">
    <div class="flex items-center justify-between">
      <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Season by Month</span>
      <div class="flex items-center gap-1.5">
        <span class="w-2 h-2 rounded-full" style="background: {seasonColor(currentSeason)};"></span>
        <span class="text-xs font-medium" style="color: {seasonColor(currentSeason)};">{MONTHS[selectedMonth]}: {seasonLabel(currentSeason)}</span>
      </div>
    </div>
    <div class="flex gap-1">
      {#each MONTHS as month, i}
        {@const status = SEASON_DATA[region]?.[i] ?? 'marginal'}
        <button
          type="button"
          onclick={() => selectedMonth = i}
          aria-label="Select {month}: {seasonLabel(status)}"
          aria-pressed={selectedMonth === i}
          class="flex-1 py-1.5 rounded text-[10px] font-semibold transition-all duration-200 {selectedMonth === i ? 'ring-2 ring-white dark:ring-neutral-300 shadow-md scale-105' : 'opacity-80 hover:opacity-100'}"
          style="background: {seasonColor(status)}; color: {status === 'marginal' ? '#1e293b' : 'white'};"
          title="{month}: {seasonLabel(status)}"
        >
          {month}
        </button>
      {/each}
    </div>
    <!-- Season legend -->
    <div class="flex items-center gap-4 text-[10px]">
      <div class="flex items-center gap-1">
        <span class="w-3 h-2 rounded-sm" style="background: #22c55e;"></span>
        <span class="text-neutral-500 dark:text-neutral-400">Prime</span>
      </div>
      <div class="flex items-center gap-1">
        <span class="w-3 h-2 rounded-sm" style="background: #eab308;"></span>
        <span class="text-neutral-500 dark:text-neutral-400">Marginal</span>
      </div>
      <div class="flex items-center gap-1">
        <span class="w-3 h-2 rounded-sm" style="background: #ef4444;"></span>
        <span class="text-neutral-500 dark:text-neutral-400">Avoid</span>
      </div>
    </div>
  </div>

  <div
    bind:this={mapContainer}
    class="w-full max-w-[680px] mx-auto aspect-[16/10] rounded-xl overflow-hidden"
    role="img"
    aria-label="Cruising ground map: {data.title}"
  ></div>

  <!-- Season info -->
  <div class="max-w-[680px] mx-auto space-y-3">
    <div class="grid grid-cols-1 sm:grid-cols-2 gap-2">
      <div class="flex items-start gap-2 p-3 rounded-lg bg-emerald-50 dark:bg-emerald-950/20 border border-emerald-200 dark:border-emerald-900">
        <span class="text-emerald-600 dark:text-emerald-400 font-bold text-sm flex-shrink-0">Best:</span>
        <span class="text-sm text-emerald-800 dark:text-emerald-300">{data.bestMonths}</span>
      </div>
      <div class="flex items-start gap-2 p-3 rounded-lg bg-red-50 dark:bg-red-950/20 border border-red-200 dark:border-red-900">
        <span class="text-red-600 dark:text-red-400 font-bold text-sm flex-shrink-0">Avoid:</span>
        <span class="text-sm text-red-800 dark:text-red-300">{data.avoidMonths}</span>
      </div>
    </div>
    <p class="text-sm text-neutral-600 dark:text-neutral-400">{data.notes}</p>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Simplified chart for reference only — always use official nautical charts for navigation
  </figcaption>
</figure>

<style>
  /* ── Leaflet dark theme overrides for this component ─────────────── */
  :global(.leaflet-container) {
    background: #040816 !important;
  }

  /* ── Zoom controls ──────────────────────────────────────────────── */
  :global(.leaflet-control-zoom a) {
    background: rgba(15, 23, 42, 0.9) !important;
    color: white !important;
    border-color: rgba(56, 189, 248, 0.2) !important;
  }
  :global(.leaflet-control-zoom a:hover) {
    background: rgba(30, 58, 95, 0.95) !important;
  }

  /* ── Scale bar ──────────────────────────────────────────────────── */
  :global(.leaflet-control-scale-line) {
    background: rgba(15, 23, 42, 0.8) !important;
    color: #94a3b8 !important;
    border-color: #94a3b8 !important;
    font-size: 10px !important;
  }

  /* ── Tooltip ────────────────────────────────────────────────────── */
  :global(.atlas-map-tooltip) {
    background: rgba(15, 23, 42, 0.95) !important;
    border: 1px solid rgba(56, 189, 248, 0.3) !important;
    color: white !important;
    font-size: 12px !important;
    border-radius: 8px !important;
    padding: 6px 10px !important;
    box-shadow: 0 4px 16px rgba(0, 0, 0, 0.5) !important;
  }

  /* ── Wind arrow marker reset ────────────────────────────────────── */
  :global(.atlas-wind-arrow) {
    background: transparent !important;
    border: none !important;
  }

  /* ── Attribution ────────────────────────────────────────────────── */
  :global(.leaflet-control-attribution) {
    background: rgba(15, 23, 42, 0.7) !important;
    color: #64748b !important;
    font-size: 9px !important;
  }
  :global(.leaflet-control-attribution a) {
    color: #94a3b8 !important;
  }
</style>
