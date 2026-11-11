<script lang="ts">
  /**
   * Points of Sail — Interactive Reference Diagram
   *
   * SVG illustration showing all six sailing zones radiating from a
   * centered boat with wind from above. Color-coded arcs, angle
   * measurements, and clean labels. Hover/click zones for details,
   * pointer-tracked angle readout, and a boat icon that rotates
   * to the selected angle. Dark-mode-aware.
   */

  const CX = 200;
  const CY = 200;
  const R = 165;

  interface Zone {
    name: string;
    minAngle: number;
    maxAngle: number;
    color: string;
    description: string;
    sailTrim: string;
    relativeSpeed: number; // 0-100 for the speed bar
  }

  const ZONES: Zone[] = [
    {
      name: 'No-Go Zone',
      minAngle: 0,
      maxAngle: 45,
      color: '#ef4444',
      description: 'The boat cannot sail directly into the wind. Sails luff and lose all power. Sailors must tack (zigzag) to make progress upwind.',
      sailTrim: 'Sails flapping — no forward drive',
      relativeSpeed: 0,
    },
    {
      name: 'Close-Hauled',
      minAngle: 45,
      maxAngle: 60,
      color: '#f59e0b',
      description: 'Sailing as close to the wind as possible while maintaining forward drive. The boat heels significantly and moves through steep chop. This is the primary upwind point of sail.',
      sailTrim: 'Sails pulled in tight, maximum draft forward, jib leads inboard',
      relativeSpeed: 55,
    },
    {
      name: 'Close Reach',
      minAngle: 60,
      maxAngle: 80,
      color: '#22d3ee',
      description: 'A comfortable and fast point of sail between close-hauled and beam reach. Good boat speed with moderate heel. Sheets are eased slightly from close-hauled.',
      sailTrim: 'Sheets eased 15-20% from close-hauled, moderate heel',
      relativeSpeed: 70,
    },
    {
      name: 'Beam Reach',
      minAngle: 80,
      maxAngle: 100,
      color: '#0ea5e9',
      description: 'Wind hits the boat from the side at roughly 90 degrees. Often the fastest and most comfortable point of sail. Heel is moderate and the ride is typically smooth.',
      sailTrim: 'Sails eased to ~45 degrees, balanced helm, moderate heel',
      relativeSpeed: 95,
    },
    {
      name: 'Broad Reach',
      minAngle: 100,
      maxAngle: 150,
      color: '#8b5cf6',
      description: 'Wind comes from behind and to the side. Fast sailing with reduced heel. Risk of accidental gybe increases as the angle widens. Spinnaker or asymmetric can be deployed.',
      sailTrim: 'Sails well eased, vang controls twist, spinnaker possible',
      relativeSpeed: 80,
    },
    {
      name: 'Run',
      minAngle: 150,
      maxAngle: 180,
      color: '#a855f7',
      description: 'Sailing directly or nearly downwind. Apparent wind drops, so boat speed decreases despite a following sea. Danger of an uncontrolled gybe if the wind shifts.',
      sailTrim: 'Sails fully eased, boom perpendicular to hull, wing-on-wing possible',
      relativeSpeed: 55,
    },
  ];

  const ANGLE_MARKS = [45, 60, 80, 90, 100, 150, 180];

  // Interactive state
  let activeZone = $state<Zone | null>(null);
  let hoverAngle = $state<number | null>(null);
  let tack = $state<'starboard' | 'port'>('starboard');

  function polarToXY(angleDeg: number, radius: number): [number, number] {
    const rad = ((angleDeg - 90) * Math.PI) / 180;
    return [CX + radius * Math.cos(rad), CY + radius * Math.sin(rad)];
  }

  function arcPath(startAngle: number, endAngle: number, radius: number): string {
    const [sx, sy] = polarToXY(startAngle, radius);
    const [ex, ey] = polarToXY(endAngle, radius);
    const largeArc = endAngle - startAngle > 180 ? 1 : 0;
    return `M ${CX} ${CY} L ${sx} ${sy} A ${radius} ${radius} 0 ${largeArc} 1 ${ex} ${ey} Z`;
  }

  function labelPosition(zone: Zone): { x: number; y: number; anchor: string } {
    const midAngle = (zone.minAngle + zone.maxAngle) / 2;
    const [x, y] = polarToXY(midAngle, R * 0.62);
    return { x, y, anchor: 'middle' };
  }

  // Find which zone an angle falls into
  function zoneForAngle(angle: number): Zone | null {
    // Normalize to 0-180 (starboard-side canonical angle)
    let canonical = angle;
    if (canonical > 180) canonical = 360 - canonical;
    for (const zone of ZONES) {
      if (canonical >= zone.minAngle && canonical < zone.maxAngle) return zone;
    }
    if (canonical === 180) return ZONES[ZONES.length - 1];
    return null;
  }

  // The boat rotation angle for the indicator (starboard convention: 0 = up, CW positive)
  const boatRotation = $derived(() => {
    if (activeZone) {
      const mid = (activeZone.minAngle + activeZone.maxAngle) / 2;
      return tack === 'starboard' ? mid : -mid;
    }
    if (hoverAngle !== null) {
      return tack === 'starboard' ? hoverAngle : -hoverAngle;
    }
    return 0;
  });

  // Handle SVG pointer interaction to track angle
  function handlePointerMove(e: PointerEvent) {
    const svg = e.currentTarget as SVGSVGElement;
    const rect = svg.getBoundingClientRect();
    const scaleX = 400 / rect.width;
    const scaleY = 420 / rect.height;
    const mx = (e.clientX - rect.left) * scaleX;
    const my = (e.clientY - rect.top) * scaleY;

    const dx = mx - CX;
    const dy = my - CY;
    const dist = Math.sqrt(dx * dx + dy * dy);

    if (dist < 15 || dist > R + 25) {
      hoverAngle = null;
      return;
    }

    // Compute angle: 0 = up (into wind), CW positive for starboard, CCW for port
    let angle = Math.atan2(dx, -dy) * (180 / Math.PI);
    if (angle < -5 || angle > 365) {
      hoverAngle = null;
      return;
    }
    // Determine tack from which side the pointer is on
    if (dx >= 0) {
      tack = 'starboard';
      hoverAngle = Math.max(0, Math.min(180, Math.round(angle)));
    } else {
      tack = 'port';
      hoverAngle = Math.max(0, Math.min(180, Math.round(-angle)));
    }
  }

  function handlePointerLeave() {
    hoverAngle = null;
  }

  function handleZoneClick(zone: Zone) {
    activeZone = activeZone === zone ? null : zone;
  }

  // Derived: the zone to show details for (clicked takes priority over hovered)
  const displayZone = $derived(activeZone ?? (hoverAngle !== null ? zoneForAngle(hoverAngle) : null));

  // Hover indicator line endpoint
  const hoverLineEnd = $derived(() => {
    if (hoverAngle === null) return null;
    const displayAngle = tack === 'starboard' ? hoverAngle : 360 - hoverAngle;
    return polarToXY(displayAngle, R + 2);
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400 mb-3">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Hover over any zone for details. Click a zone to pin it. The boat rotates to match your angle.
  </div>

  <div class="flex flex-col lg:flex-row gap-4">
    <svg
      viewBox="0 0 400 420"
      class="w-full max-w-[480px] mx-auto flex-shrink-0"
      role="img"
      aria-label="Points of sail diagram showing six wind zones around a sailboat"
      onpointermove={handlePointerMove}
      onpointerleave={handlePointerLeave}
      style="touch-action: none;"
    >
      <defs>
        <!-- Background gradient -->
        <radialGradient id="pos-bg" cx="50%" cy="50%" r="50%">
          <stop offset="0%" stop-color="#0f172a" />
          <stop offset="100%" stop-color="#020617" />
        </radialGradient>
        <!-- Arrow marker for wind -->
        <marker id="pos-wind-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
          <polygon points="0 0, 8 3, 0 6" fill="#94a3b8" />
        </marker>
        <!-- Glow filter for active elements -->
        <filter id="pos-glow" x="-50%" y="-50%" width="200%" height="200%">
          <feGaussianBlur stdDeviation="3" result="blur" />
          <feMerge><feMergeNode in="blur" /><feMergeNode in="SourceGraphic" /></feMerge>
        </filter>
      </defs>

      <!-- Background circle -->
      <circle cx={CX} cy={CY} r={R + 8} fill="url(#pos-bg)" stroke="#1e3a5f" stroke-width="1.5" />

      <!-- Zone arcs — starboard side -->
      {#each ZONES as zone}
        {@const isActive = displayZone === zone}
        <!-- svelte-ignore a11y_click_events_have_key_events -->
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <g class="cursor-pointer" onclick={() => handleZoneClick(zone)}>
          <path
            d={arcPath(zone.minAngle, zone.maxAngle, R)}
            fill={zone.color}
            fill-opacity={isActive ? 0.45 : 0.2}
            stroke={zone.color}
            stroke-width={isActive ? 2 : 1}
            stroke-opacity={isActive ? 1 : 0.4}
            class="transition-all duration-200"
          />
          <!-- Port mirror -->
          <path
            d={arcPath(360 - zone.maxAngle, 360 - zone.minAngle, R)}
            fill={zone.color}
            fill-opacity={isActive ? 0.45 : 0.2}
            stroke={zone.color}
            stroke-width={isActive ? 2 : 1}
            stroke-opacity={isActive ? 1 : 0.4}
            class="transition-all duration-200"
          />
        </g>
      {/each}

      <!-- Angle measurement lines and labels -->
      {#each ANGLE_MARKS as angle}
        {@const [lx, ly] = polarToXY(angle, R + 2)}
        {@const [tx, ty] = polarToXY(angle, R + 18)}
        <!-- Starboard -->
        <line x1={CX} y1={CY} x2={lx} y2={ly} stroke="#475569" stroke-width="0.5" stroke-dasharray="4 3" />
        <text x={tx} y={ty} text-anchor="middle" dominant-baseline="central" fill="#94a3b8" font-size="9" font-weight="600">{angle}&deg;</text>
        <!-- Port mirror -->
        {@const [lxp, lyp] = polarToXY(360 - angle, R + 2)}
        {@const [txp, typ] = polarToXY(360 - angle, R + 18)}
        <line x1={CX} y1={CY} x2={lxp} y2={lyp} stroke="#475569" stroke-width="0.5" stroke-dasharray="4 3" />
        <text x={txp} y={typ} text-anchor="middle" dominant-baseline="central" fill="#94a3b8" font-size="9" font-weight="600">{angle}&deg;</text>
      {/each}

      <!-- Zone labels (starboard side only — cleaner) -->
      {#each ZONES as zone}
        {@const pos = labelPosition(zone)}
        {@const isActive = displayZone === zone}
        <text
          x={pos.x}
          y={pos.y}
          text-anchor={pos.anchor}
          dominant-baseline="central"
          fill={zone.color}
          font-size={isActive ? '10' : '9'}
          font-weight="700"
          letter-spacing="0.02em"
          class="transition-all duration-200"
          filter={isActive ? 'url(#pos-glow)' : undefined}
        >{zone.name}</text>
      {/each}

      <!-- Hover angle indicator line -->
      {#if hoverAngle !== null}
        {@const endPt = hoverLineEnd()}
        {#if endPt}
          <line
            x1={CX}
            y1={CY}
            x2={endPt[0]}
            y2={endPt[1]}
            stroke="#f8fafc"
            stroke-width="1.5"
            stroke-dasharray="4 3"
            opacity="0.6"
          />
          <!-- Angle readout near the pointer -->
          {@const labelPt = polarToXY(tack === 'starboard' ? hoverAngle : 360 - hoverAngle, R * 0.85)}
          <rect
            x={labelPt[0] - 24}
            y={labelPt[1] - 10}
            width="48"
            height="18"
            rx="4"
            fill="rgba(0,0,0,0.75)"
            stroke="#475569"
            stroke-width="0.5"
          />
          <text
            x={labelPt[0]}
            y={labelPt[1] + 3}
            text-anchor="middle"
            fill="#f8fafc"
            font-size="10"
            font-weight="700"
          >{hoverAngle}&deg;</text>
        {/if}
      {/if}

      <!-- Wind arrow (from top) -->
      <line x1={CX} y1={12} x2={CX} y2={CY - R - 14} stroke="#94a3b8" stroke-width="2.5" marker-end="url(#pos-wind-arrow)" />
      <text x={CX} y={8} text-anchor="middle" fill="#cbd5e1" font-size="11" font-weight="700" letter-spacing="0.05em">WIND</text>

      <!-- Boat icon (center) — rotates to selected angle -->
      <g transform="translate({CX}, {CY}) rotate({boatRotation()}) scale(1.4)">
        <!-- Hull -->
        <path d="M0,-16 L7,9 L5,13 L-5,13 L-7,9 Z" fill="#f8fafc" stroke="#94a3b8" stroke-width="0.8" />
        <!-- Mast -->
        <line x1="0" y1="-14" x2="0" y2="10" stroke="#e2e8f0" stroke-width="1.2" />
        <!-- Sail -->
        <path d="M0,-14 Q10,-2 0,7" fill="none" stroke="#38bdf8" stroke-width="1.8" stroke-linecap="round" />
      </g>

      <!-- Tack label -->
      {#if hoverAngle !== null || activeZone}
        <text x={CX} y={CY + 32} text-anchor="middle" fill="#64748b" font-size="8" font-weight="600">
          {tack === 'starboard' ? 'Starboard tack' : 'Port tack'}
        </text>
      {/if}

      <!-- Caption -->
      <text x={CX} y="408" text-anchor="middle" fill="#64748b" font-size="10" font-style="italic">
        The six points of sail — mirrored on port and starboard tacks
      </text>
    </svg>

    <!-- Detail panel (right side) -->
    <div class="flex-1 min-w-[200px] space-y-3">
      <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">
        {displayZone ? displayZone.name : 'Hover or click a zone for details'}
      </h4>

      {#if displayZone}
        <div
          class="p-4 rounded-xl border transition-all duration-200"
          style="border-color: {displayZone.color}; background: {displayZone.color}12;"
        >
          <h3 class="text-sm font-bold text-neutral-900 dark:text-white mb-2" style="color: {displayZone.color}">
            {displayZone.name} ({displayZone.minAngle}&deg; &ndash; {displayZone.maxAngle}&deg;)
          </h3>
          <p class="text-xs text-neutral-600 dark:text-neutral-300 leading-relaxed mb-3">
            {displayZone.description}
          </p>
          <div class="flex items-center gap-2 text-[10px] text-neutral-500 dark:text-neutral-400 mb-2">
            <span class="inline-block w-2 h-2 rounded-full" style="background: {displayZone.color};"></span>
            <span class="font-semibold">Sail trim:</span>
            <span>{displayZone.sailTrim}</span>
          </div>
          <!-- Relative speed bar -->
          <div class="mt-3">
            <div class="flex justify-between text-[10px] mb-1">
              <span class="text-neutral-500 dark:text-neutral-400">Relative Speed</span>
              <span class="font-mono font-bold" style="color: {displayZone.color};">
                {displayZone.relativeSpeed > 0 ? `${displayZone.relativeSpeed}%` : 'N/A'}
              </span>
            </div>
            <div class="h-2.5 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
              <div
                class="h-full rounded-full transition-all duration-300"
                style="width: {displayZone.relativeSpeed}%; background: {displayZone.color};"
              ></div>
            </div>
          </div>
        </div>
      {/if}

      <!-- Zone quick-select list -->
      <div class="space-y-1">
        {#each ZONES as zone}
          {@const isActive = displayZone === zone}
          <button
            type="button"
            class="w-full flex items-center gap-2 p-2 rounded-lg border text-left transition-all duration-150
              {isActive
                ? 'border-opacity-100 bg-opacity-10'
                : 'border-transparent hover:border-neutral-200 dark:hover:border-neutral-800'}"
            style={isActive ? `border-color: ${zone.color}; background: ${zone.color}08;` : ''}
            onmouseenter={() => { if (!activeZone) activeZone = null; }}
            onclick={() => handleZoneClick(zone)}
          >
            <span class="w-2.5 h-2.5 rounded-full flex-shrink-0" style="background: {zone.color};"></span>
            <span class="text-xs font-semibold {isActive ? 'text-neutral-900 dark:text-white' : 'text-neutral-600 dark:text-neutral-400'}">
              {zone.name}
            </span>
            <span class="text-[10px] text-neutral-400 dark:text-neutral-600 ml-auto">
              {zone.minAngle}&deg;&ndash;{zone.maxAngle}&deg;
            </span>
          </button>
        {/each}
      </div>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-3 italic">
    Points of sail reference — hover the diagram to read angles, click zones or buttons for details
  </figcaption>
</figure>
