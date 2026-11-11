<script lang="ts">
  /**
   * Wind Vector Diagram — Apparent vs True Wind
   *
   * Shows how boat speed creates an apparent wind that differs from
   * the true wind. Includes a slider to adjust boat speed and see
   * how the apparent wind vector shifts in real time.
   */

  let boatSpeed = $state(5);

  // True wind: coming from the left at a fixed speed and angle.
  const TRUE_WIND_SPEED = 10; // knots (visual magnitude)
  const TRUE_WIND_ANGLE_DEG = 250; // from the left, slightly aft (degrees, 0=right)

  // Convert degrees to radians.
  function degToRad(deg: number): number {
    return (deg * Math.PI) / 180;
  }

  // True wind vector components (wind direction is where it blows FROM,
  // but the vector arrow points in the direction of airflow).
  const trueWindRad = degToRad(TRUE_WIND_ANGLE_DEG);
  const twX = Math.cos(trueWindRad) * TRUE_WIND_SPEED;
  const twY = Math.sin(trueWindRad) * TRUE_WIND_SPEED;

  // Boat velocity vector: boat moves to the right, so the headwind
  // component is to the left (opposite boat motion).
  const headwindX = $derived(-boatSpeed);
  const headwindY = 0;

  // Apparent wind = true wind + headwind.
  const awX = $derived(twX + headwindX);
  const awY = $derived(twY + headwindY);
  const apparentSpeed = $derived(Math.sqrt(awX * awX + awY * awY));
  const apparentAngleDeg = $derived(Math.round((Math.atan2(awY, awX) * 180) / Math.PI));

  // SVG scaling: 1 knot = 8px.
  const SCALE = 8;
  const BOAT_X = 200;
  const BOAT_Y = 160;
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — adjust the slider to change boat speed
  </div>

  <svg viewBox="0 0 400 300" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Vector diagram showing true wind, boat speed, and apparent wind">
    <defs>
      <marker id="wv-arrow-blue" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#3b82f6" />
      </marker>
      <marker id="wv-arrow-green" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#22c55e" />
      </marker>
      <marker id="wv-arrow-orange" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#f97316" />
      </marker>
    </defs>

    <!-- Background -->
    <rect x="0" y="0" width="400" height="300" rx="12" fill="#0f172a" />

    <!-- Water line -->
    <line x1="0" y1="220" x2="400" y2="220" stroke="#1e3a5f" stroke-width="1" stroke-dasharray="6 4" />
    <text x="380" y="236" text-anchor="end" fill="#334155" font-size="9">waterline</text>

    <!-- Boat (simple hull) -->
    <g transform="translate({BOAT_X}, {BOAT_Y})">
      <!-- Hull -->
      <path d="M-25,12 L-18,-8 L0,-20 L18,-8 L25,12 L15,18 L-15,18 Z" fill="#f8fafc" stroke="#94a3b8" stroke-width="0.8" />
      <!-- Mast -->
      <line x1="0" y1="-18" x2="0" y2="14" stroke="#e2e8f0" stroke-width="1.5" />
      <!-- Sail -->
      <path d="M0,-18 Q12,-4 0,10" fill="none" stroke="#38bdf8" stroke-width="2" stroke-linecap="round" />
      <!-- Boat direction arrow (small) -->
      <text x="35" y="0" fill="#64748b" font-size="9" dominant-baseline="central">&rarr; heading</text>
    </g>

    <!-- True Wind vector (blue) -->
    <line
      x1={BOAT_X}
      y1={BOAT_Y}
      x2={BOAT_X + twX * SCALE}
      y2={BOAT_Y + twY * SCALE}
      stroke="#3b82f6"
      stroke-width="3"
      marker-end="url(#wv-arrow-blue)"
    />
    <text
      x={BOAT_X + twX * SCALE * 0.5 - 8}
      y={BOAT_Y + twY * SCALE * 0.5 - 10}
      fill="#60a5fa"
      font-size="10"
      font-weight="700"
    >True Wind</text>
    <text
      x={BOAT_X + twX * SCALE * 0.5 - 8}
      y={BOAT_Y + twY * SCALE * 0.5 + 2}
      fill="#60a5fa"
      font-size="8"
    >{TRUE_WIND_SPEED} kt</text>

    <!-- Headwind / Boat Speed vector (green, opposite direction of motion) -->
    <line
      x1={BOAT_X}
      y1={BOAT_Y}
      x2={BOAT_X + headwindX * SCALE}
      y2={BOAT_Y + headwindY * SCALE}
      stroke="#22c55e"
      stroke-width="3"
      marker-end="url(#wv-arrow-green)"
    />
    <text
      x={BOAT_X + headwindX * SCALE * 0.5}
      y={BOAT_Y - 12}
      fill="#4ade80"
      font-size="10"
      font-weight="700"
      text-anchor="middle"
    >Boat Speed</text>
    <text
      x={BOAT_X + headwindX * SCALE * 0.5}
      y={BOAT_Y + 2}
      fill="#4ade80"
      font-size="8"
      text-anchor="middle"
    >{boatSpeed} kt (headwind)</text>

    <!-- Apparent Wind vector (orange) -->
    <line
      x1={BOAT_X}
      y1={BOAT_Y}
      x2={BOAT_X + awX * SCALE}
      y2={BOAT_Y + awY * SCALE}
      stroke="#f97316"
      stroke-width="3.5"
      stroke-dasharray="6 3"
      marker-end="url(#wv-arrow-orange)"
    />
    <text
      x={BOAT_X + awX * SCALE * 0.5 + 10}
      y={BOAT_Y + awY * SCALE * 0.5 + 16}
      fill="#fb923c"
      font-size="10"
      font-weight="700"
    >Apparent Wind</text>
    <text
      x={BOAT_X + awX * SCALE * 0.5 + 10}
      y={BOAT_Y + awY * SCALE * 0.5 + 28}
      fill="#fb923c"
      font-size="8"
    >{apparentSpeed.toFixed(1)} kt @ {apparentAngleDeg}&deg;</text>

    <!-- Legend -->
    <g transform="translate(16, 260)">
      <line x1="0" y1="0" x2="20" y2="0" stroke="#3b82f6" stroke-width="2.5" />
      <text x="26" y="4" fill="#94a3b8" font-size="9">True Wind</text>
      <line x1="100" y1="0" x2="120" y2="0" stroke="#22c55e" stroke-width="2.5" />
      <text x="126" y="4" fill="#94a3b8" font-size="9">Boat Speed</text>
      <line x1="210" y1="0" x2="230" y2="0" stroke="#f97316" stroke-width="2.5" stroke-dasharray="4 2" />
      <text x="236" y="4" fill="#94a3b8" font-size="9">Apparent Wind (vector sum)</text>
    </g>
  </svg>

  <!-- Boat speed slider -->
  <div class="flex items-center gap-4 max-w-[520px] mx-auto">
    <label for="boat-speed-slider" class="text-sm font-medium text-neutral-700 dark:text-neutral-300 whitespace-nowrap">
      Boat Speed
    </label>
    <input
      id="boat-speed-slider"
      type="range"
      min="0"
      max="12"
      step="0.5"
      bind:value={boatSpeed}
      class="flex-1 h-2 rounded-full appearance-none bg-neutral-200 dark:bg-neutral-800 accent-ocean-500 cursor-pointer"
    />
    <span class="text-sm font-mono text-neutral-600 dark:text-neutral-400 w-12 text-right">{boatSpeed} kt</span>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Move the slider to see how boat speed shifts the apparent wind forward and increases its magnitude.
  </figcaption>
</figure>
