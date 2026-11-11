<script lang="ts">
  import { Ship, Compass } from '@lucide/svelte';
  import { fly } from 'svelte/transition';
  import type { JourneyEvent } from '$lib/types/journey';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { haversineNauticalMiles } from './journeyGeoUtils';
  import JourneyEventCard from './JourneyEventCard.svelte';

  interface PortGroup {
    key: string;
    displayName: string;
    country: string | null;
    latitude: number | null;
    longitude: number | null;
    events: JourneyEvent[];
    latestTimestamp: string;
  }

  // Read visibleEvents so the Logbook filter bar also shapes the Port Log —
  // port cards with zero matching events collapse out of the grid.
  const events = $derived(journeyStore.visibleEvents);

  const ports = $derived.by<PortGroup[]>(() => {
    const map = new Map<string, PortGroup>();
    for (const e of events) {
      const key = e.location?.displayName ?? e.location?.marinaName ?? e.location?.city;
      if (!key) continue;
      if (!map.has(key)) {
        map.set(key, {
          key,
          displayName: key,
          country: e.location?.country ?? null,
          latitude: e.location?.latitude ?? null,
          longitude: e.location?.longitude ?? null,
          events: [],
          latestTimestamp: e.timestamp
        });
      }
      const group = map.get(key)!;
      group.events.push(e);
      if (e.timestamp > group.latestTimestamp) group.latestTimestamp = e.timestamp;
    }
    return [...map.values()].sort((a, b) => (a.latestTimestamp < b.latestTimestamp ? 1 : -1));
  });

  // Summary stats across every port on display: total cumulative distance
  // between consecutive chronological port visits + count of distinct countries.
  const summary = $derived.by(() => {
    if (ports.length === 0) return { totalNm: 0, countries: 0 };
    // Order ports by their FIRST visit so the distance reflects the actual
    // traversal order, not the newest-first display order.
    const chrono = ports
      .filter((p) => p.latitude != null && p.longitude != null)
      .slice()
      .sort((a, b) => {
        const fa = a.events.reduce((min, e) => (e.timestamp < min ? e.timestamp : min), a.events[0].timestamp);
        const fb = b.events.reduce((min, e) => (e.timestamp < min ? e.timestamp : min), b.events[0].timestamp);
        return fa < fb ? -1 : fa > fb ? 1 : 0;
      });
    let totalNm = 0;
    for (let i = 1; i < chrono.length; i++) {
      const a = chrono[i - 1];
      const b = chrono[i];
      totalNm += haversineNauticalMiles(
        { lat: a.latitude as number, lng: a.longitude as number },
        { lat: b.latitude as number, lng: b.longitude as number }
      );
    }
    const countries = new Set<string>();
    for (const p of ports) if (p.country) countries.add(p.country);
    return { totalNm: Math.round(totalNm), countries: countries.size };
  });

  let expanded = $state<Record<string, boolean>>({});
  let groupByCountry = $state(false);

  function toggle(key: string) {
    expanded = { ...expanded, [key]: !expanded[key] };
  }

  // Optional grouping by country when the toggle is on. Returns a list of
  // country buckets with their ports, sorted by port count desc.
  interface CountryBucket {
    country: string;
    ports: PortGroup[];
  }
  const portsByCountry = $derived.by<CountryBucket[]>(() => {
    if (!groupByCountry) return [];
    const map = new Map<string, PortGroup[]>();
    for (const p of ports) {
      const c = p.country ?? 'Unknown';
      const arr = map.get(c) ?? [];
      arr.push(p);
      map.set(c, arr);
    }
    return [...map.entries()]
      .map(([country, list]) => ({ country, ports: list }))
      .sort((a, b) => b.ports.length - a.ports.length);
  });

  /**
   * Generate a tiny inline SVG world-grid with a pulsing dot at the port's
   * coordinates. Uses a plate carrée projection (lat/lng → linear x/y on a
   * 200×100 viewBox) so the continent shapes aren't drawn — we just render
   * a gridded ocean + the dot. Cheap, scoped per card.
   */
  function portMiniMapSvg(port: PortGroup): string {
    if (port.latitude == null || port.longitude == null) return '';
    // Plate carrée: lng [-180..180] → x [0..200], lat [90..-90] → y [0..100]
    const x = ((port.longitude + 180) / 360) * 200;
    const y = ((90 - port.latitude) / 180) * 100;
    return `M ${x.toFixed(2)} ${y.toFixed(2)}`;
  }

  function portDotCoords(port: PortGroup): { x: number; y: number } | null {
    if (port.latitude == null || port.longitude == null) return null;
    const x = ((port.longitude + 180) / 360) * 200;
    const y = ((90 - port.latitude) / 180) * 100;
    return { x, y };
  }

  function eventBreakdown(group: PortGroup) {
    const counts = {
      views: group.events.filter((e) => e.type === 12).length,
      favorites: group.events.filter((e) => e.type === 30).length,
      hails: group.events.filter((e) => e.type === 60).length,
      showings: group.events.filter((e) => e.type === 70).length
    };
    return counts;
  }
</script>

<div class="space-y-3" data-testid="journey-port-log-view">
  <!-- Port log summary — distances between ports and country count. -->
  {#if ports.length > 1}
    <div
      class="rounded-2xl border border-ocean-200/60 dark:border-ocean-800/40
        bg-gradient-to-br from-ocean-50/60 to-aqua-50/40
        dark:from-ocean-950/20 dark:to-aqua-950/20
        shadow-depth-1 px-5 py-3 flex items-center justify-between gap-4 flex-wrap"
    >
      <div class="flex items-center gap-2">
        <Compass class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
        <span class="text-sm text-neutral-700 dark:text-neutral-300">
          <span class="font-bold tabular-nums">{ports.length}</span> port{ports.length === 1 ? '' : 's'}
          {#if summary.totalNm > 0}
            · <span class="font-bold tabular-nums">{summary.totalNm.toLocaleString()}</span> nm apart
          {/if}
          {#if summary.countries > 1}
            · <span class="font-bold tabular-nums">{summary.countries}</span> countries
          {/if}
        </span>
      </div>
      {#if summary.countries > 1}
        <label class="flex items-center gap-2 cursor-pointer select-none">
          <div
            class="relative w-9 h-5 rounded-full transition-colors
              {groupByCountry ? 'bg-ocean-500' : 'bg-neutral-300 dark:bg-neutral-700'}"
          >
            <input type="checkbox" bind:checked={groupByCountry} class="sr-only" />
            <div
              class="absolute top-0.5 left-0.5 w-4 h-4 rounded-full bg-white shadow
                transition-transform {groupByCountry ? 'translate-x-4' : ''}"
            ></div>
          </div>
          <span class="text-xs font-medium text-neutral-700 dark:text-neutral-300">Group by country</span>
        </label>
      {/if}
    </div>
  {/if}

  {#if ports.length === 0}
    <div
      class="rounded-2xl border border-border/60 dark:border-neutral-700/50
        bg-card dark:bg-neutral-900/60 p-12 text-center"
    >
      <Ship class="w-10 h-10 mx-auto text-neutral-300 dark:text-neutral-700 mb-3" />
      <p class="text-neutral-600 dark:text-neutral-400">No ports of call yet — your waypoints will appear here once you've viewed boats with known locations.</p>
    </div>
  {:else if groupByCountry}
    {#each portsByCountry as bucket, bi (bucket.country)}
      <div in:fly={{ y: 10, duration: 300, delay: Math.min(bi * 40, 320) }}>
        <div class="flex items-center gap-2 mb-2 px-1">
          <span class="text-[11px] uppercase tracking-wider font-bold text-ocean-700 dark:text-ocean-400">
            {bucket.country}
          </span>
          <span class="text-[10px] text-neutral-600 dark:text-neutral-400">
            · {bucket.ports.length} port{bucket.ports.length === 1 ? '' : 's'}
          </span>
        </div>
        <div class="grid grid-cols-1 md:grid-cols-2 gap-3 mb-4">
          {#each bucket.ports as port, i (port.key)}
            {@const breakdown = eventBreakdown(port)}
            {@const isExpanded = expanded[port.key]}
            {@const dot = portDotCoords(port)}
            <div
              class="rounded-2xl border border-border/60 dark:border-neutral-700/50
                bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1
                hover:shadow-depth-2 transition-all duration-300 overflow-hidden"
              in:fly={{ y: 10, duration: 300, delay: Math.min(i * 30, 300) }}
            >
              <button
                type="button"
                onclick={() => toggle(port.key)}
                aria-expanded={isExpanded}
                aria-label={`${isExpanded ? 'Collapse' : 'Expand'} ${port.displayName}`}
                class="w-full text-left p-4 flex items-start gap-3 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ocean-400"
              >
                <div class="shrink-0 w-20 h-12 rounded-xl overflow-hidden relative bg-gradient-to-br from-ocean-950 via-slate-900 to-ocean-950 ring-1 ring-ocean-500/30 shadow-depth-1">
                  <svg viewBox="0 0 200 100" class="absolute inset-0 w-full h-full" preserveAspectRatio="none" aria-hidden="true">
                    <line x1="0" y1="50" x2="200" y2="50" stroke="rgba(56, 189, 248, 0.25)" stroke-width="0.4" stroke-dasharray="2,2" />
                    <line x1="100" y1="0" x2="100" y2="100" stroke="rgba(56, 189, 248, 0.2)" stroke-width="0.4" stroke-dasharray="2,2" />
                    {#if dot}
                      <circle cx={dot.x} cy={dot.y} r="2.2" fill="#fbbf24" stroke="#f59e0b" stroke-width="0.6" />
                    {/if}
                  </svg>
                </div>
                <div class="flex-1 min-w-0">
                  <div class="flex items-start justify-between gap-3">
                    <h4 class="font-bold text-neutral-900 dark:text-white truncate">{port.displayName}</h4>
                    <span class="shrink-0 px-2 py-0.5 rounded-full text-[10px] font-semibold bg-ocean-100 dark:bg-ocean-950/50 text-ocean-700 dark:text-ocean-400">
                      {port.events.length}
                    </span>
                  </div>
                </div>
              </button>
              {#if isExpanded}
                <div class="px-4 pb-4 space-y-2 border-t border-border/40 dark:border-neutral-800/60 pt-3">
                  {#each port.events as event (event.id)}
                    <JourneyEventCard {event} compact />
                  {/each}
                </div>
              {/if}
            </div>
          {/each}
        </div>
      </div>
    {/each}
  {:else}
    <div class="grid grid-cols-1 md:grid-cols-2 gap-3">
      {#each ports as port, i (port.key)}
        {@const breakdown = eventBreakdown(port)}
        {@const isExpanded = expanded[port.key]}
        {@const dot = portDotCoords(port)}
        <div
          class="rounded-2xl border border-border/60 dark:border-neutral-700/50
            bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1
            hover:shadow-depth-2 transition-all duration-300 overflow-hidden"
          in:fly={{ y: 10, duration: 300, delay: Math.min(i * 40, 400) }}
        >
          <button
            type="button"
            onclick={() => toggle(port.key)}
            class="w-full text-left p-4 flex items-start gap-3 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ocean-400"
          >
            <!-- Inline mini-map: plate-carrée projected world grid with a
                 pulsing dot at the port's coordinates. No Leaflet instance —
                 just SVG so every card costs ~0.5 KB. -->
            <div
              class="shrink-0 w-20 h-12 rounded-xl overflow-hidden relative
                bg-gradient-to-br from-ocean-950 via-slate-900 to-ocean-950
                ring-1 ring-ocean-500/30 shadow-depth-1"
            >
              <svg viewBox="0 0 200 100" class="absolute inset-0 w-full h-full" preserveAspectRatio="none" aria-hidden="true">
                <!-- Latitude grid lines -->
                <line x1="0" y1="25" x2="200" y2="25" stroke="rgba(56, 189, 248, 0.15)" stroke-width="0.3" />
                <line x1="0" y1="50" x2="200" y2="50" stroke="rgba(56, 189, 248, 0.25)" stroke-width="0.4" stroke-dasharray="2,2" />
                <line x1="0" y1="75" x2="200" y2="75" stroke="rgba(56, 189, 248, 0.15)" stroke-width="0.3" />
                <!-- Longitude grid lines -->
                <line x1="50" y1="0" x2="50" y2="100" stroke="rgba(56, 189, 248, 0.12)" stroke-width="0.3" />
                <line x1="100" y1="0" x2="100" y2="100" stroke="rgba(56, 189, 248, 0.2)" stroke-width="0.4" stroke-dasharray="2,2" />
                <line x1="150" y1="0" x2="150" y2="100" stroke="rgba(56, 189, 248, 0.12)" stroke-width="0.3" />
                {#if dot}
                  <circle cx={dot.x} cy={dot.y} r="6" fill="rgba(251, 191, 36, 0.2)">
                    <animate attributeName="r" values="4;10;4" dur="2.4s" repeatCount="indefinite" />
                    <animate attributeName="opacity" values="0.5;0.1;0.5" dur="2.4s" repeatCount="indefinite" />
                  </circle>
                  <circle cx={dot.x} cy={dot.y} r="2.2" fill="#fbbf24" stroke="#f59e0b" stroke-width="0.6" />
                {:else}
                  <!-- Fallback pin when coordinates are unknown -->
                  <foreignObject x="85" y="35" width="30" height="30">
                    <div xmlns="http://www.w3.org/1999/xhtml" style="display:flex;align-items:center;justify-content:center;width:100%;height:100%;color:#38bdf8;">
                      <svg viewBox="0 0 24 24" width="14" height="14" fill="currentColor">
                        <path d="M12 2C8.13 2 5 5.13 5 9c0 5.25 7 13 7 13s7-7.75 7-13c0-3.87-3.13-7-7-7zm0 9.5a2.5 2.5 0 0 1 0-5 2.5 2.5 0 0 1 0 5z" />
                      </svg>
                    </div>
                  </foreignObject>
                {/if}
              </svg>
            </div>
            <div class="flex-1 min-w-0">
              <div class="flex items-start justify-between gap-3">
                <div>
                  <h4 class="font-bold text-neutral-900 dark:text-white truncate">{port.displayName}</h4>
                  {#if port.country}
                    <p class="text-xs text-neutral-600 dark:text-neutral-400">{port.country}</p>
                  {/if}
                </div>
                <span
                  class="shrink-0 px-2 py-0.5 rounded-full text-[10px] font-semibold
                    bg-ocean-100 dark:bg-ocean-950/50 text-ocean-700 dark:text-ocean-400"
                >
                  {port.events.length} {port.events.length === 1 ? 'entry' : 'entries'}
                </span>
              </div>

              <div class="mt-2 flex flex-wrap gap-2 text-[11px] text-neutral-600 dark:text-neutral-400">
                {#if breakdown.views > 0}
                  <span class="px-1.5 py-0.5 rounded bg-violet-100 dark:bg-violet-950/40 text-violet-700 dark:text-violet-300">
                    {breakdown.views} viewed
                  </span>
                {/if}
                {#if breakdown.favorites > 0}
                  <span class="px-1.5 py-0.5 rounded bg-rose-100 dark:bg-rose-950/40 text-rose-700 dark:text-rose-300">
                    {breakdown.favorites} favorited
                  </span>
                {/if}
                {#if breakdown.hails > 0}
                  <span class="px-1.5 py-0.5 rounded bg-orange-100 dark:bg-orange-950/40 text-orange-700 dark:text-orange-300">
                    {breakdown.hails} contacted
                  </span>
                {/if}
                {#if breakdown.showings > 0}
                  <span class="px-1.5 py-0.5 rounded bg-emerald-100 dark:bg-emerald-950/40 text-emerald-700 dark:text-emerald-300">
                    {breakdown.showings} toured
                  </span>
                {/if}
              </div>
            </div>
          </button>

          {#if isExpanded}
            <div class="px-4 pb-4 space-y-2 border-t border-border/40 dark:border-neutral-800/60 pt-3">
              {#each port.events as event (event.id)}
                <JourneyEventCard {event} compact />
              {/each}
            </div>
          {/if}
        </div>
      {/each}
    </div>
  {/if}
</div>
