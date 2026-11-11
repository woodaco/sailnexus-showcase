<script lang="ts">
  /**
   * Liferaft Deployment Diagram
   *
   * 4-step deployment sequence with prev/next navigation.
   * Shows the raft from stowed canister to fully inflated.
   * Styled like the knot step diagrams.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';
  import gsap from 'gsap';
  import { tick } from 'svelte';

  interface Step {
    title: string;
    instruction: string;
    detail: string;
    estimatedTime: string;
  }

  const STEPS: Step[] = [
    {
      title: 'Secure Painter',
      instruction: 'Attach the painter line to a strong point on the vessel.',
      detail: 'The painter is a 30-50 ft line packed inside the canister. Tie it to a dedicated strong point, deck cleat, or padeye. This keeps the raft tethered to the boat and triggers inflation when pulled. Use a bowline or the pre-rigged snap shackle.',
      estimatedTime: '~15 sec',
    },
    {
      title: 'Throw Overboard',
      instruction: 'Throw or slide the canister into the water on the lee side.',
      detail: 'The canister floats. Launch it to leeward so wind pushes it toward you, not away. If in a cradle, release the hold-down straps first. Do NOT inflate on deck -- it will block your escape routes.',
      estimatedTime: '~10 sec',
    },
    {
      title: 'Pull Painter to Inflate',
      instruction: 'Give the painter line a sharp, hard pull to trigger the CO2 inflation.',
      detail: 'Pull the full length of the painter and give a sharp tug at the end. The CO2 cylinder fires and the raft inflates in 15-30 seconds.',
      estimatedTime: '~20 sec',
    },
    {
      title: 'Board from Water Level',
      instruction: 'Board the raft from the lowest entry point, stepping down -- never jumping.',
      detail: 'Board from the water level or from the lowest point of the vessel. Step into the raft, do not jump. The entry is a zippered opening or boarding ramp. Assist others aboard.',
      estimatedTime: '~30 sec',
    },
    {
      title: 'Cut Painter When Ready',
      instruction: 'Cut the painter ONLY when the vessel is clearly sinking.',
      detail: 'Use the safety knife stored in the raft. Only cut the painter when you are certain the vessel is going down -- the vessel is your best chance of rescue if it stays afloat. Close the canopy, deploy the sea anchor, and activate EPIRB.',
      estimatedTime: 'When vessel sinks',
    },
  ];

  let currentStep = $state(0);
  let transitioning = $state(false);

  async function animateTransition(from: number, to: number) {
    if (transitioning) return;
    transitioning = true;
    // Simple opacity transition via state change
    currentStep = to;
    await tick();
    // Brief delay for the visual transition
    await new Promise(r => setTimeout(r, 300));
    transitioning = false;
  }

  function prev() {
    if (currentStep > 0) animateTransition(currentStep, currentStep - 1);
  }
  function next() {
    if (currentStep < STEPS.length - 1) animateTransition(currentStep, currentStep + 1);
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center justify-between mb-2">
    <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
      <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
      Interactive figure — step through liferaft deployment
    </div>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <svg viewBox="0 0 500 340" class="w-full max-w-[580px] mx-auto" role="img" aria-label="Liferaft deployment step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <linearGradient id="lr-water" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#1e3a5f" stop-opacity="0.5" />
        <stop offset="100%" stop-color="#0c1a2e" />
      </linearGradient>
      <pattern id="lr-waves" x="0" y="0" width="50" height="20" patternUnits="userSpaceOnUse">
        <path d="M0,10 Q12,5 25,10 Q38,15 50,10" fill="none" stroke="#1e3a5f" stroke-width="0.8" opacity="0.5" />
      </pattern>
      <linearGradient id="lr-canister" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#f97316" />
        <stop offset="100%" stop-color="#c2410c" />
      </linearGradient>
      <linearGradient id="lr-raft" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#f97316" />
        <stop offset="100%" stop-color="#ea580c" />
      </linearGradient>
    </defs>

    <!-- Background -->
    <rect x="0" y="0" width="500" height="340" rx="8" fill="#0f172a" />

    <!-- Step title in SVG -->
    <text x="250" y="28" fill="#e2e8f0" font-size="13" font-weight="700" text-anchor="middle">
      Step {currentStep + 1}: {STEPS[currentStep].title}
    </text>

    <!-- Step time estimate badge -->
    <g transform="translate(380, 40)">
      <rect x="0" y="0" width="100" height="24" rx="5" fill="#f97316" fill-opacity="0.15" stroke="#f97316" stroke-width="0.8" />
      <text x="50" y="16" fill="#fb923c" font-size="8" font-weight="700" text-anchor="middle">{STEPS[currentStep].estimatedTime}</text>
    </g>

    {#if currentStep === 0}
      <!-- STEP 2: Painter secured to strong point -->
      <!-- Deck surface -->
      <rect x="50" y="200" width="400" height="14" rx="2" fill="#3b3020" stroke="#5a4a32" stroke-width="0.8" />
      <path d="M50,214 L50,260 Q250,280 450,260 L450,214 Z" fill="#1e293b" stroke="#334155" stroke-width="1" />
      <rect x="0" y="260" width="500" height="80" fill="url(#lr-water)" />
      <rect x="0" y="260" width="500" height="80" fill="url(#lr-waves)" />

      <!-- Canister on deck, slightly lifted -->
      <ellipse cx="280" cy="172" rx="35" ry="12" fill="url(#lr-canister)" stroke="#c2410c" stroke-width="1" />
      <rect x="245" y="158" width="70" height="14" rx="0" fill="url(#lr-canister)" stroke="#c2410c" stroke-width="1" />
      <ellipse cx="280" cy="158" rx="35" ry="12" fill="#fb923c" stroke="#c2410c" stroke-width="1" />

      <!-- Strong point (padeye) on deck -->
      <circle cx="140" cy="200" r="6" fill="#475569" stroke="#fbbf24" stroke-width="2" />
      <circle cx="140" cy="200" r="2" fill="#fbbf24" />
      <text x="140" y="220" fill="#fbbf24" font-size="7" font-weight="600" text-anchor="middle">Strong Point</text>

      <!-- Painter line from canister to strong point -->
      <path d="M245,168 Q200,175 160,190 Q150,195 140,200" fill="none" stroke="#d4a574" stroke-width="2.5" stroke-linecap="round" />
      <!-- Painter label -->
      <text x="190" y="170" fill="#d4a574" font-size="7" font-weight="600">Painter line</text>

      <!-- Bowline knot indicator at strong point -->
      <circle cx="140" cy="196" r="4" fill="none" stroke="#d4a574" stroke-width="1.5" />

      <!-- Instruction callout -->
      <g transform="translate(300, 60)">
        <rect x="0" y="0" width="150" height="40" rx="4" fill="#22c55e" fill-opacity="0.1" stroke="#22c55e" stroke-width="0.8" />
        <text x="75" y="16" fill="#4ade80" font-size="7" font-weight="700" text-anchor="middle">Tie painter FIRST</text>
        <text x="75" y="28" fill="#86efac" font-size="6" text-anchor="middle">Before launching canister</text>
      </g>

    {:else if currentStep === 1}
      <!-- STEP 2: Canister thrown overboard, floating -->
      <!-- Deck at top -->
      <rect x="280" y="100" width="200" height="12" rx="2" fill="#3b3020" stroke="#5a4a32" stroke-width="0.8" />
      <!-- Hull side -->
      <path d="M280,112 L280,180 Q380,190 480,180 L480,112 Z" fill="#1e293b" stroke="#334155" stroke-width="1" />
      <!-- Deck railing / lifeline -->
      <line x1="280" y1="96" x2="480" y2="96" stroke="#94a3b8" stroke-width="1" />
      <!-- Stanchions -->
      <line x1="310" y1="96" x2="310" y2="100" stroke="#94a3b8" stroke-width="1.5" />
      <line x1="380" y1="96" x2="380" y2="100" stroke="#94a3b8" stroke-width="1.5" />
      <line x1="450" y1="96" x2="450" y2="100" stroke="#94a3b8" stroke-width="1.5" />

      <!-- Water -->
      <rect x="0" y="180" width="500" height="160" fill="url(#lr-water)" />
      <rect x="0" y="180" width="500" height="160" fill="url(#lr-waves)" />
      <!-- Water surface line -->
      <path d="M0,180 Q30,176 60,180 Q90,184 120,180 Q150,176 180,180 Q210,184 240,180 Q270,176 300,180 Q330,184 360,180 Q390,176 420,180 Q450,184 480,180 Q510,176 540,180" fill="none" stroke="#2563eb" stroke-width="1.2" opacity="0.5" />

      <!-- Canister floating in water (lee side) -->
      <ellipse cx="160" cy="184" rx="35" ry="12" fill="url(#lr-canister)" stroke="#c2410c" stroke-width="1" />
      <rect x="125" y="174" width="70" height="10" rx="0" fill="url(#lr-canister)" stroke="#c2410c" stroke-width="1" />
      <ellipse cx="160" cy="174" rx="35" ry="10" fill="#fb923c" stroke="#c2410c" stroke-width="1" />
      <text x="160" y="178" fill="#0f172a" font-size="5" font-weight="700" text-anchor="middle">LIFERAFT</text>

      <!-- "It floats!" label -->
      <text x="160" y="210" fill="#4ade80" font-size="8" font-weight="700" text-anchor="middle">It floats!</text>

      <!-- Painter line from strong point to canister -->
      <circle cx="310" cy="100" r="4" fill="#475569" stroke="#fbbf24" stroke-width="1.5" />
      <path d="M310,104 Q280,140 240,160 Q200,175 195,178" fill="none" stroke="#d4a574" stroke-width="2" stroke-linecap="round" />
      <text x="310" y="90" fill="#fbbf24" font-size="6" font-weight="600" text-anchor="middle">Strong pt</text>

      <!-- Wind arrow showing lee side -->
      <g transform="translate(60, 60)">
        <line x1="0" y1="0" x2="50" y2="0" stroke="#94a3b8" stroke-width="1.5" />
        <polygon points="50,-4 58,0 50,4" fill="#94a3b8" />
        <text x="25" y="-8" fill="#94a3b8" font-size="7" font-weight="600" text-anchor="middle">WIND</text>
        <text x="25" y="14" fill="#64748b" font-size="6" text-anchor="middle">Launch to leeward</text>
      </g>

      <!-- Throw arc -->
      <path d="M300,96 Q240,60 160,170" fill="none" stroke="#fbbf24" stroke-width="1" stroke-dasharray="4 3" opacity="0.5" />
      <polygon points="157,164 160,174 165,164" fill="#fbbf24" opacity="0.5" />

    {:else if currentStep === 2}
      <!-- STEP 3: Pull painter to inflate -->
      <!-- Boat hull (partial, right side) -->
      <rect x="340" y="100" width="150" height="10" rx="2" fill="#3b3020" stroke="#5a4a32" stroke-width="0.8" />
      <path d="M340,110 L340,190 Q415,200 490,190 L490,110 Z" fill="#1e293b" stroke="#334155" stroke-width="1" />

      <!-- Water -->
      <rect x="0" y="190" width="500" height="150" fill="url(#lr-water)" />
      <rect x="0" y="190" width="500" height="150" fill="url(#lr-waves)" />
      <path d="M0,190 Q30,186 60,190 Q90,194 120,190 Q150,186 180,190 Q210,194 240,190 Q270,186 300,190 Q330,194 360,190 Q390,186 420,190 Q450,194 480,190 Q510,186 540,190" fill="none" stroke="#2563eb" stroke-width="1.2" opacity="0.5" />

      <!-- Inflated raft (circular with canopy) -->
      <!-- Outer tube -->
      <ellipse cx="170" cy="195" rx="80" ry="30" fill="#ea580c" fill-opacity="0.3" stroke="#f97316" stroke-width="3" />
      <!-- Inner tube (second chamber) -->
      <ellipse cx="170" cy="195" rx="65" ry="22" fill="#0c1a2e" fill-opacity="0.6" stroke="#f97316" stroke-width="1.5" />
      <!-- Floor -->
      <ellipse cx="170" cy="200" rx="55" ry="15" fill="#1e293b" fill-opacity="0.5" />
      <!-- Canopy arch -->
      <path d="M105,195 Q110,140 170,130 Q230,140 235,195" fill="none" stroke="#fb923c" stroke-width="2" />
      <!-- Canopy side -->
      <path d="M105,195 Q110,145 170,135 Q230,145 235,195" fill="#f97316" fill-opacity="0.1" />
      <!-- Entry opening -->
      <path d="M215,180 Q230,190 235,195" fill="none" stroke="#fbbf24" stroke-width="2" />
      <text x="248" y="188" fill="#fbbf24" font-size="6" font-weight="600">Entry</text>

      <!-- Painter from raft to boat -->
      <path d="M250,195 Q290,170 340,130" fill="none" stroke="#d4a574" stroke-width="2" stroke-linecap="round" />
      <text x="300" y="155" fill="#d4a574" font-size="6" font-weight="600">Painter</text>

      <!-- CO2 bottle indicator -->
      <text x="170" y="170" fill="#94a3b8" font-size="6" text-anchor="middle" font-style="italic">CO2 inflated</text>

      <!-- Pull painter callout -->
      <g transform="translate(300, 50)">
        <rect x="0" y="0" width="160" height="44" rx="4" fill="#fbbf24" fill-opacity="0.1" stroke="#fbbf24" stroke-width="0.8" />
        <text x="80" y="14" fill="#fbbf24" font-size="7" font-weight="700" text-anchor="middle">Sharp pull on painter</text>
        <text x="80" y="25" fill="#fcd34d" font-size="6" text-anchor="middle">fires CO2 — inflates in ~20 sec</text>
        <text x="80" y="37" fill="#ef4444" font-size="6" font-weight="600" text-anchor="middle">Cut painter ONLY when vessel is sinking</text>
      </g>

      <!-- Person boarding (small figure at entry) -->
      <g transform="translate(230, 176)">
        <circle cx="0" cy="-8" r="5" fill="#94a3b8" opacity="0.7" />
        <line x1="0" y1="-3" x2="0" y2="10" stroke="#94a3b8" stroke-width="1.5" opacity="0.6" />
        <line x1="0" y1="2" x2="-8" y2="10" stroke="#94a3b8" stroke-width="1.2" opacity="0.5" />
        <line x1="0" y1="2" x2="8" y2="-2" stroke="#94a3b8" stroke-width="1.2" opacity="0.5" />
      </g>

    {:else if currentStep === 3}
      <!-- STEP 4: Board from water level -->
      <rect x="340" y="100" width="150" height="10" rx="2" fill="#3b3020" stroke="#5a4a32" stroke-width="0.8" />
      <path d="M340,110 L340,190 Q415,200 490,190 L490,110 Z" fill="#1e293b" stroke="#334155" stroke-width="1" />
      <rect x="0" y="190" width="500" height="150" fill="url(#lr-water)" />
      <rect x="0" y="190" width="500" height="150" fill="url(#lr-waves)" />
      <path d="M0,190 Q30,186 60,190 Q90,194 120,190 Q150,186 180,190 Q210,194 240,190 Q270,186 300,190 Q330,194 360,190 Q390,186 420,190 Q450,194 480,190" fill="none" stroke="#2563eb" stroke-width="1.2" opacity="0.5" />

      <!-- Inflated raft -->
      <ellipse cx="170" cy="195" rx="80" ry="30" fill="#ea580c" fill-opacity="0.3" stroke="#f97316" stroke-width="3" />
      <ellipse cx="170" cy="195" rx="65" ry="22" fill="#0c1a2e" fill-opacity="0.6" stroke="#f97316" stroke-width="1.5" />
      <path d="M105,195 Q110,140 170,130 Q230,140 235,195" fill="#f97316" fill-opacity="0.1" stroke="#fb923c" stroke-width="2" />
      <!-- Entry opening highlighted -->
      <path d="M215,180 Q230,190 235,195" fill="none" stroke="#22c55e" stroke-width="3" />
      <text x="248" y="185" fill="#22c55e" font-size="7" font-weight="700">ENTRY</text>

      <!-- Person stepping down into raft -->
      <g transform="translate(225, 170)">
        <circle cx="0" cy="-12" r="6" fill="#22c55e" opacity="0.8" />
        <line x1="0" y1="-6" x2="0" y2="12" stroke="#22c55e" stroke-width="2" opacity="0.7" />
        <line x1="0" y1="0" x2="-10" y2="10" stroke="#22c55e" stroke-width="1.5" opacity="0.6" />
        <line x1="0" y1="0" x2="10" y2="6" stroke="#22c55e" stroke-width="1.5" opacity="0.6" />
        <line x1="0" y1="12" x2="-6" y2="22" stroke="#22c55e" stroke-width="1.5" opacity="0.6" />
        <line x1="0" y1="12" x2="6" y2="22" stroke="#22c55e" stroke-width="1.5" opacity="0.6" />
      </g>
      <!-- Arrow showing step-down motion -->
      <path d="M240,155 Q235,165 230,175" fill="none" stroke="#22c55e" stroke-width="1.5" stroke-dasharray="3 2" />
      <polygon points="228,173 230,179 234,173" fill="#22c55e" />
      <text x="255" y="155" fill="#22c55e" font-size="7" font-weight="600">Step DOWN</text>
      <text x="255" y="165" fill="#22c55e" font-size="7">Never jump!</text>

      <!-- Warning -->
      <g transform="translate(60, 60)">
        <rect x="0" y="0" width="150" height="34" rx="4" fill="#22c55e" fill-opacity="0.1" stroke="#22c55e" stroke-width="0.8" />
        <text x="75" y="14" fill="#4ade80" font-size="7" font-weight="700" text-anchor="middle">Board from lowest point</text>
        <text x="75" y="26" fill="#86efac" font-size="6" text-anchor="middle">Assist others from inside</text>
      </g>

    {:else}
      <!-- STEP 5: Cut painter when vessel sinking -->
      <rect x="0" y="190" width="500" height="150" fill="url(#lr-water)" />
      <rect x="0" y="190" width="500" height="150" fill="url(#lr-waves)" />
      <path d="M0,190 Q30,186 60,190 Q90,194 120,190 Q150,186 180,190 Q210,194 240,190 Q270,186 300,190 Q330,194 360,190 Q390,186 420,190 Q450,194 480,190" fill="none" stroke="#2563eb" stroke-width="1.2" opacity="0.5" />

      <!-- Vessel sinking (partially submerged) -->
      <g transform="translate(380, 160)" opacity="0.5">
        <rect x="-20" y="10" width="80" height="8" rx="2" fill="#3b3020" stroke="#5a4a32" stroke-width="0.5" />
        <path d="M-20,18 L-20,45 Q20,55 60,45 L60,18 Z" fill="#1e293b" stroke="#334155" stroke-width="0.8" />
        <!-- Tilted mast -->
        <line x1="20" y1="10" x2="10" y2="-20" stroke="#94a3b8" stroke-width="1.5" />
      </g>
      <!-- Bubbles (sinking indication) -->
      <circle cx="390" cy="195" r="3" fill="none" stroke="#2563eb" stroke-width="0.8" opacity="0.4">
        <animate attributeName="cy" values="195;180;195" dur="2s" repeatCount="indefinite" />
        <animate attributeName="opacity" values="0.4;0;0.4" dur="2s" repeatCount="indefinite" />
      </circle>
      <circle cx="410" cy="200" r="2" fill="none" stroke="#2563eb" stroke-width="0.6" opacity="0.3">
        <animate attributeName="cy" values="200;185;200" dur="1.8s" repeatCount="indefinite" />
      </circle>

      <!-- Inflated raft (free floating) -->
      <ellipse cx="150" cy="195" rx="80" ry="30" fill="#ea580c" fill-opacity="0.3" stroke="#f97316" stroke-width="3" />
      <ellipse cx="150" cy="195" rx="65" ry="22" fill="#0c1a2e" fill-opacity="0.6" stroke="#f97316" stroke-width="1.5" />
      <path d="M85,195 Q90,140 150,130 Q210,140 215,195" fill="#f97316" fill-opacity="0.1" stroke="#fb923c" stroke-width="2" />

      <!-- Cut painter line (severed) -->
      <path d="M230,195 L270,195" fill="none" stroke="#d4a574" stroke-width="2" stroke-dasharray="4 2" opacity="0.4" />
      <!-- Cut mark (X) -->
      <g transform="translate(270, 195)">
        <line x1="-5" y1="-5" x2="5" y2="5" stroke="#ef4444" stroke-width="2" />
        <line x1="5" y1="-5" x2="-5" y2="5" stroke="#ef4444" stroke-width="2" />
      </g>
      <text x="280" y="188" fill="#ef4444" font-size="7" font-weight="700">CUT</text>

      <!-- Knife icon -->
      <g transform="translate(130, 80)">
        <rect x="0" y="0" width="110" height="44" rx="4" fill="#ef4444" fill-opacity="0.1" stroke="#ef4444" stroke-width="0.8" />
        <text x="55" y="14" fill="#f87171" font-size="7" font-weight="700" text-anchor="middle">Cut painter ONLY when</text>
        <text x="55" y="25" fill="#f87171" font-size="7" font-weight="700" text-anchor="middle">vessel is SINKING</text>
        <text x="55" y="38" fill="#fca5a5" font-size="6" text-anchor="middle">Use raft's safety knife</text>
      </g>

      <!-- Sea anchor deployed -->
      <path d="M70,195 L40,210 L50,230" fill="none" stroke="#94a3b8" stroke-width="1" stroke-dasharray="3 2" />
      <text x="30" y="240" fill="#94a3b8" font-size="6">Sea anchor</text>

      <!-- EPIRB active indicator -->
      <g transform="translate(160, 150)">
        <circle cx="0" cy="0" r="4" fill="#f97316" opacity="0.8">
          <animate attributeName="opacity" values="0.8;0.3;0.8" dur="1s" repeatCount="indefinite" />
        </circle>
        <text x="8" y="3" fill="#fb923c" font-size="6" font-weight="600">EPIRB active</text>
      </g>
    {/if}

    <!-- Step indicators at bottom -->
    <g transform="translate(115, 305)">
      {#each STEPS as _, i}
        <circle
          cx={i * 45}
          cy="0"
          r={i === currentStep ? 6 : 4}
          fill={i === currentStep ? '#f97316' : i < currentStep ? '#22c55e' : '#334155'}
          stroke={i === currentStep ? '#fb923c' : 'none'}
          stroke-width="1.5"
        />
        <text
          x={i * 45}
          y="16"
          fill={i === currentStep ? '#fb923c' : '#64748b'}
          font-size="6"
          font-weight={i === currentStep ? '700' : '400'}
          text-anchor="middle"
        >{i + 1}</text>
      {/each}
      <!-- Progress line -->
      <line x1="0" y1="0" x2={4 * 45} y2="0" stroke="#334155" stroke-width="1" opacity="0.3" />
    </g>
  </svg>

  <!-- Navigation -->
  <div class="flex items-center justify-center gap-3 max-w-[580px] mx-auto">
    <button
      type="button"
      onclick={prev}
      disabled={currentStep === 0}
      class="inline-flex items-center gap-1 px-3 py-1.5 text-sm font-medium rounded-lg border border-neutral-200 dark:border-neutral-800 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-50 dark:hover:bg-neutral-900 transition-colors disabled:opacity-30 disabled:cursor-not-allowed"
    >
      <ChevronLeft class="w-4 h-4" />
      Prev
    </button>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400 min-w-[80px] text-center">
      {currentStep + 1} / {STEPS.length}
    </span>
    <button
      type="button"
      onclick={next}
      disabled={currentStep === STEPS.length - 1}
      class="inline-flex items-center gap-1 px-3 py-1.5 text-sm font-medium rounded-lg border border-neutral-200 dark:border-neutral-800 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-50 dark:hover:bg-neutral-900 transition-colors disabled:opacity-30 disabled:cursor-not-allowed"
    >
      Next
      <ChevronRight class="w-4 h-4" />
    </button>
  </div>

  <!-- Step detail -->
  <div class="max-w-[580px] mx-auto rounded-lg bg-neutral-50 dark:bg-neutral-900 p-4">
    <div class="text-sm font-semibold text-neutral-900 dark:text-white mb-1">
      {STEPS[currentStep].instruction}
    </div>
    <div class="text-sm text-neutral-700 dark:text-neutral-300">
      {STEPS[currentStep].detail}
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Liferaft deployment sequence. Remember: step down into the raft, never jump. A raft is your last resort — stay with the vessel as long as safely possible.
  </figcaption>
</figure>
