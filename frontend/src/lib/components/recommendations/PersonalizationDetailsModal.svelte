<script lang="ts">
  import * as Dialog from '$lib/components/ui/dialog';
  import * as Button from '$lib/components/ui/button';
  import { Check, X, Heart, Search, Eye, Sliders } from '@lucide/svelte';
  import type { PersonalizationScore } from '$lib/types/recommendations';
  import { goto } from '$app/navigation';

  type Props = {
    open: boolean;
    onOpenChange: (open: boolean) => void;
    score: PersonalizationScore | null | undefined;
    favoritesCount?: number;
    savedSearchesCount?: number;
    boatsViewedCount?: number;
  };

  const {
    open,
    onOpenChange,
    score,
    favoritesCount,
    savedSearchesCount,
    boatsViewedCount,
  }: Props = $props();

  // Inputs derived from the score payload — favorites/searches/views fall back
  // to the optional explicit counts; the boolean flags from the score struct
  // are used as the authoritative completion signal.
  const inputs = $derived.by(() => {
    const interactionTotal = score?.interactionCount ?? 0;
    const hasBehavioral = score?.hasBehavioralData ?? interactionTotal > 0;
    const favorites = favoritesCount ?? 0;
    const searches = savedSearchesCount ?? 0;
    const views = boatsViewedCount ?? 0;

    return [
      {
        key: 'favorites',
        label: 'Favorites',
        description: 'Boats you have saved as favorites',
        Icon: Heart,
        completed: favorites > 0 || hasBehavioral,
        detail:
          favoritesCount !== undefined
            ? `${favorites} saved`
            : hasBehavioral
              ? 'Detected'
              : 'None yet',
      },
      {
        key: 'searches',
        label: 'Saved searches',
        description: 'Searches you have stored for reuse',
        Icon: Search,
        completed: searches > 0,
        detail:
          savedSearchesCount !== undefined ? `${searches} saved` : 'None yet',
      },
      {
        key: 'viewed',
        label: 'Boats viewed',
        description: 'Listings you have opened the detail page for',
        Icon: Eye,
        completed: views > 0 || interactionTotal > 0,
        detail:
          boatsViewedCount !== undefined
            ? `${views} viewed`
            : interactionTotal > 0
              ? `${interactionTotal} interactions`
              : 'None yet',
      },
      {
        key: 'preferences',
        label: 'Explicit preferences',
        description: 'Preferences you have set in your profile',
        Icon: Sliders,
        completed: score?.hasExplicitPreferences ?? false,
        detail:
          score?.preferenceCompleteness !== undefined
            ? `${Math.round((score.preferenceCompleteness ?? 0) * 100)}% complete`
            : score?.hasExplicitPreferences
              ? 'Set'
              : 'Not set',
      },
    ];
  });

  function goToPreferences() {
    onOpenChange(false);
    goto('/app/preferences');
  }
</script>

<Dialog.Root {open} {onOpenChange}>
  <Dialog.Content class="max-w-lg" data-testid="personalization-details-modal">
    <Dialog.Header>
      <Dialog.Title>How personalization works</Dialog.Title>
      <Dialog.Description>
        Your personalization quality score grows as we learn more about what
        you like. The more inputs you complete, the more tailored your
        recommendations become.
      </Dialog.Description>
    </Dialog.Header>

    {#if score}
      <div class="mt-2 mb-4 flex items-baseline justify-between rounded-md border bg-muted/30 px-4 py-3">
        <div class="text-sm text-muted-foreground">Current score</div>
        <div class="text-2xl font-bold">{score.score.toFixed(0)}%</div>
      </div>
    {/if}

    <div class="space-y-3">
      {#each inputs as input (input.key)}
        {@const Icon = input.Icon}
        <div
          class="flex items-start gap-3 rounded-md border p-3"
          data-testid="personalization-input-{input.key}"
        >
          <div
            class="mt-0.5 flex h-8 w-8 flex-shrink-0 items-center justify-center rounded-full {input.completed
              ? 'bg-green-100 text-green-700 dark:bg-green-900/40 dark:text-green-300'
              : 'bg-muted text-muted-foreground'}"
          >
            <Icon class="h-4 w-4" />
          </div>
          <div class="flex-1 min-w-0">
            <div class="flex items-center justify-between gap-2">
              <div class="font-medium">{input.label}</div>
              {#if input.completed}
                <span
                  class="inline-flex items-center gap-1 text-xs font-medium text-green-700 dark:text-green-300"
                >
                  <Check class="h-3.5 w-3.5" />
                  Completed
                </span>
              {:else}
                <span
                  class="inline-flex items-center gap-1 text-xs font-medium text-muted-foreground"
                >
                  <X class="h-3.5 w-3.5" />
                  Not yet
                </span>
              {/if}
            </div>
            <div class="text-sm text-muted-foreground">{input.description}</div>
            <div class="mt-1 text-xs text-muted-foreground">{input.detail}</div>
          </div>
        </div>
      {/each}
    </div>

    <Dialog.Footer class="mt-4">
      <Button.Root variant="outline" onclick={() => onOpenChange(false)}>
        Close
      </Button.Root>
      <Button.Root onclick={goToPreferences}>
        Update preferences
      </Button.Root>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>
