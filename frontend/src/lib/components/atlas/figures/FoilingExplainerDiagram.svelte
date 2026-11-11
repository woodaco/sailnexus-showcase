<script lang="ts">
  /**
   * Foiling Explainer Diagram
   *
   * Cross-section SVG showing a hydrofoil in the water with lift
   * vector arrows (same physics as an airplane wing but underwater).
   * Toggle between "Displacement mode" and "Foiling mode" to see
   * the hull rise out of the water, drag reduction, and speed
   * comparison. Animated transitions between states.
   *
   * INTERACTIVE: Speed slider (0-30 knots) animating transition from
   * displacement through transition to full foiling. Shows hydrofoil
   * lift force increasing with speed squared. Three phases visualized.
   */

  const BG = '#0c1425';
  const SKY = '#0f1b2d';
  const WATER_SURFACE = '#164e63';
  const WATER_DEEP = '#0c4a6e';
  const HULL_COLOR = '#cbd5e1';
  const FOIL_COLOR = '#0ea5e9';
  const LIFT_COLOR = '#22d3ee';
  const DRAG_COLOR = '#f97316';
  const WAVE_COLOR = '#38bdf8';
  const MAST_COLOR = '#94a3b8';

  // Speed slider drives everything
  let boatSpeed = $state(6);

  // Phase boundaries
  const TAKEOFF_SPEED = 12;
  const FULL_FOIL_SPEED = 18;

  // Derived phase
  type Phase = 'displacement' | 'transition' | 'foiling';
  const phase = $derived<Phase>(
    boatSpeed < TAKEOFF_SPEED ? 'displacement' :
    boatSpeed < FULL_FOIL_SPEED ? 'transition' : 'foiling'
  );

  // Hull vertical position interpolated based on speed
  const waterY = 175;
  const hullY = $derived(() => {
    if (boatSpeed < TAKEOFF_SPEED) return waterY;
    if (boatSpeed >= FULL_FOIL_SPEED) return 140;
    // Transition: linearly interpolate
    const t = (boatSpeed - TAKEOFF_SPEED) / (FULL_FOIL_SPEED - TAKEOFF_SPEED);
    return waterY - t * (waterY - 140);
  });

  const foilDepthFromHull = 50;
  const foilY = $derived(hullY() + foilDepthFromHull);

  // Lift force scales with speed squared (simplified)
  const liftForce = $derived(Math.min((boatSpeed * boatSpeed) / (30 * 30), 1));
  const liftArrowLen = $derived(15 + liftForce * 40);

  // Drag — decreases dramatically once foiling
  const dragForce = $derived(() => {
    if (boatSpeed < TAKEOFF_SPEED) return 0.3 + (boatSpeed / TAKEOFF_SPEED) * 0.5;
    // Drag drops once hull lifts
    return 0.3 + (1 - Math.min((boatSpeed - TAKEOFF_SPEED) / 10, 0.6)) * 0.2;
  });

  // Wave amplitude decreases as hull lifts
  const waveAmp = $derived(() => {
    if (boatSpeed < TAKEOFF_SPEED) return 3 + (boatSpeed / TAKEOFF_SPEED) * 5;
    if (boatSpeed >= FULL_FOIL_SPEED) return 1;
    const t = (boatSpeed - TAKEOFF_SPEED) / (FULL_FOIL_SPEED - TAKEOFF_SPEED);
    return 8 - t * 7;
  });

  // Phase colors
  const PHASE_COLORS: Record<Phase, string> = {
    displacement: '#94a3b8',
    transition: '#f59e0b',
    foiling: LIFT_COLOR
  };

  const PHASE_LABELS: Record<Phase, string> = {
    displacement: 'DISPLACEMENT',
    transition: 'TRANSITION',
    foiling: 'FULL FOIL'
  };

  let hullGroup: SVGGElement | undefined = $state();
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    How Foiling Works
  </h3>

  <!-- Speed slider (primary control) -->
  <div class="flex items-center gap-4 mb-5">
    <label for="foil-speed-slider" class="text-sm font-medium text-neutral-700 dark:text-neutral-300 whitespace-nowrap">
      Boat Speed
    </label>
    <input
      id="foil-speed-slider"
      type="range"
      min="0"
      max="30"
      step="0.5"
      bind:value={boatSpeed}
      class="flex-1 h-2 rounded-full appearance-none bg-neutral-200 dark:bg-neutral-800 accent-ocean-500 cursor-pointer"
    />
    <span class="text-lg font-mono font-bold w-16 text-right" style="color: {PHASE_COLORS[phase]};">
      {boatSpeed} kt
    </span>
  </div>

  <!-- Phase indicator bar -->
  <div class="flex gap-1 mb-5">
    {#each (['displacement', 'transition', 'foiling'] as Phase[]) as p}
      {@const isActive = phase === p}
      <div class="flex-1 h-1.5 rounded-full transition-all duration-300 {isActive ? 'opacity-100' : 'opacity-20'}"
           style="background: {PHASE_COLORS[p]};"></div>
    {/each}
    <div class="flex gap-4 ml-3">
      {#each (['displacement', 'transition', 'foiling'] as Phase[]) as p}
        <span class="text-[9px] font-semibold uppercase tracking-wider transition-colors duration-300"
              style="color: {phase === p ? PHASE_COLORS[p] : '#475569'};">
          {PHASE_LABELS[p]}
        </span>
      {/each}
    </div>
  </div>

  <div class="flex flex-col lg:flex-row gap-5">
    <!-- Main diagram SVG -->
    <svg viewBox="0 0 500 350" class="w-full max-w-[600px] mx-auto flex-shrink-0" role="img" aria-label="Foiling explainer showing hull lifting out of water as speed increases">
      <defs>
        <linearGradient id="foil-water-grad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color={WATER_SURFACE} stop-opacity="0.6" />
          <stop offset="100%" stop-color={WATER_DEEP} stop-opacity="0.9" />
        </linearGradient>
        <linearGradient id="foil-sky-grad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color={SKY} />
          <stop offset="100%" stop-color={BG} />
        </linearGradient>
        <marker id="foil-arrow-lift" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
          <polygon points="0,0 8,3 0,6" fill={LIFT_COLOR} />
        </marker>
        <marker id="foil-arrow-drag" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
          <polygon points="0,0 8,3 0,6" fill={DRAG_COLOR} />
        </marker>
        <marker id="foil-arrow-flow" markerWidth="6" markerHeight="4" refX="5" refY="2" orient="auto">
          <polygon points="0,0 6,2 0,4" fill="#38bdf8" opacity="0.5" />
        </marker>
      </defs>

      <!-- Background -->
      <rect width="500" height="350" rx="12" fill={BG} />

      <!-- Sky -->
      <rect x="0" y="0" width="500" height={waterY} fill="url(#foil-sky-grad)" />

      <!-- Water body -->
      <rect x="0" y={waterY} width="500" height={350 - waterY} fill="url(#foil-water-grad)" />

      <!-- Water surface waves (amplitude varies with speed/phase) -->
      {#if true}
      {@const wa = waveAmp()}
      <path d="M0,{waterY} Q30,{waterY-wa} 60,{waterY} Q90,{waterY+wa} 120,{waterY} Q150,{waterY-wa} 180,{waterY} Q210,{waterY+wa} 240,{waterY} Q270,{waterY-wa} 300,{waterY} Q330,{waterY+wa} 360,{waterY} Q390,{waterY-wa} 420,{waterY} Q450,{waterY+wa} 480,{waterY} L500,{waterY}"
        stroke={WAVE_COLOR} stroke-width="1.5" fill="none" opacity="0.7" />
      {#if phase === 'displacement'}
        <path d="M0,{waterY+4} Q35,{waterY-wa/2} 70,{waterY+4} Q105,{waterY+wa} 140,{waterY+4} Q175,{waterY-wa/2} 210,{waterY+4} Q245,{waterY+wa} 280,{waterY+4} Q315,{waterY-wa/2} 350,{waterY+4} Q385,{waterY+wa} 420,{waterY+4} Q455,{waterY-wa/2} 490,{waterY+4}"
          stroke={WAVE_COLOR} stroke-width="0.8" fill="none" opacity="0.3" />
        <!-- Bow wave -->
        {#if boatSpeed > 3}
          <path d="M200,{waterY-2} Q195,{waterY-wa*1.2} 185,{waterY-4}" stroke="white" stroke-width="1" fill="none" opacity="0.4" />
        {/if}
      {/if}
      {/if}

      <!-- HULL (position driven by speed) -->
      {#if true}
      {@const hy = hullY()}
      {@const fy = foilY}
      <g bind:this={hullGroup}>
        <!-- Hull body -->
        <path d="M200,{hy} L210,{hy-16} L310,{hy-16} L320,{hy} Q260,{hy+8} 200,{hy} Z"
          fill={HULL_COLOR} stroke="#94a3b8" stroke-width="1" />

        <!-- Cabin -->
        <path d="M220,{hy-16} L225,{hy-28} L300,{hy-28} L305,{hy-16}"
          fill="#94a3b8" stroke="#78716c" stroke-width="0.6" fill-opacity="0.5" />

        <!-- Mast -->
        <line x1="240" y1={hy-16} x2="240" y2={hy-90} stroke={MAST_COLOR} stroke-width="2" />

        <!-- Mainsail -->
        <path d="M242,{hy-88} Q275,{hy-60} 305,{hy-20} L240,{hy-22} Z"
          fill={FOIL_COLOR} fill-opacity="0.12" stroke={FOIL_COLOR} stroke-width="0.8" />

        <!-- Foil strut (vertical) -->
        <line x1="270" y1={hy} x2="270" y2={fy} stroke={FOIL_COLOR} stroke-width="2.5" />

        <!-- Foil (T-shape horizontal) -->
        <path d="M245,{fy} Q257,{fy-4} 270,{fy-2} Q283,{fy-4} 295,{fy}"
          fill="none" stroke={FOIL_COLOR} stroke-width="3" stroke-linecap="round" />

        <!-- Foil cross-section detail (airfoil shape) -->
        <ellipse cx="270" cy={fy-1} rx="25" ry="4" fill={FOIL_COLOR} fill-opacity="0.15" stroke={FOIL_COLOR} stroke-width="0.5" />

        <!-- Rudder foil (aft) -->
        <line x1="310" y1={hy} x2="310" y2={hy+25} stroke={FOIL_COLOR} stroke-width="1.5" />
        <line x1="302" y1={hy+25} x2="318" y2={hy+25} stroke={FOIL_COLOR} stroke-width="2" />
      </g>

      <!-- LIFT VECTOR ARROW (scales with speed squared) -->
      <line x1="270" y1={fy-6} x2="270" y2={fy - 6 - liftArrowLen}
        stroke={LIFT_COLOR} stroke-width="2.5" marker-end="url(#foil-arrow-lift)"
        opacity={0.3 + liftForce * 0.7} />
      <text x="278" y={fy - 6 - liftArrowLen + 8} fill={LIFT_COLOR} font-size="9" font-weight="700"
            opacity={0.3 + liftForce * 0.7}>
        LIFT
      </text>

      <!-- Lift force readout -->
      <text x="278" y={fy - 6 - liftArrowLen + 20} fill={LIFT_COLOR} font-size="7" opacity="0.7">
        F ~ V^2 ({(liftForce * 100).toFixed(0)}%)
      </text>

      <!-- Drag arrow -->
      {#if boatSpeed > 1}
        {@const dragLen = dragForce() * 50}
        {#if phase === 'displacement' || phase === 'transition'}
          <line x1="195" y1={hy-5} x2={195 - dragLen} y2={hy-5}
            stroke={DRAG_COLOR} stroke-width="2.5" marker-end="url(#foil-arrow-drag)" />
          <text x={190 - dragLen} y={hy-12} fill={DRAG_COLOR} font-size="8" font-weight="700">
            {phase === 'displacement' ? 'HULL DRAG' : 'REDUCING'}
          </text>
        {:else}
          <line x1="242" y1={fy} x2={242 - dragLen * 0.4} y2={fy}
            stroke={DRAG_COLOR} stroke-width="1.5" marker-end="url(#foil-arrow-drag)" opacity="0.7" />
          <text x={235 - dragLen * 0.4} y={fy-6} fill={DRAG_COLOR} font-size="7" font-weight="600" opacity="0.8">Foil drag only</text>
        {/if}
      {/if}

      <!-- Water flow arrows around foil -->
      {#each [-20, -10, 10, 20] as offset}
        <line x1="240" y1={fy + offset} x2="300" y2={fy + offset}
          stroke="#38bdf8" stroke-width="0.6" marker-end="url(#foil-arrow-flow)" opacity="0.3" />
      {/each}

      <!-- Faster flow over top -->
      <path d="M250,{fy-8} Q270,{fy-14} 290,{fy-8}"
        fill="none" stroke={LIFT_COLOR} stroke-width="0.8" stroke-dasharray="3 2" opacity="0.6" />
      <text x="270" y={fy-16} text-anchor="middle" fill={LIFT_COLOR} font-size="6" opacity="0.7">
        faster flow = lower pressure
      </text>

      <!-- Slower flow under bottom -->
      <path d="M250,{fy+6} Q270,{fy+10} 290,{fy+6}"
        fill="none" stroke="#64748b" stroke-width="0.8" stroke-dasharray="3 2" opacity="0.4" />
      <text x="270" y={fy+18} text-anchor="middle" fill="#64748b" font-size="6" opacity="0.6">
        slower flow = higher pressure
      </text>

      <!-- Hull-water gap callout (in transition/foiling) -->
      {#if phase === 'transition' || phase === 'foiling'}
        <line x1="320" y1={hy+2} x2="320" y2={waterY} stroke="#fbbf24" stroke-width="0.8" stroke-dasharray="3 2" />
        <text x="328" y={(hy + waterY) / 2} fill="#fbbf24" font-size="7" font-weight="600" dominant-baseline="middle">
          {phase === 'foiling' ? 'Hull clear!' : 'Lifting...'}
        </text>
        {#if phase === 'foiling'}
          <text x="328" y={(hy + waterY) / 2 + 10} fill="#fbbf24" font-size="6" opacity="0.7" dominant-baseline="middle">
            No hull speed limit
          </text>
        {/if}
      {:else if boatSpeed > 3}
        <text x="330" y={hy+6} fill="#94a3b8" font-size="7" opacity="0.6">Hull speed limit applies</text>
      {/if}

      <!-- Speed readout -->
      <rect x="15" y="15" width="130" height="60" rx="8" fill="rgba(0,0,0,0.5)" />
      <text x="25" y="34" fill="#94a3b8" font-size="9">Boat Speed</text>
      <text x="25" y="52" fill={PHASE_COLORS[phase]} font-size="18" font-weight="800">
        {boatSpeed} kt
      </text>
      <text x="25" y="66" fill={PHASE_COLORS[phase]} font-size="9" font-weight="600">
        {PHASE_LABELS[phase]}
      </text>

      <!-- Phase info box -->
      <rect x="340" y="80" width="148" height="64" rx="6" fill="rgba(0,0,0,0.4)" />
      {#if phase === 'displacement'}
        <text x="350" y="97" fill={DRAG_COLOR} font-size="8" font-weight="700">Hull Speed Limit</text>
        <text x="350" y="111" fill="#94a3b8" font-size="7">Bow wave + stern wave trap</text>
        <text x="350" y="123" fill="#94a3b8" font-size="7">the hull. More power = bigger</text>
        <text x="350" y="135" fill="#94a3b8" font-size="7">waves, not more speed.</text>
      {:else if phase === 'transition'}
        <text x="350" y="97" fill="#f59e0b" font-size="8" font-weight="700">Transition Zone</text>
        <text x="350" y="111" fill="#94a3b8" font-size="7">Foil generating lift, hull</text>
        <text x="350" y="123" fill="#94a3b8" font-size="7">rising. Drag increasing then</text>
        <text x="350" y="135" fill="#94a3b8" font-size="7">suddenly dropping as hull clears.</text>
      {:else}
        <text x="350" y="97" fill={LIFT_COLOR} font-size="8" font-weight="700">No Wave Drag</text>
        <text x="350" y="111" fill="#94a3b8" font-size="7">Hull lifts free of water.</text>
        <text x="350" y="123" fill="#94a3b8" font-size="7">Only foil drag remains —</text>
        <text x="350" y="135" fill="#94a3b8" font-size="7">speed limit disappears.</text>
      {/if}

      <!-- Takeoff speed marker on diagram -->
      <line x1="15" y1={waterY+30} x2="130" y2={waterY+30} stroke="#f59e0b" stroke-width="0.5" stroke-dasharray="2 2" opacity="0.5" />
      <text x="15" y={waterY+42} fill="#f59e0b" font-size="7" opacity="0.6">Takeoff: ~{TAKEOFF_SPEED} kt</text>
      {/if}
    </svg>

    <!-- Right panel: physics explanation -->
    <div class="flex-1 min-w-[200px] space-y-4">
      <div class="p-4 rounded-xl border transition-all duration-200"
           style="border-color: {PHASE_COLORS[phase]}; background: {phase === 'foiling' ? 'rgba(34,211,238,0.08)' : (phase === 'transition' ? 'rgba(245,158,11,0.08)' : 'rgba(0,0,0,0.02)')};">
        <h4 class="text-sm font-bold text-neutral-900 dark:text-white mb-2">
          {phase === 'displacement' ? 'Displacement Sailing' : (phase === 'transition' ? 'Transition Phase' : 'Foiling Flight')}
        </h4>
        {#if phase === 'displacement'}
          <p class="text-xs text-neutral-600 dark:text-neutral-300 leading-relaxed mb-3">
            The hull sits in the water, pushing waves aside. As speed increases,
            the bow wave and stern wave grow until they match the hull length
            — this is the <strong>hull speed limit</strong> (typically 1.34 x sqrt(LWL)).
          </p>
          <ul class="text-xs text-neutral-500 dark:text-neutral-400 space-y-1.5">
            <li class="flex items-start gap-1.5">
              <span class="w-1.5 h-1.5 rounded-full bg-[#f97316] mt-1 shrink-0"></span>
              <span>Large wetted surface area = high friction drag</span>
            </li>
            <li class="flex items-start gap-1.5">
              <span class="w-1.5 h-1.5 rounded-full bg-[#f97316] mt-1 shrink-0"></span>
              <span>Wave-making drag increases exponentially near hull speed</span>
            </li>
          </ul>
        {:else if phase === 'transition'}
          <p class="text-xs text-neutral-600 dark:text-neutral-300 leading-relaxed mb-3">
            The foil is generating significant lift. The hull is partially rising out of the water.
            This is the <strong>hardest phase</strong> — drag peaks just before the hull breaks free.
            The crew must hold their nerve through the "hump" of maximum resistance.
          </p>
          <ul class="text-xs text-neutral-500 dark:text-neutral-400 space-y-1.5">
            <li class="flex items-start gap-1.5">
              <span class="w-1.5 h-1.5 rounded-full bg-[#f59e0b] mt-1 shrink-0"></span>
              <span>Lift force growing rapidly (proportional to V squared)</span>
            </li>
            <li class="flex items-start gap-1.5">
              <span class="w-1.5 h-1.5 rounded-full bg-[#f59e0b] mt-1 shrink-0"></span>
              <span>Hull partially clear — mixed drag regime</span>
            </li>
          </ul>
        {:else}
          <p class="text-xs text-neutral-600 dark:text-neutral-300 leading-relaxed mb-3">
            As speed increases, the hydrofoil generates enough <strong>lift</strong> to raise the entire hull
            out of the water. Wave drag and hull friction vanish, leaving only the tiny foil's drag.
          </p>
          <ul class="text-xs text-neutral-500 dark:text-neutral-400 space-y-1.5">
            <li class="flex items-start gap-1.5">
              <span class="w-1.5 h-1.5 rounded-full mt-1 shrink-0" style="background: {LIFT_COLOR};"></span>
              <span>Water is 800x denser than air — small foil, huge lift</span>
            </li>
            <li class="flex items-start gap-1.5">
              <span class="w-1.5 h-1.5 rounded-full mt-1 shrink-0" style="background: {LIFT_COLOR};"></span>
              <span>No hull speed limit — 30+ knots on a Moth, 45+ on Ultims</span>
            </li>
          </ul>
        {/if}
      </div>

      <!-- Live force gauge -->
      <div class="p-4 rounded-xl bg-neutral-100 dark:bg-neutral-900">
        <h4 class="text-xs font-bold text-neutral-700 dark:text-neutral-300 uppercase tracking-wider mb-3">
          Force Gauges
        </h4>
        <div class="space-y-2">
          <div>
            <div class="flex justify-between text-[10px] mb-0.5">
              <span class="text-neutral-500">Lift Force</span>
              <span style="color: {LIFT_COLOR};" class="font-mono font-bold">{(liftForce * 100).toFixed(0)}%</span>
            </div>
            <div class="h-3 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
              <div class="h-full rounded-full transition-all duration-200" style="width: {liftForce * 100}%; background: {LIFT_COLOR};"></div>
            </div>
          </div>
          <div>
            <div class="flex justify-between text-[10px] mb-0.5">
              <span class="text-neutral-500">Hull Drag</span>
              <span class="text-orange-400 font-mono font-bold">{(dragForce() * 100).toFixed(0)}%</span>
            </div>
            <div class="h-3 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
              <div class="h-full rounded-full transition-all duration-200" style="width: {dragForce() * 100}%; background: {DRAG_COLOR};"></div>
            </div>
          </div>
        </div>
        <p class="text-[10px] text-neutral-400 mt-2 italic">
          Lift grows with speed squared. Drag drops sharply once the hull clears the water.
        </p>
      </div>

      <!-- Speed comparison -->
      <div class="p-4 rounded-xl bg-neutral-100 dark:bg-neutral-900">
        <h4 class="text-xs font-bold text-neutral-700 dark:text-neutral-300 uppercase tracking-wider mb-3">
          Speed Comparison
        </h4>
        <div class="space-y-2">
          <div class="flex items-center gap-2">
            <span class="text-[10px] text-neutral-500 dark:text-neutral-400 w-20 text-right shrink-0">Displacement</span>
            <div class="flex-1 h-4 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
              <div class="h-full rounded-full bg-[#94a3b8] flex items-center justify-end pr-1.5" style="width: {(8 / 40) * 100}%;">
                <span class="text-[8px] font-bold text-white">~8 kt</span>
              </div>
            </div>
          </div>
          <div class="flex items-center gap-2">
            <span class="text-[10px] text-neutral-500 dark:text-neutral-400 w-20 text-right shrink-0">Foiling</span>
            <div class="flex-1 h-4 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
              <div class="h-full rounded-full flex items-center justify-end pr-1.5" style="width: {(32 / 40) * 100}%; background: {LIFT_COLOR};">
                <span class="text-[8px] font-bold text-white">30+ kt</span>
              </div>
            </div>
          </div>
          <!-- Current speed indicator -->
          <div class="flex items-center gap-2">
            <span class="text-[10px] font-semibold w-20 text-right shrink-0" style="color: {PHASE_COLORS[phase]};">Current</span>
            <div class="flex-1 h-4 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
              <div class="h-full rounded-full flex items-center justify-end pr-1.5 transition-all duration-200" style="width: {(boatSpeed / 40) * 100}%; background: {PHASE_COLORS[phase]};">
                <span class="text-[8px] font-bold text-white">{boatSpeed} kt</span>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    Drag the speed slider to watch the transition from displacement through the transition hump to full foil flight
  </figcaption>
</figure>
