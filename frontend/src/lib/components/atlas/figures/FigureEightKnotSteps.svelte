<script lang="ts">
  /**
   * Figure Eight Knot (ABoK #570) — Step-by-Step Tying Diagram
   *
   * The universal stopper knot. 3 steps: form a loop, pass tail behind
   * standing part, thread through loop and tighten.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';

  interface Step {
    title: string;
    description: string;
  }

  const STEPS: Step[] = [
    {
      title: 'Form a Loop',
      description: 'Make a single loop by crossing the working end over the standing part, creating an overhand crossing about 8 inches from the bitter end.'
    },
    {
      title: 'Pass Behind the Standing Part',
      description: 'Take the working end behind and around the standing part (away from you), then bring it back toward the front of the loop.'
    },
    {
      title: 'Thread Through and Tighten',
      description: 'Pass the working end down through the original loop from the top. Pull both ends to dress the knot into its distinctive figure-eight shape.'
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
  const ROPE_STANDING = '#0ea5e9';
  const ROPE_WORKING = '#f97316';
  const HIGHLIGHT = '#38bdf8';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Figure Eight Knot — Step by Step
    </h3>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <svg viewBox="0 0 400 320" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Figure eight knot step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <filter id="f8-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <marker id="f8-load-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
    </defs>

    <rect width="400" height="320" rx="12" fill={BG} />

    <!-- Step 1: Form a Loop -->
    {#if currentStep === 0}
      <!-- Standing part going up -->
      <path d="M160,40 L160,140" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- The crossing — working end crosses over standing part -->
      <path d="M160,140 C160,180 260,180 260,140" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Working end continues down from crossing -->
      <path d="M260,140 L260,100 L230,100" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- The loop created below -->
      <path d="M160,140 L160,260" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Loop highlight -->
      <ellipse cx="210" cy="165" rx="55" ry="30" fill="none" stroke={HIGHLIGHT} stroke-width="1.5" stroke-dasharray="5,4" />
      <text x="290" y="165" fill={HIGHLIGHT} font-size="12" font-weight="600">Loop</text>
      <!-- Labels -->
      <text x="130" y="50" fill="#94a3b8" font-size="10" text-anchor="end">Standing part</text>
      <text x="230" y="90" fill="#94a3b8" font-size="10">Working end</text>
      <text x="130" y="270" fill="#94a3b8" font-size="10" text-anchor="end">To load</text>
    {/if}

    <!-- Step 2: Pass Behind Standing Part -->
    {#if currentStep === 1}
      <!-- Standing part going up -->
      <path d="M160,40 L160,130" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Standing part going down -->
      <path d="M160,145 L160,280" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Working end: from the crossing, goes right, then behind/around standing part -->
      <path d="M160,145 C160,190 270,190 270,145 L270,120 C270,80 130,80 130,120 L130,135" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" stroke-linejoin="round" />
      <!-- Direction arrow around standing part -->
      <polygon points="130,135 122,120 138,120" fill={HIGHLIGHT} />
      <!-- Label -->
      <text x="290" y="90" fill={HIGHLIGHT} font-size="11" font-weight="600">Behind &amp;</text>
      <text x="290" y="105" fill={HIGHLIGHT} font-size="11" font-weight="600">around</text>
      <path d="M285,95 L275,100" stroke={HIGHLIGHT} stroke-width="1.5" fill="none" />
      <!-- Standing part labels -->
      <text x="130" y="50" fill="#94a3b8" font-size="10" text-anchor="end">Standing part</text>
    {/if}

    <!-- Step 3: Thread Through and Tighten -->
    {#if currentStep === 2}
      <!-- Standing part up -->
      <path d="M180,40 L180,120" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Standing part down -->
      <path d="M180,180 L180,280" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- The dressed figure-eight knot body -->
      <!-- Lower loop of the 8 -->
      <path d="M180,180 C140,180 130,150 160,140" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Crossing in the middle -->
      <path d="M160,140 C190,130 230,150 220,170" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Upper loop of the 8 -->
      <path d="M220,170 C240,190 230,210 200,210 C170,210 155,195 175,178" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Tail exiting -->
      <path d="M180,120 C210,120 240,130 220,170" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#f8-shadow)" />
      <!-- Figure-8 label -->
      <text x="270" y="155" fill={HIGHLIGHT} font-size="11" font-weight="600">Figure "8"</text>
      <text x="270" y="170" fill={HIGHLIGHT} font-size="11" font-weight="600">shape</text>
      <!-- Load direction: standing part pulls downward through block -->
      <line x1="180" y1="280" x2="180" y2="300" stroke="#ef4444" stroke-width="2" marker-end="url(#f8-load-arrow)" />
      <text x="200" y="300" fill="#ef4444" font-size="9" font-weight="600">Through block</text>
      <!-- Standing part label -->
      <text x="140" y="50" fill="#94a3b8" font-size="10" text-anchor="end">Tail</text>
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
    The figure eight (ABoK #570) — the universal stopper knot that prevents a line from running through a block or fairlead
  </figcaption>
</figure>
