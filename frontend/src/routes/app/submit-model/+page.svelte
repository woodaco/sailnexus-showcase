<script lang="ts">
  import { onMount } from 'svelte';
  import { goto } from '$app/navigation';
  import { page } from '$app/stores';
  import { Ship, Check, AlertCircle, Loader2, Save, Trash2 } from '@lucide/svelte';
  import * as AlertDialog from '$lib/components/ui/alert-dialog';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import * as Accordion from '$lib/components/ui/accordion';
  import { cn } from '$lib/utils';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';
  import ImageUploader from '$lib/components/submissions/ImageUploader.svelte';
  import SubmissionSuccess from '$lib/components/submissions/SubmissionSuccess.svelte';
  import type { SubmissionResultDto } from '$lib/services/apiService';
  import DimensionsSection from './sections/DimensionsSection.svelte';
  import HullConfigSection from './sections/HullConfigSection.svelte';
  import AccommodationsSection from './sections/AccommodationsSection.svelte';
  import BuilderSection from './sections/BuilderSection.svelte';
  import ReferencesSection from './sections/ReferencesSection.svelte';
  import NotesSection from './sections/NotesSection.svelte';

  // State
  let validationErrors = $state<string[]>([]);
  let showSuccessModal = $state(false);
  let successResult = $state<SubmissionResultDto | null>(null);
  let showDraftBanner = $state(false);
  let draftMake = $state('');
  let draftModel = $state('');
  let isEditMode = $derived(!!submissionStore.editingModelId);
  let isLoadingEdit = $state(false);

  // AlertDialog state for clear form confirmation
  let showClearDialog = $state(false);

  // Computed
  let draft = $derived(submissionStore.modelDraft);
  let images = $derived(submissionStore.modelImages);
  let isSubmitting = $derived(submissionStore.modelIsSubmitting);
  let submitError = $derived(submissionStore.modelError);
  let apiValidationErrors = $derived(submissionStore.modelValidationErrors);
  let hasApiErrors = $derived(Object.keys(apiValidationErrors).length > 0);

  onMount(async () => {
    const editId = $page.url.searchParams.get('edit');
    if (editId) {
      isLoadingEdit = true;
      const success = await submissionStore.loadModelForEdit(parseInt(editId));
      isLoadingEdit = false;
      if (!success) {
        goto('/app/my-submissions');
        return;
      }
      showDraftBanner = false;
    } else {
      submissionStore.loadModelDraft();
      const d = submissionStore.modelDraft;
      if (d.make || d.model) {
        draftMake = d.make;
        draftModel = d.model;
        showDraftBanner = true;
      }
    }
  });

  function handleStartFresh() {
    submissionStore.clearModelDraft();
    showDraftBanner = false;
  }

  function handleContinueDraft() {
    showDraftBanner = false;
  }

  function validate(): boolean {
    const errors: string[] = [];

    if (!draft.make || draft.make.length < 2) {
      errors.push('Make is required (at least 2 characters)');
    }
    if (!draft.model) {
      errors.push('Model is required');
    }
    if (!draft.lengthOverall || draft.lengthOverall < 10 || draft.lengthOverall > 300) {
      errors.push('Length Overall is required (10-300 feet)');
    }

    validationErrors = errors;
    return errors.length === 0;
  }

  function handleImagesChange(newImages: typeof images) {
    submissionStore.modelImages = newImages;
  }

  async function handleSubmit() {
    if (!validate()) return;

    try {
      const result = await submissionStore.submitBoatModel();
      if (result.success) {
        // Show success modal instead of immediately redirecting
        successResult = result;
        showSuccessModal = true;
      }
    } catch (err) {
      // Error is already stored
    }
  }

  function handleSuccessClose() {
    showSuccessModal = false;
    successResult = null;
    submissionStore.clearEditMode();
    submissionStore.clearModelDraft();
    goto('/app/my-submissions?success=model');
  }

  function handleClear() {
    showClearDialog = true;
  }

  function confirmClear() {
    showClearDialog = false;
    submissionStore.clearModelDraft();
  }

  // Input class
  const inputClass = cn(
    "w-full px-3 py-2.5 rounded-lg border bg-background text-sm",
    "focus:outline-none focus:ring-2 focus:ring-primary focus:border-transparent",
    "disabled:opacity-50 disabled:cursor-not-allowed border-input"
  );

  const selectClass = cn(inputClass, "appearance-none cursor-pointer");
  const textareaClass = cn(inputClass, "resize-none");

</script>

<svelte:head>
  <title>{isEditMode ? 'Edit Boat Model' : 'Submit a Boat Model'} — SailNexus</title>
</svelte:head>

<div class="min-h-screen bg-gradient-to-b from-background to-muted/20">
  <div class="container max-w-4xl mx-auto px-4 py-8">
    {#if isLoadingEdit}
      <div class="flex flex-col items-center justify-center py-24">
        <Loader2 class="w-8 h-8 text-primary animate-spin mb-4" />
        <p class="text-muted-foreground">Loading boat model for editing...</p>
      </div>
    {:else}
    <!-- Header -->
    <div class="mb-8">
      <div class="flex items-center gap-3 mb-2">
        <div class="p-3 bg-primary/10 rounded-xl">
          <Ship class="w-6 h-6 text-primary" />
        </div>
        <div>
          <h1 class="text-2xl font-bold">{isEditMode ? 'Edit Boat Model' : 'Submit a Boat Model'}</h1>
          <p class="text-muted-foreground">
            {isEditMode ? 'Update the specifications and resubmit for review' : 'Add detailed specifications for a boat model to help other sailors'}
          </p>
        </div>
      </div>
    </div>

    <!-- Draft Banner -->
    {#if showDraftBanner && !isEditMode}
      <Card.Root class="mb-6 border-blue-200 dark:border-blue-800 bg-blue-50/50 dark:bg-blue-950/20">
        <Card.Content class="p-4">
          <div class="flex items-center justify-between gap-4">
            <div class="flex items-center gap-2">
              <Save class="w-5 h-5 text-blue-600 dark:text-blue-400 flex-shrink-0" />
              <span class="text-sm font-medium text-blue-800 dark:text-blue-200">
                You have a saved draft{draftMake || draftModel ? ` for ${draftMake} ${draftModel}`.trim() : ''}.
              </span>
            </div>
            <div class="flex gap-2 flex-shrink-0">
              <Button.Root variant="outline" size="sm" onclick={handleStartFresh} class="gap-1">
                <Trash2 class="w-3.5 h-3.5" />
                Start Fresh
              </Button.Root>
              <Button.Root size="sm" onclick={handleContinueDraft} class="gap-1">
                <Check class="w-3.5 h-3.5" />
                Continue Editing
              </Button.Root>
            </div>
          </div>
        </Card.Content>
      </Card.Root>
    {/if}

    <!-- Validation Errors -->
    {#if validationErrors.length > 0 || hasApiErrors}
      <Card.Root class="mb-6 border-destructive/20 bg-destructive/5">
        <Card.Content class="p-4">
          <div class="flex items-start gap-2">
            <AlertCircle class="w-5 h-5 text-destructive flex-shrink-0" />
            <div>
              <p class="font-medium text-destructive">Please fix the following errors:</p>
              <ul class="mt-1 text-sm text-destructive/80 list-disc list-inside">
                {#each validationErrors as error}
                  <li>{error}</li>
                {/each}
                {#each Object.entries(apiValidationErrors) as [field, messages]}
                  {#each messages as message}
                    <li><strong>{field}:</strong> {message}</li>
                  {/each}
                {/each}
              </ul>
            </div>
          </div>
        </Card.Content>
      </Card.Root>
    {/if}

    <!-- Form -->
    <div class="space-y-6">
      <!-- Primary Identity -->
      <Card.Root>
        <Card.Header>
          <Card.Title class="flex items-center gap-2">
            <Ship class="w-5 h-5" />
            Primary Identity
          </Card.Title>
          <Card.Description>Basic identification for this boat model</Card.Description>
        </Card.Header>
        <Card.Content class="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div class="space-y-2">
            <label class="text-sm font-medium" for="model-make">Make <span class="text-destructive">*</span></label>
            <input
              id="model-make"
              type="text"
              value={draft.make}
              oninput={(e) => submissionStore.updateModelDraft('make', (e.target as HTMLInputElement).value)}
              class={inputClass}
              placeholder="e.g., Catalina"
            />
          </div>
          <div class="space-y-2">
            <label class="text-sm font-medium" for="model-name">Model <span class="text-destructive">*</span></label>
            <input
              id="model-name"
              type="text"
              value={draft.model}
              oninput={(e) => submissionStore.updateModelDraft('model', (e.target as HTMLInputElement).value)}
              class={inputClass}
              placeholder="e.g., 380"
            />
          </div>
          <div class="space-y-2">
            <label class="text-sm font-medium" for="model-year-introduced">Year Introduced</label>
            <input
              id="model-year-introduced"
              type="number"
              min="1900"
              max={new Date().getFullYear()}
              value={draft.yearIntroduced || ''}
              oninput={(e) => submissionStore.updateModelDraft('yearIntroduced', parseInt((e.target as HTMLInputElement).value) || null)}
              class={inputClass}
              placeholder="e.g., 1998"
            />
          </div>
          <div class="space-y-2">
            <label class="text-sm font-medium" for="model-year-discontinued">Year Discontinued</label>
            <input
              id="model-year-discontinued"
              type="number"
              min="1900"
              max={new Date().getFullYear()}
              value={draft.yearDiscontinued || ''}
              oninput={(e) => submissionStore.updateModelDraft('yearDiscontinued', parseInt((e.target as HTMLInputElement).value) || null)}
              class={inputClass}
              placeholder="Leave empty if still in production"
            />
          </div>
        </Card.Content>
      </Card.Root>

      <!-- Accordion Sections -->
      <Accordion.Root type="multiple" class="space-y-2" value={['dimensions']}>
        <DimensionsSection {inputClass} />
        <HullConfigSection {selectClass} />
        <AccommodationsSection {inputClass} />
        <BuilderSection {inputClass} {selectClass} />
        <ReferencesSection {inputClass} />
        <NotesSection {textareaClass} />
      </Accordion.Root>

      <!-- Images -->
      <Card.Root>
        <Card.Header>
          <Card.Title>Reference Images</Card.Title>
          <Card.Description>
            Add photos of this boat model (optional but helpful)
          </Card.Description>
        </Card.Header>
        <Card.Content>
          <ImageUploader
            images={images}
            onimageschange={handleImagesChange}
          />
        </Card.Content>
      </Card.Root>

      <!-- Submit Error -->
      {#if submitError}
        <Card.Root class="border-destructive/20 bg-destructive/5">
          <Card.Content class="p-4">
            <div class="flex items-start gap-2">
              <AlertCircle class="w-5 h-5 text-destructive flex-shrink-0" />
              <div>
                <p class="font-medium text-destructive">Submission Failed</p>
                <p class="text-sm text-destructive/80">{submitError}</p>
              </div>
            </div>
          </Card.Content>
        </Card.Root>
      {/if}

      <!-- Action Buttons -->
      <div class="flex items-center justify-between pt-4">
        {#if !isEditMode}
          <Button.Root
            variant="outline"
            onclick={handleClear}
            disabled={isSubmitting}
            class="gap-2"
          >
            <Trash2 class="w-4 h-4" />
            Clear Form
          </Button.Root>
        {:else}
          <div></div>
        {/if}

        <div class="flex gap-3">
          {#if !isEditMode}
            <Button.Root
              variant="outline"
              onclick={() => submissionStore.saveModelDraft()}
              disabled={isSubmitting}
              class="gap-2"
            >
              <Save class="w-4 h-4" />
              Save Draft
            </Button.Root>
          {/if}
          <Button.Root
            onclick={handleSubmit}
            disabled={isSubmitting}
            class="gap-2 min-w-[140px]"
          >
            {#if isSubmitting}
              <Loader2 class="w-4 h-4 animate-spin" />
              {isEditMode ? 'Updating...' : 'Submitting...'}
            {:else}
              <Check class="w-4 h-4" />
              {isEditMode ? 'Update Model' : 'Submit Model'}
            {/if}
          </Button.Root>
        </div>
      </div>

      <!-- Notice -->
      <p class="text-center text-xs text-muted-foreground">
        {isEditMode ? 'Submissions may require moderation before appearing publicly.' : 'Your draft is automatically saved. Submissions may require moderation before appearing publicly.'}
      </p>
    </div>
    {/if}
  </div>
</div>

<!-- Success Modal -->
{#if showSuccessModal && successResult}
  <SubmissionSuccess
    entityType="model"
    entityId={successResult.entityId || 0}
    status={successResult.status?.status === 'Approved' ? 'Approved' : 'Pending'}
    title={`${draft.make} ${draft.model}`}
    onClose={handleSuccessClose}
  />
{/if}

<AlertDialog.Root bind:open={showClearDialog}>
  <AlertDialog.Content>
    <AlertDialog.Header>
      <AlertDialog.Title>Clear all entered data?</AlertDialog.Title>
      <AlertDialog.Description>This will remove all data you have entered in the form. Your saved draft will also be cleared. This action cannot be undone.</AlertDialog.Description>
    </AlertDialog.Header>
    <AlertDialog.Footer>
      <AlertDialog.Cancel>Cancel</AlertDialog.Cancel>
      <AlertDialog.Action onclick={confirmClear} class="bg-destructive text-destructive-foreground hover:bg-destructive/90">Clear Form</AlertDialog.Action>
    </AlertDialog.Footer>
  </AlertDialog.Content>
</AlertDialog.Root>
