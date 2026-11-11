<script lang="ts">
  /**
   * Compass Rose Diagram
   *
   * Traditional nautical compass rose with 32 points. Outer ring shows
   * True North, inner ring shows Magnetic North offset by a configurable
   * variation angle. An interactive slider lets the user set variation from
   * -30 to +30 degrees (positive = west, negative = east).
   */

  let variation = $state(12); // degrees, positive = west

  const CX = 250;
  const CY = 250;
  const OUTER_R = 210;
  const INNER_R = 145;

  // 16 primary / intercardinal labels for the outer ring
  const LABELS_16: { angle: number; label: string; size: number }[] = [
    { angle: 0, label: 'N', size: 18 },
    { angle: 22.5, label: 'NNE', size: 8 },
    { angle: 45, label: 'NE', size: 13 },
    { angle: 67.5, label: 'ENE', size: 8 },
    { angle: 90, label: 'E', size: 18 },
    { angle: 112.5, label: 'ESE', size: 8 },
    { angle: 135, label: 'SE', size: 13 },
    { angle: 157.5, label: 'SSE', size: 8 },
    { angle: 180, label: 'S', size: 18 },
    { angle: 202.5, label: 'SSW', size: 8 },
    { angle: 225, label: 'SW', size: 13 },
    { angle: 247.5, label: 'WSW', size: 8 },
    { angle: 270, label: 'W', size: 18 },
    { angle: 292.5, label: 'WNW', size: 8 },
    { angle: 315, label: 'NW', size: 13 },
    { angle: 337.5, label: 'NNW', size: 8 },
  ];

  function polarToXY(angleDeg: number, radius: number): [number, number] {
    const rad = ((angleDeg - 90) * Math.PI) / 180;
    return [CX + radius * Math.cos(rad), CY + radius * Math.sin(rad)];
  }

  // Degree tick marks (every 10 degrees)
  const degreeTicks = Array.from({ length: 36 }, (_, i) => {
    const angle = i * 10;
    const isMajor = angle % 90 === 0;
    const isMid = angle % 30 === 0 && !isMajor;
    const len = isMajor ? 15 : isMid ? 10 : 6;
    const [x1, y1] = polarToXY(angle, OUTER_R + 8);
    const [x2, y2] = polarToXY(angle, OUTER_R + 8 - len);
    return { angle, x1, y1, x2, y2, isMajor, width: isMajor ? 2 : 1 };
  });

  // 32-point decorative spokes
  const pointTicks = Array.from({ length: 32 }, (_, i) => {
    const angle = i * 11.25;
    const isCardinal = i % 8 === 0;
    const isIntercardinal = i % 4 === 0 && !isCardinal;
    const len = isCardinal ? OUTER_R - 40 : isIntercardinal ? OUTER_R - 80 : OUTER_R - 110;
    const [x2, y2] = polarToXY(angle, len);
    return { angle, x1: CX, y1: CY, x2: CX + (x2 - CX), y2: CY + (y2 - CY), isCardinal, isIntercardinal };
  });

  // Alternating triangular points for classic compass rose outer star
  function starPointPath(angleDeg: number, outerR: number, innerR: number, halfWidth: number): string {
    const [ox, oy] = polarToXY(angleDeg, outerR);
    const [lx, ly] = polarToXY(angleDeg - halfWidth, innerR);
    const [rx, ry] = polarToXY(angleDeg + halfWidth, innerR);
    return `M${CX},${CY} L${lx},${ly} L${ox},${oy} L${rx},${ry} Z`;
  }

  // Variation arc SVG path (arc from magnetic N to true N)
  const variationArc = $derived.by(() => {
    if (Math.abs(variation) < 0.5) return '';
    const startAngle = Math.min(0, -variation);
    const endAngle = Math.max(0, -variation);
    const r = INNER_R + 22;
    const [ax1, ay1] = polarToXY(startAngle, r);
    const [ax2, ay2] = polarToXY(endAngle, r);
    const largeArc = Math.abs(variation) > 180 ? 1 : 0;
    return `M ${ax1} ${ay1} A ${r} ${r} 0 ${largeArc} 1 ${ax2} ${ay2}`;
  });

  // Fleur-de-lis path for True North
  const fleurPath = 'M0,-14 L4,-5 L1.5,-5 L1.5,0 L3.5,2.5 L0,6 L-3.5,2.5 L-1.5,0 L-1.5,-5 L-4,-5 Z';

  const variationLabel = $derived(
    `${Math.abs(variation)}\u00B0${variation >= 0 ? 'W' : 'E'}`
  );
  const variationDescription = $derived(
    variation === 0
      ? 'No variation (True and Magnetic North aligned)'
      : `Magnetic North is ${Math.abs(variation)}\u00B0 ${variation >= 0 ? 'west' : 'east'} of True North`
  );
</script>

<div class="space-y-4">
  <div class="flex items-start justify-between flex-wrap gap-3">
    <div>
      <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
        Compass Rose
      </h3>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5">
        Adjust the slider to set magnetic variation. The inner (magnetic) ring rotates relative to the outer (true) ring.
      </p>
    </div>
    <div class="text-right">
      <div class="text-sm font-medium text-neutral-700 dark:text-neutral-300">
        Variation: <span class="text-ocean-600 dark:text-ocean-400 font-bold">{variationLabel}</span>
      </div>
      <div class="text-xs text-neutral-500 dark:text-neutral-400">
        {variationDescription}
      </div>
    </div>
  </div>

  <p class="text-xs text-neutral-500 dark:text-neutral-400 flex items-center gap-1.5">
    <span class="text-base leading-none">&#x2139;&#xFE0F;</span> Interactive figure &mdash; use the slider below the compass to change variation.
  </p>

  <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-[#0c1425] p-4 overflow-hidden">
    <svg
      viewBox="0 0 500 500"
      class="w-full h-auto max-w-[500px] mx-auto select-none"
      role="img"
      aria-label="Nautical compass rose showing {variationLabel} magnetic variation"
    >
      <defs>
        <radialGradient id="roseGrad" cx="50%" cy="50%" r="50%">
          <stop offset="0%" stop-color="#1e293b" />
          <stop offset="100%" stop-color="#0f172a" />
        </radialGradient>
      </defs>

      <!-- Background -->
      <circle cx={CX} cy={CY} r={OUTER_R + 28} fill="url(#roseGrad)" />

      <!-- OUTER RING: TRUE NORTH -->

      <!-- Degree tick marks -->
      {#each degreeTicks as tick}
        <line x1={tick.x1} y1={tick.y1} x2={tick.x2} y2={tick.y2}
              stroke="#64748b" stroke-width={tick.width} />
      {/each}

      <!-- Degree numbers every 30 degrees -->
      {#each [0, 30, 60, 90, 120, 150, 180, 210, 240, 270, 300, 330] as deg}
        {@const [tx, ty] = polarToXY(deg, OUTER_R + 20)}
        <text x={tx} y={ty} text-anchor="middle" dominant-baseline="central"
              fill="#64748b" font-size="8" class="select-none">
          {deg}&deg;
        </text>
      {/each}

      <!-- Outer ring circles -->
      <circle cx={CX} cy={CY} r={OUTER_R} fill="none" stroke="#475569" stroke-width="2" />
      <circle cx={CX} cy={CY} r={OUTER_R - 18} fill="none" stroke="#334155" stroke-width="1" />

      <!-- Classic alternating dark/light triangular points (cardinal) -->
      {#each [0, 90, 180, 270] as angle}
        <path d={starPointPath(angle, OUTER_R - 22, 40, 6)} fill="#e2e8f0" opacity="0.35" />
      {/each}
      {#each [45, 135, 225, 315] as angle}
        <path d={starPointPath(angle, OUTER_R - 50, 50, 5)} fill="#94a3b8" opacity="0.2" />
      {/each}

      <!-- 32-point spokes (True North oriented) -->
      {#each pointTicks as spoke}
        <line
          x1={spoke.x1} y1={spoke.y1} x2={spoke.x2} y2={spoke.y2}
          stroke={spoke.isCardinal ? '#e2e8f0' : spoke.isIntercardinal ? '#94a3b8' : '#475569'}
          stroke-width={spoke.isCardinal ? 1.5 : 0.5}
          opacity={spoke.isCardinal ? 0.5 : 0.25}
        />
      {/each}

      <!-- True North labels (16-point) -->
      {#each LABELS_16 as pt}
        {@const [lx, ly] = polarToXY(pt.angle, OUTER_R - 30)}
        <text x={lx} y={ly} text-anchor="middle" dominant-baseline="central"
              fill={pt.label === 'N' ? '#f59e0b' : pt.size >= 13 ? '#e2e8f0' : '#94a3b8'}
              font-size={pt.size} font-weight={pt.size >= 13 ? '700' : '400'}
              class="select-none">
          {pt.label}
        </text>
      {/each}

      <!-- Fleur-de-lis at True North -->
      <g transform="translate({CX}, {CY - OUTER_R + 48})">
        <path d={fleurPath} fill="#f59e0b" stroke="#f59e0b" stroke-width="0.5" transform="scale(1.3)" />
      </g>

      <!-- INNER RING: MAGNETIC NORTH -->
      <g transform="rotate({-variation}, {CX}, {CY})" class="transition-transform duration-300">
        <circle cx={CX} cy={CY} r={INNER_R} fill="none" stroke="#0ea5e9" stroke-width="2" opacity="0.7" />
        <circle cx={CX} cy={CY} r={INNER_R - 16} fill="none" stroke="#0ea5e9" stroke-width="0.5" opacity="0.3" />

        <!-- Magnetic cardinal labels -->
        {#each [{ a: 0, l: 'N' }, { a: 90, l: 'E' }, { a: 180, l: 'S' }, { a: 270, l: 'W' }] as card}
          {@const [cx2, cy2] = polarToXY(card.a, INNER_R - 8)}
          <text x={cx2} y={cy2} text-anchor="middle" dominant-baseline="central"
                fill="#38bdf8" font-size="14" font-weight="700" class="select-none">
            {card.l}
          </text>
        {/each}

        <!-- Intercardinal labels -->
        {#each [{ a: 45, l: 'NE' }, { a: 135, l: 'SE' }, { a: 225, l: 'SW' }, { a: 315, l: 'NW' }] as ic}
          {@const [icx, icy] = polarToXY(ic.a, INNER_R - 8)}
          <text x={icx} y={icy} text-anchor="middle" dominant-baseline="central"
                fill="#38bdf8" font-size="9" font-weight="500" opacity="0.7" class="select-none">
            {ic.l}
          </text>
        {/each}

        <!-- Inner decorative star (8-point) -->
        {#each Array.from({ length: 8 }, (_, i) => i * 45) as angle}
          {@const [sx, sy] = polarToXY(angle, INNER_R - 25)}
          <line x1={CX} y1={CY} x2={sx} y2={sy}
                stroke="#0ea5e9" stroke-width={angle % 90 === 0 ? 1.5 : 0.8} opacity="0.35" />
        {/each}

        <!-- Magnetic North arrow -->
        {#if true}
          {@const [mnx, mny] = polarToXY(0, INNER_R - 25)}
          <line x1={CX} y1={CY} x2={mnx} y2={mny} stroke="#38bdf8" stroke-width="2.5" opacity="0.8" />
          <circle cx={mnx} cy={mny} r="4" fill="#38bdf8" />
        {/if}
      </g>

      <!-- VARIATION ARC & DEVIATION ARROW -->
      {#if Math.abs(variation) > 0}
        <!-- Arc between true and magnetic north -->
        <path
          d={variationArc}
          fill="none" stroke="#f59e0b" stroke-width="2" stroke-dasharray="4,3" opacity="0.8"
        />

        <!-- Deviation arrow from true N line to magnetic N line -->
        {@const arrowR = INNER_R + 10}
        {@const [trueNx, trueNy] = polarToXY(0, arrowR)}
        {@const [magNx, magNy] = polarToXY(-variation, arrowR)}
        <!-- Small arrow head at the magnetic end of the arc -->
        <circle cx={magNx} cy={magNy} r="3" fill="#f59e0b" opacity="0.8" />
        <circle cx={trueNx} cy={trueNy} r="2" fill="#f59e0b" opacity="0.6" />

        <!-- Variation label at midpoint of the arc -->
        {@const [mx, my] = polarToXY(-variation / 2, INNER_R + 36)}
        <text x={mx} y={my} text-anchor="middle" dominant-baseline="central"
              fill="#f59e0b" font-size="10" font-weight="600" class="select-none">
          {variationLabel}
        </text>
      {/if}

      <!-- Center dot -->
      <circle cx={CX} cy={CY} r="4" fill="#e2e8f0" />
      <circle cx={CX} cy={CY} r="2" fill="#0f172a" />

      <!-- Legend -->
      <g transform="translate(10, 472)">
        <line x1="0" y1="0" x2="20" y2="0" stroke="#f59e0b" stroke-width="2" />
        <text x="25" y="4" fill="#94a3b8" font-size="9" class="select-none">True North</text>

        <line x1="110" y1="0" x2="130" y2="0" stroke="#38bdf8" stroke-width="2" />
        <text x="135" y="4" fill="#94a3b8" font-size="9" class="select-none">Magnetic North</text>

        <line x1="260" y1="0" x2="280" y2="0" stroke="#f59e0b" stroke-width="2" stroke-dasharray="4,3" />
        <text x="285" y="4" fill="#94a3b8" font-size="9" class="select-none">Variation Arc</text>
      </g>
    </svg>

    <!-- Slider control -->
    <div class="mt-4 px-2">
      <div class="flex items-center justify-between text-xs text-neutral-400 mb-1">
        <span>30&deg;E</span>
        <span class="font-medium text-ocean-400">Magnetic Variation</span>
        <span>30&deg;W</span>
      </div>
      <input
        type="range"
        min="-30"
        max="30"
        step="1"
        bind:value={variation}
        class="w-full h-2 rounded-full appearance-none cursor-pointer
          bg-gradient-to-r from-ocean-700 via-neutral-700 to-ocean-700
          [&::-webkit-slider-thumb]:appearance-none [&::-webkit-slider-thumb]:w-5 [&::-webkit-slider-thumb]:h-5
          [&::-webkit-slider-thumb]:rounded-full [&::-webkit-slider-thumb]:bg-ocean-400 [&::-webkit-slider-thumb]:border-2
          [&::-webkit-slider-thumb]:border-ocean-200 [&::-webkit-slider-thumb]:shadow-md [&::-webkit-slider-thumb]:cursor-grab
          [&::-moz-range-thumb]:w-5 [&::-moz-range-thumb]:h-5 [&::-moz-range-thumb]:rounded-full
          [&::-moz-range-thumb]:bg-ocean-400 [&::-moz-range-thumb]:border-2 [&::-moz-range-thumb]:border-ocean-200
          [&::-moz-range-thumb]:shadow-md [&::-moz-range-thumb]:cursor-grab"
        aria-label="Magnetic variation in degrees"
      />
      <div class="text-center mt-1 text-sm font-semibold text-ocean-400">
        {variation === 0 ? 'No variation' : `Variation: ${variationLabel}`}
      </div>
    </div>
  </div>

  <div class="text-xs text-neutral-500 dark:text-neutral-400 italic">
    The outer ring (gold labels) shows True (geographic) North. The inner ring (blue) shows Magnetic North.
    Use the slider to visualize how magnetic variation affects compass readings. Typical values range from 0&deg; to 25&deg;
    depending on your location on Earth.
  </div>
</div>
