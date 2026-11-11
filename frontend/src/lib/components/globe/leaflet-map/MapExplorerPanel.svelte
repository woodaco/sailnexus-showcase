<script lang="ts">
  /**
   * Cluster-toggle + cap-warning panel for LeafletMapView.
   * Pure presentational. Two-way binds `clusterToggle` via callback.
   */
  interface Props {
    clusterToggle: boolean;
    showCapWarning: boolean;
    individualMarkerCap: number;
    plottableCount: number;
    onClusterToggleChange: (next: boolean) => void;
  }
  let {
    clusterToggle,
    showCapWarning,
    individualMarkerCap,
    plottableCount,
    onClusterToggleChange
  }: Props = $props();
</script>

<div class="map-explorer-panel" role="region" aria-label="Map Explorer">
  <label class="cluster-toggle">
    <input
      type="checkbox"
      checked={clusterToggle}
      onchange={(e) => onClusterToggleChange((e.currentTarget as HTMLInputElement).checked)}
      aria-label="Cluster markers"
    />
    <span class="cluster-toggle-track" aria-hidden="true">
      <span class="cluster-toggle-thumb"></span>
    </span>
    <span class="cluster-toggle-label">Cluster markers</span>
  </label>
  {#if showCapWarning}
    <div class="cap-warning" role="status">
      Showing first {individualMarkerCap.toLocaleString()} of
      {plottableCount.toLocaleString()} boats. Re-enable clustering or zoom in to see more.
    </div>
  {/if}
</div>

<style>
  .map-explorer-panel {
    position: absolute;
    top: 12px;
    right: 12px;
    z-index: 500;
    display: flex;
    flex-direction: column;
    gap: 8px;
    max-width: 280px;
    padding: 10px 12px;
    border-radius: 10px;
    background: hsl(var(--popover) / 0.92);
    backdrop-filter: blur(10px);
    box-shadow: 0 4px 16px rgba(0, 0, 0, 0.15), 0 0 0 1px hsl(var(--border));
    color: hsl(var(--popover-foreground));
    font-size: 12px;
  }

  :global(.dark) .map-explorer-panel {
    background: rgba(15, 23, 42, 0.9);
    box-shadow: 0 4px 16px rgba(0, 0, 0, 0.4), 0 0 0 1px rgba(14, 165, 233, 0.25);
    color: white;
  }

  .cluster-toggle {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    cursor: pointer;
    user-select: none;
  }

  .cluster-toggle input {
    position: absolute;
    opacity: 0;
    width: 0;
    height: 0;
    pointer-events: none;
  }

  .cluster-toggle-track {
    position: relative;
    display: inline-block;
    width: 32px;
    height: 18px;
    border-radius: 9999px;
    background: hsl(var(--muted));
    transition: background-color 0.15s ease;
    flex-shrink: 0;
  }

  .cluster-toggle-thumb {
    position: absolute;
    top: 2px;
    left: 2px;
    width: 14px;
    height: 14px;
    border-radius: 50%;
    background: white;
    box-shadow: 0 1px 3px rgba(0, 0, 0, 0.25);
    transition: transform 0.15s ease;
  }

  .cluster-toggle input:checked + .cluster-toggle-track {
    background: hsl(var(--primary));
  }

  .cluster-toggle input:checked + .cluster-toggle-track .cluster-toggle-thumb {
    transform: translateX(14px);
  }

  .cluster-toggle input:focus-visible + .cluster-toggle-track {
    outline: 2px solid hsl(var(--ring));
    outline-offset: 2px;
  }

  .cluster-toggle-label {
    font-weight: 500;
  }

  .cap-warning {
    padding: 6px 8px;
    border-radius: 6px;
    background: rgba(234, 179, 8, 0.15);
    border: 1px solid rgba(234, 179, 8, 0.4);
    color: hsl(var(--foreground));
    font-size: 11px;
    line-height: 1.4;
  }

  :global(.dark) .cap-warning {
    color: #fde68a;
  }
</style>
