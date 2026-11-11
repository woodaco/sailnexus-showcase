<script lang="ts">
  /**
   * IALA Buoyage Diagram
   *
   * Interactive SVG showing a channel viewed from above with lateral marks,
   * cardinal marks, safe water mark, isolated danger mark, and a toggle to
   * switch between IALA Region A and Region B. Animated color swap on toggle.
   * Direction-of-travel arrow with compass rose.
   */

  let regionA = $state(true);
  let hoveredMark = $state<string | null>(null);

  // Colors swap between regions
  const portColor = $derived(regionA ? '#ef4444' : '#22c55e');
  const stbdColor = $derived(regionA ? '#22c55e' : '#ef4444');
  const portLabel = $derived(regionA ? 'Red (Port)' : 'Green (Port)');
  const stbdLabel = $derived(regionA ? 'Green (Starboard)' : 'Red (Starboard)');

  interface MarkInfo {
    key: string;
    name: string;
    meaning: string;
    action: string;
  }

  const MARK_INFO = $derived([
    { key: 'port', name: 'Port Lateral Mark', meaning: `Marks the port (left) side of the channel when entering from seaward. Color: ${regionA ? 'RED (Region A)' : 'GREEN (Region B)'}. Topmark: can (cylinder)`, action: 'Keep this mark to your LEFT (port side) when entering harbour' },
    { key: 'starboard', name: 'Starboard Lateral Mark', meaning: `Marks the starboard (right) side of the channel when entering from seaward. Color: ${regionA ? 'GREEN (Region A)' : 'RED (Region B)'}. Topmark: cone (triangle)`, action: 'Keep this mark to your RIGHT (starboard side) when entering harbour' },
    { key: 'north', name: 'North Cardinal Mark', meaning: 'Hazard lies SOUTH of this mark', action: 'Pass to the NORTH of this mark to avoid the hazard' },
    { key: 'south', name: 'South Cardinal Mark', meaning: 'Hazard lies NORTH of this mark', action: 'Pass to the SOUTH of this mark to avoid the hazard' },
    { key: 'east', name: 'East Cardinal Mark', meaning: 'Hazard lies WEST of this mark', action: 'Pass to the EAST of this mark to avoid the hazard' },
    { key: 'west', name: 'West Cardinal Mark', meaning: 'Hazard lies EAST of this mark', action: 'Pass to the WEST of this mark to avoid the hazard' },
    { key: 'isolated', name: 'Isolated Danger Mark', meaning: 'Sits directly ON an isolated danger (rock, wreck) with navigable water all around it', action: 'Pass on either side, but do not approach too closely' },
    { key: 'safewater', name: 'Safe Water Mark', meaning: 'Navigable water all around — marks fairway, mid-channel, or landfall', action: 'Safe to pass on either side; often marks the start of a channel' },
  ] as MarkInfo[]);

  const activeMarkInfo = $derived(hoveredMark ? MARK_INFO.find(m => m.key === hoveredMark) ?? null : null);
</script>

<div class="space-y-4">
  <!-- Header + toggle -->
  <div class="flex items-center justify-between flex-wrap gap-3">
    <div>
      <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
        IALA Buoyage System
      </h3>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5">
        Lateral and cardinal marks as seen entering a channel from seaward.
      </p>
    </div>
    <button
      type="button"
      onclick={() => (regionA = !regionA)}
      class="inline-flex items-center gap-2 px-4 py-2 rounded-xl text-sm font-medium transition-all duration-300
        {regionA
          ? 'bg-ocean-100 dark:bg-ocean-950/40 text-ocean-700 dark:text-ocean-300 border border-ocean-300 dark:border-ocean-800'
          : 'bg-coral-100 dark:bg-coral-950/40 text-coral-700 dark:text-coral-300 border border-coral-300 dark:border-coral-800'}"
    >
      <span class="w-2.5 h-2.5 rounded-full {regionA ? 'bg-ocean-500' : 'bg-coral-500'}"></span>
      Region {regionA ? 'A' : 'B'}
      <span class="text-xs opacity-70">({regionA ? 'Europe, Africa, Asia' : 'Americas, Japan, Korea'})</span>
    </button>
  </div>

  <p class="text-xs text-neutral-500 dark:text-neutral-400 flex items-center gap-1.5">
    <span class="text-base leading-none">&#x2139;&#xFE0F;</span> Interactive figure &mdash; toggle regions to see lateral mark colors swap. Hover or tap marks for details.
  </p>

  <!-- SVG Diagram -->
  <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-[#0c1425] p-4 overflow-hidden">
    <svg viewBox="0 0 720 580" class="w-full h-auto" role="img" aria-label="IALA Buoyage diagram showing channel marks for Region {regionA ? 'A' : 'B'}">
      <defs>
        <linearGradient id="buoyWaterGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#0c4a6e" stop-opacity="0.25" />
          <stop offset="100%" stop-color="#164e63" stop-opacity="0.12" />
        </linearGradient>
        <marker id="arrowReturn" markerWidth="10" markerHeight="7" refX="9" refY="3.5" orient="auto">
          <polygon points="0 0, 10 3.5, 0 7" fill="#94a3b8" />
        </marker>
        <marker id="arrowReturnLarge" markerWidth="14" markerHeight="10" refX="13" refY="5" orient="auto">
          <polygon points="0 0, 14 5, 0 10" fill="#60a5fa" />
        </marker>
        <!-- Red/white vertical stripe pattern for safe water mark -->
        <pattern id="safeWaterStripes" width="6" height="20" patternUnits="userSpaceOnUse" patternTransform="rotate(0)">
          <rect x="0" y="0" width="3" height="20" fill="#ef4444" />
          <rect x="3" y="0" width="3" height="20" fill="#ffffff" />
        </pattern>
        <!-- Red/black horizontal band pattern for isolated danger mark -->
        <pattern id="isolatedDangerBands" width="20" height="8" patternUnits="userSpaceOnUse">
          <rect x="0" y="0" width="20" height="4" fill="#000000" />
          <rect x="0" y="4" width="20" height="4" fill="#ef4444" />
        </pattern>
        <!-- Glow filter for hovered marks -->
        <filter id="buoy-glow" x="-100%" y="-100%" width="300%" height="300%">
          <feGaussianBlur stdDeviation="4" result="blur" />
          <feMerge><feMergeNode in="blur" /><feMergeNode in="SourceGraphic" /></feMerge>
        </filter>
      </defs>

      <!-- Water background -->
      <rect x="0" y="0" width="720" height="580" rx="12" fill="#0c1425" />
      <rect x="0" y="0" width="720" height="580" rx="12" fill="url(#buoyWaterGrad)" />

      <!-- Channel banks (land) -->
      <path d="M30,80 Q180,92 360,98 Q540,104 690,80 L690,20 L30,20 Z"
            fill="#78716c" fill-opacity="0.20" stroke="#a8a29e" stroke-width="1" stroke-opacity="0.3" />
      <text x="360" y="52" text-anchor="middle" fill="#a8a29e" font-size="11" font-weight="600" font-style="italic" class="select-none">
        LAND (HARBOR)
      </text>

      <path d="M30,460 Q180,448 360,442 Q540,436 690,460 L690,540 L30,540 Z"
            fill="#78716c" fill-opacity="0.20" stroke="#a8a29e" stroke-width="1" stroke-opacity="0.3" />
      <text x="360" y="510" text-anchor="middle" fill="#a8a29e" font-size="11" font-weight="600" font-style="italic" class="select-none">
        LAND
      </text>

      <!-- Channel boundaries (dashed) -->
      <path d="M30,105 Q180,117 360,123 Q540,129 690,105"
            fill="none" stroke="#475569" stroke-width="1" stroke-dasharray="6,4" stroke-opacity="0.4" />
      <path d="M30,435 Q180,423 360,417 Q540,411 690,435"
            fill="none" stroke="#475569" stroke-width="1" stroke-dasharray="6,4" stroke-opacity="0.4" />

      <!-- Direction arrow: "Returning from sea" -->
      <line x1="660" y1="270" x2="90" y2="270" stroke="#60a5fa" stroke-width="2.5" stroke-dasharray="10,5" marker-end="url(#arrowReturnLarge)" />
      <text x="375" y="255" text-anchor="middle" fill="#60a5fa" font-size="13" font-weight="700" letter-spacing="1.5" class="select-none">
        ENTERING HARBOUR
      </text>
      <text x="375" y="290" text-anchor="middle" fill="#94a3b8" font-size="10" class="select-none">
        (Direction of buoyage)
      </text>

      <!-- Compass rose (small, at top-right) -->
      <g transform="translate(660, 50)" role="presentation">
        <circle cx="0" cy="0" r="18" fill="none" stroke="#475569" stroke-width="0.5" />
        <line x1="0" y1="-18" x2="0" y2="-12" stroke="#e2e8f0" stroke-width="1.5" />
        <line x1="0" y1="12" x2="0" y2="18" stroke="#475569" stroke-width="1" />
        <line x1="-18" y1="0" x2="-12" y2="0" stroke="#475569" stroke-width="1" />
        <line x1="12" y1="0" x2="18" y2="0" stroke="#475569" stroke-width="1" />
        <text x="0" y="-22" text-anchor="middle" fill="#e2e8f0" font-size="8" font-weight="700">N</text>
        <text x="0" y="28" text-anchor="middle" fill="#475569" font-size="7">S</text>
        <text x="-24" y="3" text-anchor="middle" fill="#475569" font-size="7">W</text>
        <text x="24" y="3" text-anchor="middle" fill="#475569" font-size="7">E</text>
      </g>

      <!-- SAFE WATER MARK (at channel entrance, seaward side) -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="Safe Water Mark - navigable water all around" onpointerenter={() => hoveredMark = 'safewater'} onpointerleave={() => hoveredMark = null}>
        <circle cx="660" cy="270" r="14" fill="url(#safeWaterStripes)" stroke="#e2e8f0" stroke-width="1.5"
          filter={hoveredMark === 'safewater' ? 'url(#buoy-glow)' : ''} />
        <!-- Red sphere topmark -->
        <circle cx="660" cy="250" r="5" fill="#ef4444" />
        <text x="660" y="300" text-anchor="middle" fill="#e2e8f0" font-size="9" font-weight="500" class="select-none">
          Safe Water
        </text>
        <text x="660" y="311" text-anchor="middle" fill="#94a3b8" font-size="8" class="select-none">
          (Red/White)
        </text>
      </g>

      <!-- LATERAL MARKS: PORT HAND (top side of channel) -->

      <!-- Port mark 1 (outer) -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="Port Lateral Mark 1 - keep to your left when entering harbour" onpointerenter={() => hoveredMark = 'port'} onpointerleave={() => hoveredMark = null}>
        <circle cx="540" cy="145" r="12" fill={portColor} stroke={portColor} stroke-width="1.5"
              class="transition-colors duration-500"
              filter={hoveredMark === 'port' ? 'url(#buoy-glow)' : ''}>
          <title>Port lateral mark</title>
        </circle>
        <!-- Can topmark (cylinder / flat rectangle) -->
        <rect x="533" y="125" width="14" height="7" rx="1" fill={portColor} class="transition-colors duration-500" />
      </g>

      <!-- Port mark 2 (mid) -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="Port Lateral Mark 2 - keep to your left when entering harbour" onpointerenter={() => hoveredMark = 'port'} onpointerleave={() => hoveredMark = null}>
        <circle cx="360" cy="140" r="12" fill={portColor} stroke={portColor} stroke-width="1.5"
              class="transition-colors duration-500"
              filter={hoveredMark === 'port' ? 'url(#buoy-glow)' : ''} />
        <rect x="353" y="120" width="14" height="7" rx="1" fill={portColor} class="transition-colors duration-500" />
      </g>

      <!-- Port mark 3 (inner) -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="Port Lateral Mark 3 - keep to your left when entering harbour" onpointerenter={() => hoveredMark = 'port'} onpointerleave={() => hoveredMark = null}>
        <circle cx="180" cy="145" r="12" fill={portColor} stroke={portColor} stroke-width="1.5"
              class="transition-colors duration-500"
              filter={hoveredMark === 'port' ? 'url(#buoy-glow)' : ''} />
        <rect x="173" y="125" width="14" height="7" rx="1" fill={portColor} class="transition-colors duration-500" />
      </g>

      <!-- Label for port side -->
      <text x="360" y="180" text-anchor="middle" fill={portColor} font-size="11" font-weight="600"
            class="transition-colors duration-500 select-none">
        {portLabel} &mdash; Can Topmark &#9632;
      </text>

      <!-- LATERAL MARKS: STARBOARD HAND (bottom side of channel) -->

      <!-- Starboard mark 1 (outer) -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="Starboard Lateral Mark 1 - keep to your right when entering harbour" onpointerenter={() => hoveredMark = 'starboard'} onpointerleave={() => hoveredMark = null}>
        <circle cx="540" cy="395" r="12" fill={stbdColor} stroke={stbdColor} stroke-width="1.5"
              class="transition-colors duration-500"
              filter={hoveredMark === 'starboard' ? 'url(#buoy-glow)' : ''} />
        <!-- Cone topmark (triangle pointing up) -->
        <polygon points="540,373 532,387 548,387" fill={stbdColor} class="transition-colors duration-500" />
      </g>

      <!-- Starboard mark 2 (mid) -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="Starboard Lateral Mark 2 - keep to your right when entering harbour" onpointerenter={() => hoveredMark = 'starboard'} onpointerleave={() => hoveredMark = null}>
        <circle cx="360" cy="400" r="12" fill={stbdColor} stroke={stbdColor} stroke-width="1.5"
              class="transition-colors duration-500"
              filter={hoveredMark === 'starboard' ? 'url(#buoy-glow)' : ''} />
        <polygon points="360,378 352,392 368,392" fill={stbdColor} class="transition-colors duration-500" />
      </g>

      <!-- Starboard mark 3 (inner) -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="Starboard Lateral Mark 3 - keep to your right when entering harbour" onpointerenter={() => hoveredMark = 'starboard'} onpointerleave={() => hoveredMark = null}>
        <circle cx="180" cy="395" r="12" fill={stbdColor} stroke={stbdColor} stroke-width="1.5"
              class="transition-colors duration-500"
              filter={hoveredMark === 'starboard' ? 'url(#buoy-glow)' : ''} />
        <polygon points="180,373 172,387 188,387" fill={stbdColor} class="transition-colors duration-500" />
      </g>

      <!-- Label for starboard side -->
      <text x="360" y="432" text-anchor="middle" fill={stbdColor} font-size="11" font-weight="600"
            class="transition-colors duration-500 select-none">
        {stbdLabel} &mdash; Cone Topmark &#9650;
      </text>

      <!-- ISOLATED DANGER MARK (on a rock in the channel) -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="Isolated Danger Mark - sits directly on a hazard with navigable water around it" onpointerenter={() => hoveredMark = 'isolated'} onpointerleave={() => hoveredMark = null}>
        <!-- The rock/shoal -->
        <ellipse cx="280" cy="310" rx="18" ry="12" fill="#78716c" fill-opacity="0.3" stroke="#a8a29e" stroke-width="1" stroke-dasharray="3,2" />
        <text x="280" y="314" text-anchor="middle" fill="#a8a29e" font-size="8" font-weight="600" class="select-none">Rk</text>

        <!-- Isolated danger buoy on the rock -->
        <circle cx="280" cy="290" r="10" fill="url(#isolatedDangerBands)" stroke="#e2e8f0" stroke-width="1"
          filter={hoveredMark === 'isolated' ? 'url(#buoy-glow)' : ''} />
        <!-- Topmark: two black spheres (vertically stacked) -->
        <circle cx="280" cy="275" r="3.5" fill="#000" stroke="#e2e8f0" stroke-width="0.5" />
        <circle cx="280" cy="266" r="3.5" fill="#000" stroke="#e2e8f0" stroke-width="0.5" />
        <text x="280" y="332" text-anchor="middle" fill="#e2e8f0" font-size="9" font-weight="500" class="select-none">
          Isolated Danger
        </text>
        <text x="280" y="343" text-anchor="middle" fill="#94a3b8" font-size="8" class="select-none">
          (Black/Red bands)
        </text>
      </g>

      <!-- CARDINAL MARKS -->
      <!-- Placed around a separate hazard area -->

      <!-- Hazard area for cardinal marks -->
      <circle cx="100" cy="290" r="12" fill="#78716c" fill-opacity="0.3" stroke="#a8a29e" stroke-width="1" stroke-dasharray="3,2" />
      <text x="100" y="293" text-anchor="middle" fill="#a8a29e" font-size="8" font-weight="600" class="select-none">Rk</text>

      <!-- North Cardinal: pass to the north -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="North Cardinal Mark - hazard lies south, pass to the north" onpointerenter={() => hoveredMark = 'north'} onpointerleave={() => hoveredMark = null}>
        <rect x="93" y="240" width="14" height="20" rx="1" fill="#fbbf24" stroke="#000" stroke-width="1.5"
          filter={hoveredMark === 'north' ? 'url(#buoy-glow)' : ''} />
        <rect x="93" y="240" width="14" height="7" fill="#000" />
        <!-- Topmark: two triangles pointing UP -->
        <polygon points="100,228 94,236 106,236" fill="#000" />
        <polygon points="100,220 94,228 106,228" fill="#000" />
        <text x="100" y="216" text-anchor="middle" fill="#fbbf24" font-size="9" font-weight="700" class="select-none">N</text>
      </g>

      <!-- South Cardinal: pass to the south -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="South Cardinal Mark - hazard lies north, pass to the south" onpointerenter={() => hoveredMark = 'south'} onpointerleave={() => hoveredMark = null}>
        <!-- South cardinal body: YBY (Yellow-Black-Yellow) -->
        <rect x="93" y="316" width="14" height="20" rx="1" fill="#fbbf24" stroke="#000" stroke-width="1.5"
          filter={hoveredMark === 'south' ? 'url(#buoy-glow)' : ''} />
        <rect x="93" y="323" width="14" height="6" fill="#000" />
        <!-- Topmark: two triangles pointing DOWN -->
        <polygon points="100,348 94,340 106,340" fill="#000" />
        <polygon points="100,356 94,348 106,348" fill="#000" />
        <text x="100" y="368" text-anchor="middle" fill="#fbbf24" font-size="9" font-weight="700" class="select-none">S</text>
      </g>

      <!-- East Cardinal: pass to the east -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="East Cardinal Mark - hazard lies west, pass to the east" onpointerenter={() => hoveredMark = 'east'} onpointerleave={() => hoveredMark = null}>
        <!-- East cardinal body: BYB (Black-Yellow-Black) -->
        <rect x="128" y="280" width="14" height="20" rx="1" fill="#000" stroke="#fbbf24" stroke-width="1.5"
          filter={hoveredMark === 'east' ? 'url(#buoy-glow)' : ''} />
        <rect x="128" y="287" width="14" height="6" fill="#fbbf24" />
        <!-- Topmark: point-to-point (triangles, bases apart) -->
        <polygon points="135,268 129,276 141,276" fill="#000" />
        <polygon points="135,284 129,276 141,276" fill="#000" />
        <text x="155" y="293" text-anchor="start" fill="#fbbf24" font-size="9" font-weight="700" class="select-none">E</text>
      </g>

      <!-- West Cardinal: pass to the west -->
      <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
      <g class="cursor-pointer" role="button" tabindex="-1" aria-label="West Cardinal Mark - hazard lies east, pass to the west" onpointerenter={() => hoveredMark = 'west'} onpointerleave={() => hoveredMark = null}>
        <rect x="58" y="280" width="14" height="20" rx="1" fill="#fbbf24" stroke="#000" stroke-width="1.5"
          filter={hoveredMark === 'west' ? 'url(#buoy-glow)' : ''} />
        <rect x="58" y="287" width="14" height="7" fill="#000" />
        <!-- Topmark: base-to-base (triangles, points apart) -->
        <polygon points="65,276 59,268 71,268" fill="#000" />
        <polygon points="65,276 59,284 71,284" fill="#000" />
        <text x="53" y="293" text-anchor="end" fill="#fbbf24" font-size="9" font-weight="700" class="select-none">W</text>
      </g>

      <!-- Cardinal marks group label -->
      <text x="100" y="380" text-anchor="middle" fill="#fbbf24" font-size="9" font-weight="500" class="select-none">
        Cardinal Marks
      </text>

      <!-- LEGEND -->
      <g transform="translate(15, 490)">
        <rect x="0" y="0" width="690" height="72" rx="8" fill="#0f172a" fill-opacity="0.6" stroke="#334155" stroke-width="1" />

        <!-- Lateral marks legend -->
        <circle cx="22" cy="16" r="6" fill={portColor} class="transition-colors duration-500" />
        <text x="34" y="20" fill="#e2e8f0" font-size="10" class="select-none">Port Lateral</text>

        <circle cx="22" cy="38" r="6" fill={stbdColor} class="transition-colors duration-500" />
        <text x="34" y="42" fill="#e2e8f0" font-size="10" class="select-none">Starboard Lateral</text>

        <!-- Cardinal marks legend -->
        <rect x="155" y="10" width="10" height="14" rx="1" fill="#fbbf24" stroke="#000" stroke-width="1" />
        <text x="171" y="22" fill="#e2e8f0" font-size="10" class="select-none">Cardinal (Yellow/Black)</text>

        <!-- Safe water legend -->
        <circle cx="162" cy="40" r="6" fill="url(#safeWaterStripes)" stroke="#e2e8f0" stroke-width="0.5" />
        <text x="174" y="44" fill="#e2e8f0" font-size="10" class="select-none">Safe Water (Red/White)</text>

        <!-- Isolated danger legend -->
        <circle cx="370" cy="16" r="6" fill="url(#isolatedDangerBands)" stroke="#e2e8f0" stroke-width="0.5" />
        <text x="382" y="20" fill="#e2e8f0" font-size="10" class="select-none">Isolated Danger (Black/Red)</text>

        <!-- Hazard legend -->
        <circle cx="370" cy="40" r="6" fill="#78716c" fill-opacity="0.5" stroke="#a8a29e" stroke-width="1" />
        <text x="382" y="44" fill="#e2e8f0" font-size="10" class="select-none">Hazard / Obstruction</text>

        <!-- Region info -->
        <text x="565" y="22" fill="#94a3b8" font-size="10" class="select-none">
          Region {regionA ? 'A' : 'B'}:
        </text>
        <text x="565" y="38" fill="#94a3b8" font-size="9" class="select-none">
          Port = {regionA ? 'RED' : 'GREEN'},
        </text>
        <text x="565" y="52" fill="#94a3b8" font-size="9" class="select-none">
          Stbd = {regionA ? 'GREEN' : 'RED'}
        </text>
      </g>
    </svg>
  </div>

  <!-- Hovered mark info panel -->
  {#if activeMarkInfo}
    <div class="rounded-xl border border-ocean-300 dark:border-ocean-800 bg-ocean-50 dark:bg-ocean-950/30 p-4 space-y-1.5 transition-all duration-200">
      <h4 class="text-sm font-bold text-neutral-900 dark:text-white">{activeMarkInfo.name}</h4>
      <p class="text-sm text-neutral-700 dark:text-neutral-300">{activeMarkInfo.meaning}</p>
      <p class="text-xs text-ocean-700 dark:text-ocean-400 font-medium">{activeMarkInfo.action}</p>
    </div>
  {:else}
    <p class="text-xs text-neutral-500 dark:text-neutral-400 italic text-center">
      Hover over any mark on the diagram to see what it means and how to navigate around it.
    </p>
  {/if}

  <!-- Explanatory text -->
  <div class="text-xs text-neutral-500 dark:text-neutral-400 italic">
    Toggle the region button to see how lateral mark colors swap between IALA Region A and Region B.
    Cardinal marks (yellow/black) remain the same worldwide &mdash; they indicate which side to pass a hazard.
    The safe water mark at the entrance signals navigable water all around, while the isolated danger mark sits
    directly on a hazard with safe water surrounding it.
  </div>
</div>
