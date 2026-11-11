<script lang="ts">
  // The Voyage hero globe — Leaflet world map with glowing waypoints + GSAP-
  // interpolated sailboat marker. Coordinator: closure-bound Leaflet state
  // stays here; pure helpers in journeyHeroGlobeHelpers.ts; presentational
  // overlays (legend, loading, thread chip) are sibling components.
  import { onMount, onDestroy } from 'svelte';
  import { browser } from '$app/environment';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { bearingDegrees, sampleFlightArc, type LatLng, type LegKind } from './journeyGeoUtils';
  import { createSailboatMarker, type SailboatMarkerHandle } from './JourneySailboatMarker';
  import {
    createCoursePolyline,
    type CoursePolylineHandle,
    type CourseSegment
  } from './JourneyCoursePolyline';
  import JourneyCompassRose from './JourneyCompassRose.svelte';
  import JourneyHudReadout from './JourneyHudReadout.svelte';
  import JourneyGlobeLegend from './JourneyGlobeLegend.svelte';
  import JourneyGlobeLoadingOverlay from './JourneyGlobeLoadingOverlay.svelte';
  import JourneyThreadHighlightChip from './JourneyThreadHighlightChip.svelte';
  import {
    isPriorityEvent,
    waypointColor,
    buildTooltipHtml,
    buildWaypointIconHtml,
    buildDreamGlyphIconHtml,
    buildDreamGlyphTooltipHtml,
    prefersReducedMotion
  } from './journeyHeroGlobeHelpers';
  import { GLOBE_SAMPLING_THRESHOLD, LIVE_SPLASH_DURATION_MS } from './journeyConstants';
  import { logger } from '$lib/utils/logger';

  const log = logger.scoped('JourneyHeroGlobe');

  let containerEl: HTMLDivElement;
  let mapEl: HTMLDivElement;
  let L: typeof import('leaflet') | null = null;
  let map: import('leaflet').Map | null = null;
  let sailboat: SailboatMarkerHandle | null = null;
  let course: CoursePolylineHandle | null = null;
  const waypointMarkers: import('leaflet').Marker[] = [];
  const dreamGlyphMarkers: import('leaflet').Marker[] = [];
  let mapReady = $state(false);
  let loadError = $state<string | null>(null);

  // Reactive bridges between the store and the Leaflet world. For very dense
  // voyages (> GLOBE_SAMPLING_THRESHOLD waypoints) we sample, but the sampler
  // is priority-preserving: it always keeps the first, the last, every stage-
  // advance, every milestone-unlock, and every commitment-category event
  // (inquiry/showing/survey/financing/review). The remaining budget is filled
  // with evenly-spaced points from the rest so the course line stays smooth.
  const waypoints = $derived.by(() => {
    const all = journeyStore.waypoints;
    if (all.length <= GLOBE_SAMPLING_THRESHOLD) return all;

    const must = new Set<number>();
    must.add(0);
    must.add(all.length - 1);
    for (let i = 0; i < all.length; i++) {
      const e = all[i].event;
      if (isPriorityEvent(e.type, e.category)) must.add(i);
    }

    const budget = GLOBE_SAMPLING_THRESHOLD;
    const remaining = Math.max(0, budget - must.size);
    if (remaining > 0) {
      const everyOther = Math.max(1, Math.floor(all.length / remaining));
      for (let i = 0; i < all.length; i += everyOther) must.add(i);
    }

    const indices = Array.from(must).sort((a, b) => a - b);
    return indices.map((i) => all[i]);
  });

  const dreamMatches = $derived(journeyStore.dreamMatchWaypoints);
  const sailboatState = $derived(journeyStore.sailboatPosition);
  const nearestPort = $derived(journeyStore.nearestPort);
  const currentBearing = $derived(sailboatState.bearing);
  const currentPosition = $derived<LatLng | null>(sailboatState.position);
  const liveSplashId = $derived(journeyStore.lastLiveSplashEventId);
  const selectedThreadKey = $derived(journeyStore.selectedThreadKey);
  const highlightedEventIds = $derived(journeyStore.highlightedEventIds);
  const selectedThread = $derived(
    journeyStore.threads.find((t) => t.threadKey === selectedThreadKey) ?? null
  );
  const playbackKind = $derived(journeyStore.playback.kind);

  function exitThreadScope() {
    journeyStore.selectThread(null);
  }

  onMount(() => {
    if (!browser) return;
    void initMap();
    window.addEventListener('journey:pan-to-event', handlePanToEvent as EventListener);
  });

  onDestroy(() => {
    if (browser) {
      window.removeEventListener('journey:pan-to-event', handlePanToEvent as EventListener);
    }
    teardown();
  });

  function handlePanToEvent(ev: Event) {
    const detail = (ev as CustomEvent<{ eventId: string }>).detail;
    if (!detail?.eventId || !map) return;
    const waypoint = waypoints.find((w) => w.event.id === detail.eventId);
    if (!waypoint) return;
    map.flyTo([waypoint.position.lat, waypoint.position.lng], Math.max(map.getZoom(), 6), {
      animate: true,
      duration: 1.2
    });
  }

  async function initMap() {
    try {
      const [mod] = await Promise.all([
        import('leaflet'),
        import('leaflet/dist/leaflet.css'),
      ]);
      L = mod.default;

      await new Promise(requestAnimationFrame);
      if (!mapEl) return;

      map = L.map(mapEl, {
        center: [20, 0],
        zoom: 2,
        minZoom: 2,
        maxZoom: 14,
        worldCopyJump: true,
        zoomControl: true,
        preferCanvas: true,
        scrollWheelZoom: true,
        attributionControl: false
      });

      L.tileLayer('https://{s}.basemaps.cartocdn.com/dark_all/{z}/{x}/{y}{r}.png', {
        subdomains: 'abcd',
        maxZoom: 19,
        crossOrigin: ''
      }).addTo(map);

      course = createCoursePolyline(map, L);
      // Start the sailboat at the first waypoint (if we already have events)
      // rather than the middle of the Atlantic — avoids a stale visible frame
      // in the gap between map-ready and first waypoint render.
      const initialLatLng = waypoints.length > 0
        ? waypoints[waypoints.length - 1].position
        : { lat: 20, lng: 0 };
      sailboat = createSailboatMarker(map, L, initialLatLng);

      mapReady = true;

      // Initial render once the store already has events.
      renderWaypoints();
      renderCourseAndSailboat();

      // Fit bounds if there are waypoints.
      fitToWaypoints();
    } catch (err) {
      log.error('Failed to init hero globe', err);
      loadError = err instanceof Error ? err.message : 'Map failed to load';
    }
  }

  function teardown() {
    for (const m of waypointMarkers) m.remove();
    waypointMarkers.length = 0;
    for (const m of dreamGlyphMarkers) m.remove();
    dreamGlyphMarkers.length = 0;
    sailboat?.destroy();
    sailboat = null;
    course?.destroy();
    course = null;
    if (map) {
      map.remove();
      map = null;
    }
    L = null;
    mapReady = false;
  }

  function renderWaypoints() {
    if (!map || !L) return;
    for (const m of waypointMarkers) m.remove();
    waypointMarkers.length = 0;

    const pursuitIds = journeyStore.activePursuitBoatIds;
    const highlights = highlightedEventIds;
    const hasHighlight = highlights.size > 0;

    for (const { event, position } of waypoints) {
      const color = waypointColor(event.category);
      const boatId = event.boat?.boatListingId ?? -1;
      const isPursuing = boatId >= 0 && pursuitIds.has(boatId);
      // When a thread is selected, highlighted markers stay at full brightness
      // and everything else dims — the whole voyage still shows on the globe,
      // we just draw attention to the selected story arc.
      const isHighlighted = !hasHighlight || highlights.has(event.id);
      const dimOpacity = !isHighlighted ? 0.35 : 1;

      const icon = L.divIcon({
        className: isPursuing ? 'journey-waypoint journey-waypoint-pursuit' : 'journey-waypoint',
        html: buildWaypointIconHtml({ color, isPursuing, dimOpacity }),
        iconSize: [24, 24],
        iconAnchor: [12, 12]
      });

      const marker = L.marker([position.lat, position.lng], {
        icon,
        riseOnHover: true,
        keyboard: true,
        title: event.title,
        alt: `Voyage waypoint: ${event.title}${event.subtitle ? ` — ${event.subtitle}` : ''}`,
        zIndexOffset: isPursuing ? 400 : isHighlighted ? 200 : 0
      }).addTo(map);

      marker.bindTooltip(buildTooltipHtml(event), {
        direction: 'top',
        offset: [0, -8],
        className: 'journey-waypoint-tooltip',
        opacity: 1
      });

      marker.on('click', () => {
        journeyStore.selectEvent(event.id);
      });

      waypointMarkers.push(marker);
    }
  }

  function renderCoursePolyline() {
    if (!course || !currentPosition) return;
    const reachedIndex = sailboatState.reachedIndex;
    const t = sailboatState.t;
    const kinds = journeyStore.legKinds;

    // Build one segment per leg, using the flight arc for fly legs and the
    // straight-line pair for sail legs. Active leg (the one the sailboat is
    // currently traversing) is split at the sailboat's interpolated position
    // into a sailed sub-segment and a future sub-segment.
    const sailed: CourseSegment[] = [];
    const future: CourseSegment[] = [];

    for (let i = 0; i < waypoints.length - 1; i++) {
      const kind: LegKind = kinds[i] ?? 'sail';
      const from = waypoints[i].position;
      const to = waypoints[i + 1].position;
      const legPoints = kind === 'fly' ? sampleFlightArc(from, to, 40) : [from, to];

      if (i < reachedIndex) {
        sailed.push({ kind, points: legPoints });
      } else if (i > reachedIndex) {
        future.push({ kind, points: legPoints });
      } else {
        const splitIdx = Math.max(0, Math.min(legPoints.length - 1, Math.floor(t * (legPoints.length - 1))));
        const sailedSub = legPoints.slice(0, splitIdx + 1);
        sailedSub.push(currentPosition);
        const futureSub = [currentPosition, ...legPoints.slice(splitIdx + 1)];
        if (sailedSub.length >= 2) sailed.push({ kind, points: sailedSub });
        if (futureSub.length >= 2) future.push({ kind, points: futureSub });
      }
    }

    course.updateCourse({ sailedSegments: sailed, futureSegments: future });
  }

  function renderCourseAndSailboat() {
    if (!sailboat || !currentPosition) return;
    renderCoursePolyline();
    const reachedIndex = sailboatState.reachedIndex;
    const kinds = journeyStore.legKinds;
    const activeKind: LegKind = kinds[reachedIndex] ?? 'sail';
    sailboat.setMode(activeKind);
    sailboat.setPositionImmediate(currentPosition, currentBearing);
  }

  // Drive the sailboat marker with a leg-scoped GSAP tween while playback is
  // actively running. The playback engine advances cursorMs at RAF cadence,
  // and if we snapped the marker every frame (setPositionImmediate) the
  // motion would stutter with reactivity latency. Instead we kick off one
  // GSAP tween per leg, matched in duration to the engine's legWallMs, so
  // both the cursor and the marker arrive at the next waypoint together and
  // the boat glides smoothly between them with power2.inOut easing.
  let prevReachedIndexForTween = -1;
  let prevPlaybackKindForTween: string | null = null;

  function currentLegWallMs(numLegs: number): number {
    const targetDur = Math.max(1, journeyStore.playbackTargetDurationMs);
    const speed = Math.max(0.01, journeyStore.playbackSpeed);
    return targetDur / Math.max(1, numLegs) / speed;
  }

  function startLegTween(reachedIndex: number) {
    if (!sailboat || !currentPosition) return;
    const numLegs = Math.max(1, waypoints.length - 1);
    const targetIdx = Math.min(waypoints.length - 1, reachedIndex + 1);
    if (targetIdx <= reachedIndex) return;
    const from = waypoints[reachedIndex];
    const to = waypoints[targetIdx];
    if (!from || !to) return;

    const kinds = journeyStore.legKinds;
    const kind: LegKind = kinds[reachedIndex] ?? 'sail';
    sailboat.setMode(kind);

    // W8-10: honor the OS reduced-motion preference. Users who've opted out
    // of motion get an instant snap to the leg's destination — no GSAP
    // timeline, no easing, no arcing flight path. The cursor advances at the
    // engine's normal RAF cadence; this just kills the visual tween.
    if (prefersReducedMotion()) {
      const bearing = kind === 'fly' ? 0 : bearingDegrees(from.position, to.position);
      sailboat.setPositionImmediate(to.position, bearing);
      return;
    }

    // Snap the marker to the cursor's current position before starting the
    // tween. Without this, animateTo (linear) starts from marker.getLatLng()
    // — which could be anywhere when replaying, pressing play after a scrub,
    // or resuming from a paused state — so the boat would sail from its
    // stale location rather than from the cursor's real position.
    sailboat.setPositionImmediate(currentPosition, currentBearing);

    const legWallMs = currentLegWallMs(numLegs);
    // Partial-leg resume: if the cursor has already progressed into this
    // leg (e.g. because the user pressed Play after scrubbing midway in),
    // shrink the tween duration to just the remainder so the cursor and
    // marker still land at the next waypoint together.
    const t = Math.max(0, Math.min(0.999, sailboatState.t));
    const remainingMs = legWallMs * (1 - t);

    if (kind === 'fly') {
      void sailboat.animateTo(to.position, 0, remainingMs, {
        path: 'arc',
        from: from.position,
        startT: t
      });
    } else {
      const bearing = bearingDegrees(from.position, to.position);
      void sailboat.animateTo(to.position, bearing, remainingMs, { path: 'linear' });
    }
  }

  function fitToWaypoints() {
    if (!map || !L || waypoints.length === 0) return;
    const latLngs = waypoints.map((w) => [w.position.lat, w.position.lng] as [number, number]);
    if (latLngs.length === 1) {
      map.setView(latLngs[0], 6, { animate: false });
    } else {
      const bounds = L.latLngBounds(latLngs);
      map.fitBounds(bounds, { padding: [60, 60], animate: false, maxZoom: 8 });
    }
  }

  /**
   * Render the gold dream-boat match glyphs. These are standalone markers
   * at the coordinates of DreamBoatListingMatched events — not part of the
   * course line or the user's own waypoints. Visually distinct so the user
   * can spot "something I'm hunting for just appeared" at a glance.
   */
  function renderDreamGlyphs() {
    if (!map || !L) return;
    for (const m of dreamGlyphMarkers) m.remove();
    dreamGlyphMarkers.length = 0;

    for (const { event, position } of dreamMatches) {
      const icon = L.divIcon({
        className: 'journey-dream-glyph',
        html: buildDreamGlyphIconHtml(),
        iconSize: [26, 26],
        iconAnchor: [13, 13]
      });

      const marker = L.marker([position.lat, position.lng], {
        icon,
        zIndexOffset: 500,
        riseOnHover: true,
        keyboard: true,
        title: `Dream boat match: ${event.title}`,
        alt: `Dream boat match: ${event.title}${event.subtitle ? ` — ${event.subtitle}` : ''}`
      }).addTo(map);

      marker.bindTooltip(
        buildDreamGlyphTooltipHtml(event.title, event.subtitle),
        { direction: 'top', offset: [0, -8], className: 'journey-waypoint-tooltip', opacity: 1 }
      );

      marker.on('click', () => {
        journeyStore.selectEvent(event.id);
      });

      dreamGlyphMarkers.push(marker);
    }
  }

  // Reactive sync: whenever waypoints change, re-render and fit. Thread
  // highlight changes re-render without a refit so the user stays oriented.
  $effect(() => {
    const _w = waypoints;
    if (mapReady) {
      renderWaypoints();
      fitToWaypoints();
    }
    void _w;
  });

  $effect(() => {
    const _h = highlightedEventIds;
    if (mapReady) renderWaypoints();
    void _h;
  });

  // When a thread is selected, fly the camera to the thread's bounding box so
  // the user can see the highlighted markers at once. Clearing the selection
  // flies back to the full voyage. The full course line stays drawn either way.
  $effect(() => {
    if (!mapReady || !map || !L) return;
    const ids = highlightedEventIds;
    if (ids.size === 0) {
      fitToWaypoints();
      return;
    }
    const selected = waypoints.filter((w) => ids.has(w.event.id));
    if (selected.length === 0) return;
    const reduce = prefersReducedMotion();
    if (selected.length === 1) {
      const target: [number, number] = [selected[0].position.lat, selected[0].position.lng];
      const nextZoom = Math.max(map.getZoom(), 5);
      if (reduce) map.setView(target, nextZoom, { animate: false });
      else map.flyTo(target, nextZoom, { animate: true, duration: 1 });
      return;
    }
    const latLngs = selected.map((w) => [w.position.lat, w.position.lng] as [number, number]);
    const b = L.latLngBounds(latLngs);
    if (reduce) map.fitBounds(b, { padding: [80, 80], animate: false, maxZoom: 8 });
    else map.flyToBounds(b, { padding: [80, 80], duration: 1, maxZoom: 8 });
  });

  // When the playback reaches the end, zoom out to the full voyage so the
  // user sees the completed course before confetti finishes.
  $effect(() => {
    if (playbackKind !== 'ended' || !mapReady || !map || !L) return;
    if (waypoints.length === 0) return;
    const latLngs = waypoints.map((w) => [w.position.lat, w.position.lng] as [number, number]);
    const b = L.latLngBounds(latLngs);
    if (prefersReducedMotion()) {
      map.fitBounds(b, { padding: [60, 60], animate: false, maxZoom: 8 });
    } else {
      map.flyToBounds(b, { padding: [60, 60], duration: 1.2, maxZoom: 8 });
    }
  });

  // Re-render dream glyphs when new matches arrive.
  $effect(() => {
    const _d = dreamMatches;
    if (mapReady) renderDreamGlyphs();
    void _d;
  });

  $effect(() => {
    const _p = currentPosition;
    const _b = currentBearing;
    const kind = playbackKind;
    if (!mapReady || !sailboat) return;

    // Course polyline always reflects the cursor — cheap update, keeps the
    // dashed line synchronized with the store.
    renderCoursePolyline();

    const reachedIndex = sailboatState.reachedIndex;
    const legKinds = journeyStore.legKinds;
    const activeKind: LegKind = legKinds[reachedIndex] ?? 'sail';
    sailboat.setMode(activeKind);

    if (kind === 'playing') {
      // Start a new tween on transitions into 'playing' and on leg advance.
      const enteredPlaying = prevPlaybackKindForTween !== 'playing';
      const legAdvanced = reachedIndex !== prevReachedIndexForTween;
      if (enteredPlaying || legAdvanced) {
        startLegTween(reachedIndex);
      }
      // Between leg transitions, let the tween own the marker — do NOT
      // snap-set the position here. Per-frame reactive snaps are exactly
      // what made motion look jerky before.
    } else {
      // Paused / scrubbing / idle / ended — snap the marker so the HUD and
      // course line stay in sync with the cursor position.
      if (currentPosition) {
        sailboat.setPositionImmediate(currentPosition, currentBearing);
      }
    }

    prevPlaybackKindForTween = kind;
    prevReachedIndexForTween = reachedIndex;

    void _p;
    void _b;
  });

  // Splash burst on live waypoint arrival — brief ping on the sailboat's
  // current element so users notice a new event flowed in.
  $effect(() => {
    const id = liveSplashId;
    if (!id || !mapReady) return;
    const el = sailboat?.marker.getElement() as HTMLElement | null;
    if (!el) return;
    el.classList.remove('journey-new-splash');
    // Force a reflow so the class removal commits before re-adding — this is
    // the idiomatic CSS-animation restart dance.
    void el.offsetWidth;
    el.classList.add('journey-new-splash');
    const t = setTimeout(() => el.classList.remove('journey-new-splash'), LIVE_SPLASH_DURATION_MS);
    return () => clearTimeout(t);
  });
</script>

<div bind:this={containerEl} class="relative w-full h-[420px] md:h-[520px] lg:h-[560px] rounded-3xl overflow-hidden
    border border-border/60 dark:border-neutral-700/50 shadow-depth-3 isolate"
  data-testid="journey-hero-globe"
  role="region"
  aria-label="Voyage globe — an interactive world map showing every waypoint in your sailboat-finding journey"
>
  <!-- Leaflet map -->
  <div bind:this={mapEl} class="absolute inset-0 bg-slate-950"></div>

  <!-- Subtle vignette over the map to keep HUD legible -->
  <div
    class="absolute inset-0 pointer-events-none"
    style="background: radial-gradient(ellipse at center, transparent 40%, rgba(2,6,23,0.4) 100%);"
  ></div>

  <!-- Compass rose -->
  <JourneyCompassRose bearing={currentBearing} />

  <!-- HUD readout -->
  <JourneyHudReadout
    position={currentPosition}
    nearestPort={nearestPort}
    bearing={currentBearing}
    legKind={journeyStore.currentLegKind}
  />

  <!-- Thread highlight indicator — visible when the user has selected a
       thread. The full voyage still renders on the globe; matching markers
       are brightened while the rest dim into context. -->
  {#if selectedThread}
    <JourneyThreadHighlightChip title={selectedThread.title} onExit={exitThreadScope} />
  {/if}

  <!-- Title chip (hidden on the page — the page has its own hero. Kept for standalone use.) -->

  <!-- Waypoint legend — explains the color key for the markers -->
  <JourneyGlobeLegend />

  {#if loadError}
    <div class="absolute inset-0 flex items-center justify-center bg-slate-950/90 z-[500]">
      <div class="text-center p-6 max-w-md">
        <div class="text-red-400 font-semibold mb-2">Globe failed to load</div>
        <div class="text-sm text-slate-400">{loadError}</div>
      </div>
    </div>
  {/if}

  {#if !mapReady && !loadError}
    <JourneyGlobeLoadingOverlay />
  {/if}
</div>

<style>
  :global(.journey-waypoint-tooltip) {
    background: rgba(15, 23, 42, 0.92) !important;
    border: 1px solid rgba(56, 189, 248, 0.3) !important;
    border-radius: 8px !important;
    box-shadow: 0 4px 14px rgba(0, 0, 0, 0.4) !important;
    padding: 8px 10px !important;
  }
  :global(.journey-waypoint-tooltip::before) {
    border-top-color: rgba(15, 23, 42, 0.92) !important;
  }
  :global(.leaflet-container) {
    font-family: inherit;
    background: #020617;
  }

  /* Active pursuit ring pulse for Pursuing waypoints. The animation name uses
     the `-global-` prefix so Svelte doesn't scope-rename it — the inline style
     on the Leaflet divIcon HTML (outside Svelte's DOM) references the plain
     name directly. */
  @keyframes -global-journey-pursuit-ring {
    0%, 100% { transform: scale(1); opacity: 0.85; }
    50%      { transform: scale(1.35); opacity: 0.35; }
  }

</style>
