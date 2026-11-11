<script lang="ts">
  /**
   * Trade Winds & Global Circulation Diagram
   *
   * Interactive cylindrical projection showing global wind belts,
   * Hadley/Ferrel/Polar circulation cells, a month slider for ITCZ
   * position, monsoon region highlighting, and animated trade wind arrows.
   */
  import { onMount } from 'svelte';

  const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
  let month = $state(7); // 1-12, default July

  // ITCZ latitude shifts: Jan ~5S, Jul ~12N, sinusoidal between
  // Map to SVG Y coords: 0=90N, 200=Equator, 400=90S. Each degree ~2.22px
  const itczLat = $derived.by(() => {
    // Approximate ITCZ latitude: ranges from -5 (Jan) to +12 (Jul)
    const angle = ((month - 1) / 12) * Math.PI * 2;
    return -5 + 8.5 * (1 - Math.cos(angle - Math.PI / 6)) / 2 + 8.5 * Math.sin(angle - Math.PI / 3) * 0.3;
  });
  const ITCZ_Y = $derived(200 - itczLat * 2.22);

  // Doldrums zone width: wider in transitional months, narrower at extremes
  const doldrumsWidth = $derived.by(() => {
    // Wider in spring/fall transitions (~30px), narrower in Jan/Jul extremes (~16px)
    const angle = ((month - 1) / 12) * Math.PI * 2;
    return 18 + 8 * Math.abs(Math.sin(angle));
  });

  // Trade wind belt positions shift with ITCZ
  const neTradeTop = $derived(Math.min(155, ITCZ_Y - doldrumsWidth / 2 - 45));
  const neTradeBottom = $derived(ITCZ_Y - doldrumsWidth / 2);
  const seTradeTop = $derived(ITCZ_Y + doldrumsWidth / 2);
  const seTradeBottom = $derived(Math.max(245, ITCZ_Y + doldrumsWidth / 2 + 45));

  interface WindBelt {
    name: string;
    yTop: number;
    yBottom: number;
    color: string;
    colorDark: string;
    direction: string;
    arrowAngle: number;
  }

  const BELTS = $derived<WindBelt[]>([
    { name: 'Polar Easterlies',  yTop: 0,   yBottom: 66,  color: '#a5b4fc', colorDark: '#4338ca', direction: 'NE', arrowAngle: 135 },
    { name: 'Westerlies',        yTop: 66,  yBottom: 133, color: '#93c5fd', colorDark: '#1d4ed8', direction: 'SW', arrowAngle: 315 },
    { name: 'Horse Latitudes',   yTop: 133, yBottom: neTradeTop, color: '#fde68a', colorDark: '#92400e', direction: 'Calm', arrowAngle: 0 },
    { name: 'NE Trade Winds',    yTop: neTradeTop, yBottom: neTradeBottom, color: '#6ee7b7', colorDark: '#065f46', direction: 'NE', arrowAngle: 135 },
    { name: 'Doldrums / ITCZ',   yTop: ITCZ_Y - doldrumsWidth / 2, yBottom: ITCZ_Y + doldrumsWidth / 2, color: '#fca5a5', colorDark: '#991b1b', direction: 'Calm', arrowAngle: 0 },
    { name: 'SE Trade Winds',    yTop: seTradeTop, yBottom: seTradeBottom, color: '#6ee7b7', colorDark: '#065f46', direction: 'SE', arrowAngle: 225 },
    { name: 'Horse Latitudes',   yTop: seTradeBottom, yBottom: 267, color: '#fde68a', colorDark: '#92400e', direction: 'Calm', arrowAngle: 0 },
    { name: 'Westerlies',        yTop: 267, yBottom: 334, color: '#93c5fd', colorDark: '#1d4ed8', direction: 'NW', arrowAngle: 45 },
    { name: 'Polar Easterlies',  yTop: 334, yBottom: 400, color: '#a5b4fc', colorDark: '#4338ca', direction: 'SE', arrowAngle: 225 },
  ]);

  const LAT_LABELS = [
    { y: 0, label: '90\u00b0N' },
    { y: 66, label: '60\u00b0N' },
    { y: 133, label: '30\u00b0N' },
    { y: 200, label: 'Equator' },
    { y: 267, label: '30\u00b0S' },
    { y: 334, label: '60\u00b0S' },
    { y: 400, label: '90\u00b0S' },
  ];

  function windArrows(belt: WindBelt, count: number): { x: number; y: number; angle: number }[] {
    if (belt.direction === 'Calm') return [];
    const arrows: { x: number; y: number; angle: number }[] = [];
    const midY = (belt.yTop + belt.yBottom) / 2;
    const spacing = 420 / (count + 1);
    for (let i = 1; i <= count; i++) {
      arrows.push({ x: 60 + spacing * i - 60, y: midY, angle: belt.arrowAngle });
    }
    return arrows;
  }

  // Monsoon regions
  interface MonsoonRegion {
    name: string;
    x: number;
    y: number;
    width: number;
    height: number;
    activeMonths: number[];
    windLabel: string;
    color: string;
  }

  const MONSOONS: MonsoonRegion[] = [
    { name: 'Indian Ocean SW Monsoon', x: 310, y: 195, width: 90, height: 45, activeMonths: [6, 7, 8, 9], windLabel: 'SW', color: '#f97316' },
    { name: 'Indian Ocean NE Monsoon', x: 310, y: 195, width: 90, height: 45, activeMonths: [11, 12, 1, 2, 3], windLabel: 'NE', color: '#38bdf8' },
    { name: 'SE Asia Monsoon', x: 400, y: 188, width: 70, height: 40, activeMonths: [6, 7, 8, 9], windLabel: 'SW', color: '#f97316' },
  ];

  const activeMonsoons = $derived(MONSOONS.filter(m => m.activeMonths.includes(month)));

  // Arrow pulsing animation
  let arrowPulse = $state(0);
  let animFrame: number;

  onMount(() => {
    let lastTime = 0;
    function tick(time: number) {
      const dt = time - lastTime;
      lastTime = time;
      arrowPulse += (dt / 1000) * 1.5;
      animFrame = requestAnimationFrame(tick);
    }
    animFrame = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(animFrame);
  });

  // ITCZ label text
  const itczLabel = $derived.by(() => {
    const lat = itczLat;
    if (Math.abs(lat) < 1) return 'ITCZ (Equator)';
    return `ITCZ (~${Math.abs(lat).toFixed(0)}\u00b0${lat >= 0 ? 'N' : 'S'})`;
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — use the month slider to see how the ITCZ, trade winds, and monsoons shift through the year
  </div>

  <svg viewBox="0 0 600 460" class="w-full max-w-[680px] mx-auto" role="img" aria-label="Global wind circulation diagram showing trade winds, westerlies, polar easterlies, monsoons, and circulation cells for {MONTH_NAMES[month - 1]}">
    <defs>
      <marker id="gw-arrow" markerWidth="7" markerHeight="5" refX="6" refY="2.5" orient="auto">
        <polygon points="0 0, 7 2.5, 0 5" fill="#e2e8f0" />
      </marker>
      <marker id="gw-cell-arrow" markerWidth="6" markerHeight="4" refX="5" refY="2" orient="auto">
        <polygon points="0 0, 6 2, 0 4" fill="currentColor" />
      </marker>
      <marker id="gw-monsoon-arrow" markerWidth="7" markerHeight="5" refX="6" refY="2.5" orient="auto">
        <polygon points="0 0, 7 2.5, 0 5" fill="#f97316" />
      </marker>
    </defs>

    <!-- Map background -->
    <rect x="60" y="0" width="420" height="400" rx="4" fill="#0f172a" stroke="#1e3a5f" stroke-width="1" />

    <!-- Wind belt shading -->
    {#each BELTS as belt}
      <rect
        x="60"
        y={belt.yTop}
        width="420"
        height={Math.max(0, belt.yBottom - belt.yTop)}
        fill={belt.color}
        fill-opacity="0.12"
      />
    {/each}

    <!-- Monsoon region highlights -->
    {#each activeMonsoons as monsoon}
      <rect
        x={monsoon.x}
        y={monsoon.y}
        width={monsoon.width}
        height={monsoon.height}
        rx="4"
        fill={monsoon.color}
        fill-opacity="0.15"
        stroke={monsoon.color}
        stroke-width="1"
        stroke-opacity="0.4"
        stroke-dasharray="4 2"
      />
      <text x={monsoon.x + monsoon.width / 2} y={monsoon.y + monsoon.height / 2 - 4} fill={monsoon.color} font-size="7" font-weight="700" text-anchor="middle">
        {monsoon.name.split(' ').slice(-2).join(' ')}
      </text>
      <text x={monsoon.x + monsoon.width / 2} y={monsoon.y + monsoon.height / 2 + 8} fill={monsoon.color} font-size="6" text-anchor="middle" opacity="0.8">
        {monsoon.windLabel} winds
      </text>
    {/each}

    <!-- Latitude lines -->
    {#each LAT_LABELS as lat}
      <line x1="60" y1={lat.y} x2="480" y2={lat.y} stroke="#334155" stroke-width="0.8" stroke-dasharray="4 3" />
      <text x="54" y={lat.y + 4} fill="#94a3b8" font-size="8" text-anchor="end" font-weight="500">{lat.label}</text>
    {/each}

    <!-- ITCZ line (shifts with month) -->
    <line x1="60" y1={ITCZ_Y} x2="480" y2={ITCZ_Y} stroke="#ef4444" stroke-width="2" stroke-dasharray="6 3" opacity="0.8" />
    <text x="482" y={ITCZ_Y + 4} fill="#f87171" font-size="8" font-weight="700">{itczLabel}</text>

    <!-- Doldrums zone shading -->
    <rect
      x="60"
      y={ITCZ_Y - doldrumsWidth / 2}
      width="420"
      height={doldrumsWidth}
      fill="#fca5a5"
      fill-opacity="0.06"
    />

    <!-- Wind arrows in each belt with pulsing animation -->
    {#each BELTS as belt}
      {#each windArrows(belt, 5) as arrow, ai}
        {@const pulse = 0.6 + 0.15 * Math.sin(arrowPulse + ai * 0.7)}
        {@const shift = Math.sin(arrowPulse + ai * 0.5) * 2}
        <g transform="translate({arrow.x + 60 + shift}, {arrow.y}) rotate({arrow.angle})">
          <line x1="-12" y1="0" x2="12" y2="0" stroke="#e2e8f0" stroke-width="2" marker-end="url(#gw-arrow)" opacity={pulse} />
        </g>
      {/each}
    {/each}

    <!-- Belt labels (right side) -->
    <text x="488" y="33" fill="#a5b4fc" font-size="8" font-weight="600">Polar Easterlies</text>
    <text x="488" y="100" fill="#93c5fd" font-size="8" font-weight="600">Westerlies</text>
    <text x="488" y={133 + (neTradeTop - 133) / 2 + 4} fill="#fde68a" font-size="7" font-weight="600">Horse Lat.</text>
    <text x="488" y={(neTradeTop + neTradeBottom) / 2 + 3} fill="#6ee7b7" font-size="8" font-weight="600">NE Trades</text>
    <text x="488" y={(seTradeTop + seTradeBottom) / 2 + 3} fill="#6ee7b7" font-size="8" font-weight="600">SE Trades</text>
    <text x="488" y={(seTradeBottom + 267) / 2 + 3} fill="#fde68a" font-size="7" font-weight="600">Horse Lat.</text>
    <text x="488" y="300" fill="#93c5fd" font-size="8" font-weight="600">Westerlies</text>
    <text x="488" y="367" fill="#a5b4fc" font-size="8" font-weight="600">Polar Easterlies</text>

    <!-- Circulation cells (schematic, far left column) -->
    <g transform="translate(0, 0)">
      <!-- Hadley Cell (N) -->
      <ellipse cx="40" cy={(neTradeTop + neTradeBottom) / 2} rx="12" ry={Math.max(10, (neTradeBottom - neTradeTop) / 2)} fill="none" stroke="#34d399" stroke-width="1.5" opacity="0.6" />
      <text x="40" y={(neTradeTop + neTradeBottom) / 2 + 3} fill="#34d399" font-size="6" text-anchor="middle" dominant-baseline="central" font-weight="700">H</text>

      <!-- Ferrel Cell (N) -->
      <ellipse cx="25" cy="100" rx="12" ry="33" fill="none" stroke="#60a5fa" stroke-width="1.5" opacity="0.6" />
      <text x="25" y="100" fill="#60a5fa" font-size="6" text-anchor="middle" dominant-baseline="central" font-weight="700">F</text>

      <!-- Polar Cell (N) -->
      <ellipse cx="40" cy="33" rx="12" ry="33" fill="none" stroke="#818cf8" stroke-width="1.5" opacity="0.6" />
      <text x="40" y="33" fill="#818cf8" font-size="6" text-anchor="middle" dominant-baseline="central" font-weight="700">P</text>

      <!-- Hadley Cell (S) -->
      <ellipse cx="40" cy={(seTradeTop + seTradeBottom) / 2} rx="12" ry={Math.max(10, (seTradeBottom - seTradeTop) / 2)} fill="none" stroke="#34d399" stroke-width="1.5" opacity="0.6" />
      <text x="40" y={(seTradeTop + seTradeBottom) / 2 + 3} fill="#34d399" font-size="6" text-anchor="middle" dominant-baseline="central" font-weight="700">H</text>

      <!-- Ferrel Cell (S) -->
      <ellipse cx="25" cy="300" rx="12" ry="33" fill="none" stroke="#60a5fa" stroke-width="1.5" opacity="0.6" />
      <text x="25" y="300" fill="#60a5fa" font-size="6" text-anchor="middle" dominant-baseline="central" font-weight="700">F</text>

      <!-- Polar Cell (S) -->
      <ellipse cx="40" cy="367" rx="12" ry="33" fill="none" stroke="#818cf8" stroke-width="1.5" opacity="0.6" />
      <text x="40" y="367" fill="#818cf8" font-size="6" text-anchor="middle" dominant-baseline="central" font-weight="700">P</text>
    </g>

    <!-- Cell legend (bottom left) -->
    <g transform="translate(60, 410)">
      <circle cx="6" cy="6" r="4" fill="none" stroke="#34d399" stroke-width="1.5" />
      <text x="14" y="10" fill="#94a3b8" font-size="8">Hadley</text>
      <circle cx="66" cy="6" r="4" fill="none" stroke="#60a5fa" stroke-width="1.5" />
      <text x="74" y="10" fill="#94a3b8" font-size="8">Ferrel</text>
      <circle cx="120" cy="6" r="4" fill="none" stroke="#818cf8" stroke-width="1.5" />
      <text x="128" y="10" fill="#94a3b8" font-size="8">Polar</text>
      <line x1="180" y1="6" x2="200" y2="6" stroke="#ef4444" stroke-width="2" stroke-dasharray="4 2" />
      <text x="206" y="10" fill="#94a3b8" font-size="8">ITCZ ({MONTH_NAMES[month - 1]})</text>
    </g>

    <!-- Monsoon legend -->
    {#if activeMonsoons.length > 0}
      <g transform="translate(60, 430)">
        <rect x="0" y="0" width="10" height="10" rx="2" fill="#f97316" fill-opacity="0.2" stroke="#f97316" stroke-width="0.8" />
        <text x="16" y="8" fill="#f97316" font-size="7">Active monsoon regions ({MONTH_NAMES[month - 1]})</text>
      </g>
    {/if}

    <!-- Month label on map -->
    <rect x="64" y="4" width="60" height="18" rx="4" fill="#1e293b" stroke="#334155" stroke-width="0.5" />
    <text x="94" y="16" fill="#e2e8f0" font-size="10" font-weight="700" text-anchor="middle">{MONTH_NAMES[month - 1]}</text>
  </svg>

  <!-- Month slider -->
  <div class="max-w-[680px] mx-auto space-y-2">
    <div class="px-4">
      <label class="block text-xs text-neutral-500 dark:text-neutral-400 mb-1 text-center">
        <span>Month: <strong class="text-neutral-900 dark:text-neutral-100">{MONTH_NAMES[month - 1]}</strong></span>
        <input
          type="range"
          min="1"
          max="12"
          bind:value={month}
          aria-label="Month selector"
          class="w-full h-2 rounded-lg appearance-none cursor-pointer bg-neutral-200 dark:bg-neutral-800 accent-ocean-500"
        />
      </label>
      <div class="flex justify-between text-[10px] text-neutral-500 dark:text-neutral-500 mt-1">
        {#each MONTH_NAMES as m}
          <span class={m === MONTH_NAMES[month - 1] ? 'text-ocean-400 font-bold' : ''}>{m}</span>
        {/each}
      </div>
    </div>

    <!-- Info cards for current month -->
    <div class="grid grid-cols-2 sm:grid-cols-3 gap-2 text-sm px-2">
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5">
        <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-0.5">ITCZ Position</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium text-xs">{Math.abs(itczLat).toFixed(1)}{'\u00b0'}{itczLat >= 0 ? 'N' : 'S'}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5">
        <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-0.5">Doldrums Width</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium text-xs">~{(doldrumsWidth / 2.22).toFixed(0)}{'\u00b0'} latitude</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5">
        <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-0.5">Monsoons</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium text-xs">
          {#if activeMonsoons.length > 0}
            {activeMonsoons.map(m => m.windLabel + ' monsoon').join(', ')}
          {:else}
            Transition / inactive
          {/if}
        </div>
      </div>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Global atmospheric circulation and surface wind patterns. The ITCZ migrates with the sun, shifting trade wind belts and activating monsoon circulations.
  </figcaption>
</figure>
