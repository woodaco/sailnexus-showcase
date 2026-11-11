<script lang="ts">
  /**
   * Sheet Bend (ABoK #1431) — Step-by-Step Tying Diagram
   *
   * Joins two lines of different diameter. The larger line forms a bight,
   * the smaller line threads through. 4 steps.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';

  interface Step {
    title: string;
    description: string;
  }

  const STEPS: Step[] = [
    {
      title: 'Form a Bight in the Larger Line',
      description: 'Take the thicker (larger diameter) line and fold it back on itself to form a U-shaped bight. Hold the bight open with the two legs pointing upward.'
    },
    {
      title: 'Thread the Smaller Line Up Through',
      description: 'Pass the working end of the thinner line up through the bight from underneath. Pull enough through to have plenty of working length.'
    },
    {
      title: 'Wrap Around the Bight',
      description: 'Take the working end of the smaller line behind both legs of the bight, wrapping around the back of the U-shape from one side to the other.'
    },
    {
      title: 'Tuck Under Itself and Tighten',
      description: 'Tuck the working end of the smaller line under its own standing part (but over the bight). Pull all four ends to tighten. Both tails should exit on the same side for maximum security.'
    }
  ];

  let currentStep = $state(0);

  function prev() {
    if (currentStep > 0) currentStep--;
  }
  function next() {
    if (currentStep < STEPS.length - 1) currentStep++;
  }

  const BG = '#0c1425';
  const ROPE_LARGE = '#0ea5e9';
  const ROPE_SMALL = '#f97316';
  const HIGHLIGHT = '#38bdf8';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Sheet Bend — Step by Step
    </h3>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <svg viewBox="0 0 400 320" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Sheet bend step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <filter id="sb-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <marker id="sb-load-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
    </defs>

    <rect width="400" height="320" rx="12" fill={BG} />

    <!-- Step 1: Form a Bight -->
    {#if currentStep === 0}
      <!-- Larger line — thick rope forming a bight (U-shape) -->
      <path d="M120,50 L120,180 C120,230 220,230 220,180 L220,50" stroke={ROPE_LARGE} stroke-width="10" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Bight label -->
      <text x="170" y="250" text-anchor="middle" fill={HIGHLIGHT} font-size="12" font-weight="600">Bight</text>
      <path d="M145,240 C155,255 185,255 195,240" stroke={HIGHLIGHT} stroke-width="1.5" fill="none" stroke-dasharray="4,3" />
      <!-- Larger line label -->
      <text x="100" y="45" fill={ROPE_LARGE} font-size="10" text-anchor="end">Larger line</text>
      <!-- Thickness indicators -->
      <text x="250" y="100" fill="#94a3b8" font-size="9">Thicker rope</text>
      <line x1="245" y1="98" x2="228" y2="100" stroke="#94a3b8" stroke-width="1" />
      <!-- Smaller line waiting below -->
      <path d="M280,290 L280,180" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <text x="295" y="240" fill={ROPE_SMALL} font-size="10">Smaller line</text>
    {/if}

    <!-- Step 2: Thread Up Through Bight -->
    {#if currentStep === 1}
      <!-- Larger line bight -->
      <path d="M130,50 L130,180 C130,225 220,225 220,180 L220,50" stroke={ROPE_LARGE} stroke-width="10" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Smaller line comes up through the bight -->
      <path d="M280,290 L175,290 L175,220 L175,140" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" stroke-linejoin="round" />
      <!-- Direction arrow -->
      <polygon points="175,140 168,156 182,156" fill={HIGHLIGHT} />
      <!-- Label -->
      <text x="260" y="170" fill={HIGHLIGHT} font-size="11" font-weight="600">Up through</text>
      <text x="260" y="185" fill={HIGHLIGHT} font-size="11" font-weight="600">the bight</text>
      <line x1="250" y1="177" x2="183" y2="180" stroke={HIGHLIGHT} stroke-width="1.5" />
      <!-- Standing part label -->
      <text x="295" y="285" fill="#94a3b8" font-size="9">Standing part</text>
    {/if}

    <!-- Step 3: Wrap Around the Bight -->
    {#if currentStep === 2}
      <!-- Larger line bight -->
      <path d="M140,50 L140,180 C140,225 230,225 230,180 L230,50" stroke={ROPE_LARGE} stroke-width="10" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Smaller line: up through bight then wrapping behind both legs -->
      <path d="M300,290 L185,290 L185,220 L185,130" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" opacity="0.4" stroke-linejoin="round" />
      <!-- Wrapping around behind -->
      <path d="M185,130 L185,115 C185,100 130,95 125,115" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Behind the bight (dashed) -->
      <path d="M125,115 L125,130 C125,145 245,145 245,130 L245,115" stroke={ROPE_SMALL} stroke-width="5" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <!-- Comes out the other side -->
      <path d="M245,115 L245,100 L260,90" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Wrap arrow -->
      <path d="M260,85 C280,80 285,155 265,155" stroke={HIGHLIGHT} stroke-width="1.5" fill="none" stroke-dasharray="4,3" />
      <text x="290" y="115" fill={HIGHLIGHT} font-size="11" font-weight="600">Behind</text>
      <text x="290" y="130" fill={HIGHLIGHT} font-size="11" font-weight="600">both legs</text>
    {/if}

    <!-- Step 4: Tuck Under Itself and Tighten -->
    {#if currentStep === 3}
      <!-- Larger line bight (dressed knot position) -->
      <path d="M130,50 L130,170 C130,210 230,210 230,170 L230,50" stroke={ROPE_LARGE} stroke-width="10" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Smaller line: complete path through knot -->
      <!-- Standing part -->
      <path d="M310,290 L185,290 L185,210" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" opacity="0.5" stroke-linejoin="round" />
      <!-- Up through bight -->
      <path d="M185,210 L185,140" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Around behind both legs -->
      <path d="M185,140 C185,120 125,115 125,140 C125,155 240,155 240,140 C240,120 200,118 195,135" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Tucked under own standing part -->
      <path d="M195,135 L190,155 L180,165" stroke={ROPE_SMALL} stroke-width="6" stroke-linecap="round" fill="none" filter="url(#sb-shadow)" />
      <!-- Tuck highlight -->
      <circle cx="190" cy="148" r="12" fill="none" stroke="#22c55e" stroke-width="1.5" stroke-dasharray="4,3" />
      <text x="50" y="145" fill="#22c55e" font-size="10" font-weight="700">Tuck under</text>
      <text x="50" y="158" fill="#22c55e" font-size="10" font-weight="700">own standing part</text>
      <line x1="110" y1="150" x2="178" y2="148" stroke="#22c55e" stroke-width="1.5" />
      <!-- Load direction arrows -->
      <line x1="130" y1="50" x2="130" y2="30" stroke="#ef4444" stroke-width="2" marker-end="url(#sb-load-arrow)" />
      <text x="110" y="30" fill="#ef4444" font-size="9" text-anchor="end">Load</text>
      <line x1="310" y1="290" x2="340" y2="290" stroke="#ef4444" stroke-width="2" marker-end="url(#sb-load-arrow)" />
      <text x="348" y="295" fill="#ef4444" font-size="9">Load</text>
      <!-- Same-side note -->
      <text x="200" y="280" text-anchor="middle" fill="#94a3b8" font-size="9">Both tails exit the same side</text>
      <!-- Completion badge -->
      <circle cx="50" cy="50" r="18" fill="#22c55e" fill-opacity="0.2" stroke="#22c55e" stroke-width="2" />
      <text x="50" y="55" text-anchor="middle" fill="#22c55e" font-size="18">&#10003;</text>
    {/if}

    <!-- Step number badge -->
    <circle cx="30" cy="300" r="14" fill="#1e3a5f" stroke="#38bdf8" stroke-width="1.5" />
    <text x="30" y="305" text-anchor="middle" fill="#38bdf8" font-size="13" font-weight="700">{currentStep + 1}</text>
  </svg>

  <div class="mt-4 space-y-1">
    <h4 class="text-base font-bold text-neutral-900 dark:text-white">{STEPS[currentStep].title}</h4>
    <p class="text-sm text-neutral-600 dark:text-neutral-400">{STEPS[currentStep].description}</p>
  </div>

  <div class="flex items-center justify-between mt-5 pt-4 border-t border-neutral-200 dark:border-neutral-800">
    <button
      type="button"
      onclick={prev}
      disabled={currentStep === 0}
      class="inline-flex items-center gap-1.5 px-4 py-2 rounded-lg text-sm font-medium transition-colors
        {currentStep === 0
          ? 'text-neutral-400 dark:text-neutral-600 cursor-not-allowed'
          : 'text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
    >
      <ChevronLeft class="w-4 h-4" />
      Previous
    </button>

    <div class="flex gap-2">
      {#each STEPS as _, i}
        <button
          type="button"
          onclick={() => (currentStep = i)}
          class="w-2.5 h-2.5 rounded-full transition-colors {i === currentStep
            ? 'bg-ocean-500'
            : i < currentStep
              ? 'bg-ocean-300 dark:bg-ocean-700'
              : 'bg-neutral-300 dark:bg-neutral-700'}"
          aria-label="Go to step {i + 1}"
        ></button>
      {/each}
    </div>

    <button
      type="button"
      onclick={next}
      disabled={currentStep === STEPS.length - 1}
      class="inline-flex items-center gap-1.5 px-4 py-2 rounded-lg text-sm font-medium transition-colors
        {currentStep === STEPS.length - 1
          ? 'text-neutral-400 dark:text-neutral-600 cursor-not-allowed'
          : 'text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
    >
      Next
      <ChevronRight class="w-4 h-4" />
    </button>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-3 italic">
    The sheet bend (ABoK #1431) — the go-to knot for joining two lines of different diameter
  </figcaption>
</figure>
