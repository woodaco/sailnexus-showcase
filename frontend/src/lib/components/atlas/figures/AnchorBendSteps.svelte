<script lang="ts">
  /**
   * Anchor Bend / Fisherman's Bend (ABoK #1723) — Step-by-Step Tying Diagram
   *
   * Round turn through the ring, then a half-hitch tucked under the
   * round turn, followed by a second half-hitch. Shown on an anchor ring. 4 steps.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';

  interface Step {
    title: string;
    description: string;
  }

  const STEPS: Step[] = [
    {
      title: 'Pass Through the Ring',
      description: 'Thread the working end through the anchor ring (or shackle) from front to back. Pull several feet of line through to give yourself working room.'
    },
    {
      title: 'Complete the Round Turn',
      description: 'Pass the working end through the ring a second time in the same direction, creating a full round turn. This distributes the load and reduces chafe on the ring.'
    },
    {
      title: 'First Half-Hitch (Tucked Under)',
      description: 'Bring the working end across the standing part and make a half-hitch. Critically, tuck the working end under the round turn as well — this is what distinguishes the anchor bend from a simple round turn and two half-hitches.'
    },
    {
      title: 'Second Half-Hitch and Secure',
      description: 'Make a second half-hitch around the standing part above the first. Pull tight. For permanent anchoring, seize the tail to the standing part with small stuff or a cable tie.'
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
  const RING_FILL = '#475569';
  const RING_STROKE = '#94a3b8';
  const HIGHLIGHT = '#38bdf8';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Anchor Bend — Step by Step
    </h3>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <svg viewBox="0 0 400 320" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Anchor bend step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <filter id="ab-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <marker id="ab-load-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
    </defs>

    <rect width="400" height="320" rx="12" fill={BG} />

    <!-- Anchor ring (always visible) -->
    <circle cx="200" cy="240" r="35" fill="none" stroke={RING_STROKE} stroke-width="6" filter="url(#ab-shadow)" />
    <circle cx="200" cy="240" r="35" fill="none" stroke={RING_FILL} stroke-width="4" />
    <!-- Anchor body hint below ring -->
    <path d="M200,275 L200,300 M185,295 L215,295" stroke={RING_STROKE} stroke-width="3" stroke-linecap="round" />
    <text x="200" y="315" text-anchor="middle" fill="#64748b" font-size="9" font-style="italic">Anchor ring</text>

    <!-- Step 1: Pass Through the Ring -->
    {#if currentStep === 0}
      <!-- Standing part coming from above -->
      <path d="M180,30 L180,190" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Through the ring -->
      <path d="M180,190 L180,210 C180,230 175,250 165,255" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Behind the ring (dashed) -->
      <path d="M165,255 C155,258 165,270 180,270 C200,270 220,260 230,245" stroke={ROPE_WORKING} stroke-width="5" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <!-- Working end exits above ring -->
      <path d="M230,245 L240,230 L250,200" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Arrow showing direction through -->
      <polygon points="250,200 243,215 257,215" fill={HIGHLIGHT} />
      <!-- Label -->
      <text x="280" y="210" fill={HIGHLIGHT} font-size="11" font-weight="600">Through</text>
      <text x="280" y="225" fill={HIGHLIGHT} font-size="11" font-weight="600">the ring</text>
      <!-- Standing part label -->
      <text x="155" y="40" fill="#94a3b8" font-size="10" text-anchor="end">Standing part</text>
    {/if}

    <!-- Step 2: Complete the Round Turn -->
    {#if currentStep === 1}
      <!-- Standing part from above -->
      <path d="M170,30 L170,195" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- First pass through ring (dim) -->
      <path d="M170,195 L170,215 C170,235 165,255 160,258 C150,262 160,275 180,275 C205,275 225,260 235,240 L240,225 L240,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" opacity="0.4" />
      <!-- Second pass through ring -->
      <path d="M240,200 L240,215 C240,235 235,250 225,258" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Behind ring second time (dashed) -->
      <path d="M225,258 C215,265 195,268 185,260 C178,255 180,245 190,240" stroke={ROPE_WORKING} stroke-width="5" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <!-- Exits upward -->
      <path d="M190,240 L185,220 L175,190 L165,150" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Round turn highlight -->
      <path d="M145,210 C130,250 160,285 200,285 C240,285 265,250 255,210" stroke={HIGHLIGHT} stroke-width="1.5" fill="none" stroke-dasharray="5,4" />
      <text x="305" y="250" fill={HIGHLIGHT} font-size="11" font-weight="600">Round turn</text>
      <text x="305" y="265" fill={HIGHLIGHT} font-size="10">(two passes)</text>
    {/if}

    <!-- Step 3: First Half-Hitch Tucked Under Turn -->
    {#if currentStep === 2}
      <!-- Standing part -->
      <path d="M170,30 L170,180" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Round turn (dim) -->
      <path d="M170,180 L170,215 C170,240 160,260 155,262 C145,268 165,280 200,280 C235,280 248,260 240,240 L240,215 L240,200 L240,218 C240,240 230,255 222,260 C212,268 195,270 185,262 C180,258 180,248 188,240 L195,220 L195,170" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" opacity="0.35" />
      <!-- First half-hitch crossing over standing part -->
      <path d="M195,170 L195,150 C195,135 175,130 170,142" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Tucked under the round turn -->
      <path d="M170,142 L160,160 L155,178" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Critical tuck highlight -->
      <circle cx="163" cy="168" r="14" fill="none" stroke="#22c55e" stroke-width="1.5" stroke-dasharray="4,3" />
      <text x="60" y="155" fill="#22c55e" font-size="10" font-weight="700">Tuck under</text>
      <text x="60" y="168" fill="#22c55e" font-size="10" font-weight="700">the round turn</text>
      <line x1="115" y1="162" x2="149" y2="165" stroke="#22c55e" stroke-width="1.5" />
      <!-- Half-hitch label -->
      <text x="260" y="140" fill={HIGHLIGHT} font-size="11" font-weight="600">First half-hitch</text>
    {/if}

    <!-- Step 4: Second Half-Hitch and Secure -->
    {#if currentStep === 3}
      <!-- Standing part -->
      <path d="M180,30 L180,120" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Round turn through ring (condensed, dressed) -->
      <path d="M180,120 L180,200 C175,230 165,255 160,258 C150,265 170,280 200,280 C230,280 245,260 240,240 L240,200 C240,225 230,250 222,255 C210,262 190,265 185,255 C180,248 185,240 195,235 L200,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" opacity="0.35" />
      <!-- First half-hitch (dim) -->
      <path d="M200,200 L200,155 C200,140 180,135 175,148 L168,165" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" opacity="0.5" />
      <!-- Second half-hitch -->
      <path d="M168,165 L160,148 C155,130 175,122 182,135" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Tail exits -->
      <path d="M182,135 L190,120 L195,100" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#ab-shadow)" />
      <!-- Labels -->
      <text x="265" y="130" fill={HIGHLIGHT} font-size="10" font-weight="600">Second half-hitch</text>
      <line x1="255" y1="130" x2="195" y2="132" stroke={HIGHLIGHT} stroke-width="1.5" />
      <text x="265" y="155" fill="#94a3b8" font-size="9">Seize tail to standing</text>
      <text x="265" y="168" fill="#94a3b8" font-size="9">part for permanent use</text>
      <!-- Load direction arrow (standing part to boat) -->
      <line x1="180" y1="40" x2="180" y2="20" stroke="#ef4444" stroke-width="2" marker-end="url(#ab-load-arrow)" />
      <text x="200" y="18" fill="#ef4444" font-size="9" font-weight="600">To boat (load)</text>
      <!-- Tail label -->
      <text x="205" y="95" fill="#94a3b8" font-size="9">Tail</text>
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
    The anchor bend / fisherman's bend (ABoK #1723) — the most secure way to tie a rode to an anchor ring
  </figcaption>
</figure>
