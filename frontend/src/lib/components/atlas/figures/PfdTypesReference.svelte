<script lang="ts">
  /**
   * PFD Types Reference Diagram
   *
   * Visual reference showing all 5 PFD/life jacket types side by side.
   * Each is rendered as a simple front-view human figure wearing the PFD.
   * Click a type to see detailed specs: buoyancy, use case, pros/cons.
   */

  let selectedType = $state<number | null>(null);
  let showQuiz = $state(false);
  let quizStep = $state(0);

  interface QuizQuestion {
    question: string;
    options: { label: string; resultType: number; explanation: string }[];
  }

  const QUIZ_QUESTIONS: QuizQuestion[] = [
    {
      question: 'Where will you primarily be boating?',
      options: [
        { label: 'Open ocean / offshore', resultType: 0, explanation: 'Offshore conditions need maximum buoyancy and face-up turning.' },
        { label: 'Coastal / near-shore', resultType: 1, explanation: 'Near-shore is suitable for Type II when rescue is quick.' },
        { label: 'Inland lakes / calm water', resultType: 2, explanation: 'Calm water allows comfortable Type III flotation aids.' },
        { label: 'Active water sports (sailing, kayaking)', resultType: 4, explanation: 'Active use needs slim-fitting Type V inflatables or Type III.' },
      ],
    },
    {
      question: 'How important is comfort for all-day wear?',
      options: [
        { label: 'Safety first, comfort secondary', resultType: 0, explanation: 'Type I is bulky but gives maximum protection.' },
        { label: 'Balance of safety and comfort', resultType: 1, explanation: 'Type II provides decent protection with less bulk.' },
        { label: 'Must be comfortable enough to wear all day', resultType: 4, explanation: 'Type V inflatables are the least bulky when uninflated.' },
      ],
    },
    {
      question: 'Will you be in the water alone (possible unconsciousness)?',
      options: [
        { label: 'Yes, solo sailing / remote areas', resultType: 0, explanation: 'Only Type I reliably turns unconscious wearers face-up.' },
        { label: 'Crew nearby, supervised', resultType: 2, explanation: 'With supervision, Type III is adequate.' },
        { label: 'Always close to shore/rescue', resultType: 2, explanation: 'Near rescue, comfort matters more than face-up turning.' },
      ],
    },
  ];

  let quizAnswers = $state<number[]>([]);

  const quizResult = $derived.by(() => {
    if (quizAnswers.length < QUIZ_QUESTIONS.length) return null;
    // Most common recommended type
    const counts = new Map<number, number>();
    quizAnswers.forEach(a => counts.set(a, (counts.get(a) ?? 0) + 1));
    let maxCount = 0;
    let result = 0;
    counts.forEach((count, type) => {
      if (count > maxCount) { maxCount = count; result = type; }
    });
    return result;
  });

  function answerQuiz(typeIdx: number) {
    quizAnswers = [...quizAnswers, typeIdx];
    if (quizStep < QUIZ_QUESTIONS.length - 1) {
      quizStep++;
    }
  }

  function resetQuiz() {
    quizStep = 0;
    quizAnswers = [];
  }

  interface PfdType {
    type: string;
    name: string;
    buoyancy: string;
    buoyancyLbs: number;
    color: string;
    colorBg: string;
    turnsFaceUp: 'Yes' | 'May not' | 'No' | 'N/A — not worn' | 'Varies';
    bestUse: string;
    pros: string[];
    cons: string[];
    /** PFD vest shape: y-offset of top, vest width at shoulder, vest height */
    vestTop: number;
    vestHeight: number;
  }

  const PFD_TYPES: PfdType[] = [
    {
      type: 'Type I',
      name: 'Offshore',
      buoyancy: '22 lb (15.5 lb child)',
      buoyancyLbs: 22,
      color: '#ef4444',
      colorBg: 'rgba(239, 68, 68, 0.12)',
      turnsFaceUp: 'Yes',
      bestUse: 'Open ocean, rough water, remote areas where rescue may be slow',
      pros: [
        'Most buoyancy of any type',
        'Will turn an unconscious person face-up',
        'Best for rough, offshore conditions',
      ],
      cons: [
        'Bulky and uncomfortable for active use',
        'Not ideal for water sports or continuous wear',
      ],
      vestTop: -8,
      vestHeight: 48,
    },
    {
      type: 'Type II',
      name: 'Near-Shore',
      buoyancy: '15.5 lb (11 lb child)',
      buoyancyLbs: 15.5,
      color: '#f97316',
      colorBg: 'rgba(249, 115, 22, 0.12)',
      turnsFaceUp: 'May not',
      bestUse: 'Calm inland waters where rescue is expected quickly',
      pros: [
        'Less bulky than Type I',
        'Affordable and widely available',
        'Good for calm-water boating',
      ],
      cons: [
        'May not turn unconscious wearer face-up',
        'Less buoyancy than Type I',
        'Not suited for rough water',
      ],
      vestTop: -4,
      vestHeight: 40,
    },
    {
      type: 'Type III',
      name: 'Flotation Aid',
      buoyancy: '15.5 lb (11 lb child)',
      buoyancyLbs: 15.5,
      color: '#eab308',
      colorBg: 'rgba(234, 179, 8, 0.12)',
      turnsFaceUp: 'No',
      bestUse: 'Supervised activities — sailing, kayaking, water skiing',
      pros: [
        'Most comfortable for extended wear',
        'Wide variety of styles and fits',
        'Freedom of movement for active use',
      ],
      cons: [
        'Will not turn unconscious person face-up',
        'Wearer must tread water or tilt head back',
        'Not for rough or open water',
      ],
      vestTop: -2,
      vestHeight: 38,
    },
    {
      type: 'Type IV',
      name: 'Throwable',
      buoyancy: '16.5 lb (ring) / 18 lb (cushion)',
      buoyancyLbs: 17,
      color: '#22c55e',
      colorBg: 'rgba(34, 197, 94, 0.12)',
      turnsFaceUp: 'N/A — not worn',
      bestUse: 'Supplement to wearable PFDs; required on boats > 16 ft',
      pros: [
        'Can be thrown to someone in the water',
        'Easy to deploy quickly',
        'Required equipment on most vessels',
      ],
      cons: [
        'Not designed to be worn',
        'Not for unconscious persons',
        'Not for non-swimmers or rough water',
      ],
      vestTop: 0,
      vestHeight: 0,
    },
    {
      type: 'Type V',
      name: 'Special Use',
      buoyancy: '15.5-22 lb (varies)',
      buoyancyLbs: 19,
      color: '#3b82f6',
      colorBg: 'rgba(59, 130, 246, 0.12)',
      turnsFaceUp: 'Varies',
      bestUse: 'Specific activities — sailing harness PFDs, inflatables, deck suits',
      pros: [
        'Least bulky when uninflated',
        'Comfortable for all-day wear',
        'High buoyancy when inflated (often 22+ lb)',
      ],
      cons: [
        'Must be worn to count as PFD',
        'Inflatables require maintenance and CO2 cartridges',
        'More expensive than foam types',
      ],
      vestTop: -4,
      vestHeight: 36,
    },
  ];

  const selected = $derived(selectedType !== null ? PFD_TYPES[selectedType] : null);

  // Buoyancy bar scale
  const MAX_BUOYANCY = 24;
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — click a PFD type to see specifications, pros, and cons
  </div>

  <svg viewBox="0 0 600 340" class="w-full max-w-[680px] mx-auto" role="img" aria-label="Five PFD types shown as front-view human figures wearing each type">
    <defs>
      <linearGradient id="pfd-water" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#1e3a5f" stop-opacity="0.3" />
        <stop offset="100%" stop-color="#0c1a2e" stop-opacity="0.6" />
      </linearGradient>
    </defs>

    <!-- Background -->
    <rect x="0" y="0" width="600" height="340" rx="8" fill="#0f172a" />

    <!-- Title -->
    <text x="300" y="24" fill="#e2e8f0" font-size="13" font-weight="700" text-anchor="middle" letter-spacing="0.05em">
      PFD / LIFE JACKET TYPES
    </text>
    <text x="300" y="38" fill="#94a3b8" font-size="8" text-anchor="middle">
      U.S. Coast Guard classifications — click a type for details
    </text>

    <!-- Five figures -->
    {#each PFD_TYPES as pfd, i}
      {@const cx = 70 + i * 120}
      {@const figureY = 120}
      <g
        role="button"
        tabindex="0"
        onclick={() => selectedType = selectedType === i ? null : i}
        onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); selectedType = selectedType === i ? null : i; } }}
        style="cursor: pointer;"
        opacity={selectedType !== null && selectedType !== i ? 0.35 : 1}
      >
        <!-- Selection ring -->
        {#if selectedType === i}
          <circle cx={cx} cy={figureY + 20} r="52" fill="none" stroke={pfd.color} stroke-width="1.5" stroke-dasharray="4 3" opacity="0.5" />
        {/if}

        {#if i === 3}
          <!-- Type IV: Throwable — ring buoy, no person wearing it -->
          <!-- Ring buoy -->
          <circle cx={cx} cy={figureY + 10} r="24" fill="none" stroke={pfd.color} stroke-width="8" opacity="0.8" />
          <circle cx={cx} cy={figureY + 10} r="24" fill="none" stroke="#f8fafc" stroke-width="8" stroke-dasharray="20 17.7" opacity="0.3" />
          <!-- Rope -->
          <path d="M{cx - 24},{figureY + 10} Q{cx - 40},{figureY + 40} {cx - 28},{figureY + 52}" fill="none" stroke="#d4a574" stroke-width="1.5" stroke-linecap="round" />
          <!-- Small person in water nearby -->
          <circle cx={cx + 20} cy={figureY + 42} r="5" fill="#94a3b8" opacity="0.5" />
          <line x1={cx + 20} y1={figureY + 47} x2={cx + 20} y2={figureY + 58} stroke="#94a3b8" stroke-width="1.5" opacity="0.4" />
          <!-- "Throw to person" arrow -->
          <line x1={cx + 2} y1={figureY + 35} x2={cx + 14} y2={figureY + 40} stroke="#94a3b8" stroke-width="1" stroke-dasharray="2 2" opacity="0.5" />
        {:else}
          <!-- Human figure -->
          <!-- Head -->
          <circle cx={cx} cy={figureY - 16} r="10" fill="#1e293b" stroke="#475569" stroke-width="1" />
          <!-- Eyes -->
          <circle cx={cx - 3} cy={figureY - 18} r="1" fill="#94a3b8" />
          <circle cx={cx + 3} cy={figureY - 18} r="1" fill="#94a3b8" />

          <!-- Body -->
          <line x1={cx} y1={figureY - 6} x2={cx} y2={figureY + 35} stroke="#475569" stroke-width="2.5" />
          <!-- Arms -->
          <line x1={cx} y1={figureY + 5} x2={cx - 18} y2={figureY + 25} stroke="#475569" stroke-width="2" />
          <line x1={cx} y1={figureY + 5} x2={cx + 18} y2={figureY + 25} stroke="#475569" stroke-width="2" />
          <!-- Legs -->
          <line x1={cx} y1={figureY + 35} x2={cx - 10} y2={figureY + 58} stroke="#475569" stroke-width="2" />
          <line x1={cx} y1={figureY + 35} x2={cx + 10} y2={figureY + 58} stroke="#475569" stroke-width="2" />

          <!-- PFD vest -->
          {#if i === 0}
            <!-- Type I: Bulky offshore vest with collar -->
            <rect x={cx - 16} y={figureY + pfd.vestTop} width="32" height={pfd.vestHeight} rx="4" fill={pfd.color} fill-opacity="0.7" stroke={pfd.color} stroke-width="1.5" />
            <!-- Collar / flotation collar behind head -->
            <path d="M{cx - 14},{figureY - 8} Q{cx - 18},{figureY - 22} {cx},{figureY - 28} Q{cx + 18},{figureY - 22} {cx + 14},{figureY - 8}" fill={pfd.color} fill-opacity="0.5" stroke={pfd.color} stroke-width="1" />
            <!-- Center zip line -->
            <line x1={cx} y1={figureY + pfd.vestTop + 4} x2={cx} y2={figureY + pfd.vestTop + pfd.vestHeight - 4} stroke="#0f172a" stroke-width="1" opacity="0.4" />
          {:else if i === 1}
            <!-- Type II: Horse-collar style -->
            <path d="M{cx - 12},{figureY + 32} L{cx - 14},{figureY - 2} Q{cx - 16},{figureY - 14} {cx},{figureY - 22} Q{cx + 16},{figureY - 14} {cx + 14},{figureY - 2} L{cx + 12},{figureY + 32} Z" fill={pfd.color} fill-opacity="0.6" stroke={pfd.color} stroke-width="1.5" />
            <!-- Inner cutout to suggest horse-collar shape -->
            <line x1={cx} y1={figureY + 4} x2={cx} y2={figureY + 30} stroke="#0f172a" stroke-width="1" opacity="0.3" />
          {:else if i === 2}
            <!-- Type III: Vest style, comfortable fit -->
            <rect x={cx - 14} y={figureY + pfd.vestTop} width="28" height={pfd.vestHeight} rx="6" fill={pfd.color} fill-opacity="0.6" stroke={pfd.color} stroke-width="1.5" />
            <!-- Arm holes / side panels -->
            <rect x={cx - 14} y={figureY + 2} width="5" height="16" rx="2" fill="#0f172a" opacity="0.3" />
            <rect x={cx + 9} y={figureY + 2} width="5" height="16" rx="2" fill="#0f172a" opacity="0.3" />
            <!-- Zipper -->
            <line x1={cx} y1={figureY + pfd.vestTop + 3} x2={cx} y2={figureY + pfd.vestTop + pfd.vestHeight - 3} stroke="#0f172a" stroke-width="0.8" opacity="0.4" />
          {:else}
            <!-- Type V: Slim inflatable -->
            <rect x={cx - 12} y={figureY + pfd.vestTop} width="24" height={pfd.vestHeight} rx="3" fill={pfd.color} fill-opacity="0.5" stroke={pfd.color} stroke-width="1.5" stroke-dasharray="4 2" />
            <!-- Inflation pull tab -->
            <circle cx={cx + 10} cy={figureY + 14} r="3" fill={pfd.color} opacity="0.8" />
            <line x1={cx + 10} y1={figureY + 17} x2={cx + 10} y2={figureY + 24} stroke={pfd.color} stroke-width="1" opacity="0.6" />
            <!-- "Must be worn" indicator -->
            <text x={cx} y={figureY + pfd.vestHeight + 6} fill={pfd.color} font-size="5" text-anchor="middle" font-style="italic" opacity="0.7">must be worn</text>
          {/if}
        {/if}

        <!-- Type label -->
        <text x={cx} y={figureY + 74} fill={pfd.color} font-size="11" font-weight="700" text-anchor="middle">{pfd.type}</text>
        <text x={cx} y={figureY + 86} fill="#cbd5e1" font-size="8" font-weight="500" text-anchor="middle">{pfd.name}</text>

        <!-- Turn face-up indicator -->
        <g transform="translate({cx}, {figureY + 96})">
          {#if pfd.turnsFaceUp === 'Yes'}
            <circle cx="0" cy="0" r="5" fill="#22c55e" fill-opacity="0.2" stroke="#22c55e" stroke-width="1" />
            <text x="0" y="3.5" fill="#22c55e" font-size="7" text-anchor="middle" font-weight="700">&#10003;</text>
          {:else if pfd.turnsFaceUp === 'No' || pfd.turnsFaceUp === 'N/A — not worn'}
            <circle cx="0" cy="0" r="5" fill="#ef4444" fill-opacity="0.2" stroke="#ef4444" stroke-width="1" />
            <text x="0" y="3.5" fill="#ef4444" font-size="7" text-anchor="middle" font-weight="700">&#10007;</text>
          {:else}
            <circle cx="0" cy="0" r="5" fill="#f59e0b" fill-opacity="0.2" stroke="#f59e0b" stroke-width="1" />
            <text x="0" y="3.5" fill="#f59e0b" font-size="7" text-anchor="middle" font-weight="700">?</text>
          {/if}
          <text x="0" y="14" fill="#94a3b8" font-size="5.5" text-anchor="middle">turns face-up</text>
        </g>
      </g>
    {/each}

    <!-- Buoyancy comparison bar at bottom -->
    <g transform="translate(30, 300)">
      <text x="0" y="-4" fill="#94a3b8" font-size="7" font-weight="600">BUOYANCY COMPARISON (lbs)</text>
      {#each PFD_TYPES as pfd, i}
        {@const barWidth = (pfd.buoyancyLbs / MAX_BUOYANCY) * 300}
        {@const barX = 0}
        {@const barY = 4 + i * 7}
        <rect x={barX} y={barY} width={barWidth} height="5" rx="2" fill={pfd.color} fill-opacity={selectedType !== null && selectedType !== i ? 0.2 : 0.6} />
        <text x={barWidth + 4} y={barY + 5} fill={pfd.color} font-size="5.5" font-weight="600" opacity={selectedType !== null && selectedType !== i ? 0.4 : 1}>
          {pfd.buoyancyLbs} lb
        </text>
        <text x={340} y={barY + 5} fill="#94a3b8" font-size="5.5" text-anchor="start" opacity={selectedType !== null && selectedType !== i ? 0.3 : 0.7}>
          {pfd.type}
        </text>
      {/each}
    </g>
  </svg>

  <!-- Detail panel -->
  {#if selected}
    <div class="max-w-[680px] mx-auto rounded-lg border border-neutral-200 dark:border-neutral-800 p-4"
         style="background-color: {selected.colorBg}">
      <div class="flex items-start gap-3 mb-3">
        <div class="text-xl font-bold" style="color: {selected.color}">{selected.type}</div>
        <div>
          <div class="text-sm font-semibold text-neutral-900 dark:text-white">{selected.name}</div>
          <div class="text-xs text-neutral-600 dark:text-neutral-400">Buoyancy: {selected.buoyancy}</div>
        </div>
      </div>

      <div class="grid grid-cols-1 sm:grid-cols-2 gap-3 mb-3">
        <div>
          <div class="text-xs font-medium uppercase tracking-wider mb-1" style="color: {selected.color}">Best for</div>
          <div class="text-sm text-neutral-800 dark:text-neutral-200">{selected.bestUse}</div>
        </div>
        <div>
          <div class="text-xs font-medium uppercase tracking-wider mb-1" style="color: {selected.color}">Turns face-up</div>
          <div class="text-sm text-neutral-800 dark:text-neutral-200 font-medium">{selected.turnsFaceUp}</div>
        </div>
      </div>

      <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div>
          <div class="text-xs font-medium uppercase tracking-wider mb-1.5 text-green-500">Pros</div>
          <ul class="space-y-1">
            {#each selected.pros as pro}
              <li class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300">
                <span class="flex-shrink-0 w-1.5 h-1.5 rounded-full mt-1.5 bg-green-500"></span>
                {pro}
              </li>
            {/each}
          </ul>
        </div>
        <div>
          <div class="text-xs font-medium uppercase tracking-wider mb-1.5 text-red-400">Cons</div>
          <ul class="space-y-1">
            {#each selected.cons as con}
              <li class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300">
                <span class="flex-shrink-0 w-1.5 h-1.5 rounded-full mt-1.5 bg-red-400"></span>
                {con}
              </li>
            {/each}
          </ul>
        </div>
      </div>
    </div>
  {/if}

  <!-- "Which PFD for me?" Quiz -->
  <div class="max-w-[680px] mx-auto">
    <button
      type="button"
      onclick={() => { showQuiz = !showQuiz; if (!showQuiz) resetQuiz(); }}
      class="w-full px-4 py-3 text-sm font-medium rounded-lg border-2 transition-all duration-200
        {showQuiz
          ? 'border-ocean-500 bg-ocean-50 dark:bg-ocean-950/20 text-ocean-600 dark:text-ocean-400'
          : 'border-neutral-200 dark:border-neutral-800 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
    >
      {showQuiz ? 'Close Quiz' : 'Which PFD is right for me? Take the quiz'}
    </button>

    {#if showQuiz}
      <div class="mt-3 rounded-lg border border-ocean-200 dark:border-ocean-800 bg-ocean-50/50 dark:bg-ocean-950/10 p-4 space-y-3">
        {#if quizResult !== null}
          <!-- Quiz result -->
          <div class="text-center space-y-2">
            <div class="text-xs uppercase tracking-wider text-ocean-500 font-medium">Recommendation</div>
            <div class="text-xl font-bold" style="color: {PFD_TYPES[quizResult].color}">{PFD_TYPES[quizResult].type}: {PFD_TYPES[quizResult].name}</div>
            <p class="text-sm text-neutral-600 dark:text-neutral-400">{PFD_TYPES[quizResult].bestUse}</p>
            <div class="flex justify-center gap-3 mt-2">
              <button type="button" onclick={() => { selectedType = quizResult; showQuiz = false; }} class="px-3 py-1.5 text-xs font-medium rounded-lg bg-ocean-600 text-white">View Details</button>
              <button type="button" onclick={resetQuiz} class="px-3 py-1.5 text-xs font-medium rounded-lg border border-neutral-300 dark:border-neutral-700 text-neutral-600 dark:text-neutral-400">Retake Quiz</button>
            </div>
          </div>
        {:else}
          <!-- Quiz question -->
          <div class="text-xs uppercase tracking-wider text-ocean-500 font-medium mb-1">Question {quizStep + 1} of {QUIZ_QUESTIONS.length}</div>
          <div class="text-sm font-semibold text-neutral-900 dark:text-white mb-3">{QUIZ_QUESTIONS[quizStep].question}</div>
          <div class="grid gap-2">
            {#each QUIZ_QUESTIONS[quizStep].options as opt}
              <button
                type="button"
                onclick={() => answerQuiz(opt.resultType)}
                class="text-left px-3 py-2 text-sm rounded-lg border border-neutral-200 dark:border-neutral-800 text-neutral-700 dark:text-neutral-300 hover:bg-ocean-50 dark:hover:bg-ocean-950/20 hover:border-ocean-300 dark:hover:border-ocean-800 transition-colors"
              >
                {opt.label}
              </button>
            {/each}
          </div>
        {/if}
      </div>
    {/if}
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    U.S. Coast Guard PFD classifications. Always wear a PFD appropriate for your conditions. Type I is the only type guaranteed to turn an unconscious person face-up.
  </figcaption>
</figure>
