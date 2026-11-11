<script lang="ts">
  /**
   * Vessel Lights at Night — COLREGS Navigation Light Reference
   *
   * Dark-background SVG showing correct light configurations for
   * different vessel types. Lights rendered as glowing circles with
   * sector arcs showing visibility angles. Toggle between power
   * vessel underway, sailing vessel, anchored, fishing with gear out,
   * trawling, vessel restricted in ability to maneuver, NUC, and
   * vessel aground.
   */

  type VesselType = 'power' | 'sailing' | 'anchored' | 'fishing_gear' | 'trawling' | 'ram' | 'nuc' | 'aground';

  interface Light {
    /** Position relative to vessel center (0,0 = center of diagram) */
    x: number;
    y: number;
    color: string;
    glowColor: string;
    label: string;
    /** Visibility arc in degrees (0 = no arc drawn) */
    arcDeg: number;
    /** Facing direction of the arc center in degrees (0 = ahead) */
    arcFacing: number;
    /** Whether this is an all-round light (360 deg) */
    allRound: boolean;
  }

  interface VesselConfig {
    key: VesselType;
    title: string;
    shortTitle: string;
    rule: string;
    explanation: string;
    lights: Light[];
    hullColor: string;
  }

  const CX = 200;
  const CY = 200;

  const VESSELS: VesselConfig[] = [
    {
      key: 'power',
      title: 'Power-Driven Vessel Underway',
      shortTitle: 'Power Vessel',
      rule: 'Rule 23: Masthead light(s), sidelights, sternlight',
      explanation: 'A power-driven vessel underway must show a white masthead light (225\u00b0 forward arc), red and green sidelights (112.5\u00b0 each), and a white sternlight (135\u00b0 aft arc). Vessels over 50m show a second, higher masthead light aft. Minimum visibility ranges: masthead 6nm (50m+), 5nm (20-50m), 3nm (12-20m); sidelights 3nm (50m+), 2nm (12-50m); sternlight 3nm (50m+), 2nm (12-50m).',
      hullColor: '#475569',
      lights: [
        { x: 0, y: -60, color: '#ffffff', glowColor: '#ffffff', label: 'Masthead (225\u00b0)', arcDeg: 225, arcFacing: 0, allRound: false },
        { x: -20, y: -10, color: '#ef4444', glowColor: '#ff6b6b', label: 'Port (112.5\u00b0)', arcDeg: 112.5, arcFacing: -56.25, allRound: false },
        { x: 20, y: -10, color: '#22c55e', glowColor: '#4ade80', label: 'Starboard (112.5\u00b0)', arcDeg: 112.5, arcFacing: 56.25, allRound: false },
        { x: 0, y: 50, color: '#ffffff', glowColor: '#ffffff', label: 'Stern (135\u00b0)', arcDeg: 135, arcFacing: 180, allRound: false },
      ]
    },
    {
      key: 'sailing',
      title: 'Sailing Vessel Underway',
      shortTitle: 'Sailing Vessel',
      rule: 'Rule 25: Sidelights and sternlight (no masthead light)',
      explanation: 'A sailing vessel underway shows red and green sidelights plus a white sternlight, but NO masthead light. Under 20m, sidelights may be combined in one lantern at the masthead. Optional: red-over-green all-round lights at the masthead.',
      hullColor: '#475569',
      lights: [
        { x: -20, y: -10, color: '#ef4444', glowColor: '#ff6b6b', label: 'Port (112.5\u00b0)', arcDeg: 112.5, arcFacing: -56.25, allRound: false },
        { x: 20, y: -10, color: '#22c55e', glowColor: '#4ade80', label: 'Starboard (112.5\u00b0)', arcDeg: 112.5, arcFacing: 56.25, allRound: false },
        { x: 0, y: 50, color: '#ffffff', glowColor: '#ffffff', label: 'Stern (135\u00b0)', arcDeg: 135, arcFacing: 180, allRound: false },
      ]
    },
    {
      key: 'anchored',
      title: 'Vessel at Anchor',
      shortTitle: 'Anchored',
      rule: 'Rule 30: All-round white light (fore); second aft if \u226550m',
      explanation: 'An anchored vessel shows one all-round white light in the fore part. If 50m or more, a second all-round white light near the stern, lower than the forward light. No sidelights or sternlight. Also displays an anchor ball (day shape).',
      hullColor: '#374151',
      lights: [
        { x: 0, y: -50, color: '#ffffff', glowColor: '#ffffff', label: 'All-round White (Fore)', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: 30, color: '#ffffff', glowColor: '#e2e8f0', label: 'All-round White (Aft, if \u226550m)', arcDeg: 360, arcFacing: 0, allRound: true },
      ]
    },
    {
      key: 'fishing_gear',
      title: 'Fishing Vessel with Gear Out (not trawling)',
      shortTitle: 'Fishing (Gear)',
      rule: 'Rule 26(c): All-round red over white, sidelights/sternlight when making way',
      explanation: 'A vessel fishing other than trawling (nets, lines, gear extending more than 150m) shows all-round red over all-round white. Sidelights and sternlight are shown if making way. The red light warns other vessels of deployed gear.',
      hullColor: '#475569',
      lights: [
        { x: 0, y: -70, color: '#ef4444', glowColor: '#ff6b6b', label: 'All-round Red', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: -40, color: '#ffffff', glowColor: '#ffffff', label: 'All-round White', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: -20, y: -10, color: '#ef4444', glowColor: '#ff6b6b', label: 'Port', arcDeg: 112.5, arcFacing: -56.25, allRound: false },
        { x: 20, y: -10, color: '#22c55e', glowColor: '#4ade80', label: 'Starboard', arcDeg: 112.5, arcFacing: 56.25, allRound: false },
        { x: 0, y: 50, color: '#ffffff', glowColor: '#ffffff', label: 'Stern', arcDeg: 135, arcFacing: 180, allRound: false },
      ]
    },
    {
      key: 'trawling',
      title: 'Vessel Engaged in Trawling',
      shortTitle: 'Trawling',
      rule: 'Rule 26(b): All-round green over white, sidelights/sternlight when making way',
      explanation: 'A trawling vessel drags a dredge net or other apparatus through the water. It shows all-round green over all-round white. Plus sidelights and sternlight if making way. The green-over-white distinguishes trawling from other fishing methods.',
      hullColor: '#475569',
      lights: [
        { x: 0, y: -70, color: '#22c55e', glowColor: '#4ade80', label: 'All-round Green', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: -40, color: '#ffffff', glowColor: '#ffffff', label: 'All-round White', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: -20, y: -10, color: '#ef4444', glowColor: '#ff6b6b', label: 'Port', arcDeg: 112.5, arcFacing: -56.25, allRound: false },
        { x: 20, y: -10, color: '#22c55e', glowColor: '#4ade80', label: 'Starboard', arcDeg: 112.5, arcFacing: 56.25, allRound: false },
        { x: 0, y: 50, color: '#ffffff', glowColor: '#ffffff', label: 'Stern', arcDeg: 135, arcFacing: 180, allRound: false },
      ]
    },
    {
      key: 'ram',
      title: 'Restricted in Ability to Maneuver',
      shortTitle: 'RAM',
      rule: 'Rule 27(b): Red-white-red vertical all-round lights',
      explanation: 'A vessel restricted in her ability to maneuver (e.g. laying cable, dredging, diving operations) shows three all-round lights vertically: red-white-red. Plus normal steaming lights (masthead, sidelights, sternlight) if making way.',
      hullColor: '#475569',
      lights: [
        { x: 0, y: -80, color: '#ef4444', glowColor: '#ff6b6b', label: 'All-round Red', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: -50, color: '#ffffff', glowColor: '#ffffff', label: 'All-round White', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: -20, color: '#ef4444', glowColor: '#ff6b6b', label: 'All-round Red', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: -20, y: 10, color: '#ef4444', glowColor: '#ff6b6b', label: 'Port', arcDeg: 112.5, arcFacing: -56.25, allRound: false },
        { x: 20, y: 10, color: '#22c55e', glowColor: '#4ade80', label: 'Starboard', arcDeg: 112.5, arcFacing: 56.25, allRound: false },
        { x: 0, y: 50, color: '#ffffff', glowColor: '#ffffff', label: 'Stern', arcDeg: 135, arcFacing: 180, allRound: false },
      ]
    },
    {
      key: 'nuc',
      title: 'Not Under Command',
      shortTitle: 'NUC',
      rule: 'Rule 27(a): Two all-round red lights, sidelights and sternlight when making way',
      explanation: 'A vessel not under command (unable to maneuver as required by the rules due to exceptional circumstances, e.g. engine/steering failure) shows two all-round red lights vertically. Plus sidelights and a sternlight if making way through the water, but NO masthead light.',
      hullColor: '#475569',
      lights: [
        { x: 0, y: -70, color: '#ef4444', glowColor: '#ff6b6b', label: 'All-round Red', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: -40, color: '#ef4444', glowColor: '#ff6b6b', label: 'All-round Red', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: -20, y: -10, color: '#ef4444', glowColor: '#ff6b6b', label: 'Port (112.5\u00b0)', arcDeg: 112.5, arcFacing: -56.25, allRound: false },
        { x: 20, y: -10, color: '#22c55e', glowColor: '#4ade80', label: 'Starboard (112.5\u00b0)', arcDeg: 112.5, arcFacing: 56.25, allRound: false },
        { x: 0, y: 50, color: '#ffffff', glowColor: '#ffffff', label: 'Stern (135\u00b0)', arcDeg: 135, arcFacing: 180, allRound: false },
      ]
    },
    {
      key: 'aground',
      title: 'Vessel Aground',
      shortTitle: 'Aground',
      rule: 'Rule 30(d): Anchor lights + two all-round red lights vertically',
      explanation: 'A vessel aground shows the normal anchor lights (all-round white fore and aft) PLUS two all-round red lights arranged vertically. This warns other vessels that the grounded vessel is an obstruction and cannot move.',
      hullColor: '#374151',
      lights: [
        { x: 0, y: -80, color: '#ef4444', glowColor: '#ff6b6b', label: 'All-round Red', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: -55, color: '#ef4444', glowColor: '#ff6b6b', label: 'All-round Red', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: -30, color: '#ffffff', glowColor: '#ffffff', label: 'All-round White (Fore)', arcDeg: 360, arcFacing: 0, allRound: true },
        { x: 0, y: 30, color: '#ffffff', glowColor: '#e2e8f0', label: 'All-round White (Aft)', arcDeg: 360, arcFacing: 0, allRound: true },
      ]
    },
  ];

  let activeIdx = $state(0);
  const active = $derived(VESSELS[activeIdx]);

  /**
   * Generate an SVG arc path for a sector centered on (lx, ly).
   * arcFacing = center angle (0 = up/ahead), arcDeg = total width.
   */
  function sectorArc(lx: number, ly: number, arcFacing: number, arcDeg: number, radius: number): string {
    if (arcDeg >= 360) {
      // Full circle
      return `M ${lx - radius},${ly} A ${radius},${radius} 0 1,1 ${lx + radius},${ly} A ${radius},${radius} 0 1,1 ${lx - radius},${ly}`;
    }
    const halfArc = arcDeg / 2;
    const startAngle = arcFacing - halfArc - 90; // -90 because SVG 0 is east
    const endAngle = arcFacing + halfArc - 90;
    const startRad = (startAngle * Math.PI) / 180;
    const endRad = (endAngle * Math.PI) / 180;
    const sx = lx + radius * Math.cos(startRad);
    const sy = ly + radius * Math.sin(startRad);
    const ex = lx + radius * Math.cos(endRad);
    const ey = ly + radius * Math.sin(endRad);
    const largeArc = arcDeg > 180 ? 1 : 0;
    return `M ${lx},${ly} L ${sx},${sy} A ${radius},${radius} 0 ${largeArc},1 ${ex},${ey} Z`;
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-neutral-950 p-4 sm:p-6 space-y-4">
  <!-- Vessel type tabs -->
  <div class="flex flex-wrap gap-2 justify-center">
    {#each VESSELS as vc, i}
      <button
        type="button"
        onclick={() => (activeIdx = i)}
        class="px-3 py-1.5 rounded-full text-xs font-medium transition-all duration-200
          {activeIdx === i
            ? 'bg-ocean-600 text-white shadow-md shadow-ocean-600/30'
            : 'bg-neutral-800 text-neutral-400 hover:bg-neutral-700 hover:text-neutral-300'}"
      >
        {vc.shortTitle}
      </button>
    {/each}
  </div>

  <p class="text-xs text-neutral-500 text-center">
    Select a vessel type to see its required navigation light configuration
  </p>

  <!-- SVG night scene -->
  <svg viewBox="0 0 400 400" class="w-full max-w-[480px] mx-auto" role="img"
       aria-label="Navigation lights for {active.title}">
    <defs>
      <!-- Glow filter for lights -->
      <filter id="vl-glow-white" x="-200%" y="-200%" width="500%" height="500%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="6" result="blur" />
        <feFlood flood-color="#ffffff" flood-opacity="0.5" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
      <filter id="vl-glow-red" x="-200%" y="-200%" width="500%" height="500%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="6" result="blur" />
        <feFlood flood-color="#ef4444" flood-opacity="0.6" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
      <filter id="vl-glow-green" x="-200%" y="-200%" width="500%" height="500%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="6" result="blur" />
        <feFlood flood-color="#22c55e" flood-opacity="0.6" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
      <filter id="vl-glow-yellow" x="-200%" y="-200%" width="500%" height="500%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="6" result="blur" />
        <feFlood flood-color="#eab308" flood-opacity="0.6" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>

      <!-- Star field effect -->
      <radialGradient id="vl-sky" cx="50%" cy="20%" r="60%">
        <stop offset="0%" stop-color="#0a0f1e" />
        <stop offset="100%" stop-color="#020408" />
      </radialGradient>

      <!-- Water gradient -->
      <linearGradient id="vl-water" x1="0" y1="0.65" x2="0" y2="1">
        <stop offset="0%" stop-color="#071428" />
        <stop offset="100%" stop-color="#030a14" />
      </linearGradient>
    </defs>

    <!-- Night sky -->
    <rect x="0" y="0" width="400" height="250" fill="url(#vl-sky)" />

    <!-- Stars -->
    {#each [
      [32, 25], [85, 55], [140, 18], [220, 42], [310, 28], [365, 60],
      [50, 90], [175, 70], [260, 95], [340, 15], [390, 80], [15, 65]
    ] as [sx, sy]}
      <circle cx={sx} cy={sy} r="0.8" fill="#cbd5e1" opacity="0.6" />
    {/each}

    <!-- Horizon line -->
    <line x1="0" y1="250" x2="400" y2="250" stroke="#1e3a5f" stroke-width="1" opacity="0.6" />

    <!-- Water -->
    <rect x="0" y="250" width="400" height="150" fill="url(#vl-water)" />

    <!-- Water ripples -->
    {#each [[80, 280], [200, 300], [320, 270], [150, 350], [300, 340]] as [wx, wy]}
      <path d="M {wx - 20},{wy} Q {wx},{wy - 3} {wx + 20},{wy}" fill="none" stroke="#1e3a5f" stroke-width="0.5" opacity="0.4" />
    {/each}

    <!-- Vessel hull silhouette -->
    <g transform="translate({CX}, 260)">
      <!-- Hull -->
      <path d="M-30,0 L-35,18 L-28,25 L28,25 L35,18 L30,0 Z" fill={active.hullColor} stroke="#1e3a5f" stroke-width="0.8" />
      <!-- Superstructure -->
      <rect x="-12" y="-15" width="24" height="15" rx="2" fill="#374151" stroke="#1e3a5f" stroke-width="0.5" />
      <!-- Mast -->
      <line x1="0" y1="-15" x2="0" y2="-100" stroke="#4b5563" stroke-width="1.5" />
      {#if active.key === 'sailing'}
        <!-- Sail outline for sailing vessel -->
        <path d="M0,-95 Q20,-50 0,-10" fill="none" stroke="#4b5563" stroke-width="1" />
      {/if}
      {#if active.key === 'aground'}
        <!-- Ground/rocks beneath hull -->
        <path d="M-40,26 Q-30,30 -15,28 Q0,32 15,28 Q30,30 40,26" fill="#78716c" fill-opacity="0.4" stroke="#a8a29e" stroke-width="0.5" />
      {/if}
    </g>

    <!-- Lights with sector arcs and glow -->
    {#each active.lights as light}
      {@const lx = CX + light.x}
      {@const ly = 260 + light.y}
      {@const filterKey = light.color === '#ef4444' ? 'vl-glow-red' : light.color === '#22c55e' ? 'vl-glow-green' : light.color === '#eab308' ? 'vl-glow-yellow' : 'vl-glow-white'}

      <!-- Sector arc (visibility angle) -->
      {#if light.arcDeg > 0}
        <path
          d={sectorArc(lx, ly, light.arcFacing, light.arcDeg, 45)}
          fill={light.color}
          fill-opacity="0.08"
          stroke={light.color}
          stroke-width="0.5"
          stroke-opacity="0.3"
        />
      {/if}

      <!-- Light point with glow -->
      <circle cx={lx} cy={ly} r="5" fill={light.color} filter="url(#{filterKey})" />

      <!-- Bright center -->
      <circle cx={lx} cy={ly} r="2.5" fill="white" opacity="0.8" />
    {/each}

    <!-- Light labels -->
    {#each active.lights as light, idx}
      {@const lx = CX + light.x}
      {@const ly = 260 + light.y}
      {@const labelOffset = light.x < 0 ? -55 : light.x > 0 ? 55 : (idx % 2 === 0 ? -55 : 55)}
      {@const textAnchor = labelOffset < 0 ? 'end' : 'start'}

      <!-- Connector line -->
      <line
        x1={lx + (labelOffset < 0 ? -6 : 6)}
        y1={ly}
        x2={lx + labelOffset * 0.7}
        y2={ly}
        stroke={light.color}
        stroke-width="0.5"
        stroke-opacity="0.5"
        stroke-dasharray="2 2"
      />
      <text
        x={lx + labelOffset}
        y={ly + 3}
        text-anchor={textAnchor}
        fill={light.color}
        font-size="8"
        font-weight="600"
        opacity="0.9"
      >{light.label}</text>
    {/each}

    <!-- "Ahead" direction indicator -->
    <text x={CX} y="135" text-anchor="middle" fill="#64748b" font-size="9" font-weight="600" letter-spacing="0.1em">AHEAD</text>
    <line x1={CX} y1="140" x2={CX} y2="155" stroke="#64748b" stroke-width="1" opacity="0.5" />
  </svg>

  <!-- Rule citation and explanation -->
  <div class="text-center px-4 space-y-2">
    <p class="text-sm font-semibold text-ocean-400">{active.rule}</p>
    <p class="text-xs text-neutral-400 leading-relaxed max-w-[480px] mx-auto">
      {active.explanation}
    </p>
    <p class="text-xs text-neutral-600 mt-1">
      Lights must be displayed from sunset to sunrise and in restricted visibility.
    </p>
  </div>
</figure>
