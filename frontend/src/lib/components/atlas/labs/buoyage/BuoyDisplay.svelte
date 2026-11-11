<script lang="ts">
  import type { BuoyShape, MarkDef } from './types';
  import { RED, WHITE } from './types';

  interface Props {
    currentMark: MarkDef;
    nightMode: boolean;
    answered: boolean;
    lightOpacity: number;
    waveOffset: number;
    totalCorrect: number;
    totalAttempted: number;
  }

  let {
    currentMark,
    nightMode,
    answered,
    lightOpacity,
    waveOffset,
    totalCorrect,
    totalAttempted
  }: Props = $props();

  // SVG layout constants
  const SVG_W = 500;
  const SVG_H = 500;
  const BUOY_CX = SVG_W / 2;
  const WATER_Y = 350;
  const BUOY_TOP = 140;
  const BUOY_BOT = WATER_Y;
  const BUOY_W = 70;
  const BUOY_H = BUOY_BOT - BUOY_TOP;

  function getBuoyPath(shape: BuoyShape): string {
    const left = BUOY_CX - BUOY_W / 2;
    const right = BUOY_CX + BUOY_W / 2;
    switch (shape) {
      case 'can':
        return `M${left},${BUOY_TOP} L${right},${BUOY_TOP} L${right},${BUOY_BOT} L${left},${BUOY_BOT} Z`;
      case 'conical':
        return `M${BUOY_CX},${BUOY_TOP} L${right},${BUOY_BOT} L${left},${BUOY_BOT} Z`;
      case 'pillar':
        return `M${left + 10},${BUOY_TOP} L${right - 10},${BUOY_TOP} L${right},${BUOY_BOT} L${left},${BUOY_BOT} Z`;
      case 'spherical': {
        const cy = (BUOY_TOP + BUOY_BOT) / 2;
        const rx = BUOY_W / 2;
        const ry = BUOY_H / 2;
        return `M${BUOY_CX - rx},${cy} A${rx},${ry} 0 1,1 ${BUOY_CX + rx},${cy} A${rx},${ry} 0 1,1 ${BUOY_CX - rx},${cy} Z`;
      }
    }
  }

  function getBandRects(bands: string[]): { y: number; h: number; color: string }[] {
    const n = bands.length;
    const bandH = BUOY_H / n;
    return bands.map((color, i) => ({
      y: BUOY_TOP + i * bandH,
      h: bandH,
      color
    }));
  }

  function getTopmarkY(): number {
    return BUOY_TOP - 10;
  }
</script>

<svg
  viewBox="0 0 {SVG_W} {SVG_H}"
  width="500"
  height="500"
  class="select-none mx-auto rounded-2xl border-2 border-neutral-200 dark:border-neutral-800"
  role="img"
  aria-label="IALA buoyage mark display"
  style="background: {nightMode ? '#020617' : '#0c1425'};"
>
  <defs>
    <linearGradient id="waterGrad" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color={nightMode ? '#0a1628' : '#0f3460'} stop-opacity="0.9" />
      <stop offset="100%" stop-color={nightMode ? '#050d1a' : '#0a1a3a'} stop-opacity="1" />
    </linearGradient>
    <filter id="lightGlow" x="-50%" y="-50%" width="200%" height="200%">
      <feGaussianBlur in="SourceGraphic" stdDeviation={nightMode ? '12' : '6'} />
    </filter>
    <clipPath id="buoyClip">
      <path d={getBuoyPath(currentMark.shape)} />
    </clipPath>
  </defs>

  {#if !nightMode}
    <rect x="0" y="0" width={SVG_W} height={WATER_Y} fill="#0c1425" opacity="0.6" />
  {/if}

  <rect x="0" y={WATER_Y - 5} width={SVG_W} height={SVG_H - WATER_Y + 5} fill="url(#waterGrad)" />

  {#each [0, 1, 2] as wi}
    <path
      d="M{-50 + waveOffset * (wi % 2 === 0 ? 1 : -1)},{WATER_Y + 5 + wi * 25}
         Q{80 + waveOffset * 0.5},{WATER_Y - 5 + wi * 25} {170},{WATER_Y + 8 + wi * 25}
         Q{260 - waveOffset * 0.3},{WATER_Y + 20 + wi * 25} {350},{WATER_Y + 3 + wi * 25}
         Q{440 + waveOffset * 0.4},{WATER_Y - 8 + wi * 25} {550},{WATER_Y + 10 + wi * 25}"
      fill="none"
      stroke={nightMode ? '#1e3a5f' : '#1e5a8f'}
      stroke-width="1.5"
      stroke-opacity={0.5 - wi * 0.1}
    />
  {/each}

  {#if !nightMode || answered}
    <g clip-path="url(#buoyClip)">
      {#if currentMark.type === 'safe-water'}
        {#each { length: 10 } as _, si}
          <rect
            x={BUOY_CX - BUOY_W / 2 + si * (BUOY_W / 10)}
            y={BUOY_TOP}
            width={BUOY_W / 10}
            height={BUOY_H}
            fill={si % 2 === 0 ? RED : WHITE}
          />
        {/each}
      {:else}
        {#each getBandRects(currentMark.bands) as band}
          <rect
            x={BUOY_CX - BUOY_W}
            y={band.y}
            width={BUOY_W * 2}
            height={band.h}
            fill={band.color}
          />
        {/each}
      {/if}
    </g>
    <path
      d={getBuoyPath(currentMark.shape)}
      fill="none"
      stroke={nightMode ? '#4a5568' : '#94a3b8'}
      stroke-width="2"
    />
  {/if}

  {#if nightMode && !answered}
    <path
      d={getBuoyPath(currentMark.shape)}
      fill="#111827"
      stroke="#1e293b"
      stroke-width="1.5"
      opacity="0.7"
    />
  {/if}

  {#if !nightMode || answered}
    <g>
      {#if currentMark.topmark.type === 'cones-up'}
        <polygon points="{BUOY_CX - 8},{getTopmarkY()} {BUOY_CX},{getTopmarkY() - 18} {BUOY_CX + 8},{getTopmarkY()}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
        <polygon points="{BUOY_CX - 8},{getTopmarkY() - 20} {BUOY_CX},{getTopmarkY() - 38} {BUOY_CX + 8},{getTopmarkY() - 20}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
      {:else if currentMark.topmark.type === 'cones-down'}
        <polygon points="{BUOY_CX - 8},{getTopmarkY() - 18} {BUOY_CX},{getTopmarkY()} {BUOY_CX + 8},{getTopmarkY() - 18}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
        <polygon points="{BUOY_CX - 8},{getTopmarkY() - 38} {BUOY_CX},{getTopmarkY() - 20} {BUOY_CX + 8},{getTopmarkY() - 38}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
      {:else if currentMark.topmark.type === 'cones-base'}
        <polygon points="{BUOY_CX - 8},{getTopmarkY() - 9} {BUOY_CX},{getTopmarkY() - 22} {BUOY_CX + 8},{getTopmarkY() - 9}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
        <polygon points="{BUOY_CX - 8},{getTopmarkY() - 9} {BUOY_CX},{getTopmarkY() + 4} {BUOY_CX + 8},{getTopmarkY() - 9}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
      {:else if currentMark.topmark.type === 'cones-point'}
        <polygon points="{BUOY_CX - 8},{getTopmarkY()} {BUOY_CX},{getTopmarkY() - 11} {BUOY_CX + 8},{getTopmarkY()}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
        <polygon points="{BUOY_CX - 8},{getTopmarkY() - 38} {BUOY_CX},{getTopmarkY() - 27} {BUOY_CX + 8},{getTopmarkY() - 38}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
      {:else if currentMark.topmark.type === 'sphere'}
        <circle cx={BUOY_CX} cy={getTopmarkY() - 14} r="9" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
      {:else if currentMark.topmark.type === 'spheres'}
        <circle cx={BUOY_CX} cy={getTopmarkY() - 8} r="7" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
        <circle cx={BUOY_CX} cy={getTopmarkY() - 26} r="7" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
      {:else if currentMark.topmark.type === 'x-shape'}
        <line x1={BUOY_CX - 10} y1={getTopmarkY() - 24} x2={BUOY_CX + 10} y2={getTopmarkY() - 4} stroke={currentMark.topmark.color} stroke-width="3" stroke-linecap="round" />
        <line x1={BUOY_CX + 10} y1={getTopmarkY() - 24} x2={BUOY_CX - 10} y2={getTopmarkY() - 4} stroke={currentMark.topmark.color} stroke-width="3" stroke-linecap="round" />
      {:else if currentMark.topmark.type === 'can'}
        <rect x={BUOY_CX - 9} y={getTopmarkY() - 22} width="18" height="14" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
      {:else if currentMark.topmark.type === 'cone-up'}
        <polygon points="{BUOY_CX - 9},{getTopmarkY() - 4} {BUOY_CX},{getTopmarkY() - 22} {BUOY_CX + 9},{getTopmarkY() - 4}" fill={currentMark.topmark.color} stroke="#64748b" stroke-width="1" />
      {/if}

      {#if currentMark.topmark.type !== 'none'}
        <line
          x1={BUOY_CX}
          y1={BUOY_TOP}
          x2={BUOY_CX}
          y2={getTopmarkY()}
          stroke={nightMode ? '#4a5568' : '#94a3b8'}
          stroke-width="2"
        />
      {/if}
    </g>
  {/if}

  {#if lightOpacity > 0}
    <circle
      cx={BUOY_CX}
      cy={BUOY_TOP - 15}
      r={nightMode ? 30 : 14}
      fill={currentMark.lightColor}
      opacity={lightOpacity * (nightMode ? 0.6 : 0.3)}
      filter="url(#lightGlow)"
    />
    <circle
      cx={BUOY_CX}
      cy={BUOY_TOP - 15}
      r={nightMode ? 8 : 5}
      fill={currentMark.lightColor}
      opacity={lightOpacity}
    />
  {/if}

  <circle
    cx={BUOY_CX}
    cy={BUOY_TOP - 15}
    r="3"
    fill="none"
    stroke={nightMode ? '#334155' : '#475569'}
    stroke-width="1"
    opacity="0.5"
  />

  <text x="15" y="25" fill="#64748b" font-size="12" font-family="monospace">
    {totalCorrect}/{totalAttempted}
  </text>
</svg>
