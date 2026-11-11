<script lang="ts">
  import type { FavoriteSegment, SegmentBoat } from '$lib/types/marketMap';
  import { Anchor, Heart, Sparkles } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';

  interface Props {
    favoriteSegments: readonly FavoriteSegment[];
    favoriteOutliers: readonly SegmentBoat[];
    favoritesCount: number;
    loading?: boolean;
    onSelectSegment?: (segmentId: string) => void;
  }

  let {
    favoriteSegments,
    favoriteOutliers,
    favoritesCount,
    loading = false,
    onSelectSegment,
  }: Props = $props();

  const fmtPrice = (p: number | null) =>
    p == null ? '—' : p >= 1_000_000 ? `$${(p / 1_000_000).toFixed(2)}M` : `$${Math.round(p).toLocaleString()}`;
</script>

<aside
  data-testid="your-match-rail"
  aria-label="Your match"
  class="space-y-6 rounded-2xl border border-border bg-card p-4"
>
  <div>
    <h2 class="flex items-center gap-2 text-sm font-semibold uppercase tracking-wide text-muted-foreground">
      <Sparkles class="h-4 w-4" aria-hidden="true" />
      Your match
    </h2>

    {#if loading}
      <div class="mt-3 space-y-2">
        <div class="h-12 animate-pulse rounded-lg bg-muted/40"></div>
        <div class="h-12 animate-pulse rounded-lg bg-muted/40"></div>
      </div>
    {:else if favoritesCount < 3}
      <p data-testid="your-match-prompt" class="mt-3 text-sm text-muted-foreground">
        Favorite a few boats and we'll show you which segment of the market you're shopping in.
      </p>
      <div class="mt-3">
        <Button variant="default" size="sm" href="/app/boats">Browse boats</Button>
      </div>
    {:else if favoriteSegments.length === 0}
      <p class="mt-3 text-sm text-muted-foreground">
        Your favorites haven't been clustered yet — check back after the next refresh.
      </p>
    {:else}
      <p class="mt-3 text-xs text-muted-foreground">
        You're shopping in {favoriteSegments.length}
        {favoriteSegments.length === 1 ? 'segment' : 'segments'}:
      </p>
      <ul class="mt-2 space-y-2">
        {#each favoriteSegments as segment (segment.segmentId)}
          <li data-testid="your-match-segment">
            <button
              type="button"
              class="flex w-full items-center justify-between rounded-lg border border-border bg-background/60 px-3 py-2 text-left hover:bg-muted/50 focus:outline-none focus:ring-2 focus:ring-primary"
              onclick={() => onSelectSegment?.(segment.segmentId)}
            >
              <span class="min-w-0 flex-1 truncate text-sm font-medium">{segment.segmentLabel}</span>
              <span
                data-testid="your-match-segment-count"
                class="ml-2 flex shrink-0 items-center gap-1 text-xs text-muted-foreground"
              >
                <Heart class="h-3 w-3" aria-hidden="true" />
                {segment.favoriteCount} / {segment.totalBoatsInSegment}
              </span>
            </button>
          </li>
        {/each}
      </ul>
    {/if}
  </div>

  {#if favoritesCount >= 3 && favoriteOutliers.length > 0}
    <div>
      <h2 class="text-sm font-semibold uppercase tracking-wide text-muted-foreground">
        Deals in your segments
      </h2>
      <p class="mt-1 text-xs text-muted-foreground">
        Boats priced below the centroid for your segments.
      </p>
      <ol class="mt-3 space-y-2">
        {#each favoriteOutliers as boat, idx (boat.boatListingId)}
          <li>
            <a
              href={`/app/boats/${boat.boatListingId}`}
              class="flex items-center gap-3 rounded-lg border border-border bg-background/60 p-2 hover:bg-muted/50 focus:outline-none focus:ring-2 focus:ring-primary"
            >
              <div class="flex h-10 w-10 shrink-0 items-center justify-center overflow-hidden rounded bg-muted">
                {#if boat.imageUrl}
                  <img src={boat.imageUrl} alt="" class="h-full w-full object-cover" loading="lazy" />
                {:else}
                  <Anchor class="h-4 w-4 text-muted-foreground" aria-hidden="true" />
                {/if}
              </div>
              <div class="min-w-0 flex-1">
                <p class="truncate text-sm font-medium">{boat.title}</p>
                <p class="truncate text-xs text-muted-foreground">
                  {fmtPrice(boat.price)}
                  {#if boat.priceResidual != null && boat.priceResidual > 0}
                    · {fmtPrice(boat.priceResidual)} below centroid
                  {/if}
                </p>
              </div>
              <span class="sr-only">deal rank {idx + 1}</span>
            </a>
          </li>
        {/each}
      </ol>
    </div>
  {/if}
</aside>
