<script lang="ts">
  /**
   * Caption shown beneath the rank progress bar. Picks the primary remaining
   * gate (XP → entries → labs → pillars) so the user sees the actual blocker
   * instead of a stale XP subtraction that can go negative when XP overshoots
   * but a non-XP gate (entries read / labs completed / distinct pillars) is
   * still unmet.
   */
  import type { NextRankRequirementsDto } from '$lib/types/atlas';

  let {
    nextRankName,
    requirements,
    xpForNextRank = 0,
    xpIntoCurrentBand = 0
  }: {
    nextRankName: string | null;
    requirements: NextRankRequirementsDto | null;
    xpForNextRank?: number;
    xpIntoCurrentBand?: number;
  } = $props();
</script>

{#if nextRankName}
  {#if requirements}
    {#if requirements.xpRemaining > 0}
      {requirements.xpRemaining} XP to {nextRankName}
    {:else if requirements.entriesReadRemaining > 0}
      {requirements.entriesReadRemaining} more chapter{requirements.entriesReadRemaining === 1 ? '' : 's'} to {nextRankName}
    {:else if requirements.labsCompletedRemaining > 0}
      {requirements.labsCompletedRemaining} more lab{requirements.labsCompletedRemaining === 1 ? '' : 's'} to {nextRankName}
    {:else if requirements.distinctPillarsRemaining > 0}
      {requirements.distinctPillarsRemaining} more pillar{requirements.distinctPillarsRemaining === 1 ? '' : 's'} to {nextRankName}
    {/if}
  {:else}
    {Math.max(0, xpForNextRank - xpIntoCurrentBand)} XP to {nextRankName}
  {/if}
{/if}
