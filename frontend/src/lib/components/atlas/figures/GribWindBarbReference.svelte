<script lang="ts">
  /**
   * GRIB Wind Barb Reference Card
   *
   * Interactive SVG reference showing how to read wind barbs (staff
   * direction + barb/pennant speed encoding), a mini GRIB-like colored
   * grid, pressure contour isobars, and frontal symbols.
   */

  interface WindBarbExample {
    label: string;
    speed: number;
    description: string;
    halfBarbs: number;
    fullBarbs: number;
    pennants: number;
  }

  const BARB_EXAMPLES: WindBarbExample[] = [
    { label: 'Calm',   speed: 0,  description: 'No barbs, circle only',       halfBarbs: 0, fullBarbs: 0, pennants: 0 },
    { label: '5 kt',   speed: 5,  description: 'One half barb',               halfBarbs: 1, fullBarbs: 0, pennants: 0 },
    { label: '10 kt',  speed: 10, description: 'One full barb',               halfBarbs: 0, fullBarbs: 1, pennants: 0 },
    { label: '15 kt',  speed: 15, description: 'One full + one half barb',    halfBarbs: 1, fullBarbs: 1, pennants: 0 },
    { label: '25 kt',  speed: 25, description: 'Two full + one half barb',    halfBarbs: 1, fullBarbs: 2, pennants: 0 },
    { label: '50 kt',  speed: 50, description: 'One pennant (filled triangle)', halfBarbs: 0, fullBarbs: 0, pennants: 1 },
    { label: '65 kt',  speed: 65, description: 'Pennant + full + half barb',  halfBarbs: 1, fullBarbs: 1, pennants: 1 },
  ];

  let selectedBarb = $state<number | null>(null);

  // Wind speed color scale (green to red)
  function speedColor(kt: number): string {
    if (kt <= 5)  return '#22c55e';
    if (kt <= 10) return '#86efac';
    if (kt <= 15) return '#a3e635';
    if (kt <= 20) return '#facc15';
    if (kt <= 25) return '#fb923c';
    if (kt <= 30) return '#f97316';
    if (kt <= 40) return '#ef4444';
    return '#dc2626';
  }

  // Mini GRIB grid data (5x5)
  const GRIB_GRID = [
    [8, 12, 15, 18, 22],
    [10, 14, 20, 25, 28],
    [6,  10, 18, 30, 35],
    [4,  8,  15, 25, 30],
    [3,  5,  10, 18, 22],
  ];

  /**
   * Build an SVG path for a wind barb at a given position.
   * Staff points downward (wind blowing FROM the top toward the bottom).
   * Barbs extend to the right at the top of the staff.
   */
  function barbPath(x: number, y: number, entry: WindBarbExample): string {
    if (entry.speed === 0) return '';
    const staffLen = 40;
    const barbLen = 14;
    const halfBarbLen = 7;
    const barbSpacing = 7;
    let paths: string[] = [];
    // Staff line (vertical, wind from top)
    paths.push(`M${x},${y} L${x},${y + staffLen}`);
    let pos = 0;
    // Draw pennants first
    for (let p = 0; p < entry.pennants; p++) {
      const py = y + pos;
      paths.push(`M${x},${py} L${x + barbLen},${py + barbSpacing / 2} L${x},${py + barbSpacing} Z`);
      pos += barbSpacing;
    }
    // Full barbs
    for (let f = 0; f < entry.fullBarbs; f++) {
      const fy = y + pos;
      paths.push(`M${x},${fy} L${x + barbLen},${fy - 4}`);
      pos += barbSpacing;
    }
    // Half barbs
    for (let h = 0; h < entry.halfBarbs; h++) {
      const hy = y + pos;
      paths.push(`M${x},${hy} L${x + halfBarbLen},${hy - 3}`);
      pos += barbSpacing;
    }
    return paths.join(' ');
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure \u2014 hover or click a wind barb example to see its breakdown
  </div>

  <svg viewBox="0 0 680 520" class="w-full max-w-[720px] mx-auto" role="img" aria-label="GRIB wind barb reference card showing barb notation, a colored wind grid, isobars, and frontal symbols">
    <defs>
      <linearGradient id="gb-bg" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0f172a" />
        <stop offset="100%" stop-color="#0c1222" />
      </linearGradient>
      <marker id="gb-arrow" markerWidth="7" markerHeight="5" refX="6" refY="2.5" orient="auto">
        <polygon points="0 0, 7 2.5, 0 5" fill="#94a3b8" />
      </marker>
    </defs>

    <rect x="0" y="0" width="680" height="520" rx="8" fill="url(#gb-bg)" />

    <!-- ═══ Section 1: Wind Barb Examples ═══ -->
    <text x="20" y="28" fill="#e2e8f0" font-size="12" font-weight="700">How to Read Wind Barbs</text>
    <text x="20" y="44" fill="#64748b" font-size="8">Staff points in direction wind is blowing FROM. Barbs indicate speed.</text>

    <!-- Direction explanation -->
    <g transform="translate(20, 56)">
      <line x1="0" y1="25" x2="60" y2="25" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#gb-arrow)" />
      <text x="70" y="28" fill="#94a3b8" font-size="8">Wind FROM this direction</text>
      <rect x="130" y="15" width="12" height="5" fill="#94a3b8" rx="1" />
      <text x="148" y="23" fill="#94a3b8" font-size="8">= full barb (10 kt)</text>
      <rect x="260" y="15" width="7" height="5" fill="#94a3b8" rx="1" />
      <text x="273" y="23" fill="#94a3b8" font-size="8">= half barb (5 kt)</text>
      <polygon points="380,12 392,17 380,22" fill="#94a3b8" />
      <text x="398" y="23" fill="#94a3b8" font-size="8">= pennant (50 kt)</text>
    </g>

    <!-- Barb examples row -->
    {#each BARB_EXAMPLES as entry, i}
      {@const bx = 30 + i * 92}
      {@const by = 100}
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <g
        class="cursor-pointer"
        role="button"
        tabindex="0"
        aria-label={`Wind barb example ${entry.label}`}
        onmouseenter={() => (selectedBarb = i)}
        onmouseleave={() => (selectedBarb = null)}
        onclick={() => (selectedBarb = selectedBarb === i ? null : i)}
        onkeydown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault();
            selectedBarb = selectedBarb === i ? null : i;
          }
        }}
      >
        <!-- Highlight background -->
        <rect
          x={bx - 20} y={by - 8} width="82" height="70" rx="6"
          fill={selectedBarb === i ? '#1e293b' : 'transparent'}
          stroke={selectedBarb === i ? '#334155' : 'transparent'}
          stroke-width="1"
          class="transition-all duration-150"
        />

        <!-- Barb drawing -->
        {#if entry.speed === 0}
          <!-- Calm: concentric circles -->
          <circle cx={bx + 20} cy={by + 28} r="6" fill="none" stroke="#e2e8f0" stroke-width="1.5" />
          <circle cx={bx + 20} cy={by + 28} r="3" fill="none" stroke="#e2e8f0" stroke-width="1" />
        {:else}
          <!-- Staff + barbs -->
          <path
            d={barbPath(bx + 20, by + 8, entry)}
            fill={entry.pennants > 0 ? '#e2e8f0' : 'none'}
            stroke="#e2e8f0"
            stroke-width="2"
            stroke-linecap="round"
          />
          <!-- Station circle at base -->
          <circle cx={bx + 20} cy={by + 48} r="3" fill="none" stroke="#e2e8f0" stroke-width="1.2" />
        {/if}

        <!-- Label -->
        <text x={bx + 20} y={by + 66} fill={selectedBarb === i ? '#f8fafc' : '#94a3b8'} font-size="9" font-weight="600" text-anchor="middle">{entry.label}</text>
      </g>
    {/each}

    <!-- Selected barb description -->
    {#if selectedBarb !== null}
      <rect x="20" y="180" width="640" height="24" rx="4" fill="#1e293b" />
      <text x="340" y="196" fill="#e2e8f0" font-size="9" text-anchor="middle">{BARB_EXAMPLES[selectedBarb].description}</text>
    {:else}
      <rect x="20" y="180" width="640" height="24" rx="4" fill="#1e293b" opacity="0.4" />
      <text x="340" y="196" fill="#64748b" font-size="9" text-anchor="middle">Click or hover a barb to see details</text>
    {/if}

    <!-- Divider -->
    <line x1="20" y1="218" x2="660" y2="218" stroke="#1e3a5f" stroke-width="0.5" />

    <!-- ═══ Section 2: Mini GRIB Grid ═══ -->
    <text x="20" y="240" fill="#e2e8f0" font-size="12" font-weight="700">GRIB Wind Speed Grid</text>
    <text x="20" y="254" fill="#64748b" font-size="8">Color-coded cells show wind speed at grid points (knots)</text>

    {#each GRIB_GRID as row, ri}
      {#each row as speed, ci}
        {@const gx = 30 + ci * 52}
        {@const gy = 268 + ri * 42}
        <rect x={gx} y={gy} width="46" height="36" rx="4" fill={speedColor(speed)} fill-opacity="0.25" stroke={speedColor(speed)} stroke-width="1" stroke-opacity="0.5" />
        <text x={gx + 23} y={gy + 22} fill={speedColor(speed)} font-size="11" font-weight="700" text-anchor="middle">{speed}</text>
      {/each}
    {/each}

    <!-- Wind speed color legend -->
    <g transform="translate(310, 268)">
      <text x="0" y="10" fill="#94a3b8" font-size="8" font-weight="600">Speed Scale (kt)</text>
      {#each [
        { label: '0\u20135', color: '#22c55e' },
        { label: '5\u201310', color: '#86efac' },
        { label: '10\u201315', color: '#a3e635' },
        { label: '15\u201320', color: '#facc15' },
        { label: '20\u201325', color: '#fb923c' },
        { label: '25\u201330', color: '#f97316' },
        { label: '30\u201340', color: '#ef4444' },
        { label: '40+', color: '#dc2626' }
      ] as item, idx}
        <rect x={0} y={18 + idx * 20} width="14" height="14" rx="2" fill={item.color} fill-opacity="0.4" stroke={item.color} stroke-width="0.8" />
        <text x="20" y={29 + idx * 20} fill="#94a3b8" font-size="8">{item.label}</text>
      {/each}
    </g>

    <!-- Divider -->
    <line x1="20" y1="488" x2="660" y2="488" stroke="#1e3a5f" stroke-width="0.5" />

    <!-- ═══ Section 3: Isobars and Frontal Symbols ═══ -->
    <text x="430" y="240" fill="#e2e8f0" font-size="12" font-weight="700">Pressure &amp; Fronts</text>

    <!-- Low pressure center with isobars -->
    <g transform="translate(520, 340)">
      <ellipse cx="0" cy="0" rx="80" ry="65" fill="none" stroke="#60a5fa" stroke-width="0.8" stroke-dasharray="4 3" opacity="0.4" />
      <ellipse cx="0" cy="0" rx="58" ry="48" fill="none" stroke="#60a5fa" stroke-width="1" stroke-dasharray="4 3" opacity="0.5" />
      <ellipse cx="0" cy="0" rx="36" ry="30" fill="none" stroke="#60a5fa" stroke-width="1.2" opacity="0.6" />
      <ellipse cx="0" cy="0" rx="14" ry="12" fill="#ef4444" fill-opacity="0.15" stroke="#ef4444" stroke-width="1.5" />
      <text x="0" y="4" fill="#ef4444" font-size="12" font-weight="800" text-anchor="middle">L</text>
      <!-- Isobar pressure labels -->
      <text x="40" y="-22" fill="#60a5fa" font-size="7" opacity="0.7">1000</text>
      <text x="62" y="-38" fill="#60a5fa" font-size="7" opacity="0.6">1004</text>
      <text x="84" y="-56" fill="#60a5fa" font-size="7" opacity="0.5">1008</text>

      <!-- Wind circulation arrows (counterclockwise in NH) -->
      <path d="M-30,-35 A40,35 0 0,0 -42,0" fill="none" stroke="#94a3b8" stroke-width="1" marker-end="url(#gb-arrow)" opacity="0.6" />
      <path d="M35,30 A40,35 0 0,0 42,-5" fill="none" stroke="#94a3b8" stroke-width="1" marker-end="url(#gb-arrow)" opacity="0.6" />
    </g>

    <!-- High pressure -->
    <g transform="translate(520, 440)">
      <ellipse cx="80" cy="0" rx="30" ry="25" fill="#3b82f6" fill-opacity="0.1" stroke="#3b82f6" stroke-width="1" stroke-dasharray="4 3" opacity="0.5" />
      <text x="80" y="4" fill="#3b82f6" font-size="12" font-weight="800" text-anchor="middle">H</text>
      <text x="80" y="16" fill="#64748b" font-size="7" text-anchor="middle">1024 hPa</text>
    </g>

    <!-- Frontal symbols legend -->
    <g transform="translate(430, 420)">
      <!-- Cold front -->
      <line x1="0" y1="0" x2="60" y2="0" stroke="#3b82f6" stroke-width="2.5" />
      {#each [8, 22, 36, 50] as tx}
        <polygon points="{tx},{0} {tx + 5},{-7} {tx + 10},{0}" fill="#3b82f6" />
      {/each}
      <text x="70" y="3" fill="#94a3b8" font-size="8">Cold front</text>

      <!-- Warm front -->
      <line x1="0" y1="22" x2="60" y2="22" stroke="#ef4444" stroke-width="2.5" />
      {#each [8, 22, 36, 50] as tx}
        <path d="M{tx},22 A5,5 0 0,1 {tx + 10},22" fill="#ef4444" />
      {/each}
      <text x="70" y="25" fill="#94a3b8" font-size="8">Warm front</text>

      <!-- Occluded front -->
      <line x1="0" y1="44" x2="60" y2="44" stroke="#a855f7" stroke-width="2.5" />
      {#each [8, 28, 48] as tx, idx}
        {#if idx % 2 === 0}
          <polygon points="{tx},{44} {tx + 5},{37} {tx + 10},{44}" fill="#a855f7" />
        {:else}
          <path d="M{tx},44 A5,5 0 0,1 {tx + 10},44" fill="#a855f7" />
        {/if}
      {/each}
      <text x="70" y="47" fill="#94a3b8" font-size="8">Occluded front</text>
    </g>
  </svg>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Wind barb notation used in GRIB weather files and synoptic charts. Staff direction shows where wind blows FROM; barbs and pennants encode speed.
  </figcaption>
</figure>
