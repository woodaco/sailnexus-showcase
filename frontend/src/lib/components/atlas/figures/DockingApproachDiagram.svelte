<script lang="ts">
  /**
   * Docking Approach Diagram — Wind-Aware Top-Down View
   *
   * SVG showing a dock/slip with a boat approaching at the correct angle.
   * Four wind direction buttons with animated boat approach path.
   * Shows spring line attachment, fender positions, approach angles, and tactical notes.
   */

  import gsap from 'gsap';
  import { onMount } from 'svelte';

  type Scenario = 'wind-off' | 'wind-on' | 'wind-ahead' | 'wind-astern';
  let scenario = $state<Scenario>('wind-off');
  let animating = $state(false);
  let boatAnimX = $state(400);
  let boatAnimY = $state(300);
  let boatAnimRot = $state(0);
  let showApproachPath = $state(true);

  const BG = '#0c1425';
  const DOCK_FILL = '#78716c';
  const DOCK_STROKE = '#a8a29e';
  const BOAT_FILL = '#e2e8f0';
  const BOAT_STROKE = '#94a3b8';
  const FENDER_COLOR = '#f59e0b';
  const SPRING_COLOR = '#22c55e';
  const WIND_COLOR = '#38bdf8';

  interface ScenarioData {
    label: string;
    windDesc: string;
    boatX: number;
    boatY: number;
    boatRotation: number;
    approachLabel: string;
    description: string;
    tip: string;
    springNote: string;
    fenderNote: string;
    startX: number;
    startY: number;
    startRot: number;
    midX: number;
    midY: number;
    midRot: number;
  }

  const SCENARIOS: Record<Scenario, ScenarioData> = {
    'wind-off': {
      label: 'Wind Off the Dock',
      windDesc: 'Wind blowing away from dock',
      boatX: 140,
      boatY: 180,
      boatRotation: -5,
      approachLabel: '30-45° approach',
      description: 'Approach at a steep angle (30-45°). The wind will push you away from the dock, so you need momentum to reach it. Have bow and stern lines ready before you commit.',
      tip: 'Spring off the bow cleat first. Power forward gently against the spring to swing the stern in toward the dock.',
      springNote: 'Forward spring from bow',
      fenderNote: 'Mid-ship and stern fenders',
      startX: 400,
      startY: 300,
      startRot: -30,
      midX: 260,
      midY: 230,
      midRot: -20,
    },
    'wind-on': {
      label: 'Wind Onto the Dock',
      windDesc: 'Wind blowing toward dock',
      boatX: 140,
      boatY: 180,
      boatRotation: -3,
      approachLabel: '10-15° shallow approach',
      description: 'Approach at a very shallow angle (10-15°) with minimal speed. The wind will push you in, so barely any throttle is needed. The danger is being pinned too hard.',
      tip: 'Deploy fenders early and generously. Rig an after spring line to control your drift alongside.',
      springNote: 'After spring from stern',
      fenderNote: 'All fenders, bow to stern',
      startX: 420,
      startY: 230,
      startRot: -10,
      midX: 280,
      midY: 200,
      midRot: -6,
    },
    'wind-ahead': {
      label: 'Wind Ahead (blowing toward bow)',
      windDesc: 'Wind blowing along dock toward you',
      boatX: 140,
      boatY: 180,
      boatRotation: -3,
      approachLabel: '20-30° angle, slow approach',
      description: 'The wind is blowing along the dock toward your bow as you approach. This gives you excellent control since the wind acts as a natural brake. Use minimum power.',
      tip: 'Come alongside slowly, let the wind stop you. Secure a bow line first, then spring and stern lines.',
      springNote: 'Bow line first, then springs',
      fenderNote: 'Mid-ship fenders primary',
      startX: 380,
      startY: 320,
      startRot: -20,
      midX: 250,
      midY: 260,
      midRot: -12,
    },
    'wind-astern': {
      label: 'Wind Astern (blowing from behind)',
      windDesc: 'Wind pushing you along the dock',
      boatX: 140,
      boatY: 180,
      boatRotation: -3,
      approachLabel: '15-20° angle, very controlled',
      description: 'The wind is pushing you from behind along the dock. This is the trickiest scenario because the wind accelerates you. Approach very slowly and plan your stopping point.',
      tip: 'Secure an after spring from the stern first. Back down on it to stop forward motion. Then walk lines forward.',
      springNote: 'After spring from stern first',
      fenderNote: 'Full fender board recommended',
      startX: 370,
      startY: 70,
      startRot: -15,
      midX: 260,
      midY: 130,
      midRot: -8,
    }
  };

  const data = $derived(SCENARIOS[scenario]);

  function animateApproach(sc: Scenario) {
    const d = SCENARIOS[sc];
    animating = true;
    showApproachPath = true;
    // Start at the approach origin
    boatAnimX = d.startX;
    boatAnimY = d.startY;
    boatAnimRot = d.startRot;

    const tl = gsap.timeline({
      onComplete: () => { animating = false; }
    });
    // Phase 1: approach to midpoint
    tl.to({ x: boatAnimX, y: boatAnimY, r: boatAnimRot }, {
      x: d.midX, y: d.midY, r: d.midRot,
      duration: 1.0,
      ease: 'power2.out',
      onUpdate: function () {
        boatAnimX = this.targets()[0].x;
        boatAnimY = this.targets()[0].y;
        boatAnimRot = this.targets()[0].r;
      }
    });
    // Phase 2: midpoint to dock
    tl.to({ x: d.midX, y: d.midY, r: d.midRot }, {
      x: d.boatX, y: d.boatY, r: d.boatRotation,
      duration: 1.2,
      ease: 'power3.out',
      onUpdate: function () {
        boatAnimX = this.targets()[0].x;
        boatAnimY = this.targets()[0].y;
        boatAnimRot = this.targets()[0].r;
      }
    });
  }

  function selectScenario(sc: Scenario) {
    scenario = sc;
    animateApproach(sc);
  }

  onMount(() => {
    // Initialize boat position to the final position
    const d = SCENARIOS[scenario];
    boatAnimX = d.boatX;
    boatAnimY = d.boatY;
    boatAnimRot = d.boatRotation;
  });

  const scenarioButtons: { key: Scenario; short: string; icon: string }[] = [
    { key: 'wind-off', short: 'Off Dock', icon: '\u2192' },
    { key: 'wind-on', short: 'On Dock', icon: '\u2190' },
    { key: 'wind-ahead', short: 'Ahead', icon: '\u2193' },
    { key: 'wind-astern', short: 'Astern', icon: '\u2191' }
  ];
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4 flex-wrap gap-2">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Docking Approach
    </h3>
    <!-- Scenario toggle -->
    <div class="flex rounded-lg border border-neutral-300 dark:border-neutral-700 overflow-hidden">
      {#each scenarioButtons as btn}
        <button
          type="button"
          onclick={() => selectScenario(btn.key)}
          class="px-3 py-1.5 text-xs font-medium transition-colors {scenario === btn.key
            ? 'bg-ocean-600 text-white'
            : 'bg-white dark:bg-neutral-900 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-800'}"
        >
          <span class="mr-1">{btn.icon}</span>{btn.short}
        </button>
      {/each}
    </div>
  </div>

  <div class="flex items-center justify-between gap-2 text-xs text-neutral-500 dark:text-neutral-400 mb-3">
    <div class="flex items-center gap-2">
      <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
      Interactive — select wind direction to animate the recommended approach
    </div>
    <button
      type="button"
      onclick={() => animateApproach(scenario)}
      disabled={animating}
      class="px-2 py-1 text-xs font-medium rounded border border-neutral-300 dark:border-neutral-700 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-800 transition-colors disabled:opacity-40 disabled:cursor-not-allowed"
    >
      {animating ? 'Animating...' : 'Replay'}
    </button>
  </div>

  <svg viewBox="0 0 500 360" class="w-full max-w-[560px] mx-auto" role="img" aria-label="Docking approach diagram: {data.label}">
    <defs>
      <marker id="dock-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill={WIND_COLOR} />
      </marker>
      <marker id="dock-spring-arrow" markerWidth="7" markerHeight="5" refX="7" refY="2.5" orient="auto">
        <polygon points="0 0, 7 2.5, 0 5" fill={SPRING_COLOR} />
      </marker>
      <filter id="dock-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <pattern id="water-pattern" x="0" y="0" width="20" height="20" patternUnits="userSpaceOnUse">
        <path d="M0,10 Q5,8 10,10 Q15,12 20,10" stroke="#1e3a5f" stroke-width="0.5" fill="none" opacity="0.5" />
      </pattern>
    </defs>

    <!-- Background water -->
    <rect width="500" height="360" rx="12" fill={BG} />
    <rect width="500" height="360" rx="12" fill="url(#water-pattern)" />

    <!-- Dock (left side, vertical) -->
    <rect x="20" y="40" width="65" height="280" fill={DOCK_FILL} stroke={DOCK_STROKE} stroke-width="2" rx="3" filter="url(#dock-shadow)" />
    <!-- Dock planking lines -->
    {#each Array(14) as _, i}
      <line x1="22" y1={55 + i * 20} x2="83" y2={55 + i * 20} stroke={DOCK_STROKE} stroke-width="0.5" opacity="0.4" />
    {/each}
    <!-- Dock pilings -->
    <circle cx="35" cy="55" r="5" fill="#57534e" stroke={DOCK_STROKE} stroke-width="1" />
    <circle cx="70" cy="55" r="5" fill="#57534e" stroke={DOCK_STROKE} stroke-width="1" />
    <circle cx="35" cy="305" r="5" fill="#57534e" stroke={DOCK_STROKE} stroke-width="1" />
    <circle cx="70" cy="305" r="5" fill="#57534e" stroke={DOCK_STROKE} stroke-width="1" />
    <!-- Dock cleats -->
    <rect x="75" y="110" width="12" height="6" rx="2" fill="#a8a29e" stroke="#d6d3d1" stroke-width="0.8" />
    <rect x="75" y="210" width="12" height="6" rx="2" fill="#a8a29e" stroke="#d6d3d1" stroke-width="0.8" />
    <text x="92" y="115" fill="#d6d3d1" font-size="7">Cleat</text>
    <text x="92" y="215" fill="#d6d3d1" font-size="7">Cleat</text>

    <!-- Dock label -->
    <text x="52" y="35" text-anchor="middle" fill="#cbd5e1" font-size="11" font-weight="700">DOCK</text>

    <!-- Wind direction arrows (scenario-specific) -->
    {#if scenario === 'wind-off'}
      <!-- Wind blowing right (away from dock) -->
      {#each [100, 160, 220] as wy}
        <line x1="130" y1={wy} x2="180" y2={wy} stroke={WIND_COLOR} stroke-width="2" marker-end="url(#dock-arrow)" opacity="0.6" />
      {/each}
      <text x="155" y="85" text-anchor="middle" fill={WIND_COLOR} font-size="11" font-weight="700">WIND</text>
      <text x="155" y="260" text-anchor="middle" fill={WIND_COLOR} font-size="9" opacity="0.7">(away from dock)</text>
    {:else if scenario === 'wind-on'}
      <!-- Wind blowing left (toward dock) -->
      {#each [100, 160, 220] as wy}
        <line x1="180" y1={wy} x2="130" y2={wy} stroke={WIND_COLOR} stroke-width="2" marker-end="url(#dock-arrow)" opacity="0.6" />
      {/each}
      <text x="155" y="85" text-anchor="middle" fill={WIND_COLOR} font-size="11" font-weight="700">WIND</text>
      <text x="155" y="260" text-anchor="middle" fill={WIND_COLOR} font-size="9" opacity="0.7">(toward dock)</text>
    {:else if scenario === 'wind-ahead'}
      <!-- Wind blowing down (toward approaching bow) -->
      {#each [150, 210, 270] as wx}
        <line x1={wx} y1="80" x2={wx} y2="130" stroke={WIND_COLOR} stroke-width="2" marker-end="url(#dock-arrow)" opacity="0.6" />
      {/each}
      <text x="340" y="90" text-anchor="middle" fill={WIND_COLOR} font-size="11" font-weight="700">WIND</text>
      <text x="340" y="105" text-anchor="middle" fill={WIND_COLOR} font-size="9" opacity="0.7">(along dock, toward bow)</text>
    {:else}
      <!-- Wind blowing up (from behind, pushing boat along dock) -->
      {#each [150, 210, 270] as wx}
        <line x1={wx} y1="300" x2={wx} y2="250" stroke={WIND_COLOR} stroke-width="2" marker-end="url(#dock-arrow)" opacity="0.6" />
      {/each}
      <text x="340" y="325" text-anchor="middle" fill={WIND_COLOR} font-size="11" font-weight="700">WIND</text>
      <text x="340" y="340" text-anchor="middle" fill={WIND_COLOR} font-size="9" opacity="0.7">(from astern, pushing you)</text>
    {/if}

    <!-- Fender positions along the dock face -->
    {#if scenario === 'wind-on' || scenario === 'wind-astern'}
      <!-- More fenders for wind-on and wind-astern -->
      {#each [110, 140, 170, 200, 230] as fy}
        <ellipse cx="88" cy={fy} rx="4" ry="8" fill={FENDER_COLOR} opacity="0.7" />
      {/each}
      <text x="100" y="175" fill={FENDER_COLOR} font-size="8" font-weight="600">Fenders</text>
    {:else}
      {#each [130, 170, 210] as fy}
        <ellipse cx="88" cy={fy} rx="4" ry="8" fill={FENDER_COLOR} opacity="0.7" />
      {/each}
      <text x="100" y="175" fill={FENDER_COLOR} font-size="8" font-weight="600">Fenders</text>
    {/if}

    <!-- Approach path (curved, scenario-specific) -->
    {#if showApproachPath}
      <path d="M{data.startX},{data.startY} Q{data.midX},{data.midY} {data.boatX},{data.boatY}" stroke="#94a3b8" stroke-width="1.5" stroke-dasharray="6 4" fill="none" opacity="0.4" />
      <!-- Approach angle label near the start -->
      <text x={(data.startX + data.midX) / 2 + 10} y={(data.startY + data.midY) / 2 - 8} fill="#cbd5e1" font-size="9" font-weight="600">{data.approachLabel}</text>
    {/if}

    <!-- Ghost boat at start position (faded) -->
    <g transform="translate({data.startX}, {data.startY}) rotate({data.startRot})" opacity="0.2">
      <path d="M0,-30 C5,-26 8,-14 8,10 C8,20 5,26 0,32 C-5,26 -8,20 -8,10 C-8,-14 -5,-26 0,-30 Z" fill={BOAT_FILL} stroke={BOAT_STROKE} stroke-width="1" />
    </g>

    <!-- Boat approaching (animated position) -->
    <g transform="translate({boatAnimX}, {boatAnimY}) rotate({boatAnimRot})" filter="url(#dock-shadow)">
      <!-- Hull (top-down) -->
      <path d="M0,-45 C8,-40 12,-20 12,15 C12,30 8,40 0,48 C-8,40 -12,30 -12,15 C-12,-20 -8,-40 0,-45 Z" fill={BOAT_FILL} stroke={BOAT_STROKE} stroke-width="1.5" />
      <!-- Deck line -->
      <path d="M-8,-30 L-8,25 C-8,32 -4,38 0,40 C4,38 8,32 8,25 L8,-30" fill="none" stroke="#cbd5e1" stroke-width="0.5" opacity="0.5" />
      <!-- Cabin -->
      <rect x="-6" y="-15" width="12" height="25" rx="3" fill="#cbd5e1" stroke={BOAT_STROKE} stroke-width="0.8" />
      <!-- Bow dot -->
      <circle cx="0" cy="-42" r="2.5" fill="#38bdf8" />
      <!-- Stern dot -->
      <circle cx="0" cy="44" r="2.5" fill="#94a3b8" />
      <!-- Spring line attachment points -->
      <circle cx="-10" cy="-20" r="2" fill={SPRING_COLOR} />
      <circle cx="-10" cy="20" r="2" fill={SPRING_COLOR} />
      <!-- Labels for attachment points (only show when docked) -->
      {#if !animating}
        <text x="16" y="-18" fill={SPRING_COLOR} font-size="7" font-weight="600">Bow spring</text>
        <text x="16" y="22" fill={SPRING_COLOR} font-size="7" font-weight="600">Stern spring</text>
      {/if}
    </g>

    <!-- Spring lines from boat to dock cleats (visible when docked) -->
    {#if !animating}
      {@const sinR = Math.sin(data.boatRotation * Math.PI / 180)}
      {@const cosR = Math.cos(data.boatRotation * Math.PI / 180)}
      <!-- Bow spring line: from boat bow cleat to dock cleat -->
      {@const bowCleatX = data.boatX + (-10) * cosR - (-20) * sinR}
      {@const bowCleatY = data.boatY + (-10) * sinR + (-20) * cosR}
      <line x1={bowCleatX} y1={bowCleatY} x2="87" y2="113" stroke={SPRING_COLOR} stroke-width="1.5" stroke-dasharray="4 2" opacity="0.7" />
      <!-- Stern spring line: from boat stern cleat to dock cleat -->
      {@const sternCleatX = data.boatX + (-10) * cosR - (20) * sinR}
      {@const sternCleatY = data.boatY + (-10) * sinR + (20) * cosR}
      <line x1={sternCleatX} y1={sternCleatY} x2="87" y2="213" stroke={SPRING_COLOR} stroke-width="1.5" stroke-dasharray="4 2" opacity="0.7" />
      <!-- Bow line to forward dock cleat -->
      {@const bowTipX = data.boatX + (0) * cosR - (-45) * sinR}
      {@const bowTipY = data.boatY + (0) * sinR + (-45) * cosR}
      <line x1={bowTipX} y1={bowTipY} x2="87" y2="113" stroke="#94a3b8" stroke-width="1" stroke-dasharray="3 3" opacity="0.5" />
      <!-- Stern line to aft dock cleat -->
      {@const sternTipX = data.boatX + (0) * cosR - (48) * sinR}
      {@const sternTipY = data.boatY + (0) * sinR + (48) * cosR}
      <line x1={sternTipX} y1={sternTipY} x2="87" y2="213" stroke="#94a3b8" stroke-width="1" stroke-dasharray="3 3" opacity="0.5" />
    {/if}

    <!-- Scenario-specific warning boxes -->
    {#if scenario === 'wind-on'}
      <g>
        <rect x="300" y="300" width="180" height="40" rx="6" fill="#ef4444" fill-opacity="0.15" stroke="#ef4444" stroke-width="1" stroke-opacity="0.4" />
        <text x="310" y="318" fill="#fca5a5" font-size="9" font-weight="600">Caution: Wind will pin</text>
        <text x="310" y="332" fill="#fca5a5" font-size="9">you against the dock</text>
      </g>
    {:else if scenario === 'wind-astern'}
      <g>
        <rect x="300" y="70" width="180" height="40" rx="6" fill="#f59e0b" fill-opacity="0.15" stroke="#f59e0b" stroke-width="1" stroke-opacity="0.4" />
        <text x="310" y="88" fill="#fde68a" font-size="9" font-weight="600">Caution: Wind accelerates</text>
        <text x="310" y="102" fill="#fde68a" font-size="9">you — control speed carefully</text>
      </g>
    {/if}

    <!-- Top-down label -->
    <text x="480" y="20" text-anchor="end" fill="#64748b" font-size="9" font-style="italic">Top-down view</text>
  </svg>

  <!-- Description panel -->
  <div class="mt-4 space-y-2">
    <h4 class="text-base font-bold text-neutral-900 dark:text-white">{data.label}</h4>
    <p class="text-sm text-neutral-600 dark:text-neutral-400">{data.description}</p>

    <div class="grid grid-cols-1 sm:grid-cols-2 gap-2">
      <!-- Spring line note -->
      <div class="flex items-start gap-2 p-3 rounded-lg bg-green-50 dark:bg-green-950/20 border border-green-200 dark:border-green-900">
        <span class="text-green-600 dark:text-green-400 font-bold text-sm flex-shrink-0">Lines:</span>
        <span class="text-sm text-green-800 dark:text-green-300">{data.springNote}</span>
      </div>

      <!-- Fender note -->
      <div class="flex items-start gap-2 p-3 rounded-lg bg-yellow-50 dark:bg-yellow-950/20 border border-yellow-200 dark:border-yellow-900">
        <span class="text-yellow-600 dark:text-yellow-400 font-bold text-sm flex-shrink-0">Fenders:</span>
        <span class="text-sm text-yellow-800 dark:text-yellow-300">{data.fenderNote}</span>
      </div>
    </div>

    <div class="flex items-start gap-2 p-3 rounded-lg bg-ocean-50 dark:bg-ocean-950/20 border border-ocean-200 dark:border-ocean-900">
      <span class="text-ocean-600 dark:text-ocean-400 font-bold text-sm flex-shrink-0">Tip:</span>
      <span class="text-sm text-ocean-800 dark:text-ocean-300">{data.tip}</span>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-3 italic">
    Always plan your approach based on wind direction — it determines your angle, speed, and line handling
  </figcaption>
</figure>
