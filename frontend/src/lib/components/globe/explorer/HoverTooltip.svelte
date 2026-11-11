<script lang="ts">
  import type { BoatListing } from '$lib/types/boat';
  import { formatPriceCompact } from '$lib/utils/boat';

  interface Props {
    boat: BoatListing;
    mouseX: number;
    mouseY: number;
  }

  let { boat, mouseX, mouseY }: Props = $props();
  const formatPrice = (price: number) => formatPriceCompact(price);
</script>

<div
  class="fixed z-[700] pointer-events-none"
  style="left: {Math.min(mouseX + 20, window.innerWidth - 300)}px; top: {Math.min(mouseY - 10, window.innerHeight - 200)}px;"
>
  <div class="hover-card">
    {#if boat.mainImageUrl}
      <img src={boat.mainImageUrl} alt="{boat.make} {boat.model}" />
    {:else}
      <div class="w-full h-20 bg-gradient-to-br from-ocean-700 to-ocean-900 rounded-lg mb-2 flex items-center justify-center">
        <svg class="w-10 h-10 text-white/30" viewBox="0 0 32 32" xmlns="http://www.w3.org/2000/svg">
          <path d="M6 24 L10 28 L22 28 L26 24 L24 22 L8 22 Z M15 6 L15 22 M17 7 L17 20 L26 20 Q24 14, 17 7 Z M15 8 L15 18 L8 18 Q10 13, 15 8 Z"
                fill="none" stroke="currentColor" stroke-width="1.5"/>
        </svg>
      </div>
    {/if}
    <div class="boat-title">
      {boat.year} {boat.make} {boat.model}
    </div>
    <div class="boat-price">{formatPrice(boat.price)}</div>
    <div class="boat-location">
      {boat.lengthOverall ? `${boat.lengthOverall}'` : ''}
      {boat.lengthOverall && boat.city ? ' · ' : ''}
      {boat.city}{boat.country ? `, ${boat.country}` : ''}
    </div>
    <div class="boat-specs">
      {#if boat.hullMaterial}
        <span>{boat.hullMaterial}</span>
      {/if}
      {#if boat.engineType}
        <span>{boat.engineType}</span>
      {/if}
    </div>
    {#if boat.dealScore && boat.dealScore > 0}
      <div class="deal-score">
        <span>Deal Score:</span>
        <div class="stars">
          {#each Array(Math.min(5, Math.round(boat.dealScore / 2))) as _}
            <svg class="star" viewBox="0 0 20 20" fill="currentColor">
              <path d="M9.049 2.927c.3-.921 1.603-.921 1.902 0l1.07 3.292a1 1 0 00.95.69h3.462c.969 0 1.371 1.24.588 1.81l-2.8 2.034a1 1 0 00-.364 1.118l1.07 3.292c.3.921-.755 1.688-1.54 1.118l-2.8-2.034a1 1 0 00-1.175 0l-2.8 2.034c-.784.57-1.838-.197-1.539-1.118l1.07-3.292a1 1 0 00-.364-1.118L2.98 8.72c-.783-.57-.38-1.81.588-1.81h3.461a1 1 0 00.951-.69l1.07-3.292z"/>
            </svg>
          {/each}
        </div>
      </div>
    {/if}
    {#if boat.hasPriceReduction}
      <div class="text-xs text-green-400 mt-2 flex items-center gap-1">
        <svg class="w-3 h-3" viewBox="0 0 20 20" fill="currentColor">
          <path fill-rule="evenodd" d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z" clip-rule="evenodd"/>
        </svg>
        Price Reduced!
      </div>
    {/if}
  </div>
</div>

<style>
  .hover-card {
    background: rgba(15, 23, 42, 0.95);
    backdrop-filter: blur(12px);
    border: 1px solid rgba(14, 165, 233, 0.3);
    border-radius: 12px;
    padding: 12px;
    min-width: 200px;
    max-width: 280px;
    box-shadow: 0 8px 32px rgba(0, 0, 0, 0.4);
  }
  .hover-card :global(img) {
    width: 100%;
    height: 80px;
    object-fit: cover;
    border-radius: 8px;
    margin-bottom: 8px;
  }
  .hover-card :global(.boat-title) {
    color: white;
    font-weight: 600;
    font-size: 14px;
    line-height: 1.3;
  }
  .hover-card :global(.boat-price) {
    color: #38bdf8;
    font-weight: 700;
    font-size: 16px;
    margin-top: 2px;
  }
  .hover-card :global(.boat-location) {
    color: rgba(255, 255, 255, 0.7);
    font-size: 12px;
    margin-top: 4px;
  }
  .hover-card :global(.boat-specs) {
    display: flex;
    gap: 8px;
    margin-top: 6px;
    font-size: 11px;
    color: rgba(255, 255, 255, 0.6);
  }
  .hover-card :global(.deal-score) {
    display: flex;
    align-items: center;
    gap: 4px;
    margin-top: 6px;
    font-size: 11px;
    color: rgba(255, 255, 255, 0.7);
  }
  .hover-card :global(.deal-score .stars) {
    display: flex;
  }
  .hover-card :global(.deal-score .star) {
    width: 12px;
    height: 12px;
    color: #eab308;
  }
</style>
