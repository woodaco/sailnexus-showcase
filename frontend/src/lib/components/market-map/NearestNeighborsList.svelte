<script lang="ts">
  import type { NearestNeighbor } from '$lib/types/marketMap';
  import { Anchor } from '@lucide/svelte';

  interface Props {
    neighbors: readonly NearestNeighbor[];
    loading?: boolean;
  }

  let { neighbors, loading = false }: Props = $props();

  const fmtPrice = (p: number | null) =>
    p == null ? '—' : p >= 1_000_000 ? `$${(p / 1_000_000).toFixed(2)}M` : `$${Math.round(p).toLocaleString()}`;
</script>

<div class="space-y-2">
  {#if loading}
    {#each Array(5) as _, i (i)}
      <div class="h-16 animate-pulse rounded-lg bg-muted/40"></div>
    {/each}
  {:else if neighbors.length === 0}
    <p class="text-sm text-muted-foreground">No nearest neighbors yet — once this boat is clustered it'll show up here.</p>
  {:else}
    <ol data-testid="nearest-neighbors-list" class="space-y-2">
      {#each neighbors as neighbor, idx (neighbor.boatListingId)}
        <li data-testid="nearest-neighbor" data-rank={idx + 1}>
          <a
            href={`/app/boats/${neighbor.boatListingId}`}
            class="flex items-center gap-3 rounded-lg border border-border bg-card p-3 hover:bg-muted/50 focus:outline-none focus:ring-2 focus:ring-primary"
          >
            <div class="flex h-12 w-12 shrink-0 items-center justify-center overflow-hidden rounded bg-muted">
              {#if neighbor.imageUrl}
                <img src={neighbor.imageUrl} alt="" class="h-full w-full object-cover" loading="lazy" />
              {:else}
                <Anchor class="h-5 w-5 text-muted-foreground" aria-hidden="true" />
              {/if}
            </div>
            <div class="min-w-0 flex-1">
              <p class="truncate text-sm font-medium">{neighbor.title}</p>
              <p class="truncate text-xs text-muted-foreground">
                {[neighbor.year, neighbor.make, neighbor.model].filter(Boolean).join(' ')}
                {#if neighbor.lengthFt}· {neighbor.lengthFt} ft{/if}
              </p>
            </div>
            <div class="text-right text-xs">
              <div class="font-semibold">{fmtPrice(neighbor.price)}</div>
              <div class="text-muted-foreground">{Math.round(neighbor.similarityScore * 100)}%</div>
            </div>
            <span class="sr-only">rank {idx + 1}</span>
          </a>
        </li>
      {/each}
    </ol>
  {/if}
</div>
