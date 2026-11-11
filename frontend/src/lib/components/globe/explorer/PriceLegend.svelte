<script lang="ts">
  import { Compass } from '@lucide/svelte';

  interface Props {
    onFilterByPrice: (min: number, max: number | null) => void;
  }

  let { onFilterByPrice }: Props = $props();
</script>

<div class="fixed bottom-16 left-4 z-[200]" style="max-height: calc(100vh - 96px);">
  <div class="card-glass p-4 overflow-y-auto" style="max-height: inherit;">
    <h4 class="text-sm font-semibold text-white mb-3 flex items-center">
      <Compass class="w-4 h-4 mr-2" />
      Price Legend
    </h4>
    <div class="space-y-1 text-xs text-white/90">
      <button type="button"
        onclick={() => onFilterByPrice(0, 50000)}
        class="w-full flex items-center space-x-2 p-1.5 rounded-lg hover:bg-white/10 transition-colors text-left"
        title="Click to filter boats under $50K"
      >
        <svg viewBox="0 0 20 20" class="w-5 h-5 flex-shrink-0" xmlns="http://www.w3.org/2000/svg">
          <path d="M4 15 L6 17 L14 17 L16 15 L15 14 L5 14 Z" fill="#00ff88" stroke="white" stroke-width="0.5"/>
          <rect x="9" y="5" width="1.5" height="10" fill="white" opacity="0.9"/>
          <path d="M10.5 5.5 L10.5 13 L16 13 Q14.5 9, 10.5 5.5 Z" fill="white" stroke="#00ff88" stroke-width="0.3" opacity="0.95"/>
        </svg>
        <span>Under $50K</span>
      </button>
      <button type="button"
        onclick={() => onFilterByPrice(50000, 200000)}
        class="w-full flex items-center space-x-2 p-1.5 rounded-lg hover:bg-white/10 transition-colors text-left"
        title="Click to filter boats $50K - $200K"
      >
        <svg viewBox="0 0 20 20" class="w-5 h-5 flex-shrink-0" xmlns="http://www.w3.org/2000/svg">
          <path d="M4 15 L6 17 L14 17 L16 15 L15 14 L5 14 Z" fill="#00aaff" stroke="white" stroke-width="0.5"/>
          <rect x="9" y="5" width="1.5" height="10" fill="white" opacity="0.9"/>
          <path d="M10.5 5.5 L10.5 13 L16 13 Q14.5 9, 10.5 5.5 Z" fill="white" stroke="#00aaff" stroke-width="0.3" opacity="0.95"/>
        </svg>
        <span>$50K - $200K</span>
      </button>
      <button type="button"
        onclick={() => onFilterByPrice(200000, 500000)}
        class="w-full flex items-center space-x-2 p-1.5 rounded-lg hover:bg-white/10 transition-colors text-left"
        title="Click to filter boats $200K - $500K"
      >
        <svg viewBox="0 0 20 20" class="w-5 h-5 flex-shrink-0" xmlns="http://www.w3.org/2000/svg">
          <path d="M4 15 L6 17 L14 17 L16 15 L15 14 L5 14 Z" fill="#ffaa00" stroke="white" stroke-width="0.5"/>
          <rect x="9" y="5" width="1.5" height="10" fill="white" opacity="0.9"/>
          <path d="M10.5 5.5 L10.5 13 L16 13 Q14.5 9, 10.5 5.5 Z" fill="white" stroke="#ffaa00" stroke-width="0.3" opacity="0.95"/>
        </svg>
        <span>$200K - $500K</span>
      </button>
      <button type="button"
        onclick={() => onFilterByPrice(500000, null)}
        class="w-full flex items-center space-x-2 p-1.5 rounded-lg hover:bg-white/10 transition-colors text-left"
        title="Click to filter boats $500K+"
      >
        <svg viewBox="0 0 20 20" class="w-5 h-5 flex-shrink-0" xmlns="http://www.w3.org/2000/svg">
          <path d="M4 15 L6 17 L14 17 L16 15 L15 14 L5 14 Z" fill="#ff4444" stroke="white" stroke-width="0.5"/>
          <rect x="9" y="5" width="1.5" height="10" fill="white" opacity="0.9"/>
          <path d="M10.5 5.5 L10.5 13 L16 13 Q14.5 9, 10.5 5.5 Z" fill="white" stroke="#ff4444" stroke-width="0.3" opacity="0.95"/>
        </svg>
        <span>$500K+</span>
      </button>
      <p class="text-[10px] text-white/50 mt-2 text-center">Click to filter by price</p>
    </div>

    <!-- Marker types legend -->
    <div class="mt-3 pt-3 border-t border-white/20">
      <h5 class="text-xs font-semibold text-white/70 mb-2">Marker Types</h5>
      <div class="space-y-1.5 text-xs text-white/80">
        <div class="flex items-center space-x-2">
          <div class="w-4 h-4 rounded-full border-2 border-yellow-400 flex items-center justify-center">
            <div class="w-2 h-2 bg-yellow-400 rounded-full"></div>
          </div>
          <span>Premium/Luxury</span>
        </div>
        <div class="flex items-center space-x-2">
          <div class="w-4 h-4 rounded-full bg-green-500/30 flex items-center justify-center">
            <div class="w-2 h-2 bg-green-400 rounded-full"></div>
          </div>
          <span>Price Reduced</span>
        </div>
        <div class="flex items-center space-x-2">
          <div class="w-4 h-4 rounded-full bg-ocean-500/50 border border-ocean-400 flex items-center justify-center text-white text-[8px] font-bold">
            5
          </div>
          <span>Cluster (click to zoom)</span>
        </div>
        <div class="flex items-center space-x-2">
          <div class="w-4 h-4 rounded-lg bg-gradient-to-br from-ocean-500 to-ocean-700 flex items-center justify-center">
            <svg class="w-2.5 h-2.5 text-white" viewBox="0 0 24 24" fill="currentColor">
              <path d="M12 2C8.13 2 5 5.13 5 9c0 5.25 7 13 7 13s7-7.75 7-13c0-3.87-3.13-7-7-7z"/>
            </svg>
          </div>
          <span>Marina/Location (click for list)</span>
        </div>
      </div>
    </div>
  </div>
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
