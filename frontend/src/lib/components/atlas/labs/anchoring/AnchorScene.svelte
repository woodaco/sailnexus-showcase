<script lang="ts">
  import type { AnchorType, DeployState, RodeType, Scenario } from './types';
  import { BOTTOM_COLORS } from './data';

  interface Props {
    scenario: Scenario;
    deployState: DeployState;
    selectedAnchor: AnchorType;
    rodeType: RodeType;
    scope: number;
    anchorY: number;
    anchorX: number;
    boatX: number;
    windCurrent: number;
  }

  let {
    scenario,
    deployState,
    selectedAnchor,
    rodeType,
    scope,
    anchorY,
    anchorX,
    boatX,
    windCurrent
  }: Props = $props();

  const SVG_W = 600;
  const SVG_H = 400;
  const WATER_Y = 130;
  const BOTTOM_Y = 330;

  function rodePath(): string {
    const ax = anchorX;
    const ay = anchorY > BOTTOM_Y ? BOTTOM_Y : anchorY;
    const bx = boatX;
    const by = WATER_Y + 15;
    const sagFactor = rodeType === 'chain' ? 0.35 : 0.15;
    const midX = (ax + bx) / 2;
    const midY = Math.min(BOTTOM_Y - 10, (ay + by) / 2 + (bx - ax) * sagFactor);
    return `M${ax},${ay} Q${midX},${midY} ${bx},${by}`;
  }

  function bottomFeatures(): Array<{ type: string; x: number; y: number }> {
    const features: Array<{ type: string; x: number; y: number }> = [];
    for (let i = 0; i < 20; i++) features.push({ type: scenario.bottom, x: 15 + i * 30, y: BOTTOM_Y });
    return features;
  }
</script>

<div class="rounded-2xl border border-neutral-700/60 bg-[#0c1425] overflow-hidden">
  <svg viewBox="0 0 {SVG_W} {SVG_H}" width="100%" height="auto" class="max-w-[600px] mx-auto block" role="img" aria-label="Anchoring cross-section view">
    <defs>
      <linearGradient id="waterGrad" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0c4a6e" stop-opacity="0.6" />
        <stop offset="100%" stop-color="#0a2744" stop-opacity="0.9" />
      </linearGradient>
      <linearGradient id="skyGrad" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#1a2740" />
        <stop offset="100%" stop-color="#0f1d33" />
      </linearGradient>
    </defs>

    <rect x="0" y="0" width={SVG_W} height={WATER_Y} fill="url(#skyGrad)" />

    <!-- Wind arrows -->
    {#each Array(Math.ceil(scenario.windSpeed / 5)) as _, i}
      {@const wx = 60 + i * 70}
      {@const wy = 35 + (i % 2) * 25}
      <g opacity={0.4 + (windCurrent / scenario.windSpeed) * 0.5}>
        <line x1={wx} y1={wy} x2={wx + 30} y2={wy} stroke="#f59e0b" stroke-width="2" stroke-linecap="round" />
        <polyline points="{wx + 25},{wy - 5} {wx + 32},{wy} {wx + 25},{wy + 5}" fill="none" stroke="#f59e0b" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" />
      </g>
    {/each}

    <text x={SVG_W - 15} y="30" text-anchor="end" fill="#fbbf24" font-size="13" font-weight="600">
      {deployState === 'idle' || deployState === 'deploying' || deployState === 'deployed' || deployState === 'setting'
        ? scenario.windSpeed
        : windCurrent}kt
    </text>
    <text x={SVG_W - 15} y="48" text-anchor="end" fill="#94a3b8" font-size="10">
      {scenario.bottom === 'sand' ? 'Sandy bottom' : scenario.bottom === 'mud' ? 'Mud bottom' : scenario.bottom === 'rock' ? 'Rocky bottom' : 'Grass bottom'}
    </text>

    <!-- Water surface wave line -->
    <path
      d="M0,{WATER_Y} Q30,{WATER_Y - 6} 60,{WATER_Y} Q90,{WATER_Y + 6} 120,{WATER_Y} Q150,{WATER_Y - 5} 180,{WATER_Y} Q210,{WATER_Y + 5} 240,{WATER_Y} Q270,{WATER_Y - 6} 300,{WATER_Y} Q330,{WATER_Y + 5} 360,{WATER_Y} Q390,{WATER_Y - 5} 420,{WATER_Y} Q450,{WATER_Y + 6} 480,{WATER_Y} Q510,{WATER_Y - 5} 540,{WATER_Y} Q570,{WATER_Y + 6} {SVG_W},{WATER_Y}"
      fill="none" stroke="#38bdf8" stroke-width="2" opacity="0.5"
    />

    <rect x="0" y={WATER_Y} width={SVG_W} height={BOTTOM_Y - WATER_Y} fill="url(#waterGrad)" />
    <rect x="0" y={BOTTOM_Y} width={SVG_W} height={SVG_H - BOTTOM_Y} fill={BOTTOM_COLORS[scenario.bottom].fill} />

    {#each bottomFeatures() as f}
      {#if f.type === 'sand'}
        <circle cx={f.x + 5} cy={f.y + 8} r="1.5" fill={BOTTOM_COLORS.sand.accent} opacity="0.6" />
        <circle cx={f.x + 15} cy={f.y + 12} r="1" fill={BOTTOM_COLORS.sand.accent} opacity="0.5" />
        <circle cx={f.x + 22} cy={f.y + 6} r="1.2" fill={BOTTOM_COLORS.sand.accent} opacity="0.4" />
      {:else if f.type === 'mud'}
        <line x1={f.x} y1={f.y + 8} x2={f.x + 20} y2={f.y + 9} stroke={BOTTOM_COLORS.mud.accent} stroke-width="2" opacity="0.4" />
        <line x1={f.x + 5} y1={f.y + 16} x2={f.x + 18} y2={f.y + 17} stroke={BOTTOM_COLORS.mud.accent} stroke-width="1.5" opacity="0.3" />
      {:else if f.type === 'rock'}
        <polygon points="{f.x},{f.y + 10} {f.x + 8},{f.y - 4} {f.x + 16},{f.y + 6} {f.x + 22},{f.y - 2} {f.x + 28},{f.y + 10}" fill={BOTTOM_COLORS.rock.accent} opacity="0.4" />
      {:else}
        <line x1={f.x + 4} y1={f.y + 5} x2={f.x + 2} y2={f.y - 8} stroke="#4ade80" stroke-width="1.5" opacity="0.5" stroke-linecap="round" />
        <line x1={f.x + 8} y1={f.y + 5} x2={f.x + 10} y2={f.y - 10} stroke="#4ade80" stroke-width="1.5" opacity="0.6" stroke-linecap="round" />
        <line x1={f.x + 12} y1={f.y + 5} x2={f.x + 9} y2={f.y - 6} stroke="#22c55e" stroke-width="1" opacity="0.4" stroke-linecap="round" />
      {/if}
    {/each}

    <text x="15" y={(WATER_Y + BOTTOM_Y) / 2} fill="#64748b" font-size="10" transform="rotate(-90, 15, {(WATER_Y + BOTTOM_Y) / 2})">
      Depth: {scenario.depth}m
    </text>

    {#if deployState !== 'idle'}
      <path
        d={rodePath()}
        fill="none"
        stroke={rodeType === 'chain' ? '#a1a1aa' : '#d97706'}
        stroke-width={rodeType === 'chain' ? 2.5 : 2}
        stroke-dasharray={rodeType === 'chain' ? 'none' : '6 3'}
        opacity="0.8"
      />
    {/if}

    {#if deployState !== 'idle' && deployState !== 'deploying'}
      <text x={anchorX + 40} y={BOTTOM_Y - 20} fill="#94a3b8" font-size="9" opacity="0.7">
        Scope {scope}:1
      </text>
    {/if}

    {#if deployState !== 'idle'}
      <g transform="translate({anchorX}, {Math.min(anchorY, BOTTOM_Y)})">
        {#if selectedAnchor === 'danforth'}
          <path d="M0,-8 L0,4 M-10,4 L0,-2 L10,4 M-10,4 L-12,8 M10,4 L12,8" fill="none" stroke="#e2e8f0" stroke-width="2" stroke-linecap="round" />
        {:else if selectedAnchor === 'cqr'}
          <path d="M0,-8 L0,2 M-8,6 Q0,-2 8,6 L0,8 L-8,6" fill="none" stroke="#e2e8f0" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" />
        {:else if selectedAnchor === 'bruce'}
          <path d="M0,-8 L0,0 M-10,6 Q-4,0 0,0 Q4,0 10,6 M-10,6 L-6,8 M10,6 L6,8" fill="none" stroke="#e2e8f0" stroke-width="2" stroke-linecap="round" />
        {:else if selectedAnchor === 'rocna'}
          <path d="M0,-10 L0,2 M-8,6 Q0,-2 8,6 L0,8 L-8,6" fill="none" stroke="#e2e8f0" stroke-width="2" stroke-linecap="round" />
          <circle cx="0" cy="-4" r="5" fill="none" stroke="#fbbf24" stroke-width="1.5" opacity="0.7" />
        {:else}
          <path d="M0,-8 L0,4 M-12,4 L0,-2 L12,4 M-12,4 L-14,7 M12,4 L14,7" fill="none" stroke="#a1a1aa" stroke-width="1.5" stroke-linecap="round" />
        {/if}
        {#if deployState === 'dragging'}
          <text x="20" y="4" fill="#ef4444" font-size="11" font-weight="700">DRAG!</text>
        {/if}
      </g>
    {/if}

    <!-- Boat -->
    <g transform="translate({boatX}, {WATER_Y})">
      <path d="M-30,0 L-35,15 L35,15 L30,0 Q0,4 -30,0" fill="#1e293b" stroke="#475569" stroke-width="1.5" />
      <rect x="-22" y="-5" width="44" height="6" rx="2" fill="#334155" />
      <rect x="-10" y="-14" width="20" height="10" rx="3" fill="#475569" />
      <line x1="0" y1="-14" x2="0" y2="-55" stroke="#94a3b8" stroke-width="2" />
      <line x1="0" y1="-55" x2="-28" y2="0" stroke="#64748b" stroke-width="0.7" opacity="0.5" />
      <line x1="0" y1="-55" x2="25" y2="0" stroke="#64748b" stroke-width="0.7" opacity="0.5" />
      <circle cx="-30" cy="2" r="3" fill="#475569" stroke="#64748b" stroke-width="1" />
    </g>

    {#if deployState === 'holding'}
      <g>
        <rect x={SVG_W / 2 - 70} y="70" width="140" height="30" rx="8" fill="#166534" opacity="0.85" />
        <text x={SVG_W / 2} y="90" text-anchor="middle" fill="#4ade80" font-size="13" font-weight="700">Holding!</text>
      </g>
    {:else if deployState === 'failed'}
      <g>
        <rect x={SVG_W / 2 - 70} y="70" width="140" height="30" rx="8" fill="#7f1d1d" opacity="0.85" />
        <text x={SVG_W / 2} y="90" text-anchor="middle" fill="#fca5a5" font-size="13" font-weight="700">Anchor Failed</text>
      </g>
    {/if}
  </svg>
</div>
