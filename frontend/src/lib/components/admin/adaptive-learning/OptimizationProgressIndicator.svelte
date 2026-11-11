<script lang="ts">
  import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
  interface Props { scraperId: number; }
  const { scraperId }: Props = $props();
  const active = $derived(adaptiveLearningStore.optimizationScraperId === scraperId);
  const stage = $derived(adaptiveLearningStore.optimizationStage ?? '');
</script>
{#if active}
  <div class="progress-indicator" role="status" aria-live="polite" data-testid="optimization-progress">
    <div class="progress-bar"><div class="progress-fill"></div></div>
    <div class="progress-stage">⏳ Optimizing: {stage || 'starting…'}</div>
  </div>
{/if}
<style>
  .progress-indicator { margin-top: 0.5rem; padding: 0.5rem; background: #eef2ff; border-radius: 4px; }
  .progress-bar { height: 4px; background: #e0e7ff; border-radius: 2px; overflow: hidden; margin-bottom: 0.25rem; }
  .progress-fill { width: 100%; height: 100%; background: #4338ca; animation: shimmer 1.5s ease-in-out infinite; }
  .progress-stage { font-size: 0.75rem; color: #4338ca; }
  @keyframes shimmer { 0%,100% { opacity: 0.6; } 50% { opacity: 1; } }
</style>
