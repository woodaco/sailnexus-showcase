<script lang="ts">
  import { Compass, Loader2 } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';

  interface Props {
    variant: 'insufficient' | 'computing' | 'no-segments' | 'error';
    boatCount?: number;
    message?: string;
    onRetry?: () => void;
  }

  let { variant, boatCount, message, onRetry }: Props = $props();
</script>

<div
  data-testid="market-map-empty-state"
  data-variant={variant}
  role="status"
  aria-live="polite"
  class="rounded-2xl border border-border bg-card/60 px-8 py-12 text-center"
>
  {#if variant === 'computing'}
    <Loader2 class="mx-auto mb-4 h-8 w-8 animate-spin text-muted-foreground" />
    <h2 class="text-lg font-semibold">Mapping the market</h2>
    <p class="mt-2 text-sm text-muted-foreground">
      Usually about 90 seconds. We'll surface segments as they form.
    </p>
  {:else if variant === 'insufficient'}
    <Compass class="mx-auto mb-4 h-8 w-8 text-muted-foreground" aria-hidden="true" />
    <h2 class="text-lg font-semibold">The market map needs more listings</h2>
    <p class="mt-2 text-sm text-muted-foreground">
      We're indexing new boats daily &mdash; check back tomorrow.
      {#if boatCount !== undefined}
        Today: {boatCount} active listings.
      {/if}
    </p>
    <div class="mt-6">
      <Button variant="default" href="/app/boats" data-testid="market-map-browse-all">Browse all listings</Button>
    </div>
  {:else if variant === 'no-segments'}
    <Compass class="mx-auto mb-4 h-8 w-8 text-muted-foreground" aria-hidden="true" />
    <h2 class="text-lg font-semibold">No durable segments yet</h2>
    <p class="mt-2 text-sm text-muted-foreground">
      The market's too fragmented today. Try again after the next overnight refresh.
    </p>
  {:else}
    <Compass class="mx-auto mb-4 h-8 w-8 text-destructive" aria-hidden="true" />
    <h2 class="text-lg font-semibold">We couldn't load the market map</h2>
    <p class="mt-2 text-sm text-muted-foreground">
      {message ?? 'Something went wrong loading segments.'}
    </p>
    {#if onRetry}
      <div class="mt-6">
        <Button variant="outline" onclick={onRetry}>Try again</Button>
      </div>
    {/if}
  {/if}
</div>
