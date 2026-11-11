<script lang="ts">
  /**
   * Fire Extinguisher Class Diagram
   *
   * Grid showing fire classes (A, B, C, K) with icons, color codes,
   * compatible extinguisher types, and "DO NOT USE" warnings.
   * Click a class to see details.
   */

  let selectedClass = $state<string | null>(null);
  let selectedScenario = $state<string | null>(null);

  interface FireScenario {
    id: string;
    name: string;
    description: string;
    correctClass: string;
    correctExtinguisher: string;
    wrongChoices: { name: string; reason: string }[];
    steps: string[];
  }

  const FIRE_SCENARIOS: FireScenario[] = [
    {
      id: 'galley-grease',
      name: 'Galley Grease Fire',
      description: 'Cooking oil has caught fire in a pan on the stove.',
      correctClass: 'K',
      correctExtinguisher: 'Wet Chemical (K-class) or Fire Blanket',
      wrongChoices: [
        { name: 'Water', reason: 'Causes explosive steam flash -- burning oil sprays everywhere' },
        { name: 'CO2', reason: 'Blast of gas can splash burning oil out of the pan' },
        { name: 'Dry Chemical', reason: 'Can splash oil and does not cool below re-ignition temp' },
      ],
      steps: ['Turn off stove immediately', 'Cover pan with lid or fire blanket', 'If no lid, use wet chemical extinguisher', 'NEVER move a burning pan', 'Ventilate after fire is out'],
    },
    {
      id: 'engine-diesel',
      name: 'Engine Room Diesel Fire',
      description: 'Diesel fuel has ignited in the engine compartment.',
      correctClass: 'B',
      correctExtinguisher: 'CO2 or Dry Chemical (BC/ABC)',
      wrongChoices: [
        { name: 'Water', reason: 'Spreads burning diesel and can cause explosive splashing' },
      ],
      steps: ['Close fuel valves immediately', 'Seal engine room vents and hatches', 'Use fixed fire suppression system if available', 'If using portable, aim at base of flames', 'Do NOT open engine room until confirmed out'],
    },
    {
      id: 'electrical-panel',
      name: 'Electrical Panel Fire',
      description: 'Sparks and flames from the main electrical panel.',
      correctClass: 'C',
      correctExtinguisher: 'CO2 or Dry Chemical (BC/ABC)',
      wrongChoices: [
        { name: 'Water', reason: 'Conducts electricity -- risk of electrocution' },
        { name: 'Foam', reason: 'Foam conducts electricity -- electrocution hazard' },
      ],
      steps: ['Disconnect shore power NOW', 'Switch off battery banks at master switch', 'Once de-energized, fire becomes Class A', 'Use CO2 or dry chemical extinguisher', 'Check for smoldering behind panel'],
    },
    {
      id: 'fabric-cushion',
      name: 'Cabin Fabric/Cushion Fire',
      description: 'Seat cushions or curtains have caught fire in the cabin.',
      correctClass: 'A',
      correctExtinguisher: 'Water, Foam, or ABC Dry Chemical',
      wrongChoices: [],
      steps: ['Get all crew on deck first', 'Use water or foam to extinguish', 'Soak surrounding materials to prevent spread', 'Ventilate heavily -- toxic fumes', 'Check for hidden smoldering in foam'],
    },
  ];

  const activeScenario = $derived(selectedScenario ? FIRE_SCENARIOS.find(s => s.id === selectedScenario) : null);

  interface ExtinguisherType {
    name: string;
    color: string;
  }

  interface FireClass {
    letter: string;
    name: string;
    description: string;
    examples: string[];
    color: string;
    colorBg: string;
    iconType: 'wood' | 'fuel' | 'electrical' | 'cooking';
    useTypes: ExtinguisherType[];
    neverUse: string[];
    neverUseReason: string;
    marineNotes: string;
  }

  const FIRE_CLASSES: FireClass[] = [
    {
      letter: 'A',
      name: 'Ordinary Combustibles',
      description: 'Solid materials that leave ash when burned.',
      examples: ['Wood', 'Paper', 'Fabric', 'Fiberglass', 'Rope'],
      color: '#22c55e',
      colorBg: 'rgba(34, 197, 94, 0.1)',
      iconType: 'wood',
      useTypes: [
        { name: 'Water', color: '#3b82f6' },
        { name: 'Foam (AFFF)', color: '#a78bfa' },
        { name: 'ABC Dry Chemical', color: '#fbbf24' },
      ],
      neverUse: [],
      neverUseReason: '',
      marineNotes: 'Common in cabin fires. Check for smoldering after extinguishing. Ensure ventilation.',
    },
    {
      letter: 'B',
      name: 'Flammable Liquids',
      description: 'Liquid fuels, oils, and solvents.',
      examples: ['Diesel fuel', 'Gasoline', 'Engine oil', 'Solvents', 'Fiberglass resin'],
      color: '#ef4444',
      colorBg: 'rgba(239, 68, 68, 0.1)',
      iconType: 'fuel',
      useTypes: [
        { name: 'CO2', color: '#94a3b8' },
        { name: 'Dry Chemical (BC/ABC)', color: '#fbbf24' },
        { name: 'Foam (AFFF)', color: '#a78bfa' },
      ],
      neverUse: ['Water'],
      neverUseReason: 'Water spreads burning liquid and can cause explosive splashing.',
      marineNotes: 'Engine room fires are most common. Close fuel valves. Use fixed suppression system (clean agent or CO2) if available. Seal engine room vents.',
    },
    {
      letter: 'C',
      name: 'Electrical',
      description: 'Energized electrical equipment and wiring.',
      examples: ['Shore power connections', 'Battery banks', 'Electronics', 'Wiring', 'Inverters'],
      color: '#3b82f6',
      colorBg: 'rgba(59, 130, 246, 0.1)',
      iconType: 'electrical',
      useTypes: [
        { name: 'CO2', color: '#94a3b8' },
        { name: 'Dry Chemical (BC/ABC)', color: '#fbbf24' },
      ],
      neverUse: ['Water', 'Foam'],
      neverUseReason: 'Water and foam conduct electricity — risk of electrocution.',
      marineNotes: 'Disconnect shore power and switch off battery banks FIRST. If power is removed, fire becomes Class A. Lithium battery fires require special handling.',
    },
    {
      letter: 'K',
      name: 'Cooking Oil / Grease',
      description: 'Cooking oils and fats at high temperature.',
      examples: ['Cooking oil', 'Animal fats', 'Vegetable oils', 'Grease in galley'],
      color: '#a855f7',
      colorBg: 'rgba(168, 85, 247, 0.1)',
      iconType: 'cooking',
      useTypes: [
        { name: 'Wet Chemical (K-class)', color: '#a855f7' },
        { name: 'Fire blanket', color: '#78716c' },
      ],
      neverUse: ['Water', 'CO2', 'Dry Chemical'],
      neverUseReason: 'Water causes explosive steam and splashing of burning oil. CO2 and dry chemical can splash oil out of the pan.',
      marineNotes: 'Galley fires. Smother with a lid or fire blanket first. Turn off stove. Never move a burning pan. Wet chemical extinguishers are ideal but rare on small boats.',
    },
  ];

  const selected = $derived(selectedClass ? FIRE_CLASSES.find((c) => c.letter === selectedClass)! : null);
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — click a fire class to see compatible extinguisher types and warnings
  </div>

  <svg viewBox="0 0 600 360" class="w-full max-w-[680px] mx-auto" role="img" aria-label="Fire classification diagram showing classes A, B, C, and K with extinguisher compatibility">
    <defs>
      <filter id="fe-glow">
        <feGaussianBlur stdDeviation="2" result="coloredBlur"/>
        <feMerge>
          <feMergeNode in="coloredBlur"/>
          <feMergeNode in="SourceGraphic"/>
        </feMerge>
      </filter>
    </defs>

    <!-- Background -->
    <rect x="0" y="0" width="600" height="360" rx="8" fill="#0f172a" />

    <!-- Title -->
    <text x="300" y="24" fill="#e2e8f0" font-size="13" font-weight="700" text-anchor="middle" letter-spacing="0.05em">
      MARINE FIRE CLASSES &amp; EXTINGUISHER TYPES
    </text>
    <text x="300" y="38" fill="#94a3b8" font-size="8" text-anchor="middle">
      Click a class to see what to use — and what NEVER to use
    </text>

    <!-- Four fire class columns -->
    {#each FIRE_CLASSES as fc, i}
      {@const cx = 80 + i * 150}
      {@const cy = 130}
      <g
        role="button"
        tabindex="0"
        onclick={() => selectedClass = selectedClass === fc.letter ? null : fc.letter}
        onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); selectedClass = selectedClass === fc.letter ? null : fc.letter; } }}
        style="cursor: pointer;"
        opacity={selectedClass && selectedClass !== fc.letter ? 0.3 : 1}
      >
        <!-- Class badge (diamond shape) -->
        <g transform="translate({cx}, {cy - 40})">
          <!-- Diamond background -->
          <polygon points="0,-30 30,0 0,30 -30,0" fill={fc.color} fill-opacity="0.15" stroke={fc.color} stroke-width="2" />
          <!-- Letter -->
          <text x="0" y="8" fill={fc.color} font-size="28" font-weight="800" text-anchor="middle">{fc.letter}</text>
        </g>

        <!-- Fire icon below diamond -->
        <g transform="translate({cx}, {cy + 10})">
          {#if fc.iconType === 'wood'}
            <!-- Wood/combustible icon -->
            <rect x="-10" y="0" width="20" height="14" rx="1" fill="#78553a" stroke="#5a3d28" stroke-width="0.8" />
            <line x1="-8" y1="4" x2="8" y2="4" stroke="#5a3d28" stroke-width="0.5" />
            <line x1="-8" y1="8" x2="8" y2="8" stroke="#5a3d28" stroke-width="0.5" />
            <!-- Flame on top -->
            <path d="M0,-2 Q5,-10 2,-18 Q8,-12 6,-6 Q4,-2 0,-2" fill="#f97316" opacity="0.7" />
            <path d="M0,-2 Q-3,-8 -1,-14 Q-6,-10 -4,-5 Q-2,-2 0,-2" fill="#fbbf24" opacity="0.6" />
          {:else if fc.iconType === 'fuel'}
            <!-- Fuel canister icon -->
            <rect x="-8" y="-4" width="16" height="20" rx="2" fill="#64748b" stroke="#94a3b8" stroke-width="0.8" />
            <rect x="-4" y="-8" width="8" height="5" rx="1" fill="#64748b" stroke="#94a3b8" stroke-width="0.8" />
            <!-- Flame -->
            <path d="M0,-10 Q6,-20 2,-28 Q10,-20 6,-12 Q3,-8 0,-10" fill="#ef4444" opacity="0.8" />
          {:else if fc.iconType === 'electrical'}
            <!-- Lightning bolt icon -->
            <path d="M4,-22 L-4,-4 L2,-4 L-4,10 L8,-6 L2,-6 Z" fill="#3b82f6" opacity="0.8" stroke="#60a5fa" stroke-width="0.5" />
            <!-- Sparks -->
            <circle cx="10" cy="-10" r="1" fill="#60a5fa" opacity="0.5" />
            <circle cx="-8" cy="2" r="1" fill="#60a5fa" opacity="0.5" />
          {:else}
            <!-- Cooking pan with flame -->
            <ellipse cx="0" cy="8" rx="14" ry="5" fill="#475569" stroke="#64748b" stroke-width="0.8" />
            <line x1="14" y1="8" x2="22" y2="6" stroke="#64748b" stroke-width="2" stroke-linecap="round" />
            <!-- Grease flame -->
            <path d="M-4,2 Q0,-10 4,2" fill="#a855f7" opacity="0.6" />
            <path d="M-6,2 Q0,-16 6,2" fill="#a855f7" opacity="0.3" />
          {/if}
        </g>

        <!-- Class name -->
        <text x={cx} y={cy + 38} fill={fc.color} font-size="9" font-weight="700" text-anchor="middle">{fc.name}</text>

        <!-- Examples (compact list) -->
        <text x={cx} y={cy + 52} fill="#94a3b8" font-size="6" text-anchor="middle">{fc.examples.slice(0, 3).join(' / ')}</text>

        <!-- Compatible extinguisher icons -->
        <g transform="translate({cx}, {cy + 72})">
          <text x="0" y="0" fill="#64748b" font-size="5.5" text-anchor="middle" font-weight="600">USE:</text>
          {#each fc.useTypes as ext, j}
            <g transform="translate({(j - (fc.useTypes.length - 1) / 2) * 28}, 10)">
              <!-- Small extinguisher icon -->
              <rect x="-5" y="0" width="10" height="18" rx="2" fill={ext.color} fill-opacity="0.3" stroke={ext.color} stroke-width="0.8" />
              <rect x="-3" y="-3" width="6" height="4" rx="1" fill={ext.color} fill-opacity="0.5" />
              <text x="0" y="34" fill={ext.color} font-size="4.5" text-anchor="middle" font-weight="500">{ext.name}</text>
            </g>
          {/each}
        </g>

        <!-- NEVER USE warning -->
        {#if fc.neverUse.length > 0}
          <g transform="translate({cx}, {cy + 130})">
            <text x="0" y="0" fill="#ef4444" font-size="5.5" text-anchor="middle" font-weight="700">NEVER:</text>
            <text x="0" y="10" fill="#f87171" font-size="5.5" text-anchor="middle">{fc.neverUse.join(', ')}</text>
            <!-- X marks -->
            {#each fc.neverUse as _, nj}
              <g transform="translate({(nj - (fc.neverUse.length - 1) / 2) * 26}, 18)">
                <circle cx="0" cy="0" r="5" fill="#ef4444" fill-opacity="0.2" stroke="#ef4444" stroke-width="0.8" />
                <line x1="-2.5" y1="-2.5" x2="2.5" y2="2.5" stroke="#ef4444" stroke-width="1.2" />
                <line x1="2.5" y1="-2.5" x2="-2.5" y2="2.5" stroke="#ef4444" stroke-width="1.2" />
              </g>
            {/each}
          </g>
        {:else}
          <g transform="translate({cx}, {cy + 130})">
            <text x="0" y="0" fill="#4ade80" font-size="5.5" text-anchor="middle" font-weight="600">All common types OK</text>
          </g>
        {/if}
      </g>
    {/each}

    <!-- Bottom: Extinguisher type legend -->
    <g transform="translate(30, 310)">
      <text x="0" y="0" fill="#94a3b8" font-size="7" font-weight="600">EXTINGUISHER TYPES:</text>
      <!-- Water -->
      <rect x="0" y="8" width="8" height="14" rx="1.5" fill="#3b82f6" fill-opacity="0.4" stroke="#3b82f6" stroke-width="0.8" />
      <text x="12" y="19" fill="#3b82f6" font-size="6">Water</text>
      <!-- Foam -->
      <rect x="60" y="8" width="8" height="14" rx="1.5" fill="#a78bfa" fill-opacity="0.4" stroke="#a78bfa" stroke-width="0.8" />
      <text x="72" y="19" fill="#a78bfa" font-size="6">Foam</text>
      <!-- CO2 -->
      <rect x="115" y="8" width="8" height="14" rx="1.5" fill="#94a3b8" fill-opacity="0.4" stroke="#94a3b8" stroke-width="0.8" />
      <text x="127" y="19" fill="#94a3b8" font-size="6">CO2</text>
      <!-- Dry Chemical -->
      <rect x="160" y="8" width="8" height="14" rx="1.5" fill="#fbbf24" fill-opacity="0.4" stroke="#fbbf24" stroke-width="0.8" />
      <text x="172" y="19" fill="#fbbf24" font-size="6">Dry Chemical</text>
      <!-- Wet Chemical -->
      <rect x="260" y="8" width="8" height="14" rx="1.5" fill="#a855f7" fill-opacity="0.4" stroke="#a855f7" stroke-width="0.8" />
      <text x="272" y="19" fill="#a855f7" font-size="6">Wet Chemical</text>
      <!-- Fire blanket -->
      <rect x="360" y="8" width="12" height="14" rx="1.5" fill="#78716c" fill-opacity="0.4" stroke="#78716c" stroke-width="0.8" />
      <text x="376" y="19" fill="#78716c" font-size="6">Fire Blanket</text>

      <!-- USCG note -->
      <text x="540" y="19" fill="#64748b" font-size="5" text-anchor="end" font-style="italic">USCG requires 5-B or 20-B rated extinguishers (Apr 2022)</text>
    </g>
  </svg>

  <!-- Scenario selector buttons -->
  <div class="max-w-[680px] mx-auto">
    <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-2">Test Your Knowledge -- Select a Fire Scenario</div>
    <div class="flex flex-wrap gap-2">
      {#each FIRE_SCENARIOS as sc}
        <button
          type="button"
          onclick={() => { selectedScenario = selectedScenario === sc.id ? null : sc.id; selectedClass = sc.correctClass; }}
          class="px-3 py-2 text-xs font-medium rounded-lg border transition-all duration-200
            {selectedScenario === sc.id
              ? 'bg-red-500/15 border-red-500 text-red-400 shadow-md'
              : 'border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
        >
          {sc.name}
        </button>
      {/each}
    </div>
  </div>

  <!-- Scenario detail panel -->
  {#if activeScenario}
    <div class="max-w-[680px] mx-auto rounded-lg border-2 border-red-500/30 bg-red-50 dark:bg-red-950/10 p-4 space-y-3">
      <div class="flex items-start gap-3">
        <div class="text-lg font-bold text-red-500">SCENARIO</div>
        <div>
          <div class="text-sm font-semibold text-neutral-900 dark:text-white">{activeScenario.name}</div>
          <div class="text-xs text-neutral-600 dark:text-neutral-400">{activeScenario.description}</div>
        </div>
      </div>

      <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div class="rounded-lg bg-green-50 dark:bg-green-950/20 border border-green-200 dark:border-green-900 p-3">
          <div class="text-xs font-medium uppercase tracking-wider text-green-600 mb-1">Correct Response (Class {activeScenario.correctClass})</div>
          <div class="text-sm font-semibold text-green-800 dark:text-green-300">{activeScenario.correctExtinguisher}</div>
        </div>
        {#if activeScenario.wrongChoices.length > 0}
          <div class="rounded-lg bg-red-50 dark:bg-red-950/20 border border-red-200 dark:border-red-900 p-3">
            <div class="text-xs font-medium uppercase tracking-wider text-red-500 mb-1">WRONG Choices</div>
            {#each activeScenario.wrongChoices as wc}
              <div class="flex items-start gap-1.5 text-sm mb-1">
                <span class="text-red-500 font-bold flex-shrink-0">&#10007;</span>
                <div>
                  <span class="font-medium text-red-700 dark:text-red-400">{wc.name}:</span>
                  <span class="text-neutral-600 dark:text-neutral-400 text-xs"> {wc.reason}</span>
                </div>
              </div>
            {/each}
          </div>
        {/if}
      </div>

      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-3">
        <div class="text-xs font-medium uppercase tracking-wider text-orange-500 mb-1">Action Steps</div>
        <ol class="space-y-1">
          {#each activeScenario.steps as step, i}
            <li class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300">
              <span class="flex-shrink-0 w-4 h-4 rounded-full bg-orange-500/20 text-orange-500 text-xs font-bold flex items-center justify-center">{i + 1}</span>
              {step}
            </li>
          {/each}
        </ol>
      </div>
    </div>
  {/if}

  <!-- Detail panel -->
  {#if selected}
    <div class="max-w-[680px] mx-auto rounded-lg border border-neutral-200 dark:border-neutral-800 p-4"
         style="background-color: {selected.colorBg}">
      <div class="flex items-start gap-3 mb-3">
        <div class="text-2xl font-bold" style="color: {selected.color}">Class {selected.letter}</div>
        <div>
          <div class="text-sm font-semibold text-neutral-900 dark:text-white">{selected.name}</div>
          <div class="text-xs text-neutral-600 dark:text-neutral-400">{selected.description}</div>
        </div>
      </div>

      <div class="grid grid-cols-1 sm:grid-cols-2 gap-3 mb-3">
        <div>
          <div class="text-xs font-medium uppercase tracking-wider mb-1.5 text-green-500">Use these extinguishers</div>
          <ul class="space-y-1">
            {#each selected.useTypes as ext}
              <li class="flex items-center gap-2 text-sm text-neutral-700 dark:text-neutral-300">
                <span class="w-2.5 h-2.5 rounded-full flex-shrink-0" style="background-color: {ext.color}"></span>
                {ext.name}
              </li>
            {/each}
          </ul>
        </div>
        {#if selected.neverUse.length > 0}
          <div>
            <div class="text-xs font-medium uppercase tracking-wider mb-1.5 text-red-400">NEVER use</div>
            <ul class="space-y-1 mb-2">
              {#each selected.neverUse as nu}
                <li class="flex items-center gap-2 text-sm text-red-600 dark:text-red-400 font-medium">
                  <span class="flex-shrink-0 text-red-500">&#10007;</span>
                  {nu}
                </li>
              {/each}
            </ul>
            <div class="text-xs text-red-600 dark:text-red-400 bg-red-50 dark:bg-red-950 rounded p-2">
              {selected.neverUseReason}
            </div>
          </div>
        {/if}
      </div>

      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-3">
        <div class="text-xs font-medium uppercase tracking-wider mb-1" style="color: {selected.color}">Marine notes</div>
        <div class="text-sm text-neutral-900 dark:text-neutral-100">{selected.marineNotes}</div>
      </div>
    </div>
  {/if}

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Fire classes and compatible extinguisher types for marine use. USCG requires at least one 5-B rated extinguisher on recreational vessels (updated April 2022; replaces old B-I/B-II designations). Using the wrong extinguisher can make a fire worse or endanger the crew.
  </figcaption>
</figure>
