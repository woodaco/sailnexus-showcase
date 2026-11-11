<script lang="ts">
  /**
   * Dead Reckoning Diagram
   *
   * Chart-like SVG showing a coastline, a vessel's DR track with course line,
   * speed/time marks, set and drift arrows, EP vs DR positions, and fix marks
   * from bearings. Each element is labeled for educational clarity.
   */
</script>

<div class="space-y-4">
  <div>
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Dead Reckoning Plot
    </h3>
    <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5">
      A DR track showing course, speed, current effects, and position fixing. Each symbol is labeled.
    </p>
  </div>

  <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 overflow-hidden">
    <svg viewBox="0 0 750 480" class="w-full h-auto" role="img" aria-label="Dead reckoning plot showing DR track, estimated position, and fix marks">
      <defs>
        <linearGradient id="drLandGrad" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0%" stop-color="#a8a29e" stop-opacity="0.3" />
          <stop offset="100%" stop-color="#78716c" stop-opacity="0.15" />
        </linearGradient>
        <linearGradient id="drWaterGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#0c4a6e" stop-opacity="0.08" />
          <stop offset="100%" stop-color="#164e63" stop-opacity="0.04" />
        </linearGradient>
        <marker id="drArrow" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
          <polygon points="0 0, 8 3, 0 6" fill="#0ea5e9" />
        </marker>
        <marker id="drCurrentArrow" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
          <polygon points="0 0, 8 3, 0 6" fill="#f59e0b" />
        </marker>
        <pattern id="drGridPattern" width="40" height="40" patternUnits="userSpaceOnUse">
          <line x1="0" y1="0" x2="0" y2="40" stroke="#334155" stroke-width="0.3" opacity="0.4" />
          <line x1="0" y1="0" x2="40" y2="0" stroke="#334155" stroke-width="0.3" opacity="0.4" />
        </pattern>
      </defs>

      <!-- Water background -->
      <rect x="0" y="0" width="750" height="480" rx="12" fill="url(#drWaterGrad)" />

      <!-- Navigation grid -->
      <rect x="0" y="0" width="750" height="480" fill="url(#drGridPattern)" />

      <!-- Coastline (top-right area) -->
      <path d="M480,0 Q500,40 520,50 Q560,65 590,45 Q620,30 640,50 Q660,70 680,60 Q720,40 750,55 L750,0 Z"
            fill="url(#drLandGrad)" stroke="#78716c" stroke-width="1.5" />

      <!-- Coastline hatching (land shading) -->
      {#each Array.from({ length: 12 }, (_, i) => 500 + i * 22) as x}
        <line x1={x} y1="0" x2={x + 10} y2="30" stroke="#78716c" stroke-width="0.5" opacity="0.3" />
      {/each}

      <!-- Land label -->
      <text x="620" y="25" text-anchor="middle" fill="#a8a29e" font-size="11" font-weight="600" font-style="italic" class="select-none">
        LAND
      </text>

      <!-- Depth contour lines -->
      <path d="M430,80 Q480,95 540,110 Q600,125 660,105 Q710,90 750,100"
            fill="none" stroke="#475569" stroke-width="0.5" stroke-dasharray="8,4" opacity="0.4" />
      <text x="442" y="76" fill="#475569" font-size="8" opacity="0.5" class="select-none">10m</text>

      <path d="M350,130 Q420,150 500,165 Q580,175 660,155 Q710,140 750,150"
            fill="none" stroke="#475569" stroke-width="0.5" stroke-dasharray="8,4" opacity="0.3" />
      <text x="362" y="126" fill="#475569" font-size="8" opacity="0.4" class="select-none">20m</text>

      <!-- ══════ DEPARTURE FIX (triangle) ══════ -->
      <polygon points="100,350 92,364 108,364" fill="none" stroke="#22c55e" stroke-width="2.5" />
      <circle cx="100" cy="356" r="2" fill="#22c55e" />
      <text x="75" y="380" fill="#22c55e" font-size="10" font-weight="600" class="select-none">
        0800 FIX
      </text>

      <!-- ══════ DR COURSE LINE ══════ -->
      <!-- Main DR track: heading roughly 045 True -->
      <line x1="100" y1="350" x2="460" y2="170" stroke="#0ea5e9" stroke-width="2" marker-end="url(#drArrow)" />

      <!-- Course label -->
      <text x="220" y="240" fill="#0ea5e9" font-size="10" font-weight="600" transform="rotate(-27, 220, 240)" class="select-none">
        C 045&deg;T
      </text>
      <text x="220" y="252" fill="#0ea5e9" font-size="9" transform="rotate(-27, 220, 252)" class="select-none">
        S 6.0 kts
      </text>

      <!-- ══════ TIME MARKS (half-circles on DR line) ══════ -->
      <!-- 0900 DR -->
      <g>
        <line x1="215" y1="260" x2="225" y2="260" stroke="#0ea5e9" stroke-width="1.5" />
        <text x="235" y="264" fill="#0ea5e9" font-size="9" font-weight="500" class="select-none">0900 DR</text>
        <!-- DR position: semicircle (half-circle opening up) -->
        <path d="M215,260 A5,5 0 0,1 225,260" fill="none" stroke="#0ea5e9" stroke-width="1.5" />
      </g>

      <!-- 1000 DR -->
      <g>
        <line x1="330" y1="205" x2="340" y2="205" stroke="#0ea5e9" stroke-width="1.5" />
        <text x="350" y="209" fill="#0ea5e9" font-size="9" font-weight="500" class="select-none">1000 DR</text>
        <path d="M330,205 A5,5 0 0,1 340,205" fill="none" stroke="#0ea5e9" stroke-width="1.5" />
      </g>

      <!-- ══════ SET AND DRIFT (current) ══════ -->
      <!-- Current arrow from 1000 DR position to EP -->
      <line x1="335" y1="205" x2="380" y2="225" stroke="#f59e0b" stroke-width="2" stroke-dasharray="6,3" marker-end="url(#drCurrentArrow)" />

      <!-- Current label -->
      <text x="370" y="243" fill="#f59e0b" font-size="9" font-weight="600" class="select-none">
        Set 120&deg;T
      </text>
      <text x="370" y="254" fill="#f59e0b" font-size="9" class="select-none">
        Drift 1.2 kts
      </text>

      <!-- ══════ ESTIMATED POSITION (EP) — square ══════ -->
      <rect x="374" y="219" width="12" height="12" fill="none" stroke="#f59e0b" stroke-width="2" />
      <circle cx="380" cy="225" r="2" fill="#f59e0b" />
      <text x="394" y="228" fill="#f59e0b" font-size="10" font-weight="600" class="select-none">
        1000 EP
      </text>

      <!-- ══════ BEARING LINES (for fix) ══════ -->
      <!-- Lighthouse on coast -->
      <g>
        <circle cx="560" cy="62" r="5" fill="#fbbf24" stroke="#f59e0b" stroke-width="1.5" />
        {#each [0, 60, 120, 180, 240, 300] as a}
          {@const rad = (a * Math.PI) / 180}
          <line x1={560 + 5 * Math.cos(rad)} y1={62 + 5 * Math.sin(rad)}
                x2={560 + 10 * Math.cos(rad)} y2={62 + 10 * Math.sin(rad)}
                stroke="#fbbf24" stroke-width="0.8" />
        {/each}
        <text x="560" y="85" text-anchor="middle" fill="#a8a29e" font-size="8" class="select-none">Lt Ho</text>
      </g>

      <!-- Church spire (landmark) -->
      <g>
        <line x1="640" y1="52" x2="640" y2="65" stroke="#a8a29e" stroke-width="1.5" />
        <circle cx="640" cy="50" r="3" fill="none" stroke="#a8a29e" stroke-width="1" />
        <line x1="636" y1="65" x2="644" y2="65" stroke="#a8a29e" stroke-width="1" />
        <text x="640" y="80" text-anchor="middle" fill="#a8a29e" font-size="8" class="select-none">Ch Sp</text>
      </g>

      <!-- Bearing line from lighthouse to fix -->
      <line x1="560" y1="62" x2="430" y2="175" stroke="#22c55e" stroke-width="1" stroke-dasharray="4,3" opacity="0.7" />
      <!-- Bearing line from church to fix -->
      <line x1="640" y1="52" x2="430" y2="175" stroke="#22c55e" stroke-width="1" stroke-dasharray="4,3" opacity="0.7" />

      <!-- Bearing labels near the lines -->
      <text x="500" y="110" fill="#22c55e" font-size="8" font-weight="500" transform="rotate(-45, 500, 110)" opacity="0.8" class="select-none">
        Brg 225&deg;T
      </text>
      <text x="545" y="105" fill="#22c55e" font-size="8" font-weight="500" transform="rotate(-50, 545, 105)" opacity="0.8" class="select-none">
        Brg 205&deg;T
      </text>

      <!-- ══════ 1000 FIX (triangle from bearings) ══════ -->
      <polygon points="430,175 422,189 438,189" fill="none" stroke="#22c55e" stroke-width="2.5" />
      <circle cx="430" cy="181" r="2" fill="#22c55e" />
      <text x="445" y="184" fill="#22c55e" font-size="10" font-weight="600" class="select-none">
        1000 FIX
      </text>

      <!-- ══════ NEW DR FROM FIX ══════ -->
      <line x1="430" y1="175" x2="520" y2="130" stroke="#0ea5e9" stroke-width="1.5" stroke-dasharray="5,3" />
      <text x="488" y="143" fill="#0ea5e9" font-size="9" font-weight="500" transform="rotate(-27, 488, 143)" class="select-none">
        New DR from fix
      </text>

      <!-- ══════ LEGEND BOX ══════ -->
      <g transform="translate(20, 400)">
        <rect x="0" y="0" width="710" height="65" rx="8" fill="#0f172a" fill-opacity="0.5" stroke="#334155" stroke-width="1" />

        <!-- Course line -->
        <line x1="16" y1="14" x2="46" y2="14" stroke="#0ea5e9" stroke-width="2" />
        <text x="52" y="18" fill="#e2e8f0" font-size="9" class="select-none">DR Course line (C=course, S=speed)</text>

        <!-- DR position -->
        <path d="M16,36 A5,5 0 0,1 26,36" fill="none" stroke="#0ea5e9" stroke-width="1.5" />
        <text x="32" y="40" fill="#e2e8f0" font-size="9" class="select-none">DR Position (half-circle)</text>

        <!-- Set/drift -->
        <line x1="260" y1="14" x2="290" y2="14" stroke="#f59e0b" stroke-width="2" stroke-dasharray="4,2" />
        <text x="296" y="18" fill="#e2e8f0" font-size="9" class="select-none">Set &amp; Drift (current)</text>

        <!-- EP -->
        <rect x="260" y="30" width="10" height="10" fill="none" stroke="#f59e0b" stroke-width="1.5" />
        <text x="276" y="40" fill="#e2e8f0" font-size="9" class="select-none">Estimated Position (EP)</text>

        <!-- Fix -->
        <polygon points="490,14 485,22 495,22" fill="none" stroke="#22c55e" stroke-width="2" />
        <text x="502" y="18" fill="#e2e8f0" font-size="9" class="select-none">Fix (from cross-bearings)</text>

        <!-- Bearing line -->
        <line x1="488" y1="36" x2="508" y2="36" stroke="#22c55e" stroke-width="1" stroke-dasharray="4,2" />
        <text x="514" y="40" fill="#e2e8f0" font-size="9" class="select-none">Bearing line</text>
      </g>

      <!-- Compass rose indicator (small) -->
      <g transform="translate(60, 60)">
        <circle cx="0" cy="0" r="25" fill="#0f172a" fill-opacity="0.4" stroke="#334155" stroke-width="0.5" />
        <line x1="0" y1="-22" x2="0" y2="22" stroke="#64748b" stroke-width="0.5" />
        <line x1="-22" y1="0" x2="22" y2="0" stroke="#64748b" stroke-width="0.5" />
        <!-- North arrow -->
        <polygon points="0,-20 -3,-12 3,-12" fill="#f59e0b" />
        <text x="0" y="-24" text-anchor="middle" fill="#f59e0b" font-size="8" font-weight="700" class="select-none">N</text>
        <text x="0" y="32" text-anchor="middle" fill="#64748b" font-size="7" class="select-none">S</text>
        <text x="28" y="3" text-anchor="start" fill="#64748b" font-size="7" class="select-none">E</text>
        <text x="-28" y="3" text-anchor="end" fill="#64748b" font-size="7" class="select-none">W</text>
      </g>

      <!-- Spot depth soundings scattered on water -->
      <text x="200" y="150" fill="#0ea5e9" font-size="9" font-style="italic" opacity="0.5" class="select-none">18.4</text>
      <text x="320" y="120" fill="#0ea5e9" font-size="9" font-style="italic" opacity="0.5" class="select-none">22.1</text>
      <text x="150" y="300" fill="#0ea5e9" font-size="9" font-style="italic" opacity="0.5" class="select-none">15.7</text>
      <text x="450" y="290" fill="#0ea5e9" font-size="9" font-style="italic" opacity="0.5" class="select-none">12.3</text>
      <text x="550" y="200" fill="#0ea5e9" font-size="9" font-style="italic" opacity="0.5" class="select-none">8.6</text>
      <text x="600" y="150" fill="#0ea5e9" font-size="9" font-style="italic" opacity="0.5" class="select-none">5.2</text>
    </svg>
  </div>

  <!-- Explanatory notes -->
  <div class="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs text-neutral-600 dark:text-neutral-400">
    <div class="rounded-lg border border-neutral-200 dark:border-neutral-800 p-3">
      <span class="font-semibold text-ocean-600 dark:text-ocean-400">Dead Reckoning (DR)</span>
      — Position estimated from last known fix, course steered, and speed through the water. Ignores current.
    </div>
    <div class="rounded-lg border border-neutral-200 dark:border-neutral-800 p-3">
      <span class="font-semibold text-sunset-600 dark:text-sunset-400">Estimated Position (EP)</span>
      — DR position corrected for the estimated set and drift of the current.
    </div>
    <div class="rounded-lg border border-neutral-200 dark:border-neutral-800 p-3">
      <span class="font-semibold text-emerald-600 dark:text-emerald-400">Fix</span>
      — Position determined by crossing two or more lines of position (bearings, ranges, etc.).
    </div>
    <div class="rounded-lg border border-neutral-200 dark:border-neutral-800 p-3">
      <span class="font-semibold text-neutral-700 dark:text-neutral-300">Best Practice</span>
      — Always restart your DR from the latest fix. The old DR line is abandoned.
    </div>
  </div>
</div>
