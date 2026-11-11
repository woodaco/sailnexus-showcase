<script lang="ts">
  /**
   * The hero's "Where am I?" strip: current stage chip + one-sentence Why
   * evidence + concrete Next-Step CTA with gate progress bar. Replaces the
   * decorative stage pill with something actionable.
   *
   * Everything here is driven by the server-computed `stageGate` DTO +
   * `JOURNEY_STAGE_DISPLAY` palette, so the microcopy is in sync with the
   * rules engine.
   */

  import { Compass, ArrowRight, Lock } from '@lucide/svelte';
  import { goto } from '$app/navigation';
    import { lookupIcon } from './journeyIconLookup';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { JOURNEY_STAGE_DISPLAY, JourneyStageCode } from '$lib/types/journey';

  const currentStage = $derived(journeyStore.currentStage);
  const stageGate = $derived(journeyStore.stageGate);
  const isOwner = $derived(currentStage === JourneyStageCode.MadePort);

  const activeStage = $derived(
    currentStage != null
      ? JOURNEY_STAGE_DISPLAY.find((s) => s.code === currentStage) ?? JOURNEY_STAGE_DISPLAY[0]
      : JOURNEY_STAGE_DISPLAY[0]
  );

  const StageIcon = $derived(lookupIcon(activeStage.icon, Compass));

  const gateFraction = $derived.by(() => {
    if (!stageGate || stageGate.target <= 0) return 0;
    return Math.max(0, Math.min(1, stageGate.current / stageGate.target));
  });

  const gateCompletePct = $derived(Math.round(gateFraction * 100));

  function takeAction() {
    if (stageGate?.actionUrl) goto(stageGate.actionUrl);
  }
</script>

<section
  class="rounded-2xl border border-ocean-500/20
    bg-gradient-to-br from-slate-900/80 via-ocean-950/70 to-slate-900/80
    dark:from-slate-900/90 dark:via-ocean-950/80 dark:to-slate-900/90
    backdrop-blur-md shadow-depth-3 p-4 md:p-5 relative overflow-hidden"
  data-testid="journey-stage-next-strip"
  aria-label="Current voyage stage and next step"
>
  <!-- ambient glow -->
  <div
    class="pointer-events-none absolute -top-20 -right-10 w-80 h-80 rounded-full
      bg-ocean-400/10 blur-3xl"
    aria-hidden="true"
  ></div>

  <div class="relative grid grid-cols-1 md:grid-cols-[auto_1fr_auto] gap-4 md:gap-6 items-center">
    <!-- Stage chip -->
    <div class="flex items-center gap-3">
      <div
        class="relative w-12 h-12 rounded-xl flex items-center justify-center
          bg-gradient-to-br from-ocean-500/30 to-aqua-500/30
          border border-ocean-400/40 shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
      >
        <div class="absolute inset-0 rounded-xl bg-ocean-400/20 blur-md animate-pulse"></div>
        <StageIcon class="relative w-5 h-5 text-ocean-200" />
      </div>
      <div class="flex flex-col leading-tight">
        <span class="text-xs uppercase tracking-[0.2em] text-ocean-200 font-bold">
          Current stage
        </span>
        <span class="text-lg md:text-xl font-bold text-white">
          {activeStage.name}
        </span>
      </div>
    </div>

    <!-- Why evidence + gate progress -->
    <div class="flex flex-col gap-2 min-w-0">
      {#if stageGate?.whyCurrent}
        <p class="text-sm text-ocean-100 leading-snug">
          {stageGate.whyCurrent}
        </p>
      {:else if isOwner}
        <p class="text-sm text-amber-100 leading-snug">
          You completed the voyage. Share it or relive it whenever you want.
        </p>
      {:else}
        <p class="text-sm text-ocean-100 leading-snug italic">
          {activeStage.description}
        </p>
      {/if}

      {#if stageGate && stageGate.target > 0 && !isOwner}
        <div class="flex items-center gap-3">
          <div
            class="flex-1 h-2 rounded-full bg-slate-800/80 overflow-hidden
              border border-ocean-500/20"
            role="progressbar"
            aria-valuemin="0"
            aria-valuemax="100"
            aria-valuenow={gateCompletePct}
            aria-label="Progress to next stage"
          >
            <div
              class="h-full bg-gradient-to-r from-aqua-400 via-ocean-400 to-sunset-400
                transition-[width] duration-500 ease-out"
              style:width={`${gateCompletePct}%`}
            ></div>
          </div>
          <span class="text-xs font-mono tabular-nums text-ocean-100 whitespace-nowrap">
            {stageGate.current}/{stageGate.target}
          </span>
        </div>
        <p class="text-xs text-ocean-100 flex items-center gap-1.5">
          <Lock class="w-3 h-3" />
          <span>
            Next: <span class="font-semibold text-ocean-200">{stageGate.toStageName}</span> —
            {stageGate.gateLabel.toLowerCase()}.
          </span>
        </p>
      {/if}
    </div>

    <!-- CTA -->
    {#if stageGate?.actionUrl && stageGate.actionLabel && gateFraction < 1 && !isOwner}
      <button
        type="button"
        onclick={takeAction}
        class="group inline-flex items-center gap-2 px-4 py-2.5 rounded-xl
          bg-gradient-to-r from-sunset-500 to-amber-500
          hover:from-sunset-600 hover:to-amber-600
          text-white font-semibold text-sm shadow-[0_4px_18px_rgba(251,146,60,0.4)]
          transition-all duration-300 hover:scale-[1.03] active:scale-[0.97]
          focus-visible:ring-2 focus-visible:ring-sunset-400 focus-visible:outline-none"
        data-testid="journey-next-step-cta"
      >
        <span>{stageGate.actionLabel}</span>
        <ArrowRight class="w-4 h-4 transition-transform duration-300 group-hover:translate-x-0.5" />
      </button>
    {/if}
  </div>
</section>
