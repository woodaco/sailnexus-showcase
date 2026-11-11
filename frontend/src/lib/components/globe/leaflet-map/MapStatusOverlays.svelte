<script lang="ts">
  /**
   * Loading + initialization-failure + tile-error overlays for LeafletMapView.
   * Pure presentational sibling of the map container.
   */
  interface Props {
    loading: boolean;
    initFailed: boolean;
    tileError: boolean;
    onRetry: () => void;
  }
  let { loading, initFailed, tileError, onRetry }: Props = $props();
</script>

{#if loading}
  <div class="loading-overlay">
    <div class="text-center">
      <div class="animate-spin w-12 h-12 border-4 border-ocean-400 border-t-transparent rounded-full mx-auto mb-4"></div>
      <p class="text-ocean-600 dark:text-aqua-300">Loading 2D Map...</p>
    </div>
  </div>
{:else if initFailed || tileError}
  <div class="error-overlay">
    <div class="text-center">
      <div class="text-4xl mb-4">🗺️</div>
      <p class="text-lg font-semibold mb-2 text-neutral-900 dark:text-white">
        {initFailed ? 'Map failed to initialize' : 'Map tiles failed to load'}
      </p>
      <p class="text-ocean-600 dark:text-aqua-300 text-sm mb-4">
        {initFailed ? 'Container dimensions not ready' : 'Check your internet connection'}
      </p>
      <button
        type="button"
        onclick={onRetry}
        class="px-4 py-2 bg-ocean-600 hover:bg-ocean-700 rounded-lg text-white text-sm transition-colors"
      >
        Retry
      </button>
    </div>
  </div>
{/if}

<style>
  .loading-overlay,
  .error-overlay {
    position: absolute;
    inset: 0;
    display: flex;
    align-items: center;
    justify-content: center;
    background: hsl(var(--background) / 0.9);
    z-index: var(--z-loading, 50);
  }

  :global(.dark) .loading-overlay,
  :global(.dark) .error-overlay {
    background: rgba(15, 23, 42, 0.9);
  }
</style>
