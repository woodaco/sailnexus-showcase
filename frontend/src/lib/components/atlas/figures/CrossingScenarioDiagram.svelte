<script lang="ts">
  /**
   * Crossing Scenario Diagram — COLREGS Give-Way Situations
   *
   * Interactive SVG showing four key collision-avoidance scenarios:
   * head-on, crossing from starboard, crossing from port, and
   * overtaking. Each scenario colors vessels green (stand-on) or
   * red (give-way), shows course lines, a danger zone, the rule
   * citation, and the recommended maneuver.
   */

  type ScenarioKey = 'head-on' | 'crossing-starboard' | 'crossing-port' | 'overtaking';

  interface Vessel {
    x: number;
    y: number;
    rotation: number;
    role: 'give-way' | 'stand-on' | 'both';
    label: string;
  }

  interface Maneuver {
    /** SVG path for the recommended maneuver arc */
    path: string;
    label: string;
    labelX: number;
    labelY: number;
  }

  interface Scenario {
    key: ScenarioKey;
    title: string;
    rule: string;
    ruleNumber: string;
    vessels: [Vessel, Vessel];
    dangerZone: { cx: number; cy: number; rx: number; ry: number; rotation: number };
    maneuver: Maneuver;
  }

  const SCENARIOS: Scenario[] = [
    {
      key: 'head-on',
      title: 'Head-On',
      rule: 'Rule 14: Both vessels alter course to starboard.',
      ruleNumber: '14',
      vessels: [
        { x: 200, y: 80, rotation: 180, role: 'both', label: 'Vessel A' },
        { x: 200, y: 320, rotation: 0, role: 'both', label: 'Vessel B' }
      ],
      dangerZone: { cx: 200, cy: 200, rx: 35, ry: 35, rotation: 0 },
      maneuver: {
        path: 'M 200,130 Q 240,160 240,200',
        label: 'Both turn starboard',
        labelX: 280,
        labelY: 165
      }
    },
    {
      key: 'crossing-starboard',
      title: 'Crossing (Other on Starboard)',
      rule: 'Rule 15: Give-way vessel has the other on her starboard side.',
      ruleNumber: '15',
      vessels: [
        { x: 80, y: 200, rotation: 90, role: 'give-way', label: 'Give-Way' },
        { x: 280, y: 80, rotation: 180, role: 'stand-on', label: 'Stand-On' }
      ],
      dangerZone: { cx: 220, cy: 180, rx: 40, ry: 30, rotation: 30 },
      maneuver: {
        path: 'M 140,200 Q 160,240 180,260',
        label: 'Turn starboard\nor slow down',
        labelX: 120,
        labelY: 280
      }
    },
    {
      key: 'crossing-port',
      title: 'Crossing (Other on Port)',
      rule: 'Rule 15/17: Stand-on vessel maintains course and speed.',
      ruleNumber: '15/17',
      vessels: [
        { x: 320, y: 200, rotation: 270, role: 'stand-on', label: 'Stand-On' },
        { x: 120, y: 80, rotation: 180, role: 'give-way', label: 'Give-Way' }
      ],
      dangerZone: { cx: 180, cy: 180, rx: 40, ry: 30, rotation: -30 },
      maneuver: {
        path: 'M 120,140 Q 80,170 60,210',
        label: 'Give-way turns\nstarboard (away)',
        labelX: 28,
        labelY: 230
      }
    },
    {
      key: 'overtaking',
      title: 'Overtaking',
      rule: 'Rule 13: Overtaking vessel keeps clear regardless of type.',
      ruleNumber: '13',
      vessels: [
        { x: 200, y: 120, rotation: 180, role: 'stand-on', label: 'Stand-On' },
        { x: 200, y: 320, rotation: 180, role: 'give-way', label: 'Overtaking' }
      ],
      dangerZone: { cx: 200, cy: 200, rx: 30, ry: 40, rotation: 0 },
      maneuver: {
        path: 'M 200,280 Q 260,240 260,180',
        label: 'Pass well clear\nto either side',
        labelX: 290,
        labelY: 230
      }
    }
  ];

  let activeIdx = $state(0);
  const active = $derived(SCENARIOS[activeIdx]);

  // Approach angle control: 0-360 degrees
  let approachAngle = $state(90);
  let showDangerSector = $state(true);
  let animatingCourseAlt = $state(false);
  let courseAltProgress = $state(0); // 0-1

  // CPA calculation (simplified): based on relative angle
  const cpaDistance = $derived.by(() => {
    const idx = activeIdx;
    if (idx === 0) return 0; // head-on always converges
    // rough CPA based on approach angle deviation from collision course
    const nominalAngles = [180, 90, 270, 180];
    const nominal = nominalAngles[idx];
    const deviation = Math.abs(approachAngle - nominal);
    // CPA in cable lengths, roughly. More deviation = more CPA
    return Math.round(Math.min(deviation / 10, 20) * 10) / 10;
  });

  // Danger sector: 112.5 degrees from dead ahead on starboard side (Rule 15)
  const dangerSectorStart = $derived((approachAngle - 112.5 + 360) % 360);
  const dangerSectorEnd = $derived(approachAngle);

  function animateCourseAlteration() {
    if (animatingCourseAlt) return;
    animatingCourseAlt = true;
    courseAltProgress = 0;
    const start = performance.now();
    const dur = 1500;
    function tick(now: number) {
      courseAltProgress = Math.min(1, (now - start) / dur);
      if (courseAltProgress < 1) {
        requestAnimationFrame(tick);
      } else {
        animatingCourseAlt = false;
      }
    }
    requestAnimationFrame(tick);
  }

  function vesselColor(role: Vessel['role']): string {
    if (role === 'give-way') return '#ef4444';
    if (role === 'stand-on') return '#22c55e';
    return '#f59e0b'; // both
  }

  function vesselGlow(role: Vessel['role']): string {
    if (role === 'give-way') return 'url(#glow-red)';
    if (role === 'stand-on') return 'url(#glow-green)';
    return 'url(#glow-amber)';
  }

  /** Course projection line from vessel in its heading direction. */
  function courseLine(v: Vessel): { x2: number; y2: number } {
    const rad = (v.rotation * Math.PI) / 180;
    const len = 90;
    return { x2: v.x + Math.sin(rad) * len, y2: v.y - Math.cos(rad) * len };
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <!-- Scenario selector tabs -->
  <div class="flex flex-wrap gap-2 justify-center">
    {#each SCENARIOS as sc, i}
      <button
        type="button"
        onclick={() => (activeIdx = i)}
        class="px-3 py-1.5 rounded-full text-xs font-medium transition-all duration-200
          {activeIdx === i
            ? 'bg-ocean-600 text-white shadow-md'
            : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
      >
        {sc.title}
      </button>
    {/each}
  </div>

  <!-- SVG diagram -->
  <svg viewBox="0 0 400 400" class="w-full max-w-[480px] mx-auto" role="img"
       aria-label="COLREGS crossing scenario: {active.title}">
    <defs>
      <!-- Glow filters -->
      <filter id="glow-red" x="-50%" y="-50%" width="200%" height="200%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="4" result="blur" />
        <feFlood flood-color="#ef4444" flood-opacity="0.6" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
      <filter id="glow-green" x="-50%" y="-50%" width="200%" height="200%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="4" result="blur" />
        <feFlood flood-color="#22c55e" flood-opacity="0.6" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
      <filter id="glow-amber" x="-50%" y="-50%" width="200%" height="200%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="4" result="blur" />
        <feFlood flood-color="#f59e0b" flood-opacity="0.6" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>

      <!-- Arrow markers -->
      <marker id="cs-arrow-red" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
      <marker id="cs-arrow-green" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#22c55e" />
      </marker>
      <marker id="cs-arrow-amber" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#f59e0b" />
      </marker>
      <marker id="cs-arrow-cyan" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#06b6d4" />
      </marker>

      <!-- Water pattern -->
      <radialGradient id="cs-water" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#0c1e3a" />
        <stop offset="100%" stop-color="#020a18" />
      </radialGradient>
    </defs>

    <!-- Water background -->
    <rect x="0" y="0" width="400" height="400" rx="12" fill="url(#cs-water)" />

    <!-- Subtle compass rose -->
    <line x1="200" y1="10" x2="200" y2="390" stroke="#1e3a5f" stroke-width="0.5" stroke-dasharray="6 4" />
    <line x1="10" y1="200" x2="390" y2="200" stroke="#1e3a5f" stroke-width="0.5" stroke-dasharray="6 4" />
    <text x="200" y="22" text-anchor="middle" fill="#3b6fa0" font-size="10" font-weight="600">N</text>

    <!-- Danger zone -->
    <ellipse
      cx={active.dangerZone.cx}
      cy={active.dangerZone.cy}
      rx={active.dangerZone.rx}
      ry={active.dangerZone.ry}
      transform="rotate({active.dangerZone.rotation}, {active.dangerZone.cx}, {active.dangerZone.cy})"
      fill="#ef4444"
      fill-opacity="0.1"
      stroke="#ef4444"
      stroke-width="1.5"
      stroke-dasharray="6 4"
      stroke-opacity="0.6"
    />
    <text
      x={active.dangerZone.cx}
      y={active.dangerZone.cy + 4}
      text-anchor="middle"
      fill="#ef4444"
      fill-opacity="0.7"
      font-size="8"
      font-weight="600"
    >RISK</text>

    <!-- Course lines with arrows -->
    {#each active.vessels as v}
      {@const end = courseLine(v)}
      {@const markerColor = v.role === 'give-way' ? 'red' : v.role === 'stand-on' ? 'green' : 'amber'}
      <line
        x1={v.x}
        y1={v.y}
        x2={end.x2}
        y2={end.y2}
        stroke={vesselColor(v.role)}
        stroke-width="2"
        stroke-dasharray="8 4"
        stroke-opacity="0.7"
        marker-end="url(#cs-arrow-{markerColor})"
      />
    {/each}

    <!-- Maneuver arc -->
    <path
      d={active.maneuver.path}
      fill="none"
      stroke="#06b6d4"
      stroke-width="2"
      stroke-dasharray="5 3"
      marker-end="url(#cs-arrow-cyan)"
    />
    <!-- Maneuver label -->
    {#each active.maneuver.label.split('\n') as line, li}
      <text
        x={active.maneuver.labelX}
        y={active.maneuver.labelY + li * 13}
        text-anchor="start"
        fill="#06b6d4"
        font-size="10"
        font-weight="600"
      >{line}</text>
    {/each}

    <!-- Vessels -->
    {#each active.vessels as v}
      {@const color = vesselColor(v.role)}
      <g transform="translate({v.x}, {v.y}) rotate({v.rotation})" filter={vesselGlow(v.role)}>
        <!-- Hull -->
        <path d="M0,-14 L6,8 L4,12 L-4,12 L-6,8 Z" fill={color} stroke="#fff" stroke-width="0.6" stroke-opacity="0.5" />
        <!-- Mast -->
        <line x1="0" y1="-12" x2="0" y2="8" stroke="#fff" stroke-width="1" stroke-opacity="0.5" />
        <!-- Sail -->
        <path d="M0,-12 Q8,-2 0,6" fill="none" stroke="#fff" stroke-width="1.2" stroke-opacity="0.6" stroke-linecap="round" />
      </g>
      <!-- Label -->
      <text
        x={v.x}
        y={v.y + (v.rotation === 0 ? 28 : v.rotation === 180 ? -24 : v.rotation === 90 ? -20 : 24)}
        text-anchor="middle"
        fill={color}
        font-size="10"
        font-weight="700"
      >{v.label}</text>
    {/each}

    <!-- Danger sector arc (red sector showing danger zone from own vessel perspective) -->
    {#if showDangerSector && activeIdx !== 0}
      {@const ownV = active.vessels.find(v => v.role === 'stand-on') ?? active.vessels[0]}
      {@const sectorR = 60}
      {@const startRad = ((ownV.rotation - 112.5) * Math.PI) / 180}
      {@const endRad = ((ownV.rotation + 10) * Math.PI) / 180}
      {@const sx = ownV.x + sectorR * Math.sin(startRad)}
      {@const sy = ownV.y - sectorR * Math.cos(startRad)}
      {@const ex = ownV.x + sectorR * Math.sin(endRad)}
      {@const ey = ownV.y - sectorR * Math.cos(endRad)}
      <path
        d="M{ownV.x},{ownV.y} L{sx},{sy} A{sectorR},{sectorR} 0 0,1 {ex},{ey} Z"
        fill="#ef4444"
        fill-opacity="0.08"
        stroke="#ef4444"
        stroke-width="1"
        stroke-dasharray="4 3"
        stroke-opacity="0.4"
      />
      <text x={ownV.x + 30 * Math.sin(((ownV.rotation - 50) * Math.PI) / 180)} y={ownV.y - 30 * Math.cos(((ownV.rotation - 50) * Math.PI) / 180)} fill="#ef4444" font-size="7" font-weight="600" opacity="0.7">DANGER</text>
    {/if}

    <!-- CPA indicator -->
    {#if activeIdx !== 0}
      <g transform="translate(300, 360)">
        <rect x="0" y="0" width="90" height="26" rx="5" fill="#0c1e3a" fill-opacity="0.9" stroke={cpaDistance < 2 ? '#ef4444' : cpaDistance < 5 ? '#f59e0b' : '#22c55e'} stroke-width="1" />
        <text x="10" y="12" fill="#94a3b8" font-size="6" font-weight="600">CPA</text>
        <text x="10" y="22" fill={cpaDistance < 2 ? '#ef4444' : cpaDistance < 5 ? '#f59e0b' : '#22c55e'} font-size="10" font-weight="700">{cpaDistance} cables</text>
      </g>
    {/if}

    <!-- Animate course alteration button in SVG -->
    {#if activeIdx !== 0}
      <g
        role="button"
        tabindex="0"
        onclick={animateCourseAlteration}
        onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); animateCourseAlteration(); } }}
        style="cursor: pointer;"
      >
        <rect x="10" y="360" width="100" height="26" rx="5" fill="#06b6d4" fill-opacity="0.15" stroke="#06b6d4" stroke-width="1" />
        <text x="60" y="377" text-anchor="middle" fill="#06b6d4" font-size="8" font-weight="600">{animatingCourseAlt ? 'Altering...' : 'Show Alteration'}</text>
      </g>
    {/if}

    <!-- Course alteration animation: give-way vessel turns starboard -->
    {#if animatingCourseAlt && activeIdx !== 0}
      {@const gw = active.vessels.find(v => v.role === 'give-way') ?? active.vessels[0]}
      {@const altRot = gw.rotation + 60 * courseAltProgress}
      {@const altRad = (altRot * Math.PI) / 180}
      {@const altLen = 50 * courseAltProgress}
      {@const altX = gw.x + Math.sin(altRad) * altLen}
      {@const altY = gw.y - Math.cos(altRad) * altLen}
      <g transform="translate({altX}, {altY}) rotate({altRot})" opacity={0.6}>
        <path d="M0,-14 L6,8 L4,12 L-4,12 L-6,8 Z" fill="#06b6d4" stroke="#fff" stroke-width="0.6" stroke-opacity="0.5" />
        <line x1="0" y1="-12" x2="0" y2="8" stroke="#fff" stroke-width="1" stroke-opacity="0.5" />
      </g>
    {/if}

    <!-- Legend -->
    <g transform="translate(120, 12)">
      <rect x="-4" y="-4" width="170" height="34" rx="6" fill="#0c1e3a" fill-opacity="0.85" stroke="#1e3a5f" stroke-width="0.5" />
      <circle cx="8" cy="6" r="4" fill="#22c55e" />
      <text x="18" y="9" fill="#94a3b8" font-size="9">Stand-On (maintains course)</text>
      <circle cx="8" cy="22" r="4" fill="#ef4444" />
      <text x="18" y="25" fill="#94a3b8" font-size="9">Give-Way (must act)</text>
    </g>
  </svg>

  <!-- Approach angle slider and controls -->
  <div class="max-w-[480px] mx-auto space-y-3">
    <div class="flex items-center justify-between text-sm">
      <span class="text-neutral-600 dark:text-neutral-400">Approach Bearing</span>
      <span class="font-bold text-ocean-500">{approachAngle}°</span>
    </div>
    <input
      type="range"
      min="0"
      max="360"
      step="5"
      bind:value={approachAngle}
      class="w-full h-2 rounded-full appearance-none cursor-pointer bg-gradient-to-r from-ocean-400 via-aqua-500 to-ocean-400
        [&::-webkit-slider-thumb]:appearance-none [&::-webkit-slider-thumb]:w-5 [&::-webkit-slider-thumb]:h-5 [&::-webkit-slider-thumb]:rounded-full [&::-webkit-slider-thumb]:bg-gradient-to-br [&::-webkit-slider-thumb]:from-ocean-400 [&::-webkit-slider-thumb]:to-aqua-500 [&::-webkit-slider-thumb]:shadow-md [&::-webkit-slider-thumb]:cursor-grab [&::-webkit-slider-thumb]:border-2 [&::-webkit-slider-thumb]:border-white
        [&::-moz-range-thumb]:w-5 [&::-moz-range-thumb]:h-5 [&::-moz-range-thumb]:rounded-full [&::-moz-range-thumb]:bg-gradient-to-br [&::-moz-range-thumb]:from-ocean-400 [&::-moz-range-thumb]:to-aqua-500 [&::-moz-range-thumb]:shadow-md [&::-moz-range-thumb]:cursor-grab [&::-moz-range-thumb]:border-2 [&::-moz-range-thumb]:border-white"
      aria-label="Adjust approach bearing"
    />
    <div class="flex justify-between text-xs text-neutral-500">
      <span>0° (N)</span><span>90° (E)</span><span>180° (S)</span><span>270° (W)</span><span>360°</span>
    </div>
    <div class="flex items-center gap-3">
      <button
        type="button"
        onclick={() => showDangerSector = !showDangerSector}
        class="px-3 py-1.5 text-xs font-medium rounded-lg border transition-colors
          {showDangerSector ? 'border-red-500 bg-red-500/10 text-red-400' : 'border-neutral-300 dark:border-neutral-700 text-neutral-500'}"
      >
        {showDangerSector ? 'Danger Sector: ON' : 'Danger Sector: OFF'}
      </button>
      {#if activeIdx !== 0}
        <div class="text-sm">
          <span class="text-neutral-500 dark:text-neutral-400">CPA:</span>
          <span class="font-bold ml-1" style="color: {cpaDistance < 2 ? '#ef4444' : cpaDistance < 5 ? '#f59e0b' : '#22c55e'}">{cpaDistance} cables</span>
        </div>
      {/if}
    </div>
  </div>

  <!-- Rule citation -->
  <div class="max-w-[480px] mx-auto space-y-2">
    <div class="text-center">
      <p class="text-sm font-semibold text-ocean-600 dark:text-ocean-400">
        {active.rule}
      </p>
      <p class="text-xs text-neutral-500 dark:text-neutral-400 mt-1">
        International Regulations for Preventing Collisions at Sea (COLREGS) -- Rule {active.ruleNumber}
      </p>
    </div>
    <div class="flex items-start gap-2 p-3 rounded-lg bg-ocean-50 dark:bg-ocean-950/20 border border-ocean-200 dark:border-ocean-900">
      <span class="text-ocean-600 dark:text-ocean-400 font-bold text-sm flex-shrink-0">Note:</span>
      <span class="text-sm text-ocean-800 dark:text-ocean-300">
        These COLREGS rules apply to power-driven vessels. For two sailing vessels meeting, Rule 12 applies instead:
        port tack gives way to starboard tack; windward boat gives way when on the same tack.
      </span>
    </div>
  </div>
</figure>
