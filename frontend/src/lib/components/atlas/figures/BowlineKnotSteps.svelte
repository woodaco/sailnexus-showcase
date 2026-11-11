<script lang="ts">
  /**
   * Bowline Knot (ABoK #1010) — Step-by-Step Tying Diagram
   *
   * SVG walkthrough of the bowline using the classic rabbit-hole mnemonic.
   * 5 sequential steps with prev/next navigation. Dark-mode aware.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';

  interface Step {
    title: string;
    mnemonic: string;
    description: string;
  }

  const STEPS: Step[] = [
    {
      title: 'Form the Loop',
      mnemonic: 'Make the rabbit hole',
      description: 'Lay the standing part down. Form a small overhand loop (the "rabbit hole") in the standing part by twisting it away from you, leaving a long working end.'
    },
    {
      title: 'Up Through the Loop',
      mnemonic: 'The rabbit comes out of the hole',
      description: 'Pass the working end up through the loop from underneath.'
    },
    {
      title: 'Around the Standing Part',
      mnemonic: 'Around the tree',
      description: 'Bring the working end behind and around the standing part (the "tree"), passing from left to right behind it.'
    },
    {
      title: 'Back Down the Loop',
      mnemonic: 'Back down the hole',
      description: 'Tuck the working end back down through the same loop it came up through, parallel to where it first emerged.'
    },
    {
      title: 'Dress and Set',
      mnemonic: 'The finished bowline',
      description: 'Pull the standing part and the working-end loop apart to tighten. The knot forms a fixed loop that will not slip or bind under load.'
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
  <!-- Title -->
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Bowline Knot — Step by Step
    </h3>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <!-- SVG Diagram -->
  <svg viewBox="0 0 400 320" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Bowline knot step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <filter id="bowline-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <marker id="bowline-load-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
    </defs>

    <!-- Background -->
    <rect width="400" height="320" rx="12" fill={BG} />

    <!-- Step 1: Form the Loop -->
    {#if currentStep === 0}
      <!-- Standing part (vertical line going down) -->
      <path d="M200,280 L200,160" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- The loop ("rabbit hole") -->
      <ellipse cx="200" cy="140" rx="30" ry="25" fill="none" stroke={ROPE_STANDING} stroke-width="8" filter="url(#bowline-shadow)" />
      <!-- Standing part continues up -->
      <path d="M200,115 L200,50" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- Working end (pointing right from bottom) -->
      <path d="M200,280 L320,280" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- Loop label -->
      <text x="255" y="142" fill={HIGHLIGHT} font-size="12" font-weight="600">"Rabbit hole"</text>
      <line x1="240" y1="142" x2="232" y2="142" stroke={HIGHLIGHT} stroke-width="1.5" />
      <!-- Standing part label -->
      <text x="150" y="230" fill="#94a3b8" font-size="10" text-anchor="end">Standing part</text>
      <line x1="155" y1="226" x2="192" y2="220" stroke="#94a3b8" stroke-width="1" />
      <!-- Working end label -->
      <text x="310" y="270" fill="#94a3b8" font-size="10" text-anchor="middle">Working end</text>
      <line x1="290" y1="272" x2="280" y2="278" stroke="#94a3b8" stroke-width="1" />
    {/if}

    <!-- Step 2: Up Through the Loop -->
    {#if currentStep === 1}
      <!-- Standing part below -->
      <path d="M180,280 L180,170" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- The loop -->
      <path d="M180,170 C180,130 220,130 220,170" stroke={ROPE_STANDING} stroke-width="8" fill="none" filter="url(#bowline-shadow)" />
      <!-- Standing part continues up -->
      <path d="M220,170 L220,50" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- Working end comes up through loop -->
      <path d="M180,280 L250,280 L250,200 L200,195 L200,110" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" stroke-linejoin="round" />
      <!-- Arrow showing direction UP through loop -->
      <polygon points="200,110 192,125 208,125" fill={HIGHLIGHT} />
      <!-- Label -->
      <text x="280" y="200" fill={HIGHLIGHT} font-size="12" font-weight="600">Up through</text>
      <text x="280" y="215" fill={HIGHLIGHT} font-size="12" font-weight="600">the hole</text>
    {/if}

    <!-- Step 3: Around the Standing Part -->
    {#if currentStep === 2}
      <!-- Standing part below -->
      <path d="M180,280 L180,170" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- The loop -->
      <path d="M180,170 C180,130 220,130 220,170" stroke={ROPE_STANDING} stroke-width="8" fill="none" filter="url(#bowline-shadow)" />
      <!-- Standing part continues up (the "tree") -->
      <path d="M220,170 L220,40" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- Working end: up through loop, then around the standing part -->
      <path d="M180,280 L250,280 L250,200 L200,195 L200,100 L200,80 C200,65 240,65 240,80 L240,100" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" stroke-linejoin="round" />
      <!-- Arrow showing direction around -->
      <polygon points="240,100 233,86 248,86" fill={HIGHLIGHT} />
      <!-- "Tree" label -->
      <text x="260" y="60" fill="#4ade80" font-size="12" font-weight="600">"The tree"</text>
      <line x1="255" y1="58" x2="228" y2="55" stroke="#4ade80" stroke-width="1.5" />
      <!-- Arrow label -->
      <text x="280" y="108" fill={HIGHLIGHT} font-size="12" font-weight="600">Around</text>
      <text x="280" y="123" fill={HIGHLIGHT} font-size="12" font-weight="600">the tree</text>
    {/if}

    <!-- Step 4: Back Down the Loop -->
    {#if currentStep === 3}
      <!-- Standing part below -->
      <path d="M180,280 L180,170" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- The loop -->
      <path d="M180,170 C180,130 220,130 220,170" stroke={ROPE_STANDING} stroke-width="8" fill="none" filter="url(#bowline-shadow)" />
      <!-- Standing part up -->
      <path d="M220,170 L220,40" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- Working end: full path — up, around, and back down -->
      <path d="M180,280 L250,280 L250,200 L200,195 L200,100 L200,70 C200,55 240,55 240,70 L240,100 L210,100 L210,180" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" stroke-linejoin="round" />
      <!-- Arrow showing direction back down -->
      <polygon points="210,180 203,165 218,165" fill={HIGHLIGHT} />
      <!-- Label -->
      <text x="80" y="165" fill={HIGHLIGHT} font-size="12" font-weight="600">Back down</text>
      <text x="80" y="180" fill={HIGHLIGHT} font-size="12" font-weight="600">the hole</text>
      <line x1="140" y1="172" x2="172" y2="172" stroke={HIGHLIGHT} stroke-width="1.5" />
    {/if}

    <!-- Step 5: Dressed Knot -->
    {#if currentStep === 4}
      <!-- Standing part going down (under tension) -->
      <path d="M200,290 L200,195" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- Knot body — the dressed bowline -->
      <!-- Collar wraps -->
      <ellipse cx="200" cy="170" rx="22" ry="14" fill="none" stroke={ROPE_STANDING} stroke-width="8" filter="url(#bowline-shadow)" />
      <!-- Standing part up through knot -->
      <path d="M200,156 L200,50" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- The fixed loop (big loop to the right) -->
      <path d="M200,195 C260,195 290,140 290,120 C290,90 250,80 230,95 C215,105 210,130 215,156" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- Tail of working end exits up-left -->
      <path d="M188,158 L160,140 L140,145" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#bowline-shadow)" />
      <!-- Load direction arrows -->
      <line x1="200" y1="290" x2="200" y2="265" stroke="#ef4444" stroke-width="2" marker-end="url(#bowline-load-arrow)" />
      <text x="220" y="280" fill="#ef4444" font-size="10" font-weight="600">Load</text>
      <!-- Labels -->
      <text x="310" y="120" fill={HIGHLIGHT} font-size="12" font-weight="600">Fixed loop</text>
      <text x="310" y="135" fill={HIGHLIGHT} font-size="10">(won't slip)</text>
      <line x1="305" y1="120" x2="292" y2="118" stroke={HIGHLIGHT} stroke-width="1.5" />
      <text x="115" y="138" fill="#94a3b8" font-size="10" text-anchor="end">Tail</text>
      <text x="200" y="42" fill="#94a3b8" font-size="10" text-anchor="middle">Standing part</text>
      <!-- Checkmark badge -->
      <circle cx="55" cy="50" r="18" fill="#22c55e" fill-opacity="0.2" stroke="#22c55e" stroke-width="2" />
      <text x="55" y="55" text-anchor="middle" fill="#22c55e" font-size="18">&#10003;</text>
    {/if}

    <!-- Step number badge -->
    <circle cx="30" cy="300" r="14" fill="#1e3a5f" stroke="#38bdf8" stroke-width="1.5" />
    <text x="30" y="305" text-anchor="middle" fill="#38bdf8" font-size="13" font-weight="700">{currentStep + 1}</text>
  </svg>

  <!-- Step Info -->
  <div class="mt-4 space-y-1">
    <div class="flex items-center gap-2">
      <span class="text-sm font-semibold text-ocean-600 dark:text-ocean-400 italic">
        "{STEPS[currentStep].mnemonic}"
      </span>
    </div>
    <h4 class="text-base font-bold text-neutral-900 dark:text-white">{STEPS[currentStep].title}</h4>
    <p class="text-sm text-neutral-600 dark:text-neutral-400">{STEPS[currentStep].description}</p>
  </div>

  <!-- Navigation -->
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

    <!-- Step dots -->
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
    The bowline (ABoK #1010) — "King of Knots" — creates a fixed loop that won't slip under load
  </figcaption>
</figure>
