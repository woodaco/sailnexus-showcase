<script lang="ts">
  import { ArrowLeft, Heart, Star, Share } from '@lucide/svelte';
  import Button from '$lib/components/ui/Button.svelte';
  import WatchButton from '$lib/components/alerts/WatchButton.svelte';
  import FindSimilarButton from '$lib/components/alerts/FindSimilarButton.svelte';
  import InterestStatusControl from '$lib/components/listings/InterestStatusControl.svelte';
  import { MapPin, Calendar } from '@lucide/svelte';
  import { type InterestStatusValue } from '$lib/types/journey';
  import type { BoatListing } from '$lib/types/boat';

  interface Props {
    boat: BoatListing;
    returnPath: string;
    isFavorite: boolean;
    isInComparison: boolean;
    comparisonCount: number;
    isWatching: boolean;
    existingWatchAlertId: number | null;
    isFindingSimilar: boolean;
    existingSimilarAlertId: number | null;
    interestStatus: InterestStatusValue;
    isPro: boolean;
    isAdmin: boolean;
    onBack: (event: MouseEvent) => void;
    onToggleFavorite: () => void;
    onAddToComparison: () => void;
    onShare: () => void;
    onEnrich: () => void;
    onInterestStatusChange: (s: InterestStatusValue) => void;
  }

  const {
    boat,
    returnPath,
    isFavorite,
    isInComparison,
    comparisonCount,
    isWatching,
    existingWatchAlertId,
    isFindingSimilar,
    existingSimilarAlertId,
    interestStatus,
    isPro,
    isAdmin,
    onBack,
    onToggleFavorite,
    onAddToComparison,
    onShare,
    onEnrich,
    onInterestStatusChange
  }: Props = $props();
</script>

<div class="bg-card dark:bg-neutral-900 border-b border-border dark:border-neutral-800 shadow-sm">
  <div class="container-wide py-4 sm:py-6">
    <div class="flex flex-col 2xl:flex-row 2xl:items-start justify-between gap-4">
      <div class="flex items-start space-x-3 min-w-0 flex-1">
        <a
          href={returnPath}
          onclick={onBack}
          class="btn btn-ghost btn-icon flex-shrink-0"
          title="Back"
          data-testid="back-button"
        >
          <ArrowLeft class="w-6 h-6" />
        </a>
        <div class="min-w-0 flex-1">
          <h1 class="text-2xl sm:text-3xl font-bold text-neutral-900 dark:text-white maritime-font break-words" data-testid="boat-title" title="{boat.year} {boat.make} {boat.model}" aria-label="{boat.year} {boat.make} {boat.model}">
            {boat.year} {boat.make} {boat.model}
          </h1>
          <div class="flex flex-wrap items-center gap-x-4 text-neutral-600 dark:text-neutral-300 mt-1 text-sm sm:text-base">
            <div class="flex items-center space-x-1">
              <MapPin class="w-4 h-4" />
              <span data-testid="boat-location">{boat.city}, {boat.state}</span>
            </div>
            <div class="flex items-center space-x-1">
              <Calendar class="w-4 h-4" />
              <span>Listed {new Date(boat.lastUpdatedDate).toLocaleDateString()}</span>
            </div>
          </div>
        </div>
      </div>

      <div class="flex flex-wrap items-center gap-2 sm:gap-3 2xl:flex-shrink-0">
        <button
          type="button"
          onclick={onToggleFavorite}
          class="btn {isFavorite ? 'btn-outline text-sunset-500 border-sunset-300 bg-sunset-50 dark:bg-sunset-950' : 'btn-outline text-neutral-700 dark:text-neutral-300'} btn-sm active:scale-[0.97] transition-transform duration-150"
          data-testid="favorite-button"
          aria-pressed={isFavorite ? 'true' : 'false'}
          data-active={isFavorite ? 'true' : undefined}
        >
          <div class="flex items-center justify-center space-x-2">
            <Heart class="w-4 h-4" />
            <span>{isFavorite ? 'Saved' : 'Save'}</span>
          </div>
        </button>

        {#if isFavorite}
          <InterestStatusControl
            boatListingId={boat.id}
            currentStatus={interestStatus}
            compact={true}
            onchange={onInterestStatusChange}
          />
        {/if}

        <button
          type="button"
          onclick={onAddToComparison}
          class="btn btn-sm active:scale-[0.97] transition-transform duration-150 {isInComparison ? 'btn-outline text-aqua-700 border-aqua-300 bg-aqua-50 dark:bg-aqua-950 dark:text-aqua-200' : 'btn-primary'}"
          data-testid="detail-compare-button"
          aria-pressed={isInComparison ? 'true' : 'false'}
          data-active={isInComparison ? 'true' : undefined}
          title={isInComparison ? `In comparison (${comparisonCount} of 3) — click to view` : 'Add to comparison'}
        >
          <div class="flex items-center justify-center space-x-2">
            <Star class="w-4 h-4" {...(isInComparison ? { fill: 'currentColor' } : {})} />
            <span>{isInComparison ? `Added (${comparisonCount}/3)` : 'Compare'}</span>
          </div>
        </button>

        <WatchButton
          boatId={boat.id}
          boatTitle="{boat.year} {boat.make} {boat.model}"
          currentPrice={boat.price}
          {isWatching}
          existingAlertId={existingWatchAlertId}
        />

        <FindSimilarButton
          boatId={boat.id}
          boatTitle="{boat.year} {boat.make} {boat.model}"
          {isPro}
          isActive={isFindingSimilar}
          existingAlertId={existingSimilarAlertId}
          initialSimilarBoats={boat.similarBoats}
        />

        <Button onclick={onShare} variant="ghost" size="icon" icon={Share} data-testid="share-button" />

        {#if isAdmin}
          <Button onclick={onEnrich} variant="outline">Enrich</Button>
        {/if}
      </div>
    </div>
  </div>
</div>
