<script lang="ts">
  /**
   * Sextant SVG scene. Drag handler reports altitude up to coordinator;
   * sunGlowEl is bindable so coordinator owns its GSAP timeline.
   */
  import { fly } from 'svelte/transition';
  import type { Exercise, StarPosition } from './types';
  import { SVG_W, SVG_H, HORIZON_Y } from './types';
  import { formatAlt, getAltFromY, bodyYFor, armYFor } from './calculations';

  interface Props {
    exercise: Exercise;
    currentStarIdx: number;
    sextantAlt: number;
    dragging: boolean;
    sightLocked: boolean;
    starPositions: StarPosition[];
    svgEl?: SVGSVGElement;
    sunGlowEl?: SVGCircleElement;
    onAltChange: (alt: number) => void;
    onDraggingChange: (dragging: boolean) => void;
    onMark: () => void;
  }

  let {
    exercise,
    currentStarIdx,
    sextantAlt,
    dragging,
    sightLocked,
    starPositions,
    svgEl = $bindable(),
    sunGlowEl = $bindable(),
    onAltChange,
    onDraggingChange,
    onMark
  }: Props = $props();

  const bodyY = $derived(bodyYFor(exercise, currentStarIdx));
  const armY = $derived(armYFor(sextantAlt));

  function onSextantDown(e: MouseEvent | TouchEvent) {
    if (sightLocked) return;
    e.preventDefault();
    onDraggingChange(true);
    const clientY = 'touches' in e ? e.touches[0].clientY : e.clientY;
    if (svgEl) onAltChange(getAltFromY(svgEl, clientY));
  }

  function onSextantMove(e: MouseEvent | TouchEvent) {
    if (!dragging || sightLocked) return;
    e.preventDefault();
    const clientY = 'touches' in e ? e.touches[0].clientY : e.clientY;
    if (svgEl) onAltChange(getAltFromY(svgEl, clientY));
  }
</script>

<div class="relative" in:fly={{ y: 10, duration: 300 }}>
  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
  <svg
    bind:this={svgEl}
    viewBox="0 0 {SVG_W} {SVG_H}"
    class="w-full max-w-[600px] mx-auto select-none rounded-xl border border-neutral-200 dark:border-neutral-800 overflow-hidden"
    style="cursor: {sightLocked ? 'default' : 'ns-resize'};"
    role="application"
    aria-label="Sextant view - drag to set altitude"
    onmousedown={onSextantDown}
    onmousemove={onSextantMove}
    ontouchstart={onSextantDown}
    ontouchmove={onSextantMove}
  >
    <defs>
      <linearGradient id="skyGrad" x1="0" y1="0" x2="0" y2="1">
        {#if exercise.bodyType === 'star'}
          <stop offset="0%" stop-color="#050a18" />
          <stop offset="70%" stop-color="#0c1425" />
          <stop offset="100%" stop-color="#101c35" />
        {:else}
          <stop offset="0%" stop-color="#0f1d3a" />
          <stop offset="60%" stop-color="#1a3055" />
          <stop offset="100%" stop-color="#2a4a72" />
        {/if}
      </linearGradient>
      <linearGradient id="waterGrad" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0a2342" />
        <stop offset="100%" stop-color="#061428" />
      </linearGradient>
      <radialGradient id="sunGlow" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#fbbf24" stop-opacity="1" />
        <stop offset="40%" stop-color="#f59e0b" stop-opacity="0.8" />
        <stop offset="100%" stop-color="#f59e0b" stop-opacity="0" />
      </radialGradient>
      <radialGradient id="starGlow" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#e0e7ff" stop-opacity="1" />
        <stop offset="50%" stop-color="#a5b4fc" stop-opacity="0.5" />
        <stop offset="100%" stop-color="#6366f1" stop-opacity="0" />
      </radialGradient>
    </defs>

    <rect x="0" y="0" width={SVG_W} height={HORIZON_Y} fill="url(#skyGrad)" />

    {#if exercise.bodyType === 'star'}
      {#each starPositions as s}
        <circle cx={s.x} cy={s.y} r={s.size} fill="#c7d2fe" opacity={0.3 + Math.random() * 0.4} />
      {/each}
    {/if}

    <rect x="0" y={HORIZON_Y} width={SVG_W} height={SVG_H - HORIZON_Y} fill="url(#waterGrad)" />

    {#each [0, 1, 2, 3, 4] as i}
      <path
        d="M0,{HORIZON_Y + 18 + i * 25} Q{SVG_W * 0.25},{HORIZON_Y + 12 + i * 25} {SVG_W * 0.5},{HORIZON_Y + 18 + i * 25} Q{SVG_W * 0.75},{HORIZON_Y + 24 + i * 25} {SVG_W},{HORIZON_Y + 18 + i * 25}"
        fill="none"
        stroke="#1e3a5f"
        stroke-width="0.8"
        opacity={0.4 - i * 0.06}
      />
    {/each}

    <line x1="0" y1={HORIZON_Y} x2={SVG_W} y2={HORIZON_Y} stroke="#4a90b8" stroke-width="1.5" opacity="0.7" />
    <text x="15" y={HORIZON_Y - 5} fill="#4a90b8" font-size="10" opacity="0.6">HORIZON</text>

    {#if exercise.bodyType === 'sun'}
      <circle
        bind:this={sunGlowEl}
        cx={SVG_W / 2 + 50}
        cy={bodyY}
        r="25"
        fill="url(#sunGlow)"
        opacity="0.5"
      />
      <circle
        cx={SVG_W / 2 + 50}
        cy={bodyY}
        r="14"
        fill="#fbbf24"
        stroke="#f59e0b"
        stroke-width="2"
      />
      <text x={SVG_W / 2 + 50} y={bodyY - 22} text-anchor="middle" fill="#fbbf24" font-size="10" font-weight="600" opacity="0.8">
        {exercise.id === 3 && currentStarIdx === 1 ? exercise.star2Name : 'SUN'}
      </text>
    {:else}
      <circle
        bind:this={sunGlowEl}
        cx={SVG_W / 2 + (currentStarIdx === 0 ? 30 : -30)}
        cy={bodyY}
        r="6"
        fill="url(#starGlow)"
        opacity="0.6"
      />
      {@const sx = SVG_W / 2 + (currentStarIdx === 0 ? 30 : -30)}
      <polygon
        points="{sx},{bodyY - 6} {sx + 2},{bodyY - 2} {sx + 6},{bodyY} {sx + 2},{bodyY + 2} {sx},{bodyY + 6} {sx - 2},{bodyY + 2} {sx - 6},{bodyY} {sx - 2},{bodyY - 2}"
        fill="#e0e7ff"
        stroke="#a5b4fc"
        stroke-width="0.5"
      />
      <text x={sx} y={bodyY - 12} text-anchor="middle" fill="#a5b4fc" font-size="10" font-weight="600" opacity="0.9">
        {currentStarIdx === 0 ? exercise.starName ?? 'STAR' : exercise.star2Name ?? 'STAR 2'}
      </text>
    {/if}

    <line
      x1={SVG_W / 2 - 100}
      y1={HORIZON_Y}
      x2={SVG_W / 2 + 100}
      y2={armY}
      stroke="#f97316"
      stroke-width="2.5"
      stroke-dasharray={sightLocked ? 'none' : '8 4'}
      opacity={sightLocked ? 1 : 0.8}
    />

    {#if !sightLocked}
      <circle
        cx={SVG_W / 2 + 100}
        cy={armY}
        r="10"
        fill="#f97316"
        stroke="#fb923c"
        stroke-width="2"
        opacity={dragging ? 1 : 0.7}
        class="cursor-grab"
      />
    {/if}

    {#if sextantAlt > 0}
      {@const arcRadius = 60}
      {@const startX = SVG_W / 2 - 100 + arcRadius}
      {@const startY = HORIZON_Y}
      {@const endRad = -(sextantAlt * Math.PI) / 180}
      {@const endX = SVG_W / 2 - 100 + arcRadius * Math.cos(endRad)}
      {@const endY = HORIZON_Y + arcRadius * Math.sin(endRad)}
      {@const largeArc = sextantAlt > 90 ? 1 : 0}
      <path
        d="M{startX},{startY} A{arcRadius},{arcRadius} 0 {largeArc} 0 {endX},{endY}"
        fill="none"
        stroke="#f97316"
        stroke-width="1.5"
        opacity="0.5"
      />
    {/if}

    <rect x={SVG_W - 200} y={SVG_H - 55} width="180" height="40" rx="8" fill="#0c1425" stroke="#1e3a5f" stroke-width="1" opacity="0.9" />
    <text x={SVG_W - 190} y={SVG_H - 30} fill="#94a3b8" font-size="11">Altitude:</text>
    <text x={SVG_W - 120} y={SVG_H - 30} fill="#f59e0b" font-size="14" font-weight="700" font-family="monospace">
      {formatAlt(sextantAlt)}
    </text>

    {#if !sightLocked}
      <!-- svelte-ignore a11y_click_events_have_key_events a11y_no_noninteractive_element_interactions -->
      <g
        onclick={(e) => { e.stopPropagation(); onMark(); }}
        onkeydown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault();
            e.stopPropagation();
            onMark();
          }
        }}
        class="cursor-pointer"
        role="button"
        tabindex="0"
      >
        <rect x="20" y={SVG_H - 55} width="100" height="40" rx="8" fill="#f97316" opacity="0.9" />
        <text x="70" y={SVG_H - 28} text-anchor="middle" fill="white" font-size="14" font-weight="700">MARK!</text>
      </g>
    {:else}
      <rect x="20" y={SVG_H - 55} width="120" height="40" rx="8" fill="#22c55e" opacity="0.9" />
      <text x="80" y={SVG_H - 28} text-anchor="middle" fill="white" font-size="13" font-weight="600">SIGHT LOCKED</text>
    {/if}

    {#if !sightLocked}
      <text x={SVG_W / 2} y={SVG_H - 8} text-anchor="middle" fill="#64748b" font-size="10">
        Drag the sextant arm to bring the {exercise.bodyType === 'sun' ? 'sun' : currentStarIdx === 0 ? exercise.starName : exercise.star2Name} to the horizon, then press MARK
      </text>
    {/if}

    {#each [0, 15, 30, 45, 60, 75, 90] as deg}
      {@const y = HORIZON_Y - (deg / 90) * (HORIZON_Y - 10)}
      {#if deg <= 75}
        <line x1={SVG_W - 15} y1={y} x2={SVG_W - 5} y2={y} stroke="#4a90b8" stroke-width="1" opacity="0.4" />
        <text x={SVG_W - 18} y={y + 3} text-anchor="end" fill="#4a90b8" font-size="8" opacity="0.5">{deg}°</text>
      {/if}
    {/each}
  </svg>
</div>
