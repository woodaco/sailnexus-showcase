<script lang="ts">
  /**
   * 2D SVG fallback for mobile viewports (< 768px).
   *
   * Uses stereographic projection of real constellation positions instead
   * of d3-force simulation. Constellation line patterns are drawn with
   * the same three-state coloring as the 3D view.
   */
  import { onMount, onDestroy } from 'svelte';
  import { goto } from '$app/navigation';
  import type { ConstellationEntryDto, PillarDto } from '$lib/types/atlas';
  import { CodexEntryStateKind } from '$lib/types/atlas';
  import {
    ALL_CONSTELLATIONS,
    type ConstellationData
  } from './constellationData';
  import {
    layoutAllStars,
    type StarPlacement
  } from './constellationLayout';
  import {
    computeAllCompletionStates,
    countCompletedConstellations,
    type ConstellationCompletionState
  } from './constellationCompletion';

  interface Props {
    entries: ConstellationEntryDto[];
    pillars: PillarDto[];
    searchQuery?: string;
    activePillarId?: number | null;
    stats: { read: number; mastered: number; total: number };
  }

  let { entries, pillars, searchQuery = '', activePillarId = null, stats }: Props = $props();

  let svgElement: SVGSVGElement | undefined = $state();
  let width = $state(0);
  let height = $state(0);
  let hoveredPlacement = $state<StarPlacement | null>(null);
  let touchX = $state(0);
  let touchY = $state(0);

  // Layout state
  let placements = $state<StarPlacement[]>([]);
  let completionStates = $state<Map<string, ConstellationCompletionState>>(new Map());
  let completedCount = $derived(countCompletedConstellations(completionStates));

  // Stereographic projection

  /**
   * Project RA/Dec to 2D using a simple equirectangular-like mapping.
   * RA → x (0-24h maps to 0-width), Dec → y (-90 to +90 maps to height-0).
   */
  function projectToSvg(
    raHours: number,
    decDegrees: number,
    w: number,
    h: number
  ): { x: number; y: number } {
    const padding = 40;
    const usableW = w - padding * 2;
    const usableH = h - padding * 2;

    // RA: 0h-24h → left to right
    const x = padding + (raHours / 24) * usableW;
    // Dec: +90 → top, -90 → bottom
    const y = padding + ((90 - decDegrees) / 180) * usableH;

    return { x, y };
  }

  function project3dToSvg(
    pos: { x: number; y: number; z: number },
    w: number,
    h: number
  ): { x: number; y: number } {
    // Reverse the celestialToXyz: extract RA and Dec from xyz on sphere
    const r = Math.sqrt(pos.x * pos.x + pos.y * pos.y + pos.z * pos.z);
    if (r < 0.001) return { x: w / 2, y: h / 2 };

    const dec = Math.asin(pos.y / r) * (180 / Math.PI);
    const ra = Math.atan2(-pos.z, pos.x);
    const raHours = ((ra < 0 ? ra + Math.PI * 2 : ra) * 12) / Math.PI;

    return projectToSvg(raHours, dec, w, h);
  }

  // Colors

  function colorForState(state: number): string {
    if (state === CodexEntryStateKind.Mastered) return '#ffd27a';
    if (state === CodexEntryStateKind.Read) return '#f5a55a';
    if (state === CodexEntryStateKind.InProgress) return '#8cb8ff';
    return '#3c5a8a';
  }

  function edgeColor(
    _constellation: ConstellationData,
    edgeIndex: number,
    state: ConstellationCompletionState | undefined
  ): string {
    if (!state) return '#1a2a4a';
    if (state.isComplete) return '#ffd27a';
    const frac = state.edgeCompletion[edgeIndex] ?? 0;
    if (frac >= 1.0) return '#6cb4ee';
    if (frac > 0) return '#3c5a8a';
    return '#1a2a4a';
  }

  function edgeOpacity(
    state: ConstellationCompletionState | undefined,
    edgeIndex: number
  ): number {
    if (!state) return 0.3;
    if (state.isComplete) return 0.9;
    const frac = state.edgeCompletion[edgeIndex] ?? 0;
    if (frac >= 1.0) return 0.8;
    if (frac > 0) return 0.5;
    return 0.3;
  }

  // Visibility

  function isVisible(p: StarPlacement): boolean {
    // All stars visible by default; filter only affects dimming
    if (activePillarId != null && p.entry && p.entry.pillarId !== activePillarId) return false;
    if (searchQuery.length > 0) {
      const q = searchQuery.toLowerCase();
      if (p.entry) {
        return p.entry.title.toLowerCase().includes(q) || p.constellationName.toLowerCase().includes(q);
      }
      return p.constellationName.toLowerCase().includes(q) || (p.star.name?.toLowerCase().includes(q) ?? false);
    }
    return true;
  }

  // Layout computation

  function computeLayout() {
    if (!svgElement) return;
    const rect = svgElement.getBoundingClientRect();
    width = rect.width;
    height = rect.height;

    placements = layoutAllStars(entries, pillars);
    completionStates = computeAllCompletionStates(placements, pillars);
  }

  function handleClick(p: StarPlacement) {
    goto(`/app/atlas/entry/${p.targetSlug}?from=constellation`);
  }

  function handlePointerMove(ev: PointerEvent) {
    touchX = ev.clientX;
    touchY = ev.clientY;
  }

  function handleResize() {
    computeLayout();
  }

  onMount(() => {
    computeLayout();
    window.addEventListener('resize', handleResize);
  });

  onDestroy(() => {
    window.removeEventListener('resize', handleResize);
  });
</script>

<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
<div
  class="w-full h-full bg-[#030610] relative overflow-hidden"
  role="application"
  aria-label="Constellation Atlas — 2D celestial map of sailing knowledge"
  tabindex="0"
>
  <svg
    bind:this={svgElement}
    class="w-full h-full"
    viewBox="0 0 {width} {height}"
  >
    <!-- Constellation line patterns (all 36) -->
    {#each ALL_CONSTELLATIONS as constellation}
      {@const state = completionStates.get(constellation.iauCode)}
      {#if constellation && width > 0}
        {#each constellation.edges as edge, edgeIdx}
          {@const from = constellation.stars[edge.from]}
          {@const to = constellation.stars[edge.to]}
          {@const p1 = projectToSvg(from.ra, from.dec, width, height)}
          {@const p2 = projectToSvg(to.ra, to.dec, width, height)}
          <line
            x1={p1.x}
            y1={p1.y}
            x2={p2.x}
            y2={p2.y}
            stroke={edgeColor(constellation, edgeIdx, state)}
            stroke-opacity={edgeOpacity(state, edgeIdx)}
            stroke-width="1.5"
          />
        {/each}

        <!-- Constellation name label -->
        {@const center = projectToSvg(constellation.centerRa, constellation.centerDec, width, height)}
        <text
          x={center.x}
          y={center.y - 12}
          text-anchor="middle"
          fill="rgba(200, 210, 230, 0.4)"
          font-size="10"
          font-weight="bold"
          class="pointer-events-none select-none"
        >
          {constellation.name.toUpperCase()}
        </text>
      {/if}
    {/each}

    <!-- Stars (codex entries) -->
    {#each placements as p}
      {@const visible = isVisible(p)}
      {@const pos = project3dToSvg(p.position, width, height)}
      {@const state = p.entry?.userState ?? 0}
      {@const r = Math.max(3, (state >= 3 ? 5 : state >= 2 ? 4 : 3))}
      <circle
        cx={pos.x}
        cy={pos.y}
        r={r}
        fill={colorForState(p.entry?.userState ?? 0)}
        fill-opacity={visible ? 1 : 0.1}
        stroke={hoveredPlacement === p ? '#ffffff' : 'none'}
        stroke-width={hoveredPlacement === p ? 2 : 0}
        class="cursor-pointer transition-opacity duration-200"
        role="button"
        tabindex="-1"
        aria-label="{p.entry?.title ?? p.star.name ?? p.star.designation} — {p.constellationName}"
        onpointerenter={() => { hoveredPlacement = p; }}
        onpointerleave={() => { hoveredPlacement = null; }}
        onpointermove={handlePointerMove}
        onclick={() => handleClick(p)}
        onkeydown={(e) => e.key === 'Enter' && handleClick(p)}
      />

      <!-- Mastered glow ring -->
      {#if (p.entry?.userState ?? 0) === CodexEntryStateKind.Mastered && visible}
        <circle
          cx={pos.x}
          cy={pos.y}
          r={r + 3}
          fill="none"
          stroke="#ffd27a"
          stroke-opacity="0.3"
          stroke-width="1.5"
        />
      {/if}
    {/each}

    <!-- Bright star name labels -->
    {#each ALL_CONSTELLATIONS as constellation}
      {#if width > 0}
        {#each constellation.stars as star}
          {#if star.name && star.magnitude <= 2.0}
            {@const pos = projectToSvg(star.ra, star.dec, width, height)}
            <text
              x={pos.x}
              y={pos.y - 8}
              text-anchor="middle"
              fill="#d4c8a0"
              fill-opacity="0.6"
              font-size="8"
              class="pointer-events-none select-none"
            >
              {star.name}
            </text>
          {/if}
        {/each}
      {/if}
    {/each}
  </svg>

  <!-- Hover tooltip -->
  {#if hoveredPlacement}
    <div
      class="pointer-events-none absolute z-10 px-3 py-2 rounded-xl bg-neutral-950/90 border border-neutral-800 text-white shadow-2xl min-w-[180px]"
      style="left: {touchX + 14}px; top: {touchY - 60}px;"
    >
      <div class="text-[10px] text-neutral-400 uppercase tracking-wider">
        {hoveredPlacement.star.name ?? hoveredPlacement.star.designation} · {hoveredPlacement.constellationName}
      </div>
      {#if hoveredPlacement.isChapter && hoveredPlacement.entry}
        <div class="text-sm font-semibold maritime-font">{hoveredPlacement.entry.title}</div>
        <div class="text-xs text-neutral-400 mt-0.5">
          Tier {hoveredPlacement.entry.difficulty}
          · {hoveredPlacement.entry.estimatedMinutes} min
        </div>
      {:else}
        <div class="text-sm font-semibold maritime-font">{hoveredPlacement.constellationName}</div>
        <div class="text-xs text-neutral-400 mt-0.5">Learn about this constellation</div>
      {/if}
      <div class="text-[10px] text-aqua-300 mt-1 uppercase tracking-wider">
        Tap to open
      </div>
    </div>
  {/if}

  <!-- Stats -->
  <div class="absolute bottom-3 left-3 text-xs text-neutral-400 space-y-0.5">
    <div>{completedCount}/36 constellations · {stats.read}/{stats.total} read · {stats.mastered} mastered</div>
  </div>
</div>
