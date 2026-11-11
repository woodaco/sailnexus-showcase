<script lang="ts">
  /**
   * Anchor Scope Diagram — Interactive Cross-Section
   *
   * Side-view SVG showing water surface, seabed, boat, anchor, and rode.
   * Depth slider (2m-20m), conditions toggle (calm/moderate/storm),
   * dynamic scope ratio calculation, catenary curve animation for chain rode.
   *
   * Color coding: red < 5:1, yellow 5:1–6:1, green 7:1+
   */

  const BOW_HEIGHT = 4; // feet above water (fixed)

  type Conditions = 'calm' | 'moderate' | 'storm';
  let conditions = $state<Conditions>('moderate');
  let depthMeters = $state(6); // 2-20m slider
  let rodeType = $state<'chain' | 'mixed'>('chain');

  const depth = $derived(Math.round(depthMeters * 3.281));

  // Scope ratio based on conditions AND rode type.
  // All-chain rode has better holding due to catenary weight — lower ratios are adequate.
  // Mixed (chain + rope) rode requires higher ratios because rope is buoyant.
  const conditionScope: Record<Conditions, Record<'chain' | 'mixed', number>> = {
    calm:     { chain: 5, mixed: 7 },
    moderate: { chain: 5, mixed: 7 },
    storm:    { chain: 7, mixed: 10 },
  };
  const scope = $derived(conditionScope[conditions][rodeType]);

  const conditionLabels: Record<Conditions, Record<'chain' | 'mixed', { label: string; color: string; desc: string }>> = {
    calm: {
      chain: { label: 'Calm', color: '#22c55e', desc: 'Light winds, protected anchorage, good holding. 5:1 scope is adequate for all-chain rode.' },
      mixed: { label: 'Calm', color: '#22c55e', desc: 'Light winds, protected anchorage, good holding. 7:1 scope recommended for chain + rope rode.' },
    },
    moderate: {
      chain: { label: 'Moderate', color: '#f59e0b', desc: 'Moderate winds, some chop. 5:1 is adequate for all-chain rode due to catenary weight holding the rode low.' },
      mixed: { label: 'Moderate', color: '#f59e0b', desc: 'Moderate winds, some chop. 7:1 scope recommended for chain + rope rode — rope is buoyant and lifts off the bottom.' },
    },
    storm: {
      chain: { label: 'Storm', color: '#ef4444', desc: 'Heavy weather, strong winds, exposed anchorage. 7:1 scope essential even for all-chain rode.' },
      mixed: { label: 'Storm', color: '#ef4444', desc: 'Heavy weather, strong winds, exposed anchorage. 10:1 scope essential for chain + rope rode.' },
    },
  };

  /** Total rode length = scope * (depth + bow height) */
  const rodeLength = $derived(scope * (depth + BOW_HEIGHT));

  /** Horizontal distance from anchor to bow */
  const horizontalDist = $derived(Math.sqrt(Math.max(0, rodeLength ** 2 - (depth + BOW_HEIGHT) ** 2)));

  /** Rode angle from horizontal (at the seabed) */
  const rodeAngleDeg = $derived(
    horizontalDist > 0
      ? Math.round(Math.atan2(depth + BOW_HEIGHT, horizontalDist) * (180 / Math.PI))
      : 90
  );

  /** Color based on scope ratio — thresholds differ by rode type.
   *  Chain: 5:1 adequate (green), <5 insufficient (red).
   *  Mixed: 7:1 good (green), 5-6 marginal (yellow), <5 insufficient (red). */
  const scopeColor = $derived.by(() => {
    if (rodeType === 'chain') return scope < 5 ? '#ef4444' : '#22c55e';
    return scope < 5 ? '#ef4444' : scope < 7 ? '#f59e0b' : '#22c55e';
  });
  const scopeLabel = $derived.by(() => {
    if (rodeType === 'chain') return scope < 5 ? 'Insufficient' : 'Adequate';
    return scope < 5 ? 'Insufficient' : scope < 7 ? 'Marginal' : 'Good';
  });
  const scopeBg = $derived.by(() => {
    if (rodeType === 'chain') return scope < 5 ? 'bg-red-500/10 border-red-500/30' : 'bg-green-500/10 border-green-500/30';
    return scope < 5 ? 'bg-red-500/10 border-red-500/30' : scope < 7 ? 'bg-yellow-500/10 border-yellow-500/30' : 'bg-green-500/10 border-green-500/30';
  });

  // SVG coordinate system: viewBox 0 0 600 320
  // Water surface at y=100, seabed at y=250
  const WATER_Y = 100;
  const SEABED_Y = 250;
  const ANCHOR_X = 100; // Anchor is on the left

  // Boat X moves right as scope increases (map horizontal distance to SVG)
  // Use the maximum possible horizontal distance (scope 10, depth 40) for normalization
  const maxHDist = $derived(Math.sqrt((10 * (depth + BOW_HEIGHT)) ** 2 - (depth + BOW_HEIGHT) ** 2));
  const boatX = $derived(ANCHOR_X + (horizontalDist / maxHDist) * 400);
  const bowY = WATER_Y - 8; // Bow roller position (slightly above waterline)

  // Rode path: from anchor (seabed) to bow roller
  // Chain rode: deep catenary curve. Mixed: gentler curve.
  const rodePath = $derived.by(() => {
    const ax = ANCHOR_X;
    const ay = SEABED_Y;
    const bx = boatX;
    const by = bowY;
    if (rodeType === 'chain') {
      // True catenary approximation: chain lies on bottom then curves up
      const chainOnBottom = Math.min(horizontalDist * 0.3, 60);
      const c1x = ax + chainOnBottom;
      const c1y = ay;
      const c2x = (ax + bx) * 0.5;
      const c2y = ay + 10; // sag below seabed level visually
      const c3x = (bx + c2x) / 2;
      const c3y = (ay + by) / 2 + 20;
      return `M${ax},${ay} L${c1x},${c1y} C${c2x},${c2y} ${c3x},${c3y} ${bx},${by}`;
    }
    // Mixed (rope + chain): gentler curve
    const cx = (ax + bx) * 0.45;
    const cy = ay - (ay - by) * 0.15;
    return `M${ax},${ay} Q${cx},${cy} ${bx},${by}`;
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Anchor Scope Diagram
    </h3>
    <div class="flex items-center gap-2">
      <span class="text-sm font-bold" style="color: {scopeColor}">{scope}:1</span>
      <span class="text-xs px-2 py-0.5 rounded-full border {scopeBg}" style="color: {scopeColor}">{scopeLabel}</span>
    </div>
  </div>

  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400 mb-3">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — adjust scope ratio and water depth to see how rode geometry changes
  </div>

  <svg viewBox="0 0 600 320" class="w-full max-w-[640px] mx-auto" role="img" aria-label="Anchor scope diagram showing {scope}:1 ratio at {depth} ft depth">
    <defs>
      <!-- Water gradient -->
      <linearGradient id="scope-water" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0c4a6e" stop-opacity="0.3" />
        <stop offset="100%" stop-color="#164e63" stop-opacity="0.6" />
      </linearGradient>
      <!-- Seabed gradient -->
      <linearGradient id="scope-seabed" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#78716c" />
        <stop offset="100%" stop-color="#57534e" />
      </linearGradient>
      <!-- Sky gradient -->
      <linearGradient id="scope-sky" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0f172a" />
        <stop offset="100%" stop-color="#1e3a5f" />
      </linearGradient>
      <filter id="scope-shadow">
        <feDropShadow dx="0" dy="1" stdDeviation="1.5" flood-color="#000" flood-opacity="0.3" />
      </filter>
    </defs>

    <!-- Sky -->
    <rect x="0" y="0" width="600" height={WATER_Y} fill="url(#scope-sky)" />

    <!-- Water body -->
    <rect x="0" y={WATER_Y} width="600" height={SEABED_Y - WATER_Y} fill="url(#scope-water)" />

    <!-- Water surface line with wave effect -->
    <path d="M0,{WATER_Y} Q50,{WATER_Y - 4} 100,{WATER_Y} Q150,{WATER_Y + 4} 200,{WATER_Y} Q250,{WATER_Y - 4} 300,{WATER_Y} Q350,{WATER_Y + 4} 400,{WATER_Y} Q450,{WATER_Y - 4} 500,{WATER_Y} Q550,{WATER_Y + 4} 600,{WATER_Y}" stroke="#38bdf8" stroke-width="2" fill="none" opacity="0.7" />

    <!-- Seabed -->
    <rect x="0" y={SEABED_Y} width="600" height="70" fill="url(#scope-seabed)" />
    <!-- Seabed texture dots -->
    {#each Array(20) as _, i}
      <circle cx={30 + i * 30} cy={SEABED_Y + 10 + (i % 3) * 8} r="1.5" fill="#a8a29e" opacity="0.4" />
    {/each}

    <!-- Depth measurement (left side) -->
    <line x1="50" y1={WATER_Y + 2} x2="50" y2={SEABED_Y - 2} stroke="#94a3b8" stroke-width="1" stroke-dasharray="4 3" />
    <line x1="44" y1={WATER_Y + 2} x2="56" y2={WATER_Y + 2} stroke="#94a3b8" stroke-width="1.5" />
    <line x1="44" y1={SEABED_Y - 2} x2="56" y2={SEABED_Y - 2} stroke="#94a3b8" stroke-width="1.5" />
    <text x="42" y={(WATER_Y + SEABED_Y) / 2 + 4} text-anchor="end" fill="#cbd5e1" font-size="10" font-weight="600">{depth} ft</text>
    <text x="42" y={(WATER_Y + SEABED_Y) / 2 + 16} text-anchor="end" fill="#94a3b8" font-size="8">depth</text>

    <!-- Bow roller height measurement -->
    <line x1={boatX + 28} y1={bowY} x2={boatX + 28} y2={WATER_Y} stroke="#94a3b8" stroke-width="1" stroke-dasharray="3 2" />
    <text x={boatX + 34} y={(bowY + WATER_Y) / 2 + 4} fill="#94a3b8" font-size="8">{BOW_HEIGHT} ft</text>

    <!-- Rode (anchor line) -->
    <path d={rodePath} stroke={scopeColor} stroke-width="3.5" fill="none" stroke-linecap="round" opacity="0.9" />

    <!-- Chain portion near anchor (thicker, darker) -->
    <path d="M{ANCHOR_X},{SEABED_Y} L{ANCHOR_X + 15},{SEABED_Y - 8}" stroke="#a8a29e" stroke-width="5" stroke-linecap="round" />

    <!-- Anchor on seabed -->
    <g transform="translate({ANCHOR_X}, {SEABED_Y - 5})">
      <!-- Shank -->
      <line x1="0" y1="0" x2="0" y2="-22" stroke="#94a3b8" stroke-width="3" stroke-linecap="round" />
      <!-- Crown -->
      <line x1="-12" y1="0" x2="12" y2="0" stroke="#94a3b8" stroke-width="3" stroke-linecap="round" />
      <!-- Flukes -->
      <path d="M-12,0 L-18,8 L-10,4" fill="#94a3b8" stroke="#94a3b8" stroke-width="1.5" />
      <path d="M12,0 L18,8 L10,4" fill="#94a3b8" stroke="#94a3b8" stroke-width="1.5" />
      <!-- Ring at top -->
      <circle cx="0" cy="-24" r="4" fill="none" stroke="#94a3b8" stroke-width="2" />
    </g>

    <!-- Boat at surface -->
    <g transform="translate({boatX}, {bowY})" filter="url(#scope-shadow)">
      <!-- Hull -->
      <path d="M-25,5 L-20,-5 L25,-5 L30,5 L28,10 Q0,16 -23,10 Z" fill="#e2e8f0" stroke="#94a3b8" stroke-width="1" />
      <!-- Cabin -->
      <rect x="-8" y="-12" width="22" height="7" rx="2" fill="#cbd5e1" stroke="#94a3b8" stroke-width="0.8" />
      <!-- Mast -->
      <line x1="5" y1="-12" x2="5" y2="-45" stroke="#94a3b8" stroke-width="1.5" />
      <!-- Forestay (to bow) -->
      <line x1="-20" y1="-5" x2="5" y2="-42" stroke="#64748b" stroke-width="0.8" />
      <!-- Bow roller dot -->
      <circle cx="-20" cy="-4" r="3" fill={scopeColor} stroke="white" stroke-width="1" />
    </g>

    <!-- Horizontal distance line along seabed -->
    <line x1={ANCHOR_X} y1={SEABED_Y + 20} x2={boatX} y2={SEABED_Y + 20} stroke={scopeColor} stroke-width="1.5" />
    <line x1={ANCHOR_X} y1={SEABED_Y + 15} x2={ANCHOR_X} y2={SEABED_Y + 25} stroke={scopeColor} stroke-width="1" />
    <line x1={boatX} y1={SEABED_Y + 15} x2={boatX} y2={SEABED_Y + 25} stroke={scopeColor} stroke-width="1" />
    <text x={(ANCHOR_X + boatX) / 2} y={SEABED_Y + 35} text-anchor="middle" fill={scopeColor} font-size="10" font-weight="600">
      {Math.round(horizontalDist)} ft horizontal
    </text>

    <!-- Rode length label on the rode itself -->
    <text x={(ANCHOR_X + boatX) / 2 - 20} y={(bowY + SEABED_Y) / 2 - 12} fill={scopeColor} font-size="11" font-weight="700" transform="rotate({-rodeAngleDeg}, {(ANCHOR_X + boatX) / 2 - 20}, {(bowY + SEABED_Y) / 2 - 12})">
      {rodeLength} ft rode
    </text>

    <!-- Angle indicator at anchor -->
    <path d="M{ANCHOR_X + 35},{SEABED_Y} A35,35 0 0,0 {ANCHOR_X + 35 * Math.cos(rodeAngleDeg * Math.PI / 180)},{SEABED_Y - 35 * Math.sin(rodeAngleDeg * Math.PI / 180)}" stroke={scopeColor} stroke-width="1.5" fill="none" opacity="0.6" />
    <text x={ANCHOR_X + 42} y={SEABED_Y - 10} fill={scopeColor} font-size="9" font-weight="600">{rodeAngleDeg}deg</text>

    <!-- Scope ratio display -->
    <rect x="420" y="15" width="160" height="65" rx="8" fill="#0f172a" stroke={scopeColor} stroke-width="1.5" opacity="0.9" />
    <text x="500" y="35" text-anchor="middle" fill="#94a3b8" font-size="10" font-weight="600">SCOPE RATIO</text>
    <text x="500" y="58" text-anchor="middle" fill={scopeColor} font-size="22" font-weight="800">{scope}:1</text>
    <text x="500" y="72" text-anchor="middle" fill={scopeColor} font-size="10">{scopeLabel}</text>

    <!-- Caption -->
    <text x="300" y="310" text-anchor="middle" fill="#64748b" font-size="9" font-style="italic">
      Scope = rode length / (depth + bow height) — more scope = shallower angle = better holding
    </text>
  </svg>

  <!-- Controls -->
  <div class="mt-5 space-y-4">
    <!-- Conditions toggle -->
    <div class="space-y-2">
      <div class="flex items-center justify-between text-sm">
        <span class="text-neutral-600 dark:text-neutral-400">Conditions</span>
        <span class="text-xs px-2 py-0.5 rounded-full border" style="color: {conditionLabels[conditions][rodeType].color}; border-color: {conditionLabels[conditions][rodeType].color}40; background: {conditionLabels[conditions][rodeType].color}15">
          {conditionLabels[conditions][rodeType].label} &mdash; {scope}:1 scope
        </span>
      </div>
      <div class="flex rounded-lg overflow-hidden border border-neutral-200 dark:border-neutral-800">
        {#each (['calm', 'moderate', 'storm'] as const) as cond}
          <button
            type="button"
            onclick={() => conditions = cond}
            class="flex-1 px-3 py-2 text-sm font-medium transition-colors duration-150
              {conditions === cond
                ? 'text-white'
                : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
            style={conditions === cond ? `background-color: ${conditionLabels[cond][rodeType].color}` : ''}
          >
            {conditionLabels[cond][rodeType].label}
          </button>
        {/each}
      </div>
      <p class="text-xs text-neutral-500 dark:text-neutral-400">{conditionLabels[conditions][rodeType].desc}</p>
    </div>

    <!-- Water depth slider (meters) -->
    <div class="space-y-2">
      <div class="flex items-center justify-between text-sm">
        <span class="text-neutral-600 dark:text-neutral-400">Water Depth</span>
        <span class="font-bold text-ocean-500">{depthMeters}m ({depth} ft)</span>
      </div>
      <div class="relative">
        <input
          type="range"
          min="2"
          max="20"
          step="1"
          bind:value={depthMeters}
          class="w-full h-2 rounded-full appearance-none cursor-pointer bg-gradient-to-r from-sky-300 to-blue-700
            [&::-webkit-slider-thumb]:appearance-none [&::-webkit-slider-thumb]:w-5 [&::-webkit-slider-thumb]:h-5 [&::-webkit-slider-thumb]:rounded-full [&::-webkit-slider-thumb]:bg-gradient-to-br [&::-webkit-slider-thumb]:from-ocean-400 [&::-webkit-slider-thumb]:to-aqua-500 [&::-webkit-slider-thumb]:shadow-md [&::-webkit-slider-thumb]:cursor-grab [&::-webkit-slider-thumb]:border-2 [&::-webkit-slider-thumb]:border-white
            [&::-moz-range-thumb]:w-5 [&::-moz-range-thumb]:h-5 [&::-moz-range-thumb]:rounded-full [&::-moz-range-thumb]:bg-gradient-to-br [&::-moz-range-thumb]:from-ocean-400 [&::-moz-range-thumb]:to-aqua-500 [&::-moz-range-thumb]:shadow-md [&::-moz-range-thumb]:cursor-grab [&::-moz-range-thumb]:border-2 [&::-moz-range-thumb]:border-white"
          aria-label="Adjust water depth"
        />
        <div class="flex justify-between text-xs text-neutral-500 dark:text-neutral-500 mt-1">
          <span>2m</span>
          <span>Shallow</span>
          <span>Moderate</span>
          <span>Deep</span>
          <span>20m</span>
        </div>
      </div>
    </div>

    <!-- Rode type toggle -->
    <div class="flex items-center justify-between">
      <span class="text-sm text-neutral-600 dark:text-neutral-400">Rode Type</span>
      <div class="flex rounded-lg overflow-hidden border border-neutral-200 dark:border-neutral-800">
        <button
          type="button"
          onclick={() => rodeType = 'chain'}
          class="px-3 py-1.5 text-xs font-medium transition-colors
            {rodeType === 'chain' ? 'bg-ocean-600 text-white' : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
        >All Chain</button>
        <button
          type="button"
          onclick={() => rodeType = 'mixed'}
          class="px-3 py-1.5 text-xs font-medium transition-colors
            {rodeType === 'mixed' ? 'bg-ocean-600 text-white' : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
        >Chain + Rope</button>
      </div>
    </div>

    <!-- Calculated rode length callout -->
    <div class="rounded-xl p-4 text-center border-2" style="border-color: {scopeColor}40; background: {scopeColor}10">
      <div class="text-xs uppercase tracking-wider font-medium mb-1" style="color: {scopeColor}">Calculated Rode Needed</div>
      <div class="text-3xl font-bold" style="color: {scopeColor}">{rodeLength} ft</div>
      <div class="text-sm text-neutral-500 dark:text-neutral-400 mt-1">
        ({Math.round(rodeLength / 3.281)}m) at {scope}:1 scope in {depth} ft ({depthMeters}m) depth
      </div>
    </div>
  </div>

  <!-- Readout panel -->
  <div class="grid grid-cols-3 sm:grid-cols-6 gap-3 mt-4">
    <div class="text-center p-2 rounded-lg bg-neutral-50 dark:bg-neutral-900">
      <div class="text-xs text-neutral-500 dark:text-neutral-400">Depth</div>
      <div class="text-sm font-bold text-neutral-900 dark:text-white">{depth} ft</div>
    </div>
    <div class="text-center p-2 rounded-lg bg-neutral-50 dark:bg-neutral-900">
      <div class="text-xs text-neutral-500 dark:text-neutral-400">Bow Height</div>
      <div class="text-sm font-bold text-neutral-900 dark:text-white">{BOW_HEIGHT} ft</div>
    </div>
    <div class="text-center p-2 rounded-lg bg-neutral-50 dark:bg-neutral-900">
      <div class="text-xs text-neutral-500 dark:text-neutral-400">Total Height</div>
      <div class="text-sm font-bold text-neutral-900 dark:text-white">{depth + BOW_HEIGHT} ft</div>
    </div>
    <div class="text-center p-2 rounded-lg bg-neutral-50 dark:bg-neutral-900">
      <div class="text-xs text-neutral-500 dark:text-neutral-400">Scope</div>
      <div class="text-sm font-bold" style="color: {scopeColor}">{scope}:1</div>
    </div>
    <div class="text-center p-2 rounded-lg bg-neutral-50 dark:bg-neutral-900">
      <div class="text-xs text-neutral-500 dark:text-neutral-400">Rode Needed</div>
      <div class="text-sm font-bold text-neutral-900 dark:text-white">{rodeLength} ft</div>
    </div>
    <div class="text-center p-2 rounded-lg bg-neutral-50 dark:bg-neutral-900">
      <div class="text-xs text-neutral-500 dark:text-neutral-400">Rode Angle</div>
      <div class="text-sm font-bold text-neutral-900 dark:text-white">{rodeAngleDeg}°</div>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-3 italic">
    Standard scope: 7:1 for rope rode, 5:1 adequate for all-chain in moderate conditions. Increase in storm conditions or poor holding ground.
  </figcaption>
</figure>
