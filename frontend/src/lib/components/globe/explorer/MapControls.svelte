<script lang="ts">
  import { Eye, EyeOff, RotateCcw, ZoomIn, ZoomOut, Settings2, Layers } from '@lucide/svelte';

  interface Props {
    showBoatPins: boolean;
    showSettings: boolean;
    showLayers: boolean;
    showMarketHotspots: boolean;
    clusteringEnabled: boolean;
    zoom: number;
    onToggleBoats: () => void;
    onResetView: () => void;
    onZoomIn: () => void;
    onZoomOut: () => void;
    onToggleSettings: () => void;
    onToggleLayers: () => void;
    onToggleClustering: () => void;
    onToggleMarketHotspots: () => void;
  }

  let {
    showBoatPins,
    showSettings,
    showLayers,
    showMarketHotspots,
    clusteringEnabled,
    zoom,
    onToggleBoats,
    onResetView,
    onZoomIn,
    onZoomOut,
    onToggleSettings,
    onToggleLayers,
    onToggleClustering,
    onToggleMarketHotspots
  }: Props = $props();
</script>

<div class="fixed top-24 left-4 z-[200]">
  <div class="card-glass p-3 mb-4">
    <div class="flex flex-col space-y-2">
      <button type="button"
        onclick={onToggleBoats}
        class="flex items-center space-x-2 p-2 rounded-lg bg-ocean-800/40 hover:bg-ocean-700/60 transition-colors text-white text-sm"
        title="{showBoatPins ? 'Hide' : 'Show'} boat markers"
      >
        {#if showBoatPins}
          <Eye class="w-4 h-4" />
        {:else}
          <EyeOff class="w-4 h-4" />
        {/if}
        <span>{showBoatPins ? 'Hide' : 'Show'} Boats</span>
      </button>

      <button type="button"
        onclick={onResetView}
        class="flex items-center space-x-2 p-2 rounded-lg bg-ocean-800/40 hover:bg-ocean-700/60 transition-colors text-white text-sm"
        title="Reset map view"
      >
        <RotateCcw class="w-4 h-4" />
        <span>Reset View</span>
      </button>

      <div class="flex space-x-1">
        <button type="button"
          onclick={onZoomIn}
          class="flex-1 flex items-center justify-center p-2 rounded-lg bg-ocean-800/40 hover:bg-ocean-700/60 transition-colors text-white"
          title="Zoom in"
          aria-label="Zoom in"
        >
          <ZoomIn class="w-4 h-4" />
        </button>
        <button type="button"
          onclick={onZoomOut}
          class="flex-1 flex items-center justify-center p-2 rounded-lg bg-ocean-800/40 hover:bg-ocean-700/60 transition-colors text-white"
          title="Zoom out"
          aria-label="Zoom out"
        >
          <ZoomOut class="w-4 h-4" />
        </button>
      </div>

      <button type="button"
        onclick={onToggleSettings}
        class="flex items-center space-x-2 p-2 rounded-lg bg-ocean-800/40 hover:bg-ocean-700/60 transition-colors text-white text-sm {showSettings ? 'bg-ocean-600/80' : ''}"
        title="Map settings"
      >
        <Settings2 class="w-4 h-4" />
        <span>Settings</span>
      </button>

      <button type="button"
        onclick={onToggleLayers}
        class="flex items-center space-x-2 p-2 rounded-lg bg-ocean-800/40 hover:bg-ocean-700/60 transition-colors text-white text-sm {showLayers ? 'bg-ocean-600/80' : ''}"
        title="Toggle layers"
      >
        <Layers class="w-4 h-4" />
        <span>Layers</span>
      </button>
    </div>
  </div>

  {#if showSettings}
    <div class="card-glass p-4 mb-4 min-w-[250px]">
      <h4 class="text-white font-semibold mb-3 flex items-center">
        <Settings2 class="w-4 h-4 mr-2" />
        Map Settings
      </h4>
      <div class="space-y-3">
        <div>
          <span class="text-white/90 text-sm">Current Zoom</span>
          <div class="text-xs text-white/70">Level: {zoom}</div>
        </div>
      </div>
    </div>
  {/if}

  {#if showLayers}
    <div class="card-glass p-4 mb-4">
      <h4 class="text-white font-semibold mb-3 flex items-center">
        <Layers class="w-4 h-4 mr-2" />
        Data Layers
      </h4>
      <div class="space-y-2">
        <div class="flex items-center justify-between">
          <span class="text-white/90 text-sm">Boat Markers</span>
          <button
            type="button"
            onclick={onToggleBoats}
            aria-label="Toggle boat markers visibility"
            aria-pressed={showBoatPins}
            class="w-10 h-6 rounded-full transition-colors {showBoatPins ? 'bg-ocean-600' : 'bg-ocean-800/40'}"
          >
            <div class="w-4 h-4 bg-slate-100 rounded-full transition-transform {showBoatPins ? 'translate-x-5' : 'translate-x-1'} mt-1"></div>
          </button>
        </div>

        <div class="flex items-center justify-between">
          <span class="text-white/90 text-sm">Auto-Cluster</span>
          <button
            type="button"
            onclick={onToggleClustering}
            aria-label="Toggle marker clustering"
            aria-pressed={clusteringEnabled}
            class="w-10 h-6 rounded-full transition-colors {clusteringEnabled ? 'bg-ocean-600' : 'bg-ocean-800/40'}"
          >
            <div class="w-4 h-4 bg-slate-100 rounded-full transition-transform {clusteringEnabled ? 'translate-x-5' : 'translate-x-1'} mt-1"></div>
          </button>
        </div>

        <div class="flex items-center justify-between">
          <span class="text-white/90 text-sm">Market Hotspots</span>
          <button
            type="button"
            onclick={onToggleMarketHotspots}
            aria-label="Toggle market hotspots"
            aria-pressed={showMarketHotspots}
            class="w-10 h-6 rounded-full transition-colors {showMarketHotspots ? 'bg-ocean-600' : 'bg-ocean-800/40'}"
          >
            <div class="w-4 h-4 bg-slate-100 rounded-full transition-transform {showMarketHotspots ? 'translate-x-5' : 'translate-x-1'} mt-1"></div>
          </button>
        </div>
      </div>
    </div>
  {/if}
</div>

<style>
  .card-glass {
    background: rgba(15, 23, 42, 0.85);
    backdrop-filter: blur(12px);
    -webkit-backdrop-filter: blur(12px);
    border: 1px solid rgba(14, 165, 233, 0.2);
    border-radius: 12px;
    box-shadow: 0 8px 32px rgba(0, 0, 0, 0.3);
    pointer-events: auto;
  }
  .card-glass :global(button) {
    position: relative;
    z-index: 1;
  }
</style>
