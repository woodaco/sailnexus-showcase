<script lang="ts">
  /**
   * Storm scene SVG. Refs (rainContainer, boatGroup) are bindable so the
   * coordinator owns all GSAP timelines.
   */
  import type { Conditions, Scenario } from './types';
  import { SVG_W, SVG_H } from './types';

  interface SkyStop { offset: string; color: string; }
  interface RainDrop { x: number; y: number; length: number; delay: number; }
  interface WindArrow { x: number; y: number; scale: number; opacity: number; }

  interface Props {
    scenario: Scenario;
    conditions: Conditions;
    skyStops: SkyStop[];
    rainDrops: RainDrop[];
    windArrows: WindArrow[];
    waveAmplitude: number;
    waveOffset: number;
    poorOutcomeId: string | null;
    sceneContainer?: SVGSVGElement;
    rainContainer?: SVGGElement;
    wavePathEl?: SVGPathElement;
    boatGroup?: SVGGElement;
  }

  let {
    scenario,
    conditions,
    skyStops,
    rainDrops,
    windArrows,
    waveAmplitude,
    waveOffset,
    poorOutcomeId,
    sceneContainer = $bindable(),
    rainContainer = $bindable(),
    wavePathEl = $bindable(),
    boatGroup = $bindable()
  }: Props = $props();

  function wavePath(amplitude: number, offset: number): string {
    const y0 = SVG_H * 0.6;
    let d = `M 0 ${y0}`;
    for (let x = 0; x <= SVG_W; x += 10) {
      const y =
        y0 +
        Math.sin((x + offset) * 0.02) * amplitude +
        Math.sin((x + offset) * 0.05) * (amplitude * 0.4) +
        Math.sin((x + offset * 1.3) * 0.01) * (amplitude * 0.6);
      d += ` L ${x} ${y}`;
    }
    d += ` L ${SVG_W} ${SVG_H} L 0 ${SVG_H} Z`;
    return d;
  }
</script>

<div class="rounded-2xl overflow-hidden border border-neutral-200 dark:border-neutral-800 bg-[#0c1425]">
  <svg
    bind:this={sceneContainer}
    viewBox="0 0 {SVG_W} {SVG_H}"
    class="w-full"
    style="max-height: 350px;"
    role="img"
    aria-label="Storm scene visualization showing current conditions"
  >
    <defs>
      <linearGradient id="sky-grad" x1="0" y1="0" x2="0" y2="1">
        {#each skyStops as stop}
          <stop offset={stop.offset} stop-color={stop.color} />
        {/each}
      </linearGradient>
      <linearGradient id="ocean-grad" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="rgb(8, 47, 73)" />
        <stop offset="100%" stop-color="rgb(3, 20, 40)" />
      </linearGradient>
      <filter id="foam-blur">
        <feGaussianBlur stdDeviation="1.5" />
      </filter>
    </defs>

    <rect x="0" y="0" width={SVG_W} height={SVG_H * 0.65} fill="url(#sky-grad)" />

    {#if conditions.wind >= 40}
      <rect x="0" y="0" width={SVG_W} height={SVG_H} fill="white" opacity="0" class="lightning-flash" />
    {/if}

    {#each windArrows as arrow}
      <g transform="translate({arrow.x}, {arrow.y}) scale({arrow.scale})" opacity={arrow.opacity}>
        <line x1="0" y1="0" x2="30" y2="5" stroke="#94a3b8" stroke-width="1.5" stroke-linecap="round" />
        <line x1="22" y1="1" x2="30" y2="5" stroke="#94a3b8" stroke-width="1.5" stroke-linecap="round" />
        <line x1="22" y1="9" x2="30" y2="5" stroke="#94a3b8" stroke-width="1.5" stroke-linecap="round" />
      </g>
    {/each}

    <g bind:this={rainContainer}>
      {#each rainDrops as drop}
        <line
          class="rain-drop"
          x1={drop.x}
          y1={drop.y}
          x2={drop.x + 3}
          y2={drop.y + drop.length}
          stroke="rgba(148, 163, 184, 0.4)"
          stroke-width="0.8"
          stroke-linecap="round"
        />
      {/each}
    </g>

    {#if scenario.showCoastline}
      <g>
        <path
          d="M {SVG_W - 50} {SVG_H * 0.45} L {SVG_W} {SVG_H * 0.4} L {SVG_W} {SVG_H} L {SVG_W - 50} {SVG_H} Z"
          fill="rgb(55, 45, 35)"
          stroke="rgb(80, 65, 50)"
          stroke-width="1"
        />
        <path
          d="M {SVG_W - 55} {SVG_H * 0.58} L {SVG_W - 40} {SVG_H * 0.52} L {SVG_W - 25} {SVG_H * 0.56} L {SVG_W - 15} {SVG_H * 0.5} L {SVG_W} {SVG_H * 0.48} L {SVG_W} {SVG_H * 0.62} L {SVG_W - 55} {SVG_H * 0.62} Z"
          fill="rgb(65, 55, 45)"
          stroke="rgb(90, 75, 60)"
          stroke-width="0.5"
        />
        {#each [0, 1, 2] as i}
          <ellipse cx={SVG_W - 45 + i * 18} cy={SVG_H * 0.6 - i * 3} rx="8" ry="3" fill="rgba(255, 255, 255, 0.3)" filter="url(#foam-blur)">
            <animate attributeName="opacity" values="0.2;0.5;0.2" dur="{1.5 + i * 0.3}s" repeatCount="indefinite" />
          </ellipse>
        {/each}
      </g>
    {/if}

    <path
      bind:this={wavePathEl}
      d={wavePath(waveAmplitude, waveOffset)}
      fill="url(#ocean-grad)"
      opacity="0.9"
    />

    <path
      d={wavePath(waveAmplitude * 0.6, waveOffset * 1.4 + 100)}
      fill="rgb(6, 35, 60)"
      opacity="0.5"
    />

    {#if conditions.wind >= 25}
      {#each Array(Math.min(Math.round(conditions.wind / 10), 6)) as _, i}
        <ellipse
          cx={80 + i * 95 + Math.sin(waveOffset * 0.01 + i) * 20}
          cy={SVG_H * 0.58 + Math.sin(waveOffset * 0.02 + i * 2) * waveAmplitude * 0.3}
          rx={6 + conditions.wind * 0.1}
          ry="2"
          fill="rgba(255, 255, 255, 0.25)"
          filter="url(#foam-blur)"
        />
      {/each}
    {/if}

    <g
      bind:this={boatGroup}
      transform="translate({scenario.showCoastline ? 250 : 300}, {SVG_H * 0.55})"
    >
      <path
        d="M -30 0 C -30 0, -28 12, -5 14 L 25 14 C 35 14, 38 8, 35 0 L 30 -4 L -25 -4 Z"
        fill="rgb(40, 45, 55)"
        stroke="rgb(80, 90, 100)"
        stroke-width="0.8"
      />
      <line x1="0" y1="14" x2="0" y2="22" stroke="rgb(60, 65, 75)" stroke-width="2" />
      <line x1="5" y1="-4" x2="5" y2="-55" stroke="rgb(180, 185, 190)" stroke-width="1.5" />
      {#if poorOutcomeId !== 'a1_outcome'}
        <path
          d="M 5 -50 L 5 -4 L 25 -4 Z"
          fill="rgba(200, 200, 210, 0.15)"
          stroke="rgba(200, 200, 210, 0.3)"
          stroke-width="0.5"
        />
      {/if}
      <path
        d="M 5 -35 L 5 -8 L -15 -8 Z"
        fill="rgba(200, 200, 210, 0.1)"
        stroke="rgba(200, 200, 210, 0.25)"
        stroke-width="0.5"
      />
      <line x1="-15" y1="-4" x2="25" y2="-4" stroke="rgb(100, 105, 115)" stroke-width="0.5" />
      <rect x="15" y="-3" width="12" height="3" rx="1" fill="rgb(35, 40, 50)" stroke="rgb(70, 75, 85)" stroke-width="0.5" />
    </g>

    {#if conditions.wind >= 35}
      {#each Array(Math.round(conditions.wind / 10)) as _, i}
        <circle
          cx={200 + i * 50 + Math.sin(waveOffset * 0.05 + i * 3) * 30}
          cy={SVG_H * 0.53 + Math.cos(waveOffset * 0.03 + i * 2) * 8}
          r="1.5"
          fill="rgba(255, 255, 255, 0.2)"
        >
          <animate attributeName="opacity" values="0;0.3;0" dur="{0.8 + i * 0.2}s" repeatCount="indefinite" />
        </circle>
      {/each}
    {/if}
  </svg>
</div>

<style>
  @keyframes lightning {
    0%, 95%, 100% { opacity: 0; }
    96% { opacity: 0.15; }
    97% { opacity: 0; }
    98% { opacity: 0.1; }
  }
  .lightning-flash {
    animation: lightning 8s infinite;
  }
</style>
