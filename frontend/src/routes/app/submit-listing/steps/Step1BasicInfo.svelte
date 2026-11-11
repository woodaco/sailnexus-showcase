<script lang="ts">
  import { DollarSign } from '@lucide/svelte';
  import { cn } from '$lib/utils';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';

  interface Props {
    fieldErrors: Record<string, string>;
    inputClass: string;
    textareaClass: string;
  }

  const { fieldErrors, inputClass, textareaClass }: Props = $props();

  const draft = $derived(submissionStore.listingDraft);
</script>

<div class="space-y-6">
  <!-- Title -->
  <div class="space-y-2">
    <label class="text-sm font-medium" for="listing-title">
      Listing Title <span class="text-destructive">*</span>
    </label>
    <input
      id="listing-title"
      type="text"
      value={draft.title}
      oninput={(e) => submissionStore.updateListingDraft('title', (e.target as HTMLInputElement).value)}
      class={inputClass}
      placeholder="e.g., 2018 Catalina 380 - Well Maintained"
      aria-invalid={fieldErrors.title ? 'true' : undefined}
      aria-describedby={fieldErrors.title ? 'listing-title-error' : 'listing-title-hint'}
    />
    {#if fieldErrors.title}
      <p id="listing-title-error" class="text-xs text-destructive" data-testid="listing-title-error">
        {fieldErrors.title}
      </p>
    {/if}
    <p id="listing-title-hint" class="text-xs text-muted-foreground">
      Include year, make, model, and a key selling point
    </p>
  </div>

  <!-- Price -->
  <div class="space-y-2">
    <label class="text-sm font-medium flex items-center gap-2">
      <DollarSign class="w-4 h-4" />
      Asking Price <span class="text-destructive">*</span>
    </label>
    <div class="relative">
      <span class="absolute left-3 top-1/2 -translate-y-1/2 text-muted-foreground">$</span>
      <input
        id="listing-price"
        type="number"
        min="0"
        step="100"
        value={draft.price || ''}
        oninput={(e) => submissionStore.updateListingDraft('price', parseFloat((e.target as HTMLInputElement).value) || null)}
        class={cn(inputClass, "pl-8")}
        placeholder="0"
        aria-invalid={fieldErrors.price ? 'true' : undefined}
        aria-describedby={fieldErrors.price ? 'listing-price-error' : undefined}
      />
      <span class="absolute right-3 top-1/2 -translate-y-1/2 text-muted-foreground text-sm">USD</span>
    </div>
    {#if fieldErrors.price}
      <p id="listing-price-error" class="text-xs text-destructive" data-testid="listing-price-error">
        {fieldErrors.price}
      </p>
    {/if}
  </div>

  <!-- Condition -->
  <div class="space-y-2">
    <span class="text-sm font-medium" id="listing-condition-label">Condition</span>
    <div class="grid grid-cols-2 sm:grid-cols-4 gap-3" role="group" aria-labelledby="listing-condition-label">
      {#each ['Excellent', 'Good', 'Fair', 'Project'] as condition}
        <button
          type="button"
          onclick={() => submissionStore.updateListingDraft('condition', condition)}
          class={cn(
            "p-3 rounded-lg border-2 text-sm font-medium transition-all",
            draft.condition === condition
              ? "border-primary bg-primary/10 text-primary"
              : "border-border hover:border-primary/50"
          )}
        >
          {condition}
        </button>
      {/each}
    </div>
  </div>

  <!-- Description -->
  <div class="space-y-2">
    <label class="text-sm font-medium" for="listing-description">
      Description <span class="text-destructive">*</span>
    </label>
    <textarea
      id="listing-description"
      value={draft.description}
      oninput={(e) => submissionStore.updateListingDraft('description', (e.target as HTMLTextAreaElement).value)}
      class={textareaClass}
      placeholder="Describe your boat, its history, recent maintenance, upgrades, and what makes it special..."
      rows="6"
      aria-invalid={fieldErrors.description ? 'true' : undefined}
      aria-describedby={fieldErrors.description ? 'listing-description-error' : 'listing-description-hint'}
    ></textarea>
    {#if fieldErrors.description}
      <p id="listing-description-error" class="text-xs text-destructive" data-testid="listing-description-error">
        {fieldErrors.description}
      </p>
    {/if}
    <div id="listing-description-hint" class="flex justify-between text-xs text-muted-foreground">
      <span>Minimum 20 characters</span>
      <span>{draft.description.length} characters</span>
    </div>
  </div>
</div>
