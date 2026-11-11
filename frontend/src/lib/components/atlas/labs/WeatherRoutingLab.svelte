<script lang="ts">
  /**
   * Weather Routing Lab
   *
   * Plan sailing passages considering wind forecasts. The user places
   * waypoints on a real Leaflet map (CARTO dark tiles), views wind conditions
   * along the route at different forecast hours via a time slider, and
   * evaluates whether the route is safe and efficient.
   */
  import { onMount, onDestroy } from 'svelte';
  import { fly } from 'svelte/transition';
  import { Sparkles, Clock, Info } from '@lucide/svelte';
  import gsap from 'gsap';
  import type * as LTypes from 'leaflet';
  import { initAtlasMap, createWindArrow, disableMapInteraction, type LeafletNamespace } from '../atlasLeafletUtils';

  import type { Waypoint, RouteEval, Scenario } from './weather-routing/types';
  import { SCENARIOS } from './weather-routing/scenarios';
  import {
    interpWind,
    windColor,
    isOnLand,
    isInShallows,
    findNearestWind,
    compassDir,
    formatTime,
    evaluateRoute as runEvaluateRoute,
  } from './weather-routing/routing';
  import { haversineNauticalMiles } from '../../dashboard/journey/journeyGeoUtils';

  import ScenarioHeader from './weather-routing/ScenarioHeader.svelte';
  import RouteSummary from './weather-routing/RouteSummary.svelte';
  import WindLegend from './weather-routing/WindLegend.svelte';
  import ActionButtons from './weather-routing/ActionButtons.svelte';
  import ScenarioProgress from './weather-routing/ScenarioProgress.svelte';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  // State
  let scenarioIdx = $state(0);
  let waypoints = $state<Waypoint[]>([]);
  let forecastHour = $state(0);
  let evaluation = $state<RouteEval | null>(null);
  let scenariosPassed = $state<Set<number>>(new Set());
  let labComplete = $state(false);
  let showTips = $state(false);
  let hoverWind = $state<{ dir: number; speed: number } | null>(null);

  // Leaflet state
  let mapContainer: HTMLDivElement | undefined = $state();
  let timeSliderEl: HTMLDivElement | undefined = $state();
  let windLegendEl: HTMLDivElement | undefined = $state();
  let L: LeafletNamespace | null = null;
  let mapInstance: LTypes.Map | null = null;
  let windGroup: LTypes.LayerGroup | null = null;
  let waypointGroup: LTypes.LayerGroup | null = null;
  let routeGroup: LTypes.LayerGroup | null = null;
  let harborGroup: LTypes.LayerGroup | null = null;
  let shallowGroup: LTypes.LayerGroup | null = null;
  let mapReady = $state(false);

  const scenario = $derived(SCENARIOS[scenarioIdx]);
  const canEvaluate = $derived(waypoints.length >= 2);
  const canAdvance = $derived(scenariosPassed.has(scenario.id));

  const currentWindField = $derived(
    scenario.wind.map((wp) => ({
      lat: wp.lat,
      lng: wp.lng,
      ...interpWind(wp.conditions, forecastHour)
    }))
  );

  // Map click → add waypoint
  function onMapClick(e: LTypes.LeafletMouseEvent) {
    if (evaluation) return;
    const { lat, lng } = e.latlng;

    if (isOnLand(scenario, lat, lng)) {
      if (L && mapInstance) {
        const mi = mapInstance;
        const flash = L.circleMarker([lat, lng], {
          radius: 12,
          color: '#ef4444',
          fillColor: '#ef4444',
          fillOpacity: 0.5,
          weight: 2
        }).addTo(mi);
        setTimeout(() => mi.removeLayer(flash), 600);
      }
      return;
    }

    if (isInShallows(scenario, lat, lng)) {
      if (L && mapInstance) {
        const mi = mapInstance;
        const flash = L.circleMarker([lat, lng], {
          radius: 12,
          color: '#facc15',
          fillColor: '#facc15',
          fillOpacity: 0.4,
          weight: 2
        }).addTo(mi);
        setTimeout(() => mi.removeLayer(flash), 800);
      }
    }

    waypoints = [...waypoints, { lat, lng }];
    evaluation = null;
  }

  function removeLastWaypoint() {
    if (waypoints.length === 0) return;
    waypoints = waypoints.slice(0, -1);
    evaluation = null;
  }

  function evaluateRoute() {
    const result = runEvaluateRoute(scenario, waypoints);
    if (!result) return;
    evaluation = result;

    if (result.passed) {
      scenariosPassed = new Set([...scenariosPassed, scenario.id]);
      if (scenariosPassed.size >= 3 && !labComplete) {
        labComplete = true;
        onComplete?.(100);
      }
    }
  }

  function nextScenario() {
    if (scenarioIdx < SCENARIOS.length - 1) {
      scenarioIdx++;
      waypoints = [];
      evaluation = null;
      forecastHour = 0;
      showTips = false;
    }
  }

  function reset() {
    scenarioIdx = 0;
    waypoints = [];
    evaluation = null;
    forecastHour = 0;
    scenariosPassed = new Set();
    labComplete = false;
    showTips = false;
  }

  function resetScenario() {
    waypoints = [];
    evaluation = null;
    forecastHour = 0;
    showTips = false;
  }

  function legColor(i: number): string {
    if (!evaluation || i >= evaluation.legs.length) return '#60a5fa';
    return evaluation.legs[i].color;
  }

  // Leaflet map management
  function destroyMap() {
    if (mapInstance) {
      mapInstance.off('click', onMapClick);
      mapInstance.off('mousemove');
      mapInstance.remove();
      mapInstance = null;
    }
    windGroup = null;
    waypointGroup = null;
    routeGroup = null;
    harborGroup = null;
    shallowGroup = null;
    mapReady = false;
  }

  function buildMap() {
    if (!L || !mapContainer) return;
    destroyMap();

    const sc = scenario;
    const handle = initAtlasMap(mapContainer, L, {
      center: sc.center,
      zoom: sc.zoom,
      scrollWheelZoom: true,
      zoomControl: true
    });
    mapInstance = handle.map;

    shallowGroup = L.layerGroup().addTo(mapInstance);
    harborGroup = L.layerGroup().addTo(mapInstance);
    windGroup = L.layerGroup().addTo(mapInstance);
    routeGroup = L.layerGroup().addTo(mapInstance);
    waypointGroup = L.layerGroup().addTo(mapInstance);

    renderShallows(sc);
    renderHarbors(sc);
    renderWindField();

    mapInstance.on('click', onMapClick);

    mapInstance.on('mousemove', (e: LTypes.LeafletMouseEvent) => {
      const { lat, lng } = e.latlng;
      hoverWind = findNearestWind(scenario, lat, lng, forecastHour);
    });

    mapReady = true;
  }

  function renderShallows(sc: Scenario) {
    if (!shallowGroup || !L) return;
    shallowGroup.clearLayers();
    for (const s of sc.shallows) {
      const radiusM = s.radiusNm * 1852;
      const circle = L.circle([s.center.lat, s.center.lng], {
        radius: radiusM,
        color: '#2a5a7a',
        fillColor: '#1a3a5a',
        fillOpacity: 0.5,
        weight: 1.5,
        dashArray: '6 3',
        interactive: false
      });
      circle.addTo(shallowGroup);

      const label = L.marker([s.center.lat, s.center.lng], {
        icon: L.divIcon({
          className: 'weather-routing-depth-label',
          html: `<span style="color:#4a8aaa;font-size:11px;font-weight:600;text-shadow:0 1px 3px rgba(0,0,0,0.8)">${s.depth}m</span>`,
          iconSize: [30, 16],
          iconAnchor: [15, 8]
        }),
        interactive: false
      });
      label.addTo(shallowGroup);
    }
  }

  function renderHarbors(sc: Scenario) {
    if (!harborGroup || !L) return;
    harborGroup.clearLayers();
    for (const harbor of sc.harbors) {
      L.circleMarker([harbor.lat, harbor.lng], {
        radius: 8,
        color: '#38bdf8',
        fillColor: '#0f2847',
        fillOpacity: 0.9,
        weight: 2,
        interactive: false
      }).addTo(harborGroup);

      L.circleMarker([harbor.lat, harbor.lng], {
        radius: 3,
        color: '#38bdf8',
        fillColor: '#38bdf8',
        fillOpacity: 1,
        weight: 0,
        interactive: false
      }).addTo(harborGroup);

      L.marker([harbor.lat, harbor.lng], {
        icon: L.divIcon({
          className: 'weather-routing-harbor-label',
          html: `<span style="color:#7dd3fc;font-size:11px;font-weight:600;white-space:nowrap;text-shadow:0 1px 4px rgba(0,0,0,0.9)">${harbor.name}</span>`,
          iconSize: [120, 18],
          iconAnchor: [60, -12]
        }),
        interactive: false
      }).addTo(harborGroup);
    }
  }

  function renderWindField() {
    if (!windGroup || !L || !mapInstance) return;
    windGroup.clearLayers();
    for (const wp of currentWindField) {
      createWindArrow(L, wp.lat, wp.lng, wp.dir, wp.speed, windGroup, undefined, windColor(wp.speed));
    }
  }

  function renderWaypointsAndRoute() {
    if (!waypointGroup || !routeGroup || !L) return;
    waypointGroup.clearLayers();
    routeGroup.clearLayers();

    for (let i = 1; i < waypoints.length; i++) {
      const prev = waypoints[i - 1];
      const wp = waypoints[i];
      const color = evaluation ? legColor(i - 1) : '#60a5fa';
      const dashArray = evaluation ? undefined : '8 5';

      L.polyline(
        [
          [prev.lat, prev.lng],
          [wp.lat, wp.lng]
        ],
        {
          color,
          weight: 3,
          opacity: 0.9,
          dashArray,
          lineCap: 'round',
          interactive: false
        }
      ).addTo(routeGroup);

      const midLat = (prev.lat + wp.lat) / 2;
      const midLng = (prev.lng + wp.lng) / 2;
      const dist = haversineNauticalMiles(prev, wp);
      let labelHtml = `<span style="color:#94a3b8;font-size:10px;font-weight:500;text-shadow:0 1px 3px rgba(0,0,0,0.9)">${dist.toFixed(1)}nm</span>`;
      if (evaluation && evaluation.legs[i - 1]) {
        const leg = evaluation.legs[i - 1];
        labelHtml += `<br><span style="color:${leg.color};font-size:9px;font-weight:500;text-shadow:0 1px 3px rgba(0,0,0,0.9)">${leg.boatSpeed.toFixed(1)}kt / ${formatTime(leg.timeHours)}</span>`;
      }
      L.marker([midLat, midLng], {
        icon: L.divIcon({
          className: 'weather-routing-leg-label',
          html: `<div style="text-align:center;line-height:1.3">${labelHtml}</div>`,
          iconSize: [100, 30],
          iconAnchor: [50, -4]
        }),
        interactive: false
      }).addTo(routeGroup);
    }

    for (let i = 0; i < waypoints.length; i++) {
      const wp = waypoints[i];
      const fillColor =
        i === 0 ? '#22c55e' : i === waypoints.length - 1 ? '#ef4444' : '#60a5fa';

      L.circleMarker([wp.lat, wp.lng], {
        radius: 7,
        color: '#ffffff',
        fillColor,
        fillOpacity: 0.95,
        weight: 1.5,
        interactive: false
      }).addTo(waypointGroup);

      L.marker([wp.lat, wp.lng], {
        icon: L.divIcon({
          className: 'weather-routing-wp-label',
          html: `<span style="color:#cbd5e1;font-size:10px;font-weight:700;text-shadow:0 1px 3px rgba(0,0,0,0.8)">${i + 1}</span>`,
          iconSize: [16, 16],
          iconAnchor: [-8, 8]
        }),
        interactive: false
      }).addTo(waypointGroup);
    }
  }

  // Reactive updates
  $effect(() => {
    void currentWindField;
    if (mapReady) {
      renderWindField();
    }
  });

  $effect(() => {
    void waypoints;
    void evaluation;
    if (mapReady) {
      renderWaypointsAndRoute();
    }
  });

  $effect(() => {
    void scenario;
    if (L && mapContainer) {
      queueMicrotask(() => buildMap());
    }
  });

  $effect(() => {
    if (L && timeSliderEl) {
      disableMapInteraction(timeSliderEl, L);
    }
  });

  $effect(() => {
    if (L && windLegendEl) {
      disableMapInteraction(windLegendEl, L);
    }
  });

  onMount(async () => {
    L = await import('leaflet');
    await import('leaflet/dist/leaflet.css');
    if (mapContainer) {
      buildMap();
      gsap.from(mapContainer, { opacity: 0, y: 12, duration: 0.6, ease: 'power2.out' });
    }
  });

  onDestroy(() => {
    destroyMap();
  });
</script>

<div class="space-y-4">
  <ScenarioHeader
    {scenario}
    {scenarioIdx}
    {showTips}
    onResetScenario={resetScenario}
    onResetAll={reset}
    onToggleTips={() => (showTips = !showTips)}
  />

  <div class="flex flex-col xl:flex-row gap-4 items-start">
    <div class="flex-shrink-0 relative">
      <div
        bind:this={mapContainer}
        class="rounded-xl border border-ocean-800/60 cursor-crosshair"
        style="width: 600px; height: 450px; background: #040816;"
        role="application"
        aria-label="Nautical chart — click to place waypoints"
      ></div>

      <div
        bind:this={timeSliderEl}
        class="absolute bottom-3 left-3 right-3 bg-[#0a1628]/90 backdrop-blur-sm rounded-lg border border-ocean-800/40 px-3 py-2 z-[1000]"
      >
        <div class="flex items-center gap-3">
          <Clock class="w-4 h-4 text-neutral-500 flex-shrink-0" />
          <input
            type="range"
            min="0"
            max={scenario.maxHours}
            step="0.5"
            bind:value={forecastHour}
            class="flex-1 accent-ocean-500 h-1.5 bg-neutral-800 rounded-full cursor-pointer"
          />
          <span class="text-sm font-mono text-neutral-400 w-16 text-right">
            T+{forecastHour.toFixed(0)}h
          </span>
        </div>
        <div class="flex justify-between text-[10px] text-neutral-600 mt-1 px-1">
          {#each scenario.timeSteps as ts}
            <span>{ts}h</span>
          {/each}
        </div>
        {#if hoverWind}
          <div class="text-xs text-neutral-500 mt-1">
            Wind at cursor: <span class="font-semibold" style="color: {windColor(hoverWind.speed)}"
              >{hoverWind.speed.toFixed(0)}kt {compassDir(hoverWind.dir)}</span
            >
          </div>
        {/if}
      </div>
    </div>

    <div class="flex-1 min-w-[260px] space-y-4">
      <RouteSummary {waypoints} {evaluation} {scenario} />

      <div bind:this={windLegendEl}>
        <WindLegend />
      </div>

      <ActionButtons
        waypointCount={waypoints.length}
        {canEvaluate}
        {evaluation}
        {canAdvance}
        isLastScenario={scenarioIdx >= SCENARIOS.length - 1}
        onRemoveLast={removeLastWaypoint}
        onEvaluate={evaluateRoute}
        onResetScenario={resetScenario}
        onNextScenario={nextScenario}
      />

      <ScenarioProgress
        scenarios={SCENARIOS}
        {scenarioIdx}
        {scenariosPassed}
      />

      {#if labComplete}
        <div
          class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
          in:fly={{ y: 8, duration: 400 }}
        >
          <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
          <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
            Lab Complete!
          </h3>
          <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
            You've mastered weather routing across all three scenarios. +100 XP
          </p>
        </div>
      {/if}

      {#if waypoints.length === 0 && !labComplete}
        <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2">
          <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
          <span>
            Click the map to place waypoints from {scenario.harbors[0].name} to {scenario.harbors[
              scenario.harbors.length - 1
            ].name}. Use the time slider to preview wind conditions at different hours. Evaluate
            your route when ready.
          </span>
        </div>
      {/if}
    </div>
  </div>
</div>

<style>
  :global(.weather-routing-depth-label),
  :global(.weather-routing-harbor-label),
  :global(.weather-routing-leg-label),
  :global(.weather-routing-wp-label) {
    background: transparent !important;
    border: none !important;
    box-shadow: none !important;
  }
  :global(.atlas-wind-arrow) {
    background: transparent !important;
    border: none !important;
  }
</style>

