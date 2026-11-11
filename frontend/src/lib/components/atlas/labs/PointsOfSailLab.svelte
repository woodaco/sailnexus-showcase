<script lang="ts">
  /**
   * Points of Sail Interactive Lab
   *
   * A radial wind-clock where the user drags to set the wind direction
   * relative to the boat. The boat auto-orients, the sail trim adjusts,
   * and the current point-of-sail zone lights up with its name. When
   * the user has visited all six zones, the lab is complete.
   *
   * Pure SVG — no three.js, no Canvas 2D API — so it's accessible,
   * responsive, and works on mobile. GSAP animates the boat rotation
   * and sail trim transitions.
   */
  import { onMount, onDestroy } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import {
    Wind,
    CheckCircle2,
    RotateCcw,
    Sparkles,
    Info
  } from '@lucide/svelte';
  import gsap from 'gsap';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  // State

  /** Wind direction in degrees (0 = from top, clockwise). */
  let windAngle = $state(0);

  /** The user is actively dragging the wind arrow. */
  let dragging = $state(false);

  /** Set of zone names the user has visited during this session. */
  let visitedZones = $state<Set<string>>(new Set());

  /** Whether the lab is complete (all 6 zones visited). */
  let complete = $state(false);

  /** The current zone name derived from the wind angle. */
  const currentZone = $derived(getZone(windAngle));

  /** Lab SVG container ref. */
  let svgEl: SVGSVGElement | undefined = $state();

  /** Name of the most recently discovered zone (for flash feedback). */
  let lastDiscoveredZone = $state<string | null>(null);
  let discoveryTimeout: ReturnType<typeof setTimeout> | null = null;

  // Zone definitions

  interface Zone {
    name: string;
    label: string;
    minAngle: number; // inclusive (from the boat's perspective)
    maxAngle: number; // exclusive
    color: string;
    description: string;
    relativeSpeed: number; // 0–5 scale for speed bar display
  }

  const ZONES: Zone[] = [
    { name: 'no-go',        label: 'No-Go Zone',    minAngle: 0,   maxAngle: 45,  color: '#ef4444', description: 'Sails luff — the boat cannot generate forward drive. Must tack (zigzag) to go upwind.', relativeSpeed: 0 },
    { name: 'close-hauled', label: 'Close-Hauled',   minAngle: 45,  maxAngle: 60,  color: '#f59e0b', description: 'Heeled and fast — the tightest upwind angle. Sails pulled in tight, maximum heel.', relativeSpeed: 3 },
    { name: 'close-reach',  label: 'Close Reach',    minAngle: 60,  maxAngle: 80,  color: '#22d3ee', description: 'Fast and balanced — a comfortable angle with good speed and moderate heel.', relativeSpeed: 4 },
    { name: 'beam-reach',   label: 'Beam Reach',     minAngle: 80,  maxAngle: 100, color: '#06b6d4', description: 'Wind abeam — usually the fastest point of sail. Sails eased to about 45 degrees.', relativeSpeed: 5 },
    { name: 'broad-reach',  label: 'Broad Reach',    minAngle: 100, maxAngle: 150, color: '#8b5cf6', description: 'Downwind power with rolling. Risk of accidental gybe if the wind shifts astern.', relativeSpeed: 3 },
    { name: 'run',          label: 'Run (Downwind)', minAngle: 150, maxAngle: 180, color: '#a855f7', description: 'Wind dead astern — sails winged out. Slowest point of sail despite apparent ease.', relativeSpeed: 2 },
  ];

  const TOTAL_ZONES = ZONES.length;

  function getZone(angle: number): Zone {
    // Normalize: the angle represents where the wind comes FROM
    // relative to the boat's heading (0 = dead ahead). We display
    // symmetrically — port tack and starboard tack mirror the same
    // zones, so we only need 0-180°.
    const a = Math.abs(((angle % 360) + 360) % 360);
    const effective = a > 180 ? 360 - a : a;
    for (const zone of ZONES) {
      if (effective >= zone.minAngle && effective < zone.maxAngle) {
        return zone;
      }
    }
    return ZONES[ZONES.length - 1];
  }

  // Sail angle derived from wind angle

  /** Returns the visual angle the sail should display (relative to boat heading). */
  const sailAngle = $derived.by(() => {
    const zone = currentZone;
    // In the no-go zone, sail flaps (show perpendicular to boat).
    if (zone.name === 'no-go') return 0;
    // Elsewhere, the sail opens proportionally from the wind.
    const a = Math.abs(((windAngle % 360) + 360) % 360);
    const effective = a > 180 ? 360 - a : a;
    // Map 45°–180° → 5°–80° sail opening.
    return 5 + ((effective - 45) / 135) * 75;
  });

  // Heel angle (visual lean)

  const heelAngle = $derived.by(() => {
    const zone = currentZone;
    if (zone.name === 'no-go') return 0;
    if (zone.name === 'close-hauled') return 18;
    if (zone.name === 'close-reach') return 12;
    if (zone.name === 'beam-reach') return 8;
    if (zone.name === 'broad-reach') return 5;
    return 2; // run
  });

  // Drag interaction

  function getAngleFromEvent(e: MouseEvent | TouchEvent): number {
    if (!svgEl) return windAngle;
    const rect = svgEl.getBoundingClientRect();
    const cx = rect.left + rect.width / 2;
    const cy = rect.top + rect.height / 2;
    const clientX = 'touches' in e ? e.touches[0].clientX : e.clientX;
    const clientY = 'touches' in e ? e.touches[0].clientY : e.clientY;
    const dx = clientX - cx;
    const dy = clientY - cy;
    const rad = Math.atan2(dx, -dy);
    return ((rad * 180) / Math.PI + 360) % 360;
  }

  function onPointerDown(e: MouseEvent | TouchEvent) {
    e.preventDefault();
    dragging = true;
    windAngle = getAngleFromEvent(e);
    trackZone();
  }

  function onPointerMove(e: MouseEvent | TouchEvent) {
    if (!dragging) return;
    e.preventDefault();
    windAngle = getAngleFromEvent(e);
    trackZone();
  }

  function onPointerUp() {
    dragging = false;
  }

  function trackZone() {
    const zone = currentZone;
    if (!visitedZones.has(zone.name)) {
      visitedZones = new Set([...visitedZones, zone.name]);

      // Flash the discovered zone name briefly
      lastDiscoveredZone = zone.label;
      if (discoveryTimeout) clearTimeout(discoveryTimeout);
      discoveryTimeout = setTimeout(() => { lastDiscoveredZone = null; }, 1800);

      if (visitedZones.size >= TOTAL_ZONES && !complete) {
        complete = true;
        onComplete?.(100);
      }
    }
  }

  function reset() {
    visitedZones = new Set();
    complete = false;
    windAngle = 0;
  }

  // SVG geometry helpers

  const CX = 200;
  const CY = 200;
  const R = 170;

  function polarToXY(angle: number, radius: number): [number, number] {
    const rad = ((angle - 90) * Math.PI) / 180;
    return [CX + radius * Math.cos(rad), CY + radius * Math.sin(rad)];
  }

  function arcPath(startAngle: number, endAngle: number, radius: number): string {
    const [sx, sy] = polarToXY(startAngle, radius);
    const [ex, ey] = polarToXY(endAngle, radius);
    const largeArc = endAngle - startAngle > 180 ? 1 : 0;
    return `M ${CX} ${CY} L ${sx} ${sy} A ${radius} ${radius} 0 ${largeArc} 1 ${ex} ${ey} Z`;
  }

  const windArrowEnd = $derived<[number, number]>(polarToXY(windAngle, R - 10));
  const windLabelPos = $derived<[number, number]>(polarToXY(windAngle, R + 20));

  // Lifecycle

  onMount(() => {
    window.addEventListener('mouseup', onPointerUp);
    window.addEventListener('touchend', onPointerUp);
    return () => {
      window.removeEventListener('mouseup', onPointerUp);
      window.removeEventListener('touchend', onPointerUp);
    };
  });
</script>

<div class="space-y-6">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <Wind class="w-6 h-6 text-ocean-500" />
        Points of Sail Lab
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Drag the wind arrow around the compass. Visit all six sailing zones to complete the lab.
      </p>
    </div>
    <div class="flex items-center gap-2">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        {visitedZones.size} / {TOTAL_ZONES} zones
      </span>
      <button
        type="button"
        onclick={reset}
        class="inline-flex items-center gap-1 px-3 py-1.5 text-xs rounded-lg bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700 transition-colors"
      >
        <RotateCcw class="w-3 h-3" />
        Reset
      </button>
    </div>
  </div>

  <!-- SVG Wind Clock -->
  <div class="flex flex-col lg:flex-row gap-6 items-start">
    <div class="relative flex-shrink-0">
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <!-- svelte-ignore a11y_no_noninteractive_tabindex -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <svg
        bind:this={svgEl}
        viewBox="0 0 400 400"
        width="400"
        height="400"
        class="select-none cursor-crosshair mx-auto"
        role="application"
        aria-label="Points of sail wind compass — drag to explore"
        tabindex="0"
        onmousedown={onPointerDown}
        onmousemove={onPointerMove}
        ontouchstart={onPointerDown}
        ontouchmove={onPointerMove}
        onkeydown={(e) => {
          const step = 15;
          if (e.key === 'ArrowLeft' || e.key === 'ArrowDown') {
            e.preventDefault();
            windAngle = (windAngle - step + 360) % 360;
            trackZone();
          } else if (e.key === 'ArrowRight' || e.key === 'ArrowUp') {
            e.preventDefault();
            windAngle = (windAngle + step) % 360;
            trackZone();
          } else if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault();
            trackZone();
          }
        }}
      >
        <!-- Background circle -->
        <circle cx={CX} cy={CY} r={R} fill="#0c1425" stroke="#1e3a5f" stroke-width="2" />

        <!-- Zone arcs (mirrored: port and starboard sides) -->
        {#each ZONES as zone}
          {@const visited = visitedZones.has(zone.name)}
          {@const active = currentZone.name === zone.name}
          <!-- Starboard side -->
          <path
            d={arcPath(zone.minAngle, zone.maxAngle, R - 2)}
            fill={zone.color}
            fill-opacity={active ? 0.55 : visited ? 0.3 : 0.1}
            stroke={zone.color}
            stroke-width={active ? 2 : 0.5}
            stroke-opacity={0.6}
          />
          <!-- Port side (mirror) -->
          <path
            d={arcPath(360 - zone.maxAngle, 360 - zone.minAngle, R - 2)}
            fill={zone.color}
            fill-opacity={active ? 0.55 : visited ? 0.3 : 0.1}
            stroke={zone.color}
            stroke-width={active ? 2 : 0.5}
            stroke-opacity={0.6}
          />
        {/each}

        <!-- Compass marks (N, S, E, W) -->
        <text x={CX} y={CY - R - 5} text-anchor="middle" fill="#94a3b8" font-size="12" font-weight="600">N</text>
        <text x={CX} y={CY + R + 15} text-anchor="middle" fill="#94a3b8" font-size="12" font-weight="600">S</text>
        <text x={CX + R + 10} y={CY + 4} text-anchor="start" fill="#94a3b8" font-size="12" font-weight="600">E</text>
        <text x={CX - R - 10} y={CY + 4} text-anchor="end" fill="#94a3b8" font-size="12" font-weight="600">W</text>

        <!-- Boat icon (center, always points up / north) -->
        <g transform="translate({CX}, {CY}) rotate(0) scale(1.2)">
          <!-- Hull -->
          <path
            d="M0,-18 L8,10 L6,14 L-6,14 L-8,10 Z"
            fill="#f8fafc"
            stroke="#94a3b8"
            stroke-width="1"
            transform="skewX({-heelAngle * 0.3})"
          />
          <!-- Mast -->
          <line x1="0" y1="-16" x2="0" y2="12" stroke="#e2e8f0" stroke-width="1.5" />
          <!-- Sail (opens based on wind angle) -->
          <path
            d="M0,-16 Q{Math.sin(sailAngle * Math.PI / 180) * 20},{-2 + sailAngle * 0.08} 0,8"
            fill="none"
            stroke="#38bdf8"
            stroke-width="2"
            stroke-linecap="round"
          />
        </g>

        <!-- Wind arrow -->
        <line
          x1={CX}
          y1={CY}
          x2={windArrowEnd[0]}
          y2={windArrowEnd[1]}
          stroke="#f59e0b"
          stroke-width="3"
          stroke-linecap="round"
          opacity="0.9"
        />
        <!-- Arrow tip -->
        <circle
          cx={windArrowEnd[0]}
          cy={windArrowEnd[1]}
          r="8"
          fill="#f59e0b"
          stroke="#fbbf24"
          stroke-width="2"
          class="cursor-grab"
          opacity={dragging ? 1 : 0.8}
        />
        <!-- Wind label -->
        <text
          x={windLabelPos[0]}
          y={windLabelPos[1]}
          text-anchor="middle"
          fill="#fbbf24"
          font-size="10"
          font-weight="700"
        >
          WIND
        </text>

        <!-- Zone discovered notification (flashes when a new zone is visited) -->
        {#if lastDiscoveredZone}
          <g transition:fade={{ duration: 400 }}>
            <rect x={CX - 60} y={CY + 40} width="120" height="26" rx="13" fill="rgba(34,197,94,0.2)" stroke="rgba(34,197,94,0.5)" stroke-width="1" />
            <text x={CX} y={CY + 57} text-anchor="middle" fill="#22c55e" font-size="10" font-weight="700">
              {lastDiscoveredZone} found!
            </text>
          </g>
        {/if}

        <!-- Zone visited indicators (small dots around the edge) -->
        {#each ZONES as zone, i}
          {@const midAngle = (zone.minAngle + zone.maxAngle) / 2}
          {@const [dx, dy] = polarToXY(midAngle, R + 12)}
          {#if visitedZones.has(zone.name)}
            <circle cx={dx} cy={dy} r="4" fill={zone.color} opacity="0.9" />
          {:else}
            <circle cx={dx} cy={dy} r="3" fill="none" stroke={zone.color} stroke-width="1" opacity="0.3" />
          {/if}
        {/each}
      </svg>
    </div>

    <!-- Info panel (right side) -->
    <div class="flex-1 min-w-[250px] space-y-4">
      <!-- Current zone display -->
      <div
        class="rounded-2xl border-2 p-5 transition-all duration-300"
        style="border-color: {currentZone.color}; background: {currentZone.color}10;"
      >
        <div class="flex items-center gap-2 mb-2">
          {#if visitedZones.has(currentZone.name)}
            <CheckCircle2 class="w-5 h-5" style="color: {currentZone.color}" />
          {:else}
            <Info class="w-5 h-5" style="color: {currentZone.color}" />
          {/if}
          <h3 class="text-lg font-bold maritime-font" style="color: {currentZone.color}">
            {currentZone.label}
          </h3>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-400">
          {currentZone.description}
        </p>
        <div class="text-xs text-neutral-500 dark:text-neutral-500 mt-2">
          Wind angle: {Math.round(windAngle)}° · Sail opening: {Math.round(sailAngle)}° · Heel: {heelAngle}°
        </div>
        <!-- Relative speed bar -->
        <div class="mt-3">
          <div class="flex items-center justify-between text-xs text-neutral-500 dark:text-neutral-400 mb-1">
            <span>Relative Speed</span>
            <span>{currentZone.relativeSpeed === 0 ? 'None' : `${currentZone.relativeSpeed}/5`}</span>
          </div>
          <div class="h-2 rounded-full bg-neutral-200/20 overflow-hidden">
            <div
              class="h-full rounded-full transition-all duration-500"
              style="width: {currentZone.relativeSpeed / 5 * 100}%; background: {currentZone.color};"
            ></div>
          </div>
        </div>
      </div>

      <!-- Zone checklist -->
      <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
        <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">
          Zone Checklist
        </h4>
        <div class="space-y-2">
          {#each ZONES as zone}
            {@const visited = visitedZones.has(zone.name)}
            <div class="flex items-center gap-2.5">
              <div
                class="w-4 h-4 rounded-full border-2 flex items-center justify-center transition-colors"
                style="border-color: {zone.color}; {visited ? `background: ${zone.color}` : ''}"
              >
                {#if visited}
                  <CheckCircle2 class="w-3 h-3 text-white" />
                {/if}
              </div>
              <span
                class="text-sm {visited ? 'text-neutral-900 dark:text-white font-medium' : 'text-neutral-500 dark:text-neutral-400'}"
              >
                {zone.label}
              </span>
              <span class="text-xs text-neutral-400 ml-auto">
                {zone.minAngle}°–{zone.maxAngle}°
              </span>
            </div>
          {/each}
        </div>
      </div>

      <!-- Completion state -->
      {#if complete}
        <div
          class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
          in:fly={{ y: 8, duration: 400 }}
        >
          <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
          <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
            Lab Complete!
          </h3>
          <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
            You've sailed through all six points of sail. +100 XP
          </p>
        </div>
      {/if}

      <!-- Hint -->
      {#if !complete && visitedZones.size === 0}
        <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2">
          <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
          <span>
            Drag the yellow wind dot around the compass to feel each zone.
            Start at 0° (dead ahead) and sweep all the way to 180° (dead downwind).
          </span>
        </div>
      {/if}
    </div>
  </div>
</div>
