<script lang="ts">
  /**
   * Harbor SVG scene — pure presentational. The coordinator passes physics
   * state in; this module renders water, dock, pilings, fenders, moored
   * boats, wind arrows, wake, and the player boat. The svgEl ref is passed
   * up via $bindable for any consumer that needs it (currently unused, but
   * kept for parity with the other Atlas labs).
   */
  import {
    SVG_W,
    SVG_H,
    BOAT_LENGTH,
    BOAT_BEAM,
    type Scenario,
    type WakeLine,
    type WindArrow,
  } from './types';
  import { degToRad } from './physics';

  interface Props {
    scenario: Scenario;
    boatX: number;
    boatY: number;
    boatHeading: number;
    rudder: number;
    bumps: number;
    lastBumpTime: number;
    wakeLines: WakeLine[];
    windArrows: WindArrow[];
    windDirLabel: string;
    svgEl?: SVGSVGElement;
  }

  let {
    scenario,
    boatX,
    boatY,
    boatHeading,
    rudder,
    bumps,
    lastBumpTime,
    wakeLines,
    windArrows,
    windDirLabel,
    svgEl = $bindable(),
  }: Props = $props();

  // Re-evaluate bump-flash overlay every render. We can't reactively read
  // performance.now(), but the parent triggers re-renders frequently via the
  // game loop updating bumps/lastBumpTime/boatX, so this is good enough.
  const bumpFlash = $derived(bumps > 0 && performance.now() - lastBumpTime < 300);
</script>

<svg
  bind:this={svgEl}
  viewBox="0 0 {SVG_W} {SVG_H}"
  class="w-full max-w-[700px] mx-auto rounded-xl border border-neutral-700 select-none"
  style="background: #0c1a2e;"
  role="application"
  aria-label="Docking simulator harbor view"
>
  <defs>
    <!-- Water wave pattern -->
    <pattern id="waves" x="0" y="0" width="60" height="30" patternUnits="userSpaceOnUse">
      <path d="M0,15 Q15,5 30,15 Q45,25 60,15" fill="none" stroke="#1a3550" stroke-width="0.8" opacity="0.5" />
      <path d="M0,25 Q15,15 30,25 Q45,35 60,25" fill="none" stroke="#152d44" stroke-width="0.5" opacity="0.3" />
    </pattern>
    <!-- Dock wood gradient -->
    <linearGradient id="dockWood" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#8B6914" />
      <stop offset="30%" stop-color="#6B4E0A" />
      <stop offset="70%" stop-color="#7A5A10" />
      <stop offset="100%" stop-color="#5C420A" />
    </linearGradient>
    <!-- Plank lines -->
    <pattern id="planks" x="0" y="0" width="30" height="40" patternUnits="userSpaceOnUse">
      <rect width="30" height="40" fill="url(#dockWood)" />
      <line x1="0" y1="0" x2="30" y2="0" stroke="#4a3508" stroke-width="0.5" />
      <line x1="0" y1="20" x2="30" y2="20" stroke="#4a3508" stroke-width="0.5" />
      <line x1="15" y1="0" x2="15" y2="20" stroke="#4a3508" stroke-width="0.3" />
      <line x1="0" y1="20" x2="0" y2="40" stroke="#4a3508" stroke-width="0.3" />
    </pattern>
    <!-- Target slip glow -->
    <filter id="targetGlow">
      <feGaussianBlur stdDeviation="3" result="blur" />
      <feMerge>
        <feMergeNode in="blur" />
        <feMergeNode in="SourceGraphic" />
      </feMerge>
    </filter>
  </defs>

  <!-- Water background with waves -->
  <rect width={SVG_W} height={SVG_H} fill="#0c1a2e" />
  <rect width={SVG_W} height={SVG_H} fill="url(#waves)" />

  <!-- Target slip (dashed green outline) -->
  <rect
    x={scenario.target.x}
    y={scenario.target.y}
    width={scenario.target.w}
    height={scenario.target.h}
    fill="#22c55e"
    fill-opacity="0.08"
    stroke="#22c55e"
    stroke-width="1.5"
    stroke-dasharray="6 3"
    rx="3"
    filter="url(#targetGlow)"
  />
  <text
    x={scenario.target.x + scenario.target.w / 2}
    y={scenario.target.y + scenario.target.h / 2 + 4}
    text-anchor="middle"
    fill="#22c55e"
    font-size="9"
    font-weight="600"
    opacity="0.6"
  >TARGET</text>

  <!-- Dock planks -->
  {#each scenario.dockRects as dr}
    <rect
      x={dr.x}
      y={dr.y}
      width={dr.w}
      height={dr.h}
      fill="url(#planks)"
      stroke="#5C420A"
      stroke-width="1"
      rx="1"
    />
  {/each}

  <!-- Dock edges (collision lines - subtle visual) -->
  {#each scenario.dockSegments as seg}
    <line
      x1={seg.x1} y1={seg.y1} x2={seg.x2} y2={seg.y2}
      stroke="#7A5A10"
      stroke-width="2"
    />
  {/each}

  <!-- Pilings -->
  {#each scenario.pilings as p}
    <circle cx={p.x} cy={p.y} r="5" fill="#5C420A" stroke="#4a3508" stroke-width="1" />
    <circle cx={p.x} cy={p.y} r="2.5" fill="#7A5A10" />
  {/each}

  <!-- Fenders -->
  {#each scenario.fenders as f}
    <circle cx={f.x} cy={f.y} r="3.5" fill="#eab308" opacity="0.7" stroke="#ca8a04" stroke-width="0.5" />
  {/each}

  <!-- Moored boats (static, gray) -->
  {#each scenario.moored as m}
    <g transform="translate({m.x}, {m.y}) rotate({m.heading})">
      <path
        d="M0,{-m.length/2} L{m.beam/2},{m.length*0.15} L{m.beam*0.45},{m.length/2} L{-m.beam*0.45},{m.length/2} L{-m.beam/2},{m.length*0.15} Z"
        fill="#4b5563"
        stroke="#6b7280"
        stroke-width="1"
        opacity="0.8"
      />
      <line x1="0" y1={-m.length/2} x2="0" y2={m.length/2} stroke="#6b7280" stroke-width="0.7" opacity="0.5" />
    </g>
  {/each}

  <!-- Wind indicators -->
  {#each windArrows as wa}
    <g transform="translate({wa.x}, {wa.y}) rotate({wa.angle})">
      <line x1="0" y1="-8" x2="0" y2="8" stroke="#60a5fa" stroke-width="1.5" opacity="0.5" />
      <polygon points="0,-8 -3,-3 3,-3" fill="#60a5fa" opacity="0.5" />
    </g>
  {/each}
  <text x="560" y="48" text-anchor="middle" fill="#60a5fa" font-size="9" opacity="0.6" font-weight="600">
    WIND {scenario.wind.speed}kt {windDirLabel}
  </text>

  <!-- Wake lines -->
  {#each wakeLines as wl}
    <line
      x1={wl.x1} y1={wl.y1} x2={wl.x2} y2={wl.y2}
      stroke="#cffafe"
      stroke-width="1"
      opacity={wl.opacity}
      stroke-linecap="round"
    />
  {/each}

  <!-- Player boat -->
  <g transform="translate({boatX}, {boatY}) rotate({boatHeading})">
    <!-- Hull -->
    <path
      d="M0,{-BOAT_LENGTH/2} L{BOAT_BEAM/2},{BOAT_LENGTH*0.15} L{BOAT_BEAM*0.45},{BOAT_LENGTH/2} L{-BOAT_BEAM*0.45},{BOAT_LENGTH/2} L{-BOAT_BEAM/2},{BOAT_LENGTH*0.15} Z"
      fill="#f0f9ff"
      stroke="#94a3b8"
      stroke-width="1.2"
    />
    <!-- Blue deck stripe -->
    <path
      d="M0,{-BOAT_LENGTH/2 + 6} L{BOAT_BEAM/2 - 3},{BOAT_LENGTH*0.15} L{BOAT_BEAM*0.45 - 2},{BOAT_LENGTH/2 - 3} L{-BOAT_BEAM*0.45 + 2},{BOAT_LENGTH/2 - 3} L{-BOAT_BEAM/2 + 3},{BOAT_LENGTH*0.15} Z"
      fill="none"
      stroke="#3b82f6"
      stroke-width="0.8"
      opacity="0.5"
    />
    <!-- Center line (heading) -->
    <line x1="0" y1={-BOAT_LENGTH/2} x2="0" y2={BOAT_LENGTH/2} stroke="#64748b" stroke-width="0.8" />
    <!-- Mast -->
    <circle cx="0" cy={-BOAT_LENGTH * 0.1} r="1.5" fill="#cbd5e1" />
    <!-- Rudder -->
    <line
      x1="0"
      y1={BOAT_LENGTH / 2}
      x2={Math.sin(degToRad(rudder)) * 8}
      y2={BOAT_LENGTH / 2 + Math.cos(degToRad(rudder)) * 8}
      stroke="#f59e0b"
      stroke-width="2"
      stroke-linecap="round"
    />
  </g>

  <!-- Bump flash overlay -->
  {#if bumpFlash}
    <rect width={SVG_W} height={SVG_H} fill="#ef4444" opacity="0.15" />
  {/if}
</svg>
