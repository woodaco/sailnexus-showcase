<script lang="ts">
  /**
   * Hurricane Tracking Diagram
   *
   * Interactive Leaflet map of the Atlantic basin showing an animated hurricane
   * track with recurvature, dangerous/navigable semicircles, wind field
   * circles, forecast cone, Saffir-Simpson indicator, and escape routes.
   *
   * Converted from hardcoded SVG to real CARTO dark tiles with Leaflet overlays.
   */
  import { onMount, onDestroy } from 'svelte';
  import type * as LTypes from 'leaflet';
  import { initAtlasMap, type LeafletNamespace } from '$lib/components/atlas/atlasLeafletUtils';
  import {
    SEASONS,
    CATEGORIES,
    TRACK_POINTS,
    EARLY_SEASON_TRACKS,
    LATE_SEASON_TRACKS,
    getTrackPosition,
    bearingDeg,
    type SeasonKey
  } from './hurricaneTrackingData';

  let season = $state<SeasonKey>('peak');

  const activeSeason = $derived(SEASONS.find((s) => s.key === season)!);

  let showRule123 = $state(false);
  let showEscapeRoutes = $state(false);

  // Animated storm track
  let stormProgress = $state(0); // 0 to 1, position along track
  let animFrame: number;
  let isAnimating = $state(false);

  const stormPos = $derived(getTrackPosition(stormProgress));
  const currentCat = $derived(CATEGORIES[stormPos.catIndex]);
  const windFieldRadius = $derived(currentCat.windField);

  function startAnimation() {
    isAnimating = true;
    stormProgress = 0;
    let lastTime = 0;
    function tick(time: number) {
      if (!isAnimating) return;
      const dt = time - lastTime;
      lastTime = time;
      stormProgress = Math.min(1, stormProgress + dt / 15000); // 15 second full animation
      if (stormProgress >= 1) {
        isAnimating = false;
        return;
      }
      animFrame = requestAnimationFrame(tick);
    }
    animFrame = requestAnimationFrame(tick);
  }

  function stopAnimation() {
    isAnimating = false;
    cancelAnimationFrame(animFrame);
  }

  // Leaflet state

  let mapContainer: HTMLDivElement | undefined = $state();
  let map: LTypes.Map | null = null;
  let L: LeafletNamespace | null = null;

  // Layer groups
  let trackGroup: LTypes.LayerGroup | null = null;
  let forecastGroup: LTypes.LayerGroup | null = null;
  let windFieldGroup: LTypes.LayerGroup | null = null;
  let rule123Group: LTypes.LayerGroup | null = null;
  let escapeGroup: LTypes.LayerGroup | null = null;
  let seasonTrackGroup: LTypes.LayerGroup | null = null;
  let stormMarker: LTypes.Marker | null = null;
  let mdrRect: LTypes.Rectangle | null = null;
  let titleMarker: LTypes.Marker | null = null;

  // Wind pulse for hurricane symbol CSS animation
  let windPulse = $state(0);
  let pulseFrame: number;

  // Map initialization

  async function initMap() {
    if (!mapContainer) return;

    L = await import('leaflet');
    await import('leaflet/dist/leaflet.css');

    const handle = initAtlasMap(mapContainer, L, {
      center: [25, -55],
      zoom: 3,
      minZoom: 2,
      maxZoom: 8,
      scrollWheelZoom: true,
      zoomControl: true,
    });
    map = handle.map;

    // Create persistent layer groups
    trackGroup = L.layerGroup().addTo(map);
    forecastGroup = L.layerGroup().addTo(map);
    windFieldGroup = L.layerGroup().addTo(map);
    rule123Group = L.layerGroup();
    escapeGroup = L.layerGroup();
    seasonTrackGroup = L.layerGroup().addTo(map);

    // MDR rectangle (always visible)
    mdrRect = L.rectangle([[10, -60], [20, -20]], {
      color: '#ef4444',
      weight: 1,
      dashArray: '6 4',
      fillColor: '#ef4444',
      fillOpacity: 0.06,
      interactive: false,
    }).addTo(map);

    // MDR label
    const mdrIcon = L.divIcon({
      className: 'hurricane-mdr-label',
      html: '<div style="color: #ef4444; font-size: 11px; font-weight: 600; white-space: nowrap; opacity: 0.8; text-shadow: 0 1px 4px rgba(0,0,0,0.8);">Main Development Region (MDR)</div>',
      iconSize: [200, 20],
      iconAnchor: [100, 10],
    });
    L.marker([20.5, -40], { icon: mdrIcon, interactive: false, keyboard: false }).addTo(map);

    // Title marker
    const titleIcon = L.divIcon({
      className: 'hurricane-title',
      html: '<div style="color: #e2e8f0; font-size: 15px; font-weight: 700; white-space: nowrap; text-shadow: 0 2px 8px rgba(0,0,0,0.9);">Atlantic Hurricane Tracks</div>',
      iconSize: [220, 24],
      iconAnchor: [110, 12],
    });
    titleMarker = L.marker([48, -55], { icon: titleIcon, interactive: false, keyboard: false }).addTo(map);

    rebuildSeasonLayers();
    rebuildStormLayers();
  }

  // Season-specific layers

  function rebuildSeasonLayers() {
    if (!map || !L || !seasonTrackGroup) return;
    // Local aliases for narrowed non-null types
    const lf = L;
    const stg = seasonTrackGroup;
    stg.clearLayers();

    if (season === 'early') {
      // Early season: Gulf of Mexico tracks
      lf.polyline(EARLY_SEASON_TRACKS.primary, {
        color: '#eab308',
        weight: 3,
        dashArray: '8 4',
        opacity: 0.9,
      }).addTo(stg);

      lf.polyline(EARLY_SEASON_TRACKS.secondary, {
        color: '#eab308',
        weight: 2,
        dashArray: '6 4',
        opacity: 0.6,
      }).addTo(stg);

      // Formation zone
      lf.circle([23, -88], {
        radius: 250000,
        color: '#eab308',
        weight: 1,
        dashArray: '4 4',
        fillColor: '#eab308',
        fillOpacity: 0.06,
        interactive: false,
      }).addTo(stg);

      const fzIcon = lf.divIcon({
        className: 'hurricane-zone-label',
        html: '<div style="color: #eab308; font-size: 11px; font-weight: 500; white-space: nowrap; opacity: 0.8; text-shadow: 0 1px 4px rgba(0,0,0,0.8);">Gulf formation zone</div>',
        iconSize: [140, 16],
        iconAnchor: [70, 8],
      });
      lf.marker([23, -88], { icon: fzIcon, interactive: false, keyboard: false }).addTo(stg);

    } else if (season === 'late') {
      // Late season: Caribbean tracks
      lf.polyline(LATE_SEASON_TRACKS.primary, {
        color: '#8b5cf6',
        weight: 3,
        dashArray: '8 4',
        opacity: 0.9,
      }).addTo(stg);

      lf.polyline(LATE_SEASON_TRACKS.secondary, {
        color: '#8b5cf6',
        weight: 2,
        dashArray: '6 4',
        opacity: 0.5,
      }).addTo(stg);

      // Formation zone
      lf.circle([15, -73], {
        radius: 220000,
        color: '#8b5cf6',
        weight: 1,
        dashArray: '4 4',
        fillColor: '#8b5cf6',
        fillOpacity: 0.06,
        interactive: false,
      }).addTo(stg);

      const lzIcon = lf.divIcon({
        className: 'hurricane-zone-label',
        html: '<div style="color: #8b5cf6; font-size: 11px; font-weight: 500; white-space: nowrap; opacity: 0.8; text-shadow: 0 1px 4px rgba(0,0,0,0.8);">Late-season zone</div>',
        iconSize: [130, 16],
        iconAnchor: [65, 8],
      });
      lf.marker([15, -73], { icon: lzIcon, interactive: false, keyboard: false }).addTo(stg);
    }
    // Peak season: no static season tracks needed (the animated track handles it)
  }

  // Storm track + overlays (peak season)

  function rebuildStormLayers() {
    if (!map || !L) return;
    // Local aliases for narrowed non-null types
    const lf = L;
    const mp = map;
    const tg = trackGroup!;
    const fg = forecastGroup!;
    const wfg = windFieldGroup!;
    const rg = rule123Group!;
    const eg = escapeGroup!;

    // Clear all storm-related groups
    trackGroup?.clearLayers();
    forecastGroup?.clearLayers();
    windFieldGroup?.clearLayers();
    rule123Group?.clearLayers();
    escapeGroup?.clearLayers();

    if (stormMarker) {
      mp.removeLayer(stormMarker);
      stormMarker = null;
    }

    if (season !== 'peak') return;

    // Faded full track path
    const fullLatLngs: [number, number][] = TRACK_POINTS.map(p => [p.lat, p.lng]);
    lf.polyline(fullLatLngs, {
      color: '#ef4444',
      weight: 1.5,
      dashArray: '6 4',
      opacity: 0.2,
      interactive: false,
    }).addTo(tg);

    // Completed track segments colored by category
    const completedIdx = Math.floor(stormProgress * (TRACK_POINTS.length - 1));
    for (let i = 0; i < completedIdx && i < TRACK_POINTS.length - 1; i++) {
      const p0 = TRACK_POINTS[i];
      const p1 = TRACK_POINTS[i + 1];
      lf.polyline([[p0.lat, p0.lng], [p1.lat, p1.lng]], {
        color: CATEGORIES[p0.cat].color,
        weight: 3,
        opacity: 0.85,
        lineCap: 'round',
        lineJoin: 'round',
        interactive: false,
      }).addTo(tg);
    }

    // Category dots at completed track points
    for (let i = 0; i <= completedIdx && i < TRACK_POINTS.length; i++) {
      const tp = TRACK_POINTS[i];
      lf.circleMarker([tp.lat, tp.lng], {
        radius: 4,
        color: CATEGORIES[tp.cat].color,
        fillColor: CATEGORIES[tp.cat].color,
        fillOpacity: 0.85,
        weight: 1,
        interactive: false,
      }).addTo(tg);
    }

    // Current storm position
    const pos = stormPos;
    const cat = currentCat;

    // Compute bearing for semicircle orientation
    const nextPos = getTrackPosition(Math.min(1, stormProgress + 0.05));
    const bearing = bearingDeg(pos.lat, pos.lng, nextPos.lat, nextPos.lng);

    // Wind field circle
    if (windFieldRadius > 0) {
      lf.circle([pos.lat, pos.lng], {
        radius: windFieldRadius,
        color: cat.color,
        weight: 1,
        fillColor: cat.color,
        fillOpacity: 0.08,
        opacity: 0.6,
        interactive: false,
      }).addTo(wfg);

      // Dangerous semicircle (right side of track in NH)
      // and navigable semicircle (left side) using divIcon with SVG
      const semicircleSize = 80; // px size for the divIcon
      const dangerHtml = `
        <svg width="${semicircleSize}" height="${semicircleSize}" viewBox="0 0 100 100" style="transform: rotate(${bearing}deg);">
          <path d="M50,50 m0,-45 a45,45 0 0,1 0,90 z" fill="rgba(239,68,68,0.12)" stroke="#ef4444" stroke-width="1" stroke-dasharray="4 3" opacity="0.6"/>
          <text x="72" y="50" fill="#ef4444" font-size="7" font-weight="600" text-anchor="middle" dominant-baseline="middle" transform="rotate(${-bearing}, 72, 50)">DANGER</text>
        </svg>`;
      const navHtml = `
        <svg width="${semicircleSize}" height="${semicircleSize}" viewBox="0 0 100 100" style="transform: rotate(${bearing}deg);">
          <path d="M50,50 m0,45 a45,45 0 0,1 0,-90 z" fill="rgba(59,130,246,0.08)" stroke="#3b82f6" stroke-width="1" stroke-dasharray="4 3" opacity="0.5"/>
          <text x="28" y="50" fill="#3b82f6" font-size="7" font-weight="600" text-anchor="middle" dominant-baseline="middle" transform="rotate(${-bearing}, 28, 50)">NAV</text>
        </svg>`;

      const dangerIcon = lf.divIcon({
        className: 'hurricane-semicircle',
        html: dangerHtml,
        iconSize: [semicircleSize, semicircleSize],
        iconAnchor: [semicircleSize / 2, semicircleSize / 2],
      });
      lf.marker([pos.lat, pos.lng], { icon: dangerIcon, interactive: false, keyboard: false }).addTo(wfg);

      const navIcon = lf.divIcon({
        className: 'hurricane-semicircle',
        html: navHtml,
        iconSize: [semicircleSize, semicircleSize],
        iconAnchor: [semicircleSize / 2, semicircleSize / 2],
      });
      lf.marker([pos.lat, pos.lng], { icon: navIcon, interactive: false, keyboard: false }).addTo(wfg);
    }

    // Forecast cone (3 circles ahead of storm)
    if (stormProgress < 0.85) {
      const ahead1 = getTrackPosition(Math.min(1, stormProgress + 0.15));
      const ahead2 = getTrackPosition(Math.min(1, stormProgress + 0.3));
      const ahead3 = getTrackPosition(Math.min(1, stormProgress + 0.45));

      lf.circle([ahead1.lat, ahead1.lng], {
        radius: 50000,
        color: cat.color,
        weight: 1,
        dashArray: '4 3',
        fillColor: cat.color,
        fillOpacity: 0.05,
        opacity: 0.5,
        interactive: false,
      }).addTo(fg);

      lf.circle([ahead2.lat, ahead2.lng], {
        radius: 80000,
        color: cat.color,
        weight: 1,
        dashArray: '4 3',
        fillColor: cat.color,
        fillOpacity: 0.04,
        opacity: 0.4,
        interactive: false,
      }).addTo(fg);

      lf.circle([ahead3.lat, ahead3.lng], {
        radius: 120000,
        color: cat.color,
        weight: 1,
        dashArray: '4 3',
        fillColor: cat.color,
        fillOpacity: 0.03,
        opacity: 0.3,
        interactive: false,
      }).addTo(fg);
    }

    // Hurricane symbol marker
    const hurricaneHtml = `
      <div class="hurricane-icon-wrapper" style="color: ${cat.color}; filter: drop-shadow(0 0 8px ${cat.color}80);">
        <svg viewBox="0 0 20 20" width="24" height="24" style="animation: hurricane-spin 3s linear infinite;">
          <circle cx="10" cy="10" r="3" fill="none" stroke="currentColor" stroke-width="1.5" />
          <path d="M10,3 Q14,7 10,10 Q6,13 10,17" fill="none" stroke="currentColor" stroke-width="1.2" />
          <path d="M10,3 Q6,7 10,10 Q14,13 10,17" fill="none" stroke="currentColor" stroke-width="1.2" />
        </svg>
      </div>`;
    const hurricaneIcon = lf.divIcon({
      className: 'hurricane-symbol',
      html: hurricaneHtml,
      iconSize: [24, 24],
      iconAnchor: [12, 12],
    });
    stormMarker = lf.marker([pos.lat, pos.lng], {
      icon: hurricaneIcon,
      zIndexOffset: 600,
      interactive: false,
      keyboard: false,
    }).addTo(mp);

    // Category badge above storm
    const badgeHtml = `<div style="background: ${cat.color}; color: #fff; font-size: 11px; font-weight: 700; padding: 2px 8px; border-radius: 4px; white-space: nowrap; text-shadow: 0 1px 2px rgba(0,0,0,0.5); box-shadow: 0 2px 8px rgba(0,0,0,0.4);">${cat.cat}</div>`;
    const badgeIcon = lf.divIcon({
      className: 'hurricane-badge',
      html: badgeHtml,
      iconSize: [40, 18],
      iconAnchor: [20, 40], // positioned above the storm
    });
    lf.marker([pos.lat, pos.lng], { icon: badgeIcon, interactive: false, keyboard: false }).addTo(tg);

    // 1-2-3 Rule overlay
    if (stormProgress < 0.85) {
      const r1Pos = getTrackPosition(Math.min(1, stormProgress + 0.15));
      const r2Pos = getTrackPosition(Math.min(1, stormProgress + 0.3));
      const r3Pos = getTrackPosition(Math.min(1, stormProgress + 0.45));

      // 24hr / 100 NM
      lf.circle([r1Pos.lat, r1Pos.lng], {
        radius: 185200,
        color: '#fbbf24',
        weight: 1.5,
        dashArray: '6 4',
        fillColor: '#fbbf24',
        fillOpacity: 0.08,
        interactive: false,
      }).addTo(rg);
      const label24 = lf.divIcon({
        className: 'hurricane-rule-label',
        html: '<div style="color: #fbbf24; font-size: 10px; font-weight: 600; white-space: nowrap; text-shadow: 0 1px 4px rgba(0,0,0,0.9);">24hr / 100 NM</div>',
        iconSize: [100, 14],
        iconAnchor: [50, 24],
      });
      lf.marker([r1Pos.lat, r1Pos.lng], { icon: label24, interactive: false, keyboard: false }).addTo(rg);

      // 48hr / 200 NM
      lf.circle([r2Pos.lat, r2Pos.lng], {
        radius: 370400,
        color: '#f97316',
        weight: 1.5,
        dashArray: '6 4',
        fillColor: '#f97316',
        fillOpacity: 0.06,
        interactive: false,
      }).addTo(rg);
      const label48 = lf.divIcon({
        className: 'hurricane-rule-label',
        html: '<div style="color: #f97316; font-size: 10px; font-weight: 600; white-space: nowrap; text-shadow: 0 1px 4px rgba(0,0,0,0.9);">48hr / 200 NM</div>',
        iconSize: [100, 14],
        iconAnchor: [50, 24],
      });
      lf.marker([r2Pos.lat, r2Pos.lng], { icon: label48, interactive: false, keyboard: false }).addTo(rg);

      // 72hr / 300 NM
      lf.circle([r3Pos.lat, r3Pos.lng], {
        radius: 555600,
        color: '#ef4444',
        weight: 1.5,
        dashArray: '6 4',
        fillColor: '#ef4444',
        fillOpacity: 0.04,
        interactive: false,
      }).addTo(rg);
      const label72 = lf.divIcon({
        className: 'hurricane-rule-label',
        html: '<div style="color: #ef4444; font-size: 10px; font-weight: 600; white-space: nowrap; text-shadow: 0 1px 4px rgba(0,0,0,0.9);">72hr / 300 NM</div>',
        iconSize: [100, 14],
        iconAnchor: [50, 24],
      });
      lf.marker([r3Pos.lat, r3Pos.lng], { icon: label72, interactive: false, keyboard: false }).addTo(rg);

      // Forecast track line from storm to 72hr position
      lf.polyline([[pos.lat, pos.lng], [r3Pos.lat, r3Pos.lng]], {
        color: '#f8fafc',
        weight: 1,
        dashArray: '4 3',
        opacity: 0.4,
        interactive: false,
      }).addTo(rg);
    }

    // Escape routes
    if (windFieldRadius > 0) {
      // Perpendicular escape to navigable side (left of track in NH)
      const perpAngle1 = ((bearing - 90 + 360) % 360) * (Math.PI / 180);
      const escapeDist = 0.04; // degrees offset for visual arrow length
      const esc1End: [number, number] = [
        pos.lat + Math.cos(perpAngle1) * escapeDist * 4,
        pos.lng + Math.sin(perpAngle1) * escapeDist * 4 / Math.cos(pos.lat * Math.PI / 180),
      ];

      lf.polyline([[pos.lat, pos.lng], esc1End], {
        color: '#22c55e',
        weight: 2.5,
        dashArray: '6 4',
        opacity: 0.7,
        interactive: false,
      }).addTo(eg);

      // Label at end of escape route
      const escLabel1 = lf.divIcon({
        className: 'hurricane-escape-label',
        html: '<div style="color: #22c55e; font-size: 10px; font-weight: 600; white-space: nowrap; text-shadow: 0 1px 4px rgba(0,0,0,0.9);">Escape to<br/>nav. side</div>',
        iconSize: [80, 28],
        iconAnchor: [40, 14],
      });
      lf.marker(esc1End, { icon: escLabel1, interactive: false, keyboard: false }).addTo(eg);

      // Second route: perpendicular other direction (for running perpendicular)
      const perpAngle2 = ((bearing + 90 + 360) % 360) * (Math.PI / 180);
      const esc2End: [number, number] = [
        pos.lat + Math.cos(perpAngle2) * escapeDist * 3,
        pos.lng + Math.sin(perpAngle2) * escapeDist * 3 / Math.cos(pos.lat * Math.PI / 180),
      ];

      lf.polyline([[pos.lat, pos.lng], esc2End], {
        color: '#22c55e',
        weight: 1.5,
        dashArray: '5 4',
        opacity: 0.5,
        interactive: false,
      }).addTo(eg);

      const escLabel2 = lf.divIcon({
        className: 'hurricane-escape-label',
        html: '<div style="color: #22c55e; font-size: 9px; font-weight: 500; white-space: nowrap; text-shadow: 0 1px 4px rgba(0,0,0,0.9);">Run perpendicular</div>',
        iconSize: [110, 14],
        iconAnchor: [55, 7],
      });
      lf.marker(esc2End, { icon: escLabel2, interactive: false, keyboard: false }).addTo(eg);
    }

    // Toggle layer visibility
    updateLayerVisibility();
  }

  function updateLayerVisibility() {
    if (!map || !rule123Group || !escapeGroup) return;

    if (showRule123 && season === 'peak') {
      if (!map.hasLayer(rule123Group)) map.addLayer(rule123Group);
    } else {
      if (map.hasLayer(rule123Group)) map.removeLayer(rule123Group);
    }

    if (showEscapeRoutes && season === 'peak') {
      if (!map.hasLayer(escapeGroup)) map.addLayer(escapeGroup);
    } else {
      if (map.hasLayer(escapeGroup)) map.removeLayer(escapeGroup);
    }
  }

  // Effects

  // Rebuild season layers when season changes
  $effect(() => {
    const _season = season;
    if (map && L) {
      rebuildSeasonLayers();
      rebuildStormLayers();
    }
  });

  // Update storm overlays when progress changes
  $effect(() => {
    const _progress = stormProgress;
    const _catIndex = stormPos.catIndex;
    if (map && L && season === 'peak') {
      rebuildStormLayers();
    }
  });

  // Toggle layer visibility when overlay flags change
  $effect(() => {
    const _rule = showRule123;
    const _escape = showEscapeRoutes;
    updateLayerVisibility();
  });

  // Lifecycle

  onMount(() => {
    // Wind pulse animation
    let lastTime = 0;
    function tick(time: number) {
      const dt = time - lastTime;
      lastTime = time;
      windPulse += (dt / 1000) * 3;
      pulseFrame = requestAnimationFrame(tick);
    }
    pulseFrame = requestAnimationFrame(tick);

    initMap();

    return () => {
      cancelAnimationFrame(pulseFrame);
      cancelAnimationFrame(animFrame);
    };
  });

  onDestroy(() => {
    cancelAnimationFrame(pulseFrame);
    cancelAnimationFrame(animFrame);
    isAnimating = false;

    if (map) {
      map.remove();
      map = null;
    }
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — animate a storm track, toggle overlays, or drag the storm position slider
  </div>

  <div
    bind:this={mapContainer}
    class="w-full max-w-[720px] mx-auto aspect-[16/10] rounded-xl overflow-hidden"
    style="background-color: #040816;"
    role="img"
    aria-label="Atlantic hurricane tracking diagram with animated storm track, Saffir-Simpson scale, and the 1-2-3 rule"
  ></div>

  <div class="max-w-[720px] mx-auto space-y-3">
    <!-- Season toggle -->
    <div class="flex rounded-xl overflow-hidden border border-neutral-200 dark:border-neutral-800">
      {#each SEASONS as s}
        <button
          type="button"
          onclick={() => (season = s.key)}
          class="flex-1 px-3 py-2.5 text-sm font-medium transition-all duration-200
            {season === s.key
              ? 'text-white shadow-inner'
              : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
          style={season === s.key ? `background-color: ${s.color}` : ''}
        >
          <span class="block">{s.label}</span>
          <span class="block text-[10px] opacity-70">{s.subtitle}</span>
        </button>
      {/each}
    </div>

    <!-- Storm animation controls (peak season only) -->
    {#if season === 'peak'}
      <div class="space-y-2">
        <div class="flex items-center gap-3">
          <button
            type="button"
            onclick={() => isAnimating ? stopAnimation() : startAnimation()}
            class="flex items-center gap-2 px-3 py-2 rounded-lg text-sm font-medium transition-all duration-200 border bg-neutral-50 dark:bg-neutral-900 border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-800"
          >
            <svg class="w-4 h-4" viewBox="0 0 20 20" fill="currentColor">
              {#if isAnimating}
                <rect x="5" y="4" width="3" height="12" rx="1" />
                <rect x="12" y="4" width="3" height="12" rx="1" />
              {:else}
                <path d="M6 4l10 6-10 6V4z" />
              {/if}
            </svg>
            {isAnimating ? 'Pause' : 'Animate'} Storm Track
          </button>

          <!-- Category display -->
          <div class="flex items-center gap-2">
            <span class="w-3 h-3 rounded-full" style="background-color: {currentCat.color}"></span>
            <span class="text-sm font-medium text-neutral-900 dark:text-neutral-100">{currentCat.cat} — {currentCat.label}</span>
          </div>
        </div>

        <!-- Storm progress slider -->
        <div class="px-2">
          <label class="block text-xs text-neutral-500 dark:text-neutral-400 mb-1">
            <span>Storm progress: <strong class="text-neutral-900 dark:text-neutral-100">{Math.round(stormProgress * 100)}%</strong></span>
            <input
              type="range"
              min="0"
              max="100"
              value={Math.round(stormProgress * 100)}
              oninput={(e) => { stopAnimation(); stormProgress = parseInt((e.target as HTMLInputElement).value) / 100; }}
              aria-label="Storm progress"
              class="w-full h-2 rounded-lg appearance-none cursor-pointer bg-neutral-200 dark:bg-neutral-800 accent-ocean-500"
            />
          </label>
          <div class="flex justify-between text-[10px] text-neutral-500 mt-1">
            <span>Formation</span>
            <span>Peak</span>
            <span>Extratropical</span>
          </div>
        </div>
      </div>
    {/if}

    <!-- Toggle buttons row -->
    <div class="flex flex-wrap items-center gap-2">
      <button
        type="button"
        onclick={() => (showRule123 = !showRule123)}
        class="flex items-center gap-2 px-3 py-2 rounded-lg text-sm font-medium transition-all duration-200 border
          {showRule123
            ? 'bg-amber-500/10 border-amber-500/30 text-amber-400'
            : 'bg-neutral-50 dark:bg-neutral-900 border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400'}"
      >
        <svg class="w-4 h-4" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.5">
          <circle cx="10" cy="10" r="3" /><circle cx="10" cy="10" r="6" stroke-dasharray="3 2" /><circle cx="10" cy="10" r="9" stroke-dasharray="3 2" />
        </svg>
        1-2-3 Rule
      </button>

      {#if season === 'peak'}
        <button
          type="button"
          onclick={() => (showEscapeRoutes = !showEscapeRoutes)}
          class="flex items-center gap-2 px-3 py-2 rounded-lg text-sm font-medium transition-all duration-200 border
            {showEscapeRoutes
              ? 'bg-green-500/10 border-green-500/30 text-green-400'
              : 'bg-neutral-50 dark:bg-neutral-900 border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400'}"
        >
          <svg class="w-4 h-4" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.5">
            <path d="M10 2 L10 10 L16 16" />
          </svg>
          Escape Routes
        </button>
      {/if}

      {#if showRule123}
        <span class="text-xs text-neutral-500 dark:text-neutral-400">
          Mariner's rule: avoid the 100/200/300 NM error circles at 24/48/72 hours
        </span>
      {/if}
    </div>

    <!-- Season description -->
    <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
      <div class="text-neutral-900 dark:text-neutral-100 text-sm font-medium">{activeSeason.description}</div>
    </div>

    <!-- Saffir-Simpson legend -->
    <div class="flex flex-wrap gap-1.5">
      {#each CATEGORIES as cat}
        <div class="flex items-center gap-1.5 px-2 py-1 rounded-md bg-neutral-50 dark:bg-neutral-900 text-xs" style={season === 'peak' && currentCat.cat === cat.cat ? `border: 1px solid ${cat.color}40; background-color: ${cat.color}10` : ''}>
          <span class="w-2.5 h-2.5 rounded-full" style="background-color: {cat.color}"></span>
          <span class="text-neutral-600 dark:text-neutral-400">{cat.cat}</span>
          <span class="text-neutral-500 dark:text-neutral-400">{cat.kt} kt</span>
        </div>
      {/each}
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Atlantic hurricane tracks by season. In the Northern Hemisphere, the dangerous semicircle is to the right of the storm's path — always sail to the navigable (left) side.
  </figcaption>
</figure>

<style>
  /* ── Leaflet container dark theme ─────────────────────────────── */
  :global(.leaflet-container) {
    background: #040816 !important;
  }
  :global(.leaflet-tile-pane) {
    background: #040816 !important;
  }

  /* ── Leaflet zoom controls ────────────────────────────────────── */
  :global(.leaflet-control-zoom a) {
    background: rgba(15, 23, 42, 0.9) !important;
    color: white !important;
    border-color: rgba(56, 189, 248, 0.2) !important;
  }
  :global(.leaflet-control-zoom a:hover) {
    background: rgba(30, 58, 95, 0.95) !important;
  }

  /* ── Tooltips ─────────────────────────────────────────────────── */
  :global(.atlas-map-tooltip) {
    background: rgba(15, 23, 42, 0.95) !important;
    border: 1px solid rgba(56, 189, 248, 0.3) !important;
    color: white !important;
    font-size: 12px !important;
    border-radius: 8px !important;
    padding: 6px 10px !important;
  }

  /* ── Hurricane icon animation ───────────────────────────────── */
  :global(.hurricane-symbol) {
    background: none !important;
    border: none !important;
  }

  :global(.hurricane-icon-wrapper) {
    display: flex;
    align-items: center;
    justify-content: center;
  }

  @keyframes -global-hurricane-spin {
    from { transform: rotate(0deg); }
    to { transform: rotate(360deg); }
  }

  /* ── Strip default divIcon styling ──────────────────────────── */
  :global(.hurricane-semicircle),
  :global(.hurricane-badge),
  :global(.hurricane-mdr-label),
  :global(.hurricane-title),
  :global(.hurricane-zone-label),
  :global(.hurricane-rule-label),
  :global(.hurricane-escape-label) {
    background: none !important;
    border: none !important;
  }
</style>
