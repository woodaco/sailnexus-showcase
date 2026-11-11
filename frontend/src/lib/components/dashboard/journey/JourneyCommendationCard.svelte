<script lang="ts">
  import type { JourneyMilestone } from '$lib/types/journey';
  import { Award, Lock } from '@lucide/svelte';

  let { milestone }: { milestone: JourneyMilestone } = $props();

  const progressPercent = $derived(
    milestone.target === 0
      ? 0
      : Math.min(100, Math.round((milestone.progress / milestone.target) * 100))
  );

  const rarityClass = $derived.by(() => {
    if (!milestone.isUnlocked) return 'ring-border/60 dark:ring-neutral-800 bg-neutral-50 dark:bg-neutral-900';
    switch (milestone.rarity) {
      case 'legendary':
        return 'ring-amber-400 bg-gradient-to-br from-amber-50 via-yellow-50 to-orange-50 dark:from-amber-950/40 dark:via-yellow-950/40 dark:to-orange-950/40 shadow-[0_0_24px_rgba(251,191,36,0.4)]';
      case 'epic':
        return 'ring-violet-400 bg-gradient-to-br from-violet-50 to-purple-50 dark:from-violet-950/40 dark:to-purple-950/40 shadow-[0_0_18px_rgba(167,139,250,0.35)]';
      case 'rare':
        return 'ring-ocean-400 bg-gradient-to-br from-ocean-50 to-aqua-50 dark:from-ocean-950/40 dark:to-aqua-950/40 shadow-[0_0_14px_rgba(56,189,248,0.3)]';
      case 'uncommon':
        return 'ring-emerald-400 bg-gradient-to-br from-emerald-50 to-teal-50 dark:from-emerald-950/30 dark:to-teal-950/30';
      default:
        return 'ring-neutral-300 dark:ring-neutral-700 bg-card dark:bg-neutral-900/60';
    }
  });

  const rarityLabel = $derived(milestone.rarity.charAt(0).toUpperCase() + milestone.rarity.slice(1));
</script>

<div
  class="relative rounded-xl ring-1 p-3 transition-all duration-300 hover:scale-[1.02]
    focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-cyan-400/70
    {rarityClass}"
  title={milestone.description}
  data-testid="journey-commendation-card"
  data-code={milestone.code}
  role="group"
  aria-label={`${rarityLabel} commendation: ${milestone.name}${milestone.isUnlocked ? ' (earned)' : ` (${progressPercent}% progress)`}`}
>
  <div class="flex items-center gap-3">
    <div
      class="shrink-0 w-12 h-12 rounded-lg flex items-center justify-center
        {milestone.isUnlocked
          ? 'bg-gradient-to-br from-amber-400 to-yellow-500 text-white shadow-depth-1'
          : 'bg-neutral-200 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400'}"
    >
      {#if milestone.isUnlocked}
        <Award class="w-6 h-6" />
      {:else}
        <Lock class="w-5 h-5" />
      {/if}
    </div>

    <div class="flex-1 min-w-0">
      <div class="flex items-center gap-2 mb-0.5">
        <h4
          class="text-sm font-bold truncate
            {milestone.isUnlocked ? 'text-neutral-900 dark:text-white' : 'text-neutral-600 dark:text-neutral-400'}"
        >
          {milestone.name}
        </h4>
        <span
          class="text-[9px] uppercase tracking-wider font-semibold px-1.5 py-0.5 rounded
            {milestone.isUnlocked
              ? 'bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-300'
              : 'bg-neutral-200 dark:bg-neutral-800 text-neutral-700 dark:text-neutral-300'}"
        >
          {rarityLabel}
        </span>
      </div>
      <p class="text-[11px] text-neutral-600 dark:text-neutral-400 leading-tight line-clamp-2">
        {milestone.description}
      </p>

      {#if !milestone.isUnlocked && milestone.target > 1}
        <div class="mt-2">
          <div class="flex items-center justify-between text-[9px] text-neutral-600 dark:text-neutral-400 mb-1">
            <span>{milestone.progress} / {milestone.target}</span>
            <span>{progressPercent}%</span>
          </div>
          <div class="h-1 rounded-full bg-neutral-200 dark:bg-neutral-800 overflow-hidden">
            <div
              class="h-full bg-gradient-to-r from-ocean-400 to-aqua-400 transition-all duration-500"
              style:width={`${progressPercent}%`}
            ></div>
          </div>
        </div>
      {/if}
    </div>
  </div>
</div>
