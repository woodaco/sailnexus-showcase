<script lang="ts">
  /**
   * Interest status segmented control. Renders four buttons matching the
   * four InterestStatus values and fires the PATCH endpoint on click.
   *
   * Used on the boat listing detail page next to the heart button, and on
   * the favorites page as a per-card inline selector.
   */

  import { Eye, Target, X, Sparkles } from '@lucide/svelte';
  import { updateFavoriteStatus, INTEREST_STATUS_DISPLAY } from '$lib/services/favoriteStatusService';
  import { InterestStatus, type InterestStatusValue } from '$lib/types/journey';
  import { toastStore } from '$lib/stores/toastStore.svelte';

  let {
    boatListingId,
    currentStatus = InterestStatus.Watching,
    disabled = false,
    compact = false,
    onchange
  }: {
    boatListingId: number;
    currentStatus?: InterestStatusValue;
    disabled?: boolean;
    compact?: boolean;
    onchange?: (status: InterestStatusValue) => void;
  } = $props();

  // Track optimistic state so the UI updates immediately even if the
  // network is slow. Reverts on failure. Initialized to Watching and
  // then mirrored from the prop via $effect so prop updates flow in.
  let optimisticStatus = $state<InterestStatusValue>(InterestStatus.Watching);
  let pending = $state(false);

  // Mirror the prop into local state. Runs on mount (capturing the initial
  // prop value) and on every subsequent prop change so the control stays
  // in sync with parent-driven re-renders.
  $effect(() => {
    optimisticStatus = currentStatus;
  });

  const iconMap: Record<InterestStatusValue, typeof Eye> = {
    [InterestStatus.Watching]: Eye,
    [InterestStatus.Pursuing]: Target,
    [InterestStatus.Passed]: X,
    [InterestStatus.Dream]: Sparkles
  };

  async function pick(status: InterestStatusValue) {
    if (disabled || pending || status === optimisticStatus) return;
    const previous = optimisticStatus;
    optimisticStatus = status;
    pending = true;
    try {
      const res = await updateFavoriteStatus(boatListingId, status);
      if (!res) {
        optimisticStatus = previous;
        toastStore.error('Could not update', 'Add the boat to favorites first, then set a status.');
        return;
      }
      onchange?.(status);
      const display = INTEREST_STATUS_DISPLAY[status];
      toastStore.success(`${display.label}`, display.description);
    } catch (err) {
      optimisticStatus = previous;
      toastStore.error('Update failed', err instanceof Error ? err.message : 'Unknown error');
    } finally {
      pending = false;
    }
  }

  const options: InterestStatusValue[] = [
    InterestStatus.Watching,
    InterestStatus.Pursuing,
    InterestStatus.Passed,
    InterestStatus.Dream
  ];
</script>

<div
  class="inline-flex items-center gap-0.5 p-0.5 rounded-xl
    bg-neutral-100 dark:bg-neutral-900/70
    border border-border/60 dark:border-neutral-700/50
    {pending ? 'opacity-70' : ''}"
  role="radiogroup"
  aria-label="Interest status"
>
  {#each options as opt}
    {@const Icon = iconMap[opt]}
    {@const display = INTEREST_STATUS_DISPLAY[opt]}
    {@const active = optimisticStatus === opt}
    <button
      type="button"
      role="radio"
      aria-checked={active}
      disabled={disabled || pending}
      onclick={() => pick(opt)}
      title={display.description}
      class="flex items-center gap-1.5 rounded-lg transition-all
        {compact ? 'px-2 py-1 text-[11px]' : 'px-3 py-1.5 text-xs'}
        font-semibold
        {active
          ? display.badgeClass + ' shadow-depth-1'
          : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-800'}
        disabled:cursor-not-allowed"
    >
      <Icon class={compact ? 'w-3 h-3' : 'w-3.5 h-3.5'} />
      {#if !compact}
        <span>{display.shortLabel}</span>
      {/if}
    </button>
  {/each}
</div>
