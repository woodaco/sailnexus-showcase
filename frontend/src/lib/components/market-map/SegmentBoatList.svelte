<script lang="ts">
  import type { SegmentBoat } from '$lib/types/marketMap';
  import { Anchor } from '@lucide/svelte';

  interface Props {
    title: string;
    boats: readonly SegmentBoat[];
    emptyText?: string;
    showResidual?: boolean;
  }

  let { title, boats, emptyText = 'No boats here.', showResidual = false }: Props = $props();

  const fmtPrice = (p: number | null) =>
    p == null ? '—' : p >= 1_000_000 ? `$${(p / 1_000_000).toFixed(2)}M` : `$${Math.round(p).toLocaleString()}`;
</script>

<section class="rounded-2xl border border-border bg-card p-4">
  <h3 class="mb-3 text-sm font-semibold uppercase tracking-wide text-muted-foreground">{title}</h3>
  {#if boats.length === 0}
    <p class="text-sm text-muted-foreground">{emptyText}</p>
  {:else}
    <ul class="grid grid-cols-1 gap-3 md:grid-cols-2">
      {#each boats as boat (boat.boatListingId)}
        <li>
          <a
            href={`/app/boats/${boat.boatListingId}`}
            class="flex h-full gap-3 rounded-xl border border-border bg-background/60 p-3 hover:bg-muted/50 focus:outline-none focus:ring-2 focus:ring-primary"
          >
            <div class="flex h-16 w-16 shrink-0 items-center justify-center overflow-hidden rounded bg-muted">
              {#if boat.imageUrl}
                <img src={boat.imageUrl} alt="" class="h-full w-full object-cover" loading="lazy" />
              {:else}
                <Anchor class="h-5 w-5 text-muted-foreground" aria-hidden="true" />
              {/if}
            </div>
            <div class="min-w-0 flex-1">
              <p class="truncate text-sm font-medium">{boat.title}</p>
              <p class="text-xs text-muted-foreground">
                {[boat.year, boat.make, boat.model].filter(Boolean).join(' ')}
                {#if boat.lengthFt}· {boat.lengthFt} ft{/if}
              </p>
              <p class="mt-1 flex items-center gap-2 text-xs">
                <span class="font-semibold">{fmtPrice(boat.price)}</span>
                {#if showResidual && boat.priceResidual != null && boat.priceResidual > 0}
                  <span class="rounded-full bg-emerald-500/15 px-2 py-0.5 text-emerald-700 dark:text-emerald-300">
                    {fmtPrice(boat.priceResidual)} below centroid
                  </span>
                {/if}
                {#if boat.isRepresentative}
                  <span class="rounded-full bg-primary/15 px-2 py-0.5 text-primary">representative</span>
                {/if}
              </p>
            </div>
          </a>
        </li>
      {/each}
    </ul>
  {/if}
</section>
