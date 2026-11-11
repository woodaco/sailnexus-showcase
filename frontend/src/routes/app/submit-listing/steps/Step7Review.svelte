<script lang="ts">
  import { AlertCircle, FileText, Anchor, MapPin, User, Camera } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { submissionStore, type UploadedImage } from '$lib/stores/submissionStore.svelte';

  interface Props {
    submitError: string | null;
    apiValidationErrors: Record<string, string[]>;
    hasApiErrors: boolean;
  }

  const { submitError, apiValidationErrors, hasApiErrors }: Props = $props();

  const draft = $derived(submissionStore.listingDraft);
  const images = $derived<UploadedImage[]>(submissionStore.listingImages);
</script>

<div class="space-y-6">
  <p class="text-muted-foreground">
    Review your listing details before submitting. You can go back to any step to make changes.
  </p>

  <!-- Summary Cards -->
  <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
    <!-- Basic Info -->
    <Card.Root class="hover:shadow-md transition-shadow duration-300">
      <Card.Header class="pb-2">
        <Card.Title class="text-sm flex items-center gap-2">
          <FileText class="w-4 h-4" />
          Basic Info
        </Card.Title>
      </Card.Header>
      <Card.Content class="text-sm space-y-1">
        <p><strong>Title:</strong> {draft.title || 'Not set'}</p>
        <p><strong>Price:</strong> ${draft.price?.toLocaleString() || 'Not set'}</p>
        <p><strong>Condition:</strong> {draft.condition || 'Not set'}</p>
      </Card.Content>
    </Card.Root>

    <!-- Boat Model -->
    <Card.Root class="hover:shadow-md transition-shadow duration-300">
      <Card.Header class="pb-2">
        <Card.Title class="text-sm flex items-center gap-2">
          <Anchor class="w-4 h-4" />
          Boat
        </Card.Title>
      </Card.Header>
      <Card.Content class="text-sm space-y-1">
        <p><strong>Make/Model:</strong> {draft.make} {draft.model}</p>
        <p><strong>Year:</strong> {draft.year || 'Not set'}</p>
        <p><strong>Length:</strong> {draft.lengthOverall ? `${draft.lengthOverall}'` : 'Not set'}</p>
      </Card.Content>
    </Card.Root>

    <!-- Location -->
    <Card.Root class="hover:shadow-md transition-shadow duration-300">
      <Card.Header class="pb-2">
        <Card.Title class="text-sm flex items-center gap-2">
          <MapPin class="w-4 h-4" />
          Location
        </Card.Title>
      </Card.Header>
      <Card.Content class="text-sm">
        <p>{draft.city}, {draft.state}, {draft.country}</p>
      </Card.Content>
    </Card.Root>

    <!-- Contact -->
    <Card.Root class="hover:shadow-md transition-shadow duration-300">
      <Card.Header class="pb-2">
        <Card.Title class="text-sm flex items-center gap-2">
          <User class="w-4 h-4" />
          Contact
        </Card.Title>
      </Card.Header>
      <Card.Content class="text-sm space-y-1">
        <p><strong>Name:</strong> {draft.contactName || 'Not set'}</p>
        <p><strong>Type:</strong> {draft.sellerType}</p>
        <p><strong>Public:</strong> {draft.showContactPublicly ? 'Yes' : 'No'}</p>
      </Card.Content>
    </Card.Root>
  </div>

  <!-- Photos Summary -->
  {#if images.length > 0}
    <div>
      <h4 class="text-sm font-medium mb-2 flex items-center gap-2">
        <Camera class="w-4 h-4" />
        Photos ({images.length})
      </h4>
      <div class="flex gap-2 overflow-x-auto pb-2">
        {#each images.slice(0, 5) as image}
          <img
            src={image.url}
            alt="Preview"
            class="w-16 h-16 rounded-lg object-cover flex-shrink-0"
          />
        {/each}
        {#if images.length > 5}
          <div class="w-16 h-16 rounded-lg bg-muted flex items-center justify-center text-sm text-muted-foreground flex-shrink-0">
            +{images.length - 5}
          </div>
        {/if}
      </div>
    </div>
  {/if}

  <!-- Terms -->
  <div class="p-4 bg-muted/50 rounded-lg">
    <p class="text-sm text-muted-foreground">
      By submitting this listing, you confirm that you have the right to sell this boat
      and that all information provided is accurate to the best of your knowledge.
    </p>
  </div>

  <!-- Submit Error -->
  {#if submitError || hasApiErrors}
    <div class="p-4 bg-destructive/10 border border-destructive/20 rounded-lg">
      <div class="flex items-start gap-2">
        <AlertCircle class="w-5 h-5 text-destructive flex-shrink-0" />
        <div>
          <p class="font-medium text-destructive">Submission Failed</p>
          {#if submitError}
            <p class="text-sm text-destructive/80">{submitError}</p>
          {/if}
          {#if hasApiErrors}
            <ul class="mt-1 text-sm text-destructive/80 list-disc list-inside">
              {#each Object.entries(apiValidationErrors) as [field, messages]}
                {#each messages as message}
                  <li><strong>{field}:</strong> {message}</li>
                {/each}
              {/each}
            </ul>
          {/if}
        </div>
      </div>
    </div>
  {/if}

  <!-- API Validation Errors -->
  {#if Object.keys(submissionStore.listingValidationErrors).length > 0}
    <div class="p-4 bg-destructive/10 border border-destructive/20 rounded-lg">
      <div class="flex items-start gap-2">
        <AlertCircle class="w-5 h-5 text-destructive flex-shrink-0 mt-0.5" />
        <div>
          <p class="font-medium text-destructive">Validation Errors</p>
          {#each Object.entries(submissionStore.listingValidationErrors) as [field, errors]}
            <div class="mt-1">
              <p class="text-sm font-medium text-destructive/90">{field}:</p>
              <ul class="text-sm text-destructive/80 list-disc list-inside">
                {#each errors as error}
                  <li>{error}</li>
                {/each}
              </ul>
            </div>
          {/each}
        </div>
      </div>
    </div>
  {/if}
</div>
