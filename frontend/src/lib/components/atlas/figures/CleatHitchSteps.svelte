<script lang="ts">
  /**
   * Cleat Hitch (ABoK #1594) — Step-by-Step Tying Diagram
   *
   * Top-down SVG showing the three stages of securing a line to a horn cleat:
   * base wrap, figure-eight, and locking hitch. Arrows show direction of pull.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';

  interface Step {
    title: string;
    description: string;
  }

  const STEPS: Step[] = [
    {
      title: 'Base Wrap',
      description: 'Lead the line to the far horn of the cleat, then make one full wrap around the base, passing under both horns. This absorbs the initial load.'
    },
    {
      title: 'Figure-Eight Crosses',
      description: 'Cross the line diagonally over the top of the cleat to the opposite horn, wrap under, then cross back. One or two figure-eight crosses provide sufficient grip.'
    },
    {
      title: 'Locking Hitch',
      description: 'On the final cross, form an underhand loop and slip it over the horn. Pull tight. This locking turn prevents the line from working free.'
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
  const CLEAT_FILL = '#475569';
  const CLEAT_STROKE = '#64748b';
  const ROPE = '#d4a574';
  const ROPE_LIGHT = '#e8c49a';
  const ARROW_COLOR = '#38bdf8';
  const LOAD_COLOR = '#ef4444';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Cleat Hitch — Step by Step
    </h3>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <svg viewBox="0 0 400 300" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Cleat hitch step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <filter id="cleat-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <marker id="cleat-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill={ARROW_COLOR} />
      </marker>
      <marker id="cleat-load-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill={LOAD_COLOR} />
      </marker>
    </defs>

    <!-- Background -->
    <rect width="400" height="300" rx="12" fill={BG} />

    <!-- Cleat (top-down view, centered) -->
    <!-- Base rectangle -->
    <rect x="165" y="120" width="70" height="60" rx="6" fill={CLEAT_FILL} stroke={CLEAT_STROKE} stroke-width="2" filter="url(#cleat-shadow)" />
    <!-- Left horn -->
    <path d="M165,135 L140,125 L138,130 L155,142 L155,158 L138,170 L140,175 L165,165" fill={CLEAT_FILL} stroke={CLEAT_STROKE} stroke-width="1.5" filter="url(#cleat-shadow)" />
    <!-- Right horn -->
    <path d="M235,135 L260,125 L262,130 L245,142 L245,158 L262,170 L260,175 L235,165" fill={CLEAT_FILL} stroke={CLEAT_STROKE} stroke-width="1.5" filter="url(#cleat-shadow)" />
    <!-- Center bolt -->
    <circle cx="200" cy="150" r="5" fill="#334155" stroke={CLEAT_STROKE} stroke-width="1" />

    <!-- Step 1: Base Wrap -->
    {#if currentStep === 0}
      <!-- Line from load direction (below) coming up -->
      <path d="M200,290 L200,175 L145,168 L145,135 L255,135 L255,168 L200,160" stroke={ROPE} stroke-width="7" stroke-linecap="round" stroke-linejoin="round" fill="none" filter="url(#cleat-shadow)" />
      <!-- Direction arrows -->
      <line x1="200" y1="285" x2="200" y2="250" stroke={LOAD_COLOR} stroke-width="2" marker-end="url(#cleat-load-arrow)" />
      <text x="220" y="270" fill={LOAD_COLOR} font-size="11" font-weight="600">Load</text>
      <!-- Wrap direction arrow -->
      <path d="M170,105 C185,95 215,95 230,105" stroke={ARROW_COLOR} stroke-width="1.5" fill="none" marker-end="url(#cleat-arrow)" />
      <text x="200" y="92" text-anchor="middle" fill={ARROW_COLOR} font-size="10" font-weight="600">Full wrap around base</text>
      <!-- Far horn label -->
      <text x="268" y="122" fill="#94a3b8" font-size="9">Far horn</text>
    {/if}

    <!-- Step 2: Figure-Eight Crosses -->
    {#if currentStep === 1}
      <!-- Base wrap (already done, dimmer) -->
      <path d="M200,290 L200,175 L145,168 L145,135 L255,135 L255,160" stroke={ROPE} stroke-width="7" stroke-linecap="round" stroke-linejoin="round" fill="none" opacity="0.4" filter="url(#cleat-shadow)" />
      <!-- Figure eight pattern -->
      <path d="M255,160 L145,135 L145,160 L255,135 L255,165 L145,140" stroke={ROPE_LIGHT} stroke-width="7" stroke-linecap="round" stroke-linejoin="round" fill="none" filter="url(#cleat-shadow)" />
      <!-- Cross direction arrows -->
      <path d="M240,100 L160,85" stroke={ARROW_COLOR} stroke-width="1.5" fill="none" marker-end="url(#cleat-arrow)" />
      <text x="200" y="80" text-anchor="middle" fill={ARROW_COLOR} font-size="10" font-weight="600">Diagonal crosses</text>
      <!-- Second cross arrow -->
      <path d="M160,195 L240,210" stroke={ARROW_COLOR} stroke-width="1.5" fill="none" marker-end="url(#cleat-arrow)" />
      <text x="200" y="225" text-anchor="middle" fill={ARROW_COLOR} font-size="10" font-weight="600">Under horn, cross back</text>
      <!-- Load arrow -->
      <line x1="200" y1="285" x2="200" y2="260" stroke={LOAD_COLOR} stroke-width="2" marker-end="url(#cleat-load-arrow)" />
    {/if}

    <!-- Step 3: Locking Hitch -->
    {#if currentStep === 2}
      <!-- All previous wraps (dim) -->
      <path d="M200,290 L200,175 L145,168 L145,135 L255,135 L255,160 L145,135 L145,160 L255,135" stroke={ROPE} stroke-width="7" stroke-linecap="round" stroke-linejoin="round" fill="none" opacity="0.35" filter="url(#cleat-shadow)" />
      <!-- Locking hitch: loop under the cross -->
      <path d="M255,135 L200,148 C190,152 180,148 175,140 L145,128" stroke={ROPE_LIGHT} stroke-width="7" stroke-linecap="round" stroke-linejoin="round" fill="none" filter="url(#cleat-shadow)" />
      <!-- Loop indicator -->
      <path d="M190,147 C185,157 180,157 178,147" stroke={ROPE_LIGHT} stroke-width="5" stroke-linecap="round" fill="none" filter="url(#cleat-shadow)" />
      <!-- Locking label -->
      <text x="200" y="80" text-anchor="middle" fill="#22c55e" font-size="11" font-weight="700">Locking turn</text>
      <path d="M200,83 L200,108 L192,120" stroke="#22c55e" stroke-width="1.5" fill="none" marker-end="none" />
      <!-- Underhand loop label -->
      <text x="300" y="152" fill={ARROW_COLOR} font-size="10" font-weight="600">Underhand loop</text>
      <text x="300" y="166" fill={ARROW_COLOR} font-size="10">slips over horn</text>
      <line x1="290" y1="152" x2="260" y2="148" stroke={ARROW_COLOR} stroke-width="1" />
      <!-- Completion badge -->
      <circle cx="50" cy="40" r="16" fill="#22c55e" fill-opacity="0.2" stroke="#22c55e" stroke-width="2" />
      <text x="50" y="45" text-anchor="middle" fill="#22c55e" font-size="16">&#10003;</text>
      <!-- Tail label -->
      <text x="125" y="122" fill="#94a3b8" font-size="9">Tail (free)</text>
      <!-- Load arrow -->
      <line x1="200" y1="285" x2="200" y2="260" stroke={LOAD_COLOR} stroke-width="2" marker-end="url(#cleat-load-arrow)" />
      <text x="220" y="270" fill={LOAD_COLOR} font-size="10" font-weight="600">Load</text>
    {/if}

    <!-- Step number badge -->
    <circle cx="30" cy="280" r="14" fill="#1e3a5f" stroke="#38bdf8" stroke-width="1.5" />
    <text x="30" y="285" text-anchor="middle" fill="#38bdf8" font-size="13" font-weight="700">{currentStep + 1}</text>

    <!-- "Top-down view" label -->
    <text x="370" y="20" text-anchor="end" fill="#64748b" font-size="9" font-style="italic">Top-down view</text>
  </svg>

  <!-- Step info -->
  <div class="mt-4 space-y-1">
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
    The cleat hitch (ABoK #1594) — the standard way to secure a dock line to a horn cleat
  </figcaption>
</figure>
