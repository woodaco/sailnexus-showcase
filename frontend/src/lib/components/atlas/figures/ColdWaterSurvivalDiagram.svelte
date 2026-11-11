<script lang="ts">
  /**
   * 1-10-1 Cold Water Survival Diagram
   *
   * Visual showing the 1-10-1 rule: 1 minute cold shock,
   * 10 minutes cold incapacitation, 1 hour hypothermia.
   * Timeline with human figure showing progressive effects,
   * water temperature color scale, survival time estimates.
   */

  let selectedPhase = $state<'shock' | 'incapacitation' | 'hypothermia' | null>(null);
  let waterTempC = $state(10);

  // Dynamic survival estimates based on temperature (1-2-3 rule approximation)
  const survivalEstimate = $derived.by(() => {
    if (waterTempC <= 2) return { exhaustion: '< 15 min', survival: '< 45 min', severity: 'extreme' as const };
    if (waterTempC <= 4) return { exhaustion: '15-30 min', survival: '30-90 min', severity: 'extreme' as const };
    if (waterTempC <= 10) return { exhaustion: '30-60 min', survival: '1-3 hrs', severity: 'severe' as const };
    if (waterTempC <= 15) return { exhaustion: '1-2 hrs', survival: '1-6 hrs', severity: 'moderate' as const };
    if (waterTempC <= 21) return { exhaustion: '2-7 hrs', survival: '2-40 hrs', severity: 'mild' as const };
    return { exhaustion: '3-12+ hrs', survival: 'Extended', severity: 'warm' as const };
  });

  const tempColor = $derived.by(() => {
    if (waterTempC <= 4) return '#312e81';
    if (waterTempC <= 10) return '#4338ca';
    if (waterTempC <= 15) return '#6366f1';
    if (waterTempC <= 21) return '#818cf8';
    return '#a5b4fc';
  });

  const severityLabel = $derived.by(() => {
    const s = survivalEstimate.severity;
    if (s === 'extreme') return 'EXTREME DANGER';
    if (s === 'severe') return 'SEVERE COLD';
    if (s === 'moderate') return 'COLD WATER';
    if (s === 'mild') return 'COOL WATER';
    return 'WARM WATER';
  });

  const recommendedActions = $derived.by(() => {
    if (waterTempC <= 4) return ['Get out IMMEDIATELY or die', 'You have seconds to act, not minutes', 'Do NOT attempt to swim', 'Activate PLB/EPIRB instantly'];
    if (waterTempC <= 10) return ['Control breathing for 1 minute', 'Self-rescue within 10 minutes or not at all', 'Adopt HELP position if rescue is coming', 'Keep all clothing on'];
    if (waterTempC <= 15) return ['Control breathing, stay calm', 'Swim to safety if within 100m', 'Adopt HELP position to conserve heat', 'Signal for help, activate beacon'];
    if (waterTempC <= 21) return ['Swim to safety if possible', 'Conserve energy for rescue', 'Stay with vessel or flotation', 'Huddle with others if multiple MOB'];
    return ['Swim to safety or nearest vessel', 'Hypothermia still possible over hours', 'Stay visible, signal for help', 'Float on back to conserve energy'];
  });

  // Heat loss zones for the body diagram
  const heatLossZones = [
    { label: 'Head', pct: '40%', y: 0, color: '#ef4444' },
    { label: 'Torso (core)', pct: '30%', y: 1, color: '#f97316' },
    { label: 'Groin', pct: '20%', y: 2, color: '#f59e0b' },
    { label: 'Extremities', pct: '10%', y: 3, color: '#eab308' },
  ];

  interface Phase {
    key: 'shock' | 'incapacitation' | 'hypothermia';
    time: string;
    title: string;
    subtitle: string;
    color: string;
    colorBg: string;
    effects: string[];
    action: string;
    widthPct: number; // relative width in the timeline bar
  }

  const PHASES: Phase[] = [
    {
      key: 'shock',
      time: '1 Minute',
      title: 'Cold Shock',
      subtitle: 'Gasp reflex & hyperventilation',
      color: '#f59e0b',
      colorBg: 'rgba(245, 158, 11, 0.12)',
      effects: [
        'Involuntary gasp reflex — risk of inhaling water',
        'Hyperventilation — rapid, uncontrolled breathing',
        'Heart rate spikes, blood pressure surges',
        'Panic response — disorientation',
      ],
      action: 'Focus on breathing. Do NOT swim. Hold onto something. Keep airway clear.',
      widthPct: 8,
    },
    {
      key: 'incapacitation',
      time: '10 Minutes',
      title: 'Cold Incapacitation',
      subtitle: 'Swimming failure & grip loss',
      color: '#f97316',
      colorBg: 'rgba(249, 115, 22, 0.12)',
      effects: [
        'Muscles cool and lose function',
        'Grip strength fails — cannot hold onto lines or ladder',
        'Swimming failure — arms and legs stop working',
        'Self-rescue becomes impossible',
      ],
      action: 'Get out of the water NOW. If you cannot, adopt HELP position. Activate PLB/EPIRB.',
      widthPct: 32,
    },
    {
      key: 'hypothermia',
      time: '1 Hour',
      title: 'Hypothermia',
      subtitle: 'Core temperature drops',
      color: '#ef4444',
      colorBg: 'rgba(239, 68, 68, 0.12)',
      effects: [
        'Core body temperature drops below 35\u00b0C (95\u00b0F)',
        'Confusion, slurred speech, poor decisions',
        'Shivering stops — body losing the battle',
        'Unconsciousness, then cardiac arrest',
      ],
      action: 'Minimize heat loss: HELP or huddle position. Do not remove clothing. Wait for rescue.',
      widthPct: 60,
    },
  ];

  interface TempRow {
    temp: string;
    color: string;
    exhaustion: string;
    survival: string;
  }

  const TEMP_TABLE: TempRow[] = [
    { temp: '< 2\u00b0C (< 36\u00b0F)',    color: '#312e81', exhaustion: '< 15 min',   survival: '< 45 min' },
    { temp: '2-4\u00b0C (36-40\u00b0F)',    color: '#3730a3', exhaustion: '15-30 min',  survival: '30-90 min' },
    { temp: '4-10\u00b0C (40-50\u00b0F)',   color: '#4338ca', exhaustion: '30-60 min',  survival: '1-3 hrs' },
    { temp: '10-15\u00b0C (50-59\u00b0F)',  color: '#4f46e5', exhaustion: '1-2 hrs',    survival: '1-6 hrs' },
    { temp: '15-21\u00b0C (59-70\u00b0F)',  color: '#6366f1', exhaustion: '2-7 hrs',    survival: '2-40 hrs' },
    { temp: '21-27\u00b0C (70-80\u00b0F)',  color: '#818cf8', exhaustion: '3-12 hrs',   survival: '3-indefinite' },
    { temp: '> 27\u00b0C (> 80\u00b0F)',    color: '#a5b4fc', exhaustion: 'Indefinite', survival: 'Indefinite' },
  ];

  const activePhase = $derived(selectedPhase ? PHASES.find((p) => p.key === selectedPhase)! : null);
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — click a phase for details. Memorize the 1-10-1 rule.
  </div>

  <svg viewBox="0 0 600 320" class="w-full max-w-[660px] mx-auto" role="img" aria-label="1-10-1 cold water survival diagram showing cold shock, incapacitation, and hypothermia phases">
    <defs>
      <!-- Water gradient -->
      <linearGradient id="cw-water" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#1e3a5f" stop-opacity="0.6" />
        <stop offset="100%" stop-color="#0c1a2e" />
      </linearGradient>
      <!-- Temperature gradient bar -->
      <linearGradient id="cw-temp-gradient" x1="0" y1="0" x2="1" y2="0">
        <stop offset="0%" stop-color="#ef4444" />
        <stop offset="15%" stop-color="#f97316" />
        <stop offset="40%" stop-color="#eab308" />
        <stop offset="70%" stop-color="#3b82f6" />
        <stop offset="100%" stop-color="#1e3a8a" />
      </linearGradient>
    </defs>

    <!-- Background -->
    <rect x="0" y="0" width="600" height="320" rx="8" fill="#0f172a" />

    <!-- Title -->
    <text x="300" y="24" fill="#e2e8f0" font-size="14" font-weight="700" text-anchor="middle" letter-spacing="0.05em">
      THE 1 - 10 - 1 RULE
    </text>
    <text x="300" y="40" fill="#94a3b8" font-size="9" text-anchor="middle">
      Your survival timeline in cold water
    </text>

    <!-- Water surface line -->
    <path d="M0,100 Q30,95 60,100 Q90,105 120,100 Q150,95 180,100 Q210,105 240,100 Q270,95 300,100 Q330,105 360,100 Q390,95 420,100 Q450,105 480,100 Q510,95 540,100 Q570,105 600,100"
      fill="none" stroke="#2563eb" stroke-width="1.5" opacity="0.5" />

    <!-- Water fill -->
    <path d="M0,100 Q30,95 60,100 Q90,105 120,100 Q150,95 180,100 Q210,105 240,100 Q270,95 300,100 Q330,105 360,100 Q390,95 420,100 Q450,105 480,100 Q510,95 540,100 Q570,105 600,100 L600,280 L0,280 Z"
      fill="url(#cw-water)" />

    <!-- Three human figures showing progressive deterioration -->

    <!-- Figure 1: Cold Shock (1 min) — active, gasping -->
    <g
      transform="translate(110, 90)"
      role="button"
      tabindex="0"
      onclick={() => selectedPhase = selectedPhase === 'shock' ? null : 'shock'}
      onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); selectedPhase = selectedPhase === 'shock' ? null : 'shock'; } }}
      style="cursor: pointer;"
      opacity={selectedPhase && selectedPhase !== 'shock' ? 0.4 : 1}
    >
      <!-- Head -->
      <circle cx="0" cy="4" r="12" fill="#fbbf24" fill-opacity="0.8" stroke="#f59e0b" stroke-width="1.5" />
      <!-- Open mouth (gasping) -->
      <ellipse cx="0" cy="9" rx="4" ry="3" fill="#1e293b" />
      <!-- Eyes (wide) -->
      <circle cx="-4" cy="2" r="1.5" fill="#1e293b" />
      <circle cx="4" cy="2" r="1.5" fill="#1e293b" />
      <!-- Body in water -->
      <line x1="0" y1="16" x2="0" y2="55" stroke="#fbbf24" stroke-width="3" opacity="0.6" />
      <!-- Arms up (gasping gesture) -->
      <line x1="0" y1="25" x2="-20" y2="10" stroke="#fbbf24" stroke-width="2.5" opacity="0.6" />
      <line x1="0" y1="25" x2="20" y2="10" stroke="#fbbf24" stroke-width="2.5" opacity="0.6" />
      <!-- Legs -->
      <line x1="0" y1="55" x2="-10" y2="80" stroke="#fbbf24" stroke-width="2.5" opacity="0.4" />
      <line x1="0" y1="55" x2="10" y2="80" stroke="#fbbf24" stroke-width="2.5" opacity="0.4" />

      <!-- Gasp effect lines -->
      <line x1="8" y1="-5" x2="14" y2="-10" stroke="#fbbf24" stroke-width="1" opacity="0.5" />
      <line x1="10" y1="0" x2="18" y2="-2" stroke="#fbbf24" stroke-width="1" opacity="0.5" />
      <line x1="-8" y1="-5" x2="-14" y2="-10" stroke="#fbbf24" stroke-width="1" opacity="0.5" />
    </g>

    <!-- Figure 2: Incapacitation (10 min) — weakening -->
    <g
      transform="translate(300, 95)"
      role="button"
      tabindex="0"
      onclick={() => selectedPhase = selectedPhase === 'incapacitation' ? null : 'incapacitation'}
      onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); selectedPhase = selectedPhase === 'incapacitation' ? null : 'incapacitation'; } }}
      style="cursor: pointer;"
      opacity={selectedPhase && selectedPhase !== 'incapacitation' ? 0.4 : 1}
    >
      <!-- Head (lower in water) -->
      <circle cx="0" cy="4" r="12" fill="#fb923c" fill-opacity="0.7" stroke="#f97316" stroke-width="1.5" />
      <!-- Closed/struggling mouth -->
      <line x1="-3" y1="8" x2="3" y2="8" stroke="#1e293b" stroke-width="1.5" />
      <!-- Eyes (strained) -->
      <line x1="-5" y1="1" x2="-2" y2="1" stroke="#1e293b" stroke-width="1.2" />
      <line x1="2" y1="1" x2="5" y2="1" stroke="#1e293b" stroke-width="1.2" />
      <!-- Body -->
      <line x1="0" y1="16" x2="0" y2="55" stroke="#fb923c" stroke-width="3" opacity="0.5" />
      <!-- Arms hanging -->
      <line x1="0" y1="25" x2="-15" y2="45" stroke="#fb923c" stroke-width="2.5" opacity="0.4" />
      <line x1="0" y1="25" x2="15" y2="45" stroke="#fb923c" stroke-width="2.5" opacity="0.4" />
      <!-- Legs -->
      <line x1="0" y1="55" x2="-8" y2="80" stroke="#fb923c" stroke-width="2.5" opacity="0.3" />
      <line x1="0" y1="55" x2="8" y2="80" stroke="#fb923c" stroke-width="2.5" opacity="0.3" />
    </g>

    <!-- Figure 3: Hypothermia (1 hr) — HELP position, fading -->
    <g
      transform="translate(490, 98)"
      role="button"
      tabindex="0"
      onclick={() => selectedPhase = selectedPhase === 'hypothermia' ? null : 'hypothermia'}
      onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); selectedPhase = selectedPhase === 'hypothermia' ? null : 'hypothermia'; } }}
      style="cursor: pointer;"
      opacity={selectedPhase && selectedPhase !== 'hypothermia' ? 0.4 : 1}
    >
      <!-- Head (barely above water) -->
      <circle cx="0" cy="4" r="12" fill="#f87171" fill-opacity="0.5" stroke="#ef4444" stroke-width="1.5" />
      <!-- Closed eyes -->
      <line x1="-4" y1="2" x2="-1" y2="2" stroke="#1e293b" stroke-width="1" />
      <line x1="1" y1="2" x2="4" y2="2" stroke="#1e293b" stroke-width="1" />
      <!-- Body (fetal / HELP) -->
      <line x1="0" y1="16" x2="0" y2="40" stroke="#f87171" stroke-width="3" opacity="0.35" />
      <!-- Arms crossed over chest (HELP position) -->
      <line x1="-12" y1="22" x2="12" y2="30" stroke="#f87171" stroke-width="2.5" opacity="0.3" />
      <line x1="12" y1="22" x2="-12" y2="30" stroke="#f87171" stroke-width="2.5" opacity="0.3" />
      <!-- Legs tucked -->
      <line x1="0" y1="40" x2="-6" y2="60" stroke="#f87171" stroke-width="2.5" opacity="0.2" />
      <line x1="0" y1="40" x2="6" y2="60" stroke="#f87171" stroke-width="2.5" opacity="0.2" />

      <!-- HELP label -->
      <text x="0" y="78" fill="#94a3b8" font-size="7" text-anchor="middle" font-style="italic">HELP position</text>
    </g>

    <!-- Phase labels above figures -->
    <g>
      <text x="110" y="68" fill="#f59e0b" font-size="18" font-weight="800" text-anchor="middle">1</text>
      <text x="110" y="80" fill="#f59e0b" font-size="8" font-weight="600" text-anchor="middle">MINUTE</text>

      <text x="300" y="68" fill="#f97316" font-size="18" font-weight="800" text-anchor="middle">10</text>
      <text x="300" y="80" fill="#f97316" font-size="8" font-weight="600" text-anchor="middle">MINUTES</text>

      <text x="490" y="68" fill="#ef4444" font-size="18" font-weight="800" text-anchor="middle">1</text>
      <text x="490" y="80" fill="#ef4444" font-size="8" font-weight="600" text-anchor="middle">HOUR</text>
    </g>

    <!-- Phase subtitles -->
    <g>
      <text x="110" y="200" fill="#fbbf24" font-size="9" font-weight="700" text-anchor="middle">Cold Shock</text>
      <text x="110" y="212" fill="#94a3b8" font-size="7" text-anchor="middle">Gasp reflex</text>

      <text x="300" y="200" fill="#fb923c" font-size="9" font-weight="700" text-anchor="middle">Incapacitation</text>
      <text x="300" y="212" fill="#94a3b8" font-size="7" text-anchor="middle">Swimming failure</text>

      <text x="490" y="200" fill="#f87171" font-size="9" font-weight="700" text-anchor="middle">Hypothermia</text>
      <text x="490" y="212" fill="#94a3b8" font-size="7" text-anchor="middle">Core temp drops</text>
    </g>

    <!-- Timeline bar at bottom -->
    <g transform="translate(30, 240)">
      <text x="0" y="-4" fill="#94a3b8" font-size="7" font-weight="600">TIMELINE</text>

      <!-- Phase 1 bar (1 min) -->
      <rect x="0" y="2" width={540 * 0.08} height="16" rx="4" fill="#f59e0b" fill-opacity="0.4" stroke="#f59e0b" stroke-width="1" />
      <text x={540 * 0.04} y="13" fill="#fbbf24" font-size="7" text-anchor="middle" font-weight="700">1m</text>

      <!-- Phase 2 bar (10 min) -->
      <rect x={540 * 0.08} y="2" width={540 * 0.32} height="16" rx="4" fill="#f97316" fill-opacity="0.3" stroke="#f97316" stroke-width="1" />
      <text x={540 * 0.08 + 540 * 0.16} y="13" fill="#fb923c" font-size="7" text-anchor="middle" font-weight="700">10 min</text>

      <!-- Phase 3 bar (1 hr) -->
      <rect x={540 * 0.40} y="2" width={540 * 0.60} height="16" rx="4" fill="#ef4444" fill-opacity="0.2" stroke="#ef4444" stroke-width="1" />
      <text x={540 * 0.40 + 540 * 0.30} y="13" fill="#f87171" font-size="7" text-anchor="middle" font-weight="700">~1 hour</text>
    </g>

    <!-- Water temperature gradient bar -->
    <g transform="translate(30, 280)">
      <text x="0" y="-4" fill="#94a3b8" font-size="7" font-weight="600">WATER TEMPERATURE</text>
      <rect x="0" y="2" width="540" height="10" rx="4" fill="url(#cw-temp-gradient)" opacity="0.7" />
      <text x="0" y="24" fill="#f87171" font-size="7">Warm</text>
      <text x="540" y="24" fill="#6366f1" font-size="7" text-anchor="end">Cold</text>
      <text x="270" y="24" fill="#94a3b8" font-size="7" text-anchor="middle">Lower temp = faster progression</text>
    </g>
  </svg>

  <!-- Phase detail panel -->
  {#if activePhase}
    <div class="max-w-[660px] mx-auto rounded-lg border border-neutral-200 dark:border-neutral-800 p-4"
         style="background-color: {activePhase.colorBg}">
      <div class="flex items-start gap-3 mb-3">
        <div class="text-2xl font-bold" style="color: {activePhase.color}">{activePhase.time}</div>
        <div>
          <div class="text-sm font-semibold text-neutral-900 dark:text-white">{activePhase.title}</div>
          <div class="text-xs text-neutral-600 dark:text-neutral-400">{activePhase.subtitle}</div>
        </div>
      </div>
      <ul class="space-y-1.5 mb-3">
        {#each activePhase.effects as effect}
          <li class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300">
            <span class="flex-shrink-0 w-1.5 h-1.5 rounded-full mt-1.5" style="background-color: {activePhase.color}"></span>
            {effect}
          </li>
        {/each}
      </ul>
      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-3">
        <div class="text-xs font-medium uppercase tracking-wider mb-1" style="color: {activePhase.color}">What to do</div>
        <div class="text-sm text-neutral-900 dark:text-neutral-100 font-medium">{activePhase.action}</div>
      </div>
    </div>
  {/if}

  <!-- Water temperature slider -->
  <div class="max-w-[660px] mx-auto space-y-3">
    <div class="space-y-2">
      <div class="flex items-center justify-between text-sm">
        <span class="text-neutral-600 dark:text-neutral-400">Water Temperature</span>
        <span class="font-bold" style="color: {tempColor}">{waterTempC}°C ({Math.round(waterTempC * 9/5 + 32)}°F)</span>
      </div>
      <input
        type="range"
        min="0"
        max="25"
        step="1"
        bind:value={waterTempC}
        class="w-full h-2 rounded-full appearance-none cursor-pointer
          [&::-webkit-slider-thumb]:appearance-none [&::-webkit-slider-thumb]:w-5 [&::-webkit-slider-thumb]:h-5 [&::-webkit-slider-thumb]:rounded-full [&::-webkit-slider-thumb]:bg-white [&::-webkit-slider-thumb]:shadow-md [&::-webkit-slider-thumb]:cursor-grab [&::-webkit-slider-thumb]:border-2 [&::-webkit-slider-thumb]:border-neutral-400
          [&::-moz-range-thumb]:w-5 [&::-moz-range-thumb]:h-5 [&::-moz-range-thumb]:rounded-full [&::-moz-range-thumb]:bg-white [&::-moz-range-thumb]:shadow-md [&::-moz-range-thumb]:cursor-grab [&::-moz-range-thumb]:border-2 [&::-moz-range-thumb]:border-neutral-400"
        style="background: linear-gradient(to right, #1e3a8a 0%, #3b82f6 30%, #6366f1 50%, #818cf8 70%, #a5b4fc 100%)"
        aria-label="Adjust water temperature"
      />
      <div class="flex justify-between text-xs text-neutral-500">
        <span>0°C (32°F)</span>
        <span>Ice cold</span>
        <span>Cold</span>
        <span>Cool</span>
        <span>25°C (77°F)</span>
      </div>
    </div>

    <!-- Dynamic survival readout -->
    <div class="rounded-xl p-4 border-2" style="border-color: {tempColor}40; background: {tempColor}10">
      <div class="flex items-center justify-between mb-2">
        <span class="text-xs uppercase tracking-wider font-bold" style="color: {tempColor}">{severityLabel}</span>
        <span class="text-lg font-bold" style="color: {tempColor}">{waterTempC}°C</span>
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div>
          <div class="text-xs text-neutral-500 dark:text-neutral-400">Exhaustion / Incapacitation</div>
          <div class="text-base font-bold text-neutral-900 dark:text-white">{survivalEstimate.exhaustion}</div>
        </div>
        <div>
          <div class="text-xs text-neutral-500 dark:text-neutral-400">Expected Survival</div>
          <div class="text-base font-bold text-neutral-900 dark:text-white">{survivalEstimate.survival}</div>
        </div>
      </div>
    </div>

    <!-- Recommended actions (dynamic) -->
    <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
      <div class="text-xs font-medium uppercase tracking-wider mb-2" style="color: {tempColor}">Recommended Actions at {waterTempC}°C</div>
      <ul class="space-y-1">
        {#each recommendedActions as action}
          <li class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300">
            <span class="flex-shrink-0 w-1.5 h-1.5 rounded-full mt-1.5" style="background-color: {tempColor}"></span>
            {action}
          </li>
        {/each}
      </ul>
    </div>

    <!-- Heat loss zones -->
    <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
      <div class="text-xs font-medium uppercase tracking-wider mb-2 text-red-400">Body Heat Loss Zones</div>
      <div class="grid grid-cols-2 sm:grid-cols-4 gap-2">
        {#each heatLossZones as zone}
          <div class="flex items-center gap-2 p-2 rounded-lg" style="background: {zone.color}15">
            <span class="w-3 h-3 rounded-full flex-shrink-0" style="background-color: {zone.color}"></span>
            <div>
              <div class="text-xs font-semibold text-neutral-900 dark:text-white">{zone.label}</div>
              <div class="text-xs font-bold" style="color: {zone.color}">{zone.pct} heat loss</div>
            </div>
          </div>
        {/each}
      </div>
      <p class="text-xs text-neutral-500 dark:text-neutral-400 mt-2 italic">Protect head, torso, and groin first. The HELP position minimizes exposure of these zones.</p>
    </div>
  </div>

  <!-- Survival time table -->
  <div class="max-w-[660px] mx-auto">
    <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-2">
      Estimated survival times by water temperature
    </div>
    <div class="overflow-x-auto rounded-lg border border-neutral-200 dark:border-neutral-800">
      <table class="w-full text-sm">
        <thead>
          <tr class="bg-neutral-50 dark:bg-neutral-900">
            <th class="text-left px-3 py-2 font-medium text-neutral-600 dark:text-neutral-400">Water Temp</th>
            <th class="text-left px-3 py-2 font-medium text-neutral-600 dark:text-neutral-400">Exhaustion</th>
            <th class="text-left px-3 py-2 font-medium text-neutral-600 dark:text-neutral-400">Expected Survival</th>
          </tr>
        </thead>
        <tbody>
          {#each TEMP_TABLE as row}
            <tr class="border-t border-neutral-100 dark:border-neutral-800"
                style={waterTempC >= 0 && `${waterTempC}` === row.temp.match(/\d+/)?.[0] ? `background: ${tempColor}10` : ''}>
              <td class="px-3 py-2 font-medium">
                <span class="inline-flex items-center gap-2">
                  <span class="w-2.5 h-2.5 rounded-full flex-shrink-0" style="background-color: {row.color}"></span>
                  <span class="text-neutral-900 dark:text-neutral-100">{row.temp}</span>
                </span>
              </td>
              <td class="px-3 py-2 text-neutral-700 dark:text-neutral-300">{row.exhaustion}</td>
              <td class="px-3 py-2 text-neutral-700 dark:text-neutral-300">{row.survival}</td>
            </tr>
          {/each}
        </tbody>
      </table>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    The 1-10-1 rule: 1 minute to control breathing, 10 minutes of meaningful movement, ~1 hour before hypothermia. Survival times vary with body composition, clothing, and sea state.
  </figcaption>
</figure>
