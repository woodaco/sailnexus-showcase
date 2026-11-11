<script lang="ts">
  import type { MarketSegmentSummary } from '$lib/types/marketMap';

  interface Props {
    segments: readonly MarketSegmentSummary[];
    selectedId: string | null;
    onSelect: (segmentId: string) => void;
  }

  let { segments, selectedId, onSelect }: Props = $props();

  function priceLabel(segment: MarketSegmentSummary): string {
    const p10 = segment.centroidPriceP10;
    const p90 = segment.centroidPriceP90;
    if (p10 == null || p90 == null) return '';
    const fmt = (n: number) => (n >= 1_000_000 ? `$${(n / 1_000_000).toFixed(1)}M` : `$${Math.round(n / 1000)}k`);
    return `${fmt(p10)}–${fmt(p90)}`;
  }

  function handleKeydown(event: KeyboardEvent, segmentId: string, index: number) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      onSelect(segmentId);
      return;
    }
    if (event.key === 'ArrowRight' || event.key === 'ArrowLeft') {
      event.preventDefault();
      const next = event.key === 'ArrowRight' ? index + 1 : index - 1;
      const target = document.querySelector<HTMLButtonElement>(
        `[data-segment-chip-index="${(next + segments.length) % segments.length}"]`,
      );
      target?.focus();
    }
  }
</script>

<div
  data-testid="segment-chips-bar"
  role="tablist"
  aria-label="Market segments"
  class="flex flex-wrap items-center gap-2"
>
  {#each segments as segment, index (segment.id)}
    {@const isActive = segment.id === selectedId}
    <button
      type="button"
      role="tab"
      tabindex={isActive ? 0 : -1}
      aria-selected={isActive}
      data-testid="segment-chip"
      data-segment-chip-index={index}
      class="rounded-full border px-3 py-1 text-xs font-medium transition focus:outline-none focus:ring-2 focus:ring-primary focus:ring-offset-2 {isActive
        ? 'border-primary bg-primary text-primary-foreground'
        : 'border-border bg-card hover:bg-muted'}"
      onclick={() => onSelect(segment.id)}
      onkeydown={(e) => handleKeydown(e, segment.id, index)}
    >
      <span>{segment.label}</span>
      {#if priceLabel(segment)}
        <span class="ml-1 opacity-70">{priceLabel(segment)}</span>
      {/if}
      <span class="ml-1 opacity-60">· {segment.boatCount}</span>
    </button>
  {/each}
</div>
