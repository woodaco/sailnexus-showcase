<script lang="ts">
  /**
   * Clove Hitch (ABoK #1245) — Step-by-Step Tying Diagram
   *
   * Two successive half-hitches around a post or rail.
   * Commonly used for hanging fenders. 3 steps.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';

  interface Step {
    title: string;
    description: string;
  }

  const STEPS: Step[] = [
    {
      title: 'First Half-Hitch',
      description: 'Pass the working end over the post (or rail) from front to back. Bring it around and cross over the standing part to form the first half-hitch.'
    },
    {
      title: 'Second Half-Hitch',
      description: 'Continue in the same direction — pass the working end over the post again, beside the first wrap. The second turn mirrors the first, crossing over the standing part a second time.'
    },
    {
      title: 'Tuck and Tighten',
      description: 'Tuck the working end under the second crossing. Pull both ends to snug the hitch against the post. The two crossings jam against each other, locking the hitch in place.'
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
  const POST_FILL = '#475569';
  const POST_STROKE = '#64748b';
  const HIGHLIGHT = '#38bdf8';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Clove Hitch — Step by Step
    </h3>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <svg viewBox="0 0 400 320" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Clove hitch step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <filter id="ch-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <marker id="ch-load-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
    </defs>

    <rect width="400" height="320" rx="12" fill={BG} />

    <!-- Post (vertical rail) — always visible -->
    <rect x="185" y="30" width="30" height="260" rx="6" fill={POST_FILL} stroke={POST_STROKE} stroke-width="2" filter="url(#ch-shadow)" />
    <text x="200" y="22" text-anchor="middle" fill="#64748b" font-size="9" font-style="italic">Post / rail</text>

    <!-- Step 1: First Half-Hitch -->
    {#if currentStep === 0}
      <!-- Standing part coming from left -->
      <path d="M40,140 L185,140" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Wrap over and behind the post -->
      <path d="M185,140 C185,140 200,120 215,130 L215,140" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Behind the post (dashed to show it's behind) -->
      <path d="M215,140 L215,170" stroke={ROPE_STANDING} stroke-width="6" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <!-- Coming back around the front, crossing over standing part -->
      <path d="M215,170 C230,185 230,190 215,195 L185,195" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Working end continues -->
      <path d="M185,195 L140,195" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Arrow showing direction -->
      <polygon points="140,195 155,188 155,202" fill={HIGHLIGHT} />
      <!-- Crossing point highlight -->
      <circle cx="185" cy="167" r="15" fill="none" stroke={HIGHLIGHT} stroke-width="1.5" stroke-dasharray="4,3" />
      <text x="280" y="160" fill={HIGHLIGHT} font-size="11" font-weight="600">Crosses over</text>
      <text x="280" y="175" fill={HIGHLIGHT} font-size="11" font-weight="600">standing part</text>
      <line x1="270" y1="165" x2="202" y2="167" stroke={HIGHLIGHT} stroke-width="1" />
      <!-- Labels -->
      <text x="60" y="133" fill="#94a3b8" font-size="10">Standing part</text>
    {/if}

    <!-- Step 2: Second Half-Hitch -->
    {#if currentStep === 1}
      <!-- Standing part (dim first wrap) -->
      <path d="M40,130 L185,130" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" opacity="0.4" />
      <!-- First wrap around post (dimmed) -->
      <path d="M185,130 C200,115 215,120 215,135 L215,165 C230,180 230,185 215,190 L185,190" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" opacity="0.4" />
      <!-- Second wrap: continues around post again -->
      <path d="M185,190 C170,200 170,210 185,215" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Goes over the post -->
      <path d="M185,215 C200,205 215,205 215,215" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Behind and back around -->
      <path d="M215,215 L215,240" stroke={ROPE_WORKING} stroke-width="6" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <path d="M215,240 C230,252 230,258 215,260 L160,260" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Direction arrow -->
      <polygon points="160,260 175,253 175,267" fill={HIGHLIGHT} />
      <!-- Labels -->
      <text x="280" y="210" fill={HIGHLIGHT} font-size="11" font-weight="600">Second wrap</text>
      <text x="280" y="225" fill={HIGHLIGHT} font-size="11" font-weight="600">same direction</text>
      <!-- Bracket showing two wraps -->
      <path d="M240,130 L250,130 L250,260 L240,260" stroke="#94a3b8" stroke-width="1" fill="none" />
      <text x="260" y="185" fill="#94a3b8" font-size="9" writing-mode="tb">Two half-hitches</text>
    {/if}

    <!-- Step 3: Tuck and Tighten -->
    {#if currentStep === 2}
      <!-- Full clove hitch dressed -->
      <!-- Standing part from left -->
      <path d="M40,130 L185,130" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- First wrap: over post, behind, and crossing -->
      <path d="M185,130 C200,115 215,120 215,135 L215,165 C228,178 228,182 215,185 L185,185" stroke={ROPE_STANDING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Second wrap: around post -->
      <path d="M185,185 C170,195 170,205 185,210 C200,200 215,200 215,210 L215,235 C228,248 228,252 215,255" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Tuck under the second crossing -->
      <path d="M215,255 L195,255 C188,250 185,245 190,238" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Working end exits -->
      <path d="M190,238 L175,220" stroke={ROPE_WORKING} stroke-width="8" stroke-linecap="round" fill="none" filter="url(#ch-shadow)" />
      <!-- Tuck highlight -->
      <text x="270" y="248" fill="#22c55e" font-size="11" font-weight="700">Tucked under</text>
      <line x1="265" y1="248" x2="220" y2="252" stroke="#22c55e" stroke-width="1.5" />
      <!-- Load direction arrows -->
      <line x1="55" y1="130" x2="35" y2="130" stroke="#ef4444" stroke-width="2" marker-end="url(#ch-load-arrow)" />
      <text x="30" y="120" fill="#ef4444" font-size="9" text-anchor="end">Load</text>
      <!-- Tail label -->
      <text x="155" y="215" fill="#94a3b8" font-size="9">Tail</text>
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
    The clove hitch (ABoK #1245) — two successive half-hitches, ideal for temporarily securing fenders to a rail
  </figcaption>
</figure>
