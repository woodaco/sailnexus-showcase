<script lang="ts">
  /**
   * Hull Speed Graph
   *
   * SVG chart plotting Hull Speed = 1.34 * sqrt(LWL) for waterline
   * lengths from 20 ft to 60 ft, with dotted reference lines for
   * common boat sizes. Dark-mode-aware, responsive via viewBox.
   *
   * INTERACTIVE: Waterline length slider that dynamically updates the
   * hull speed curve. Shows displacement vs planing hull curves, with
   * S/L ratio axis and the speed/length ratio sweet spot.
   */

  // Chart dimensions within the SVG viewBox.
  const PAD = { top: 30, right: 30, bottom: 50, left: 55 };
  const W = 500;
  const H = 340;
  const plotW = W - PAD.left - PAD.right;
  const plotH = H - PAD.top - PAD.bottom;

  // Data range.
  const LWL_MIN = 20;
  const LWL_MAX = 60;
  const SPEED_MIN = 3;
  const SPEED_MAX = 16;

  let lwlSlider = $state(35);
  let showPlaning = $state(false);

  function hullSpeed(lwl: number): number {
    return 1.34 * Math.sqrt(lwl);
  }

  // S/L ratio: speed / sqrt(lwl)
  function slRatio(speed: number, lwl: number): number {
    return speed / Math.sqrt(lwl);
  }

  // Planing hull can exceed hull speed — models a curve that breaks through
  function planingSpeed(lwl: number): number {
    // Planing hulls can achieve S/L ratios of 2.5-3.5+
    // This models a planing hull that transitions around S/L=1.34
    const hs = hullSpeed(lwl);
    return hs * 2.2; // approximate planing factor
  }

  function xScale(lwl: number): number {
    return PAD.left + ((lwl - LWL_MIN) / (LWL_MAX - LWL_MIN)) * plotW;
  }

  function yScale(speed: number): number {
    return PAD.top + plotH - ((speed - SPEED_MIN) / (SPEED_MAX - SPEED_MIN)) * plotH;
  }

  // Build the displacement curve path.
  const STEPS = 80;

  const displacementPath = (() => {
    let d = '';
    for (let i = 0; i <= STEPS; i++) {
      const lwl = LWL_MIN + (i / STEPS) * (LWL_MAX - LWL_MIN);
      const speed = hullSpeed(lwl);
      const x = xScale(lwl);
      const y = yScale(speed);
      d += i === 0 ? `M ${x} ${y}` : ` L ${x} ${y}`;
    }
    return d;
  })();

  // Semi-displacement curve (S/L = 1.8)
  const semiDisplacementPath = (() => {
    let d = '';
    for (let i = 0; i <= STEPS; i++) {
      const lwl = LWL_MIN + (i / STEPS) * (LWL_MAX - LWL_MIN);
      const speed = 1.8 * Math.sqrt(lwl);
      const x = xScale(lwl);
      const y = yScale(Math.min(speed, SPEED_MAX));
      d += i === 0 ? `M ${x} ${y}` : ` L ${x} ${y}`;
    }
    return d;
  })();

  // Planing curve (S/L = 2.5+)
  const planingPath = (() => {
    let d = '';
    for (let i = 0; i <= STEPS; i++) {
      const lwl = LWL_MIN + (i / STEPS) * (LWL_MAX - LWL_MIN);
      const speed = 2.5 * Math.sqrt(lwl);
      const x = xScale(lwl);
      const y = yScale(Math.min(speed, SPEED_MAX));
      d += i === 0 ? `M ${x} ${y}` : ` L ${x} ${y}`;
    }
    return d;
  })();

  // Computed values for the slider position
  const selectedHullSpeed = $derived(hullSpeed(lwlSlider));
  const selectedSLRatio = $derived(slRatio(selectedHullSpeed, lwlSlider));
  const selectedX = $derived(xScale(lwlSlider));
  const selectedY = $derived(yScale(selectedHullSpeed));

  // Y-axis ticks.
  const Y_TICKS = [4, 6, 8, 10, 12, 14, 16];
  // X-axis ticks.
  const X_TICKS = [20, 25, 30, 35, 40, 45, 50, 55, 60];

  // S/L ratio reference lines
  const SL_RATIOS = [
    { ratio: 1.0, label: 'S/L 1.0 (cruising)', color: '#64748b' },
    { ratio: 1.34, label: 'S/L 1.34 (hull speed)', color: '#f97316' },
    { ratio: 1.8, label: 'S/L 1.8 (semi-disp)', color: '#a855f7' },
  ];
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400 mb-3">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Drag the slider to explore hull speed at any waterline length. Toggle planing hull curves.
  </div>

  <svg viewBox="0 0 {W} {H}" class="w-full max-w-[560px] mx-auto" role="img" aria-label="Hull speed graph with interactive waterline length slider">
    <!-- Background -->
    <rect x="0" y="0" width={W} height={H} rx="12" fill="#0f172a" />

    <!-- Grid lines -->
    {#each Y_TICKS as tick}
      {#if yScale(tick) >= PAD.top && yScale(tick) <= H - PAD.bottom}
        <line
          x1={PAD.left}
          y1={yScale(tick)}
          x2={W - PAD.right}
          y2={yScale(tick)}
          stroke="#1e293b"
          stroke-width="0.8"
        />
        <text x={PAD.left - 8} y={yScale(tick) + 3} text-anchor="end" fill="#64748b" font-size="10">{tick}</text>
      {/if}
    {/each}
    {#each X_TICKS as tick}
      <line
        x1={xScale(tick)}
        y1={PAD.top}
        x2={xScale(tick)}
        y2={H - PAD.bottom}
        stroke="#1e293b"
        stroke-width="0.8"
      />
      <text x={xScale(tick)} y={H - PAD.bottom + 16} text-anchor="middle" fill="#64748b" font-size="10">{tick}</text>
    {/each}

    <!-- Axis labels -->
    <text x={W / 2} y={H - 6} text-anchor="middle" fill="#94a3b8" font-size="11" font-weight="600">Waterline Length (ft)</text>
    <text
      x={14}
      y={PAD.top + plotH / 2}
      text-anchor="middle"
      fill="#94a3b8"
      font-size="11"
      font-weight="600"
      transform="rotate(-90, 14, {PAD.top + plotH / 2})"
    >Speed (knots)</text>

    <!-- Planing curves (shown behind displacement) -->
    {#if showPlaning}
      <!-- Planing hull curve -->
      <path d={planingPath} fill="none" stroke="#22d3ee" stroke-width="2" stroke-dasharray="6 3" opacity="0.6" />
      <!-- Semi-displacement curve -->
      <path d={semiDisplacementPath} fill="none" stroke="#a855f7" stroke-width="2" stroke-dasharray="4 3" opacity="0.5" />
    {/if}

    <!-- Displacement hull speed curve -->
    <path d={displacementPath} fill="none" stroke="#0ea5e9" stroke-width="3" stroke-linecap="round" />

    <!-- S/L ratio sweet spot zone (S/L 1.0 to 1.34) for the selected LWL -->
    {#if true}
    {@const sweetLow = 1.0 * Math.sqrt(lwlSlider)}
    {@const sweetHigh = 1.34 * Math.sqrt(lwlSlider)}
    {#if yScale(sweetHigh) >= PAD.top && yScale(sweetLow) <= H - PAD.bottom}
      <rect
        x={selectedX - 8}
        y={yScale(sweetHigh)}
        width="16"
        height={yScale(sweetLow) - yScale(sweetHigh)}
        fill="#22c55e"
        opacity="0.1"
        rx="3"
      />
    {/if}

    <!-- Selected boat marker -->
    <!-- Dotted vertical line -->
    <line x1={selectedX} y1={H - PAD.bottom} x2={selectedX} y2={selectedY} stroke="#f97316" stroke-width="1.5" stroke-dasharray="3 3" />
    <!-- Dotted horizontal line -->
    <line x1={PAD.left} y1={selectedY} x2={selectedX} y2={selectedY} stroke="#f97316" stroke-width="1.5" stroke-dasharray="3 3" />
    <!-- Dot -->
    <circle cx={selectedX} cy={selectedY} r="6" fill="#f97316" stroke="#fb923c" stroke-width="2" />

    <!-- Selected boat readout -->
    <rect x={selectedX + 10} y={selectedY - 28} width="120" height="36" rx="6" fill="rgba(0,0,0,0.7)" />
    <text x={selectedX + 18} y={selectedY - 14} fill="#fb923c" font-size="10" font-weight="700">
      LWL {lwlSlider} ft
    </text>
    <text x={selectedX + 18} y={selectedY} fill="#0ea5e9" font-size="10" font-weight="700">
      Hull Speed: {selectedHullSpeed.toFixed(1)} kt
    </text>

    <!-- Planing speed reference for same LWL if enabled -->
    {#if showPlaning}
      {@const planSpeed = Math.min(2.5 * Math.sqrt(lwlSlider), SPEED_MAX)}
      {@const semiSpeed = Math.min(1.8 * Math.sqrt(lwlSlider), SPEED_MAX)}
      {#if yScale(semiSpeed) >= PAD.top}
        <circle cx={selectedX} cy={yScale(semiSpeed)} r="4" fill="#a855f7" stroke="#c084fc" stroke-width="1.5" opacity="0.7" />
        <text x={selectedX + 10} y={yScale(semiSpeed) + 4} fill="#a855f7" font-size="8">{semiSpeed.toFixed(1)} kt (semi)</text>
      {/if}
      {#if yScale(planSpeed) >= PAD.top}
        <circle cx={selectedX} cy={yScale(planSpeed)} r="4" fill="#22d3ee" stroke="#67e8f9" stroke-width="1.5" opacity="0.7" />
        <text x={selectedX + 10} y={yScale(planSpeed) + 4} fill="#22d3ee" font-size="8">{planSpeed.toFixed(1)} kt (planing)</text>
      {/if}
    {/if}

    <!-- Formula and S/L labels -->
    <text x={W - PAD.right - 4} y={PAD.top + 16} text-anchor="end" fill="#0ea5e9" font-size="9" font-weight="600" font-style="italic">
      Displacement: V = 1.34 x sqrt(LWL)
    </text>
    {#if showPlaning}
      <text x={W - PAD.right - 4} y={PAD.top + 28} text-anchor="end" fill="#a855f7" font-size="8" font-style="italic" opacity="0.7">
        Semi-disp: S/L = 1.8
      </text>
      <text x={W - PAD.right - 4} y={PAD.top + 40} text-anchor="end" fill="#22d3ee" font-size="8" font-style="italic" opacity="0.7">
        Planing: S/L = 2.5+
      </text>
    {/if}

    <!-- S/L ratio readout -->
    <text x={PAD.left + 8} y={PAD.top + 16} fill="#22c55e" font-size="9" font-weight="600">
      S/L ratio: {selectedSLRatio.toFixed(2)}
    </text>

    <!-- Legend -->
    <line x1={PAD.left + 10} y1={H - 10} x2={PAD.left + 30} y2={H - 10} stroke="#0ea5e9" stroke-width="2.5" />
    <text x={PAD.left + 35} y={H - 7} fill="#94a3b8" font-size="8">Displacement hull</text>
    {#if showPlaning}
      <line x1={PAD.left + 150} y1={H - 10} x2={PAD.left + 170} y2={H - 10} stroke="#a855f7" stroke-width="2" stroke-dasharray="4 3" />
      <text x={PAD.left + 175} y={H - 7} fill="#94a3b8" font-size="8">Semi-displacement</text>
      <line x1={PAD.left + 290} y1={H - 10} x2={PAD.left + 310} y2={H - 10} stroke="#22d3ee" stroke-width="2" stroke-dasharray="6 3" />
      <text x={PAD.left + 315} y={H - 7} fill="#94a3b8" font-size="8">Planing</text>
    {/if}
    {/if}
  </svg>

  <!-- Controls -->
  <div class="flex flex-col sm:flex-row items-center gap-4 max-w-[560px] mx-auto mt-4">
    <div class="flex items-center gap-3 flex-1 w-full">
      <label for="lwl-slider" class="text-sm font-medium text-neutral-700 dark:text-neutral-300 whitespace-nowrap">
        Waterline Length
      </label>
      <input
        id="lwl-slider"
        type="range"
        min="20"
        max="60"
        step="1"
        bind:value={lwlSlider}
        class="flex-1 h-2 rounded-full appearance-none bg-neutral-200 dark:bg-neutral-800 accent-ocean-500 cursor-pointer"
      />
      <span class="text-sm font-mono text-neutral-600 dark:text-neutral-400 w-12 text-right">{lwlSlider} ft</span>
    </div>
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border whitespace-nowrap {showPlaning
        ? 'text-white bg-cyan-600 border-cyan-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-cyan-500'}"
      onclick={() => (showPlaning = !showPlaning)}
    >
      {showPlaning ? 'Hide' : 'Show'} Planing Hulls
    </button>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic mt-3">
    Hull speed increases with waterline length but with diminishing returns. Planing hulls break through the hull speed barrier by rising onto their own bow wave.
  </figcaption>
</figure>
