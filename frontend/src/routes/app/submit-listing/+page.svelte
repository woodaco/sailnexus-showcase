<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import { goto } from '$app/navigation';
  import { page } from '$app/stores';
  import {
    Ship, ChevronLeft, ChevronRight, Check, AlertCircle, Loader2,
    FileText, Anchor, Settings, MapPin, Camera, User, Eye,
    Save, Trash2
  } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { cn } from '$lib/utils';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';
  import ImageUploader from '$lib/components/submissions/ImageUploader.svelte';
  import SpecificationsPanel from '$lib/components/submissions/SpecificationsPanel.svelte';
  import LocationSelector from '$lib/components/submissions/LocationSelector.svelte';
  import SellerInfoPanel from '$lib/components/submissions/SellerInfoPanel.svelte';
  import SubmissionSuccess from '$lib/components/submissions/SubmissionSuccess.svelte';
  import type { BoatModelSuggestionDto, SubmissionResultDto } from '$lib/services/apiService';

  import Step1BasicInfo from './steps/Step1BasicInfo.svelte';
  import Step2BoatModel from './steps/Step2BoatModel.svelte';
  import Step7Review from './steps/Step7Review.svelte';

  // State
  // T-0442: stepValidation also carries `fieldErrors` so each input can
  // declare `aria-invalid` and `aria-describedby` against its specific
  // error message, and focus can be moved to the first invalid control.
  let stepValidation = $state<{ valid: boolean; errors: string[]; fieldErrors: Record<string, string> }>({ valid: true, errors: [], fieldErrors: {} });
  let showCreateModelForm = $state(false);
  let showSuccessModal = $state(false);
  let successResult = $state<SubmissionResultDto | null>(null);
  let isEditMode = $derived(!!submissionStore.editingListingId);
  let isLoadingEdit = $state(false);
  let showDraftBanner = $state(false);
  let draftInfo = $state('');

  // Computed
  let currentStep = $derived(submissionStore.listingCurrentStep);
  let steps = $derived(submissionStore.listingSteps);
  let draft = $derived(submissionStore.listingDraft);
  let images = $derived(submissionStore.listingImages);
  let isSubmitting = $derived(submissionStore.listingIsSubmitting);
  let submitError = $derived(submissionStore.listingError);
  let apiValidationErrors = $derived(submissionStore.listingValidationErrors);
  let hasApiErrors = $derived(Object.keys(apiValidationErrors).length > 0);
  let isFirstStep = $derived(currentStep === 1);
  let isLastStep = $derived(currentStep === steps.length);
  let currentStepInfo = $derived(steps.find(s => s.step === currentStep));

  // Step icons
  const stepIcons: Record<number, typeof Ship> = {
    1: FileText,
    2: Anchor,
    3: Settings,
    4: MapPin,
    5: Camera,
    6: User,
    7: Eye
  };

  // Clear the editingListingId / editingModelId when leaving the page so the
  // next visit starts fresh and doesn't inadvertently submit as an edit
  // against a stale id. Listing draft persistence (wave 14 T-0160) is not
  // touched here — clearEditMode() only resets the edit-target IDs.
  onDestroy(() => {
    submissionStore.clearEditMode();
  });

  onMount(async () => {
    const editId = $page.url.searchParams.get('edit');
    if (editId) {
      isLoadingEdit = true;
      const success = await submissionStore.loadListingForEdit(parseInt(editId));
      isLoadingEdit = false;
      if (!success) {
        goto('/app/my-submissions');
        return;
      }
    } else {
      submissionStore.loadListingDraft();
      const d = submissionStore.listingDraft;
      if (d.make || d.model || d.title) {
        draftInfo = `${d.make || ''} ${d.model || ''}`.trim() || d.title || 'Untitled';
        showDraftBanner = true;
      }
    }
  });

  function handleStartFresh() {
    submissionStore.clearListingDraft();
    showDraftBanner = false;
  }

  function handleContinueDraft() {
    showDraftBanner = false;
  }

  // T-0442: maps each step's fieldErrors keys to the DOM ids of the
  // matching input controls. After a failed submit we move focus to the
  // first invalid input so keyboard / AT users land on the offending field
  // instead of having to visually scan the form.
  const fieldFocusIds: Record<number, Record<string, string>> = {
    1: {
      title: 'listing-title',
      price: 'listing-price',
      description: 'listing-description'
    }
  };

  function focusFirstInvalidField(step: number, fieldErrors: Record<string, string>) {
    const map = fieldFocusIds[step];
    if (!map) return;
    for (const field of Object.keys(fieldErrors)) {
      const id = map[field];
      if (!id) continue;
      // Defer to next microtask so the error block has rendered and the
      // input has its `aria-invalid` attribute applied before focus moves.
      queueMicrotask(() => {
        const el = document.getElementById(id) as HTMLElement | null;
        if (el && typeof el.focus === 'function') {
          el.focus();
          el.scrollIntoView?.({ block: 'center', behavior: 'smooth' });
        }
      });
      return;
    }
  }

  function validateCurrentStep() {
    stepValidation = submissionStore.validateListingStep(currentStep);
    if (!stepValidation.valid) {
      focusFirstInvalidField(currentStep, stepValidation.fieldErrors);
    }
    return stepValidation.valid;
  }

  // Navigation
  function goNext() {
    if (validateCurrentStep()) {
      submissionStore.nextListingStep();
    }
  }

  function goPrev() {
    submissionStore.prevListingStep();
  }

  function goToStep(step: number) {
    // In edit mode, allow navigating to any step (all data is pre-populated)
    // Otherwise, only allow going back, or going forward if current step is valid
    if (isEditMode || step < currentStep || validateCurrentStep()) {
      submissionStore.setListingStep(step);
    }
  }

  function handleBoatMatch(boat: BoatModelSuggestionDto | null) {
    submissionStore.setMatchedBoat(boat);
    showCreateModelForm = false;
  }

  function handleCreateNewModel(data: { make: string; model: string }) {
    showCreateModelForm = true;
    submissionStore.updateListingDraft('createNewModel', true);
    submissionStore.updateListingDraft('make', data.make);
    submissionStore.updateListingDraft('model', data.model);
    submissionStore.updateListingDraft('newBoatModel', {
      make: data.make,
      model: data.model,
      lengthOverall: null,
      beam: null,
      draft: null,
      displacement: null,
      designer: '',
      yearIntroduced: null,
      yearDiscontinued: null,
      hullMaterial: '',
      hullType: '',
      rigType: '',
      keelType: '',
      berths: null,
      cabins: null,
      heads: null
    });
  }

  function handleImagesChange(newImages: typeof images) {
    submissionStore.listingImages = newImages;
  }

  async function handleSubmit() {
    if (!validateCurrentStep()) return;

    try {
      const result = await submissionStore.submitListing();
      if (result.success) {
        // Show success modal instead of immediately redirecting
        successResult = result;
        showSuccessModal = true;
      }
    } catch {
      // Error is already stored in submissionStore
    }
  }

  function handleSuccessClose() {
    showSuccessModal = false;
    successResult = null;
    submissionStore.clearEditMode();
    submissionStore.clearListingDraft();
    goto('/app/my-submissions?success=listing');
  }

  // Input class
  const inputClass = cn(
    "w-full px-3 py-2.5 rounded-lg border bg-background text-sm",
    "focus:outline-none focus:ring-2 focus:ring-primary focus:border-transparent",
    "disabled:opacity-50 disabled:cursor-not-allowed border-input"
  );

  const textareaClass = cn(inputClass, "resize-none min-h-[120px]");
</script>

<svelte:head>
  <title>{isEditMode ? 'Edit Boat Listing' : 'Submit a Boat Listing'} — SailNexus</title>
</svelte:head>

<div data-testid="submit-listing-page" class="min-h-screen bg-gradient-to-b from-background to-muted/20">
  <div class="container-content py-8">
    {#if isLoadingEdit}
      <div class="flex flex-col items-center justify-center py-24">
        <Loader2 class="w-8 h-8 text-primary animate-spin mb-4" />
        <p class="text-muted-foreground">Loading listing for editing...</p>
      </div>
    {:else}
    <!-- Header -->
    <div class="mb-8">
      <div class="flex items-center gap-3 mb-2">
        <div class="p-3 bg-primary/10 rounded-xl">
          <Ship class="w-6 h-6 text-primary" />
        </div>
        <div>
          <h1 class="text-2xl font-bold">{isEditMode ? 'Edit Boat Listing' : 'Submit Your Boat Listing'}</h1>
          <p class="text-muted-foreground">
            {isEditMode ? 'Update your listing details and resubmit for review' : 'List your sailboat for sale and reach thousands of potential buyers'}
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
                You have a saved draft{draftInfo ? ` for ${draftInfo}` : ''}.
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

    <!-- Progress Steps -->
    <div data-testid="submit-listing-steps" class="mb-8">
      <div class="flex items-center justify-between relative">
        <!-- Progress Line -->
        <div class="absolute top-5 left-0 right-0 h-0.5 bg-border">
          <div
            class="h-full bg-primary transition-all duration-500"
            style="width: {((currentStep - 1) / (steps.length - 1)) * 100}%"
          ></div>
        </div>

        {#each steps as step}
          {@const Icon = stepIcons[step.step] || FileText}
          {@const isComplete = step.step < currentStep}
          {@const isCurrent = step.step === currentStep}
          <button type="button"
            onclick={() => goToStep(step.step)}
            class="relative z-10 flex flex-col items-center gap-2 group hover:scale-[1.02] active:scale-[0.98] transition-all duration-200"
          >
            <div class={cn(
              "w-10 h-10 rounded-full flex items-center justify-center transition-all",
              "border-2",
              isComplete && "bg-primary border-primary text-primary-foreground",
              isCurrent && "bg-background border-primary text-primary ring-4 ring-primary/20",
              !isComplete && !isCurrent && "bg-muted border-muted-foreground/30 text-muted-foreground"
            )}>
              {#if isComplete}
                <Check class="w-5 h-5" />
              {:else}
                <Icon class="w-5 h-5" />
              {/if}
            </div>
            <div class={cn(
              "text-xs font-medium text-center hidden sm:block",
              isCurrent && "text-primary",
              !isCurrent && "text-muted-foreground"
            )}>
              {step.title}
            </div>
          </button>
        {/each}
      </div>
    </div>

    <!-- Current Step Title (Mobile) -->
    <div class="sm:hidden mb-4 text-center">
      <span class="text-sm text-muted-foreground">Step {currentStep} of {steps.length}</span>
      <h2 class="text-lg font-semibold">{currentStepInfo?.title}</h2>
      <p class="text-sm text-muted-foreground">{currentStepInfo?.description}</p>
    </div>

    <!-- Main Form Card -->
    <Card.Root class="mb-6 hover:shadow-md transition-shadow duration-300">
      <Card.Header class="hidden sm:block">
        <div class="flex items-center justify-between">
          <div>
            <Card.Title data-testid="submit-listing-step-title">{currentStepInfo?.title}</Card.Title>
            <Card.Description>{currentStepInfo?.description}</Card.Description>
          </div>
          <Badge data-testid="submit-listing-step-number" variant="secondary">Step {currentStep} of {steps.length}</Badge>
        </div>
      </Card.Header>
      <Card.Content class="p-6">
        <!-- Validation Errors -->
        {#if !stepValidation.valid && stepValidation.errors.length > 0}
          <!--
            T-0442: role="alert" + aria-live="assertive" so screen readers
            announce the validation failure when the user clicks Next on
            an invalid step. The block was previously a silent <div>.
          -->
          <div
            data-testid="submit-listing-validation-errors"
            role="alert"
            aria-live="assertive"
            aria-atomic="true"
            class="mb-6 p-4 bg-destructive/10 border border-destructive/20 rounded-lg"
          >
            <div class="flex items-start gap-2">
              <AlertCircle class="w-5 h-5 text-destructive flex-shrink-0 mt-0.5" />
              <div>
                <p class="font-medium text-destructive">Please fix the following errors:</p>
                <ul class="mt-1 text-sm text-destructive/80 list-disc list-inside">
                  {#each stepValidation.errors as error}
                    <li>{error}</li>
                  {/each}
                </ul>
              </div>
            </div>
          </div>
        {/if}

        {#if currentStep === 1}
          <Step1BasicInfo
            fieldErrors={stepValidation.fieldErrors}
            {inputClass}
            {textareaClass}
          />
        {/if}

        {#if currentStep === 2}
          <Step2BoatModel
            {showCreateModelForm}
            {inputClass}
            onMatch={handleBoatMatch}
            onCreateNew={handleCreateNewModel}
          />
        {/if}

        <!-- Step 3: Specifications -->
        {#if currentStep === 3}
          <SpecificationsPanel
            specifications={{
              lengthOverall: draft.lengthOverall || 0,
              beam: draft.beam || undefined,
              draft: draft.draft || undefined,
              displacement: draft.displacement || undefined,
              engineType: draft.engineType || undefined,
              engineMake: draft.engineMake || undefined,
              engineHorsepower: draft.engineHorsepower || undefined,
              engineHours: draft.engineHours || undefined,
              engineYear: draft.engineYear || undefined,
              hullMaterial: draft.hullMaterial || undefined,
              hullConfiguration: draft.hullConfiguration || undefined,
              rigType: draft.rigType || undefined,
              keelType: draft.keelType || undefined,
              berths: draft.berths || undefined,
              heads: draft.heads || undefined,
              cabins: draft.cabins || undefined,
              fuelCapacity: draft.fuelCapacity || undefined,
              waterCapacity: draft.waterCapacity || undefined,
              holdingTankCapacity: draft.holdingTankCapacity || undefined
            }}
            onchange={(specs) => {
              submissionStore.updateListingDraft('lengthOverall', specs.lengthOverall || null);
              submissionStore.updateListingDraft('beam', specs.beam || null);
              submissionStore.updateListingDraft('draft', specs.draft || null);
              submissionStore.updateListingDraft('displacement', specs.displacement || null);
              submissionStore.updateListingDraft('engineType', specs.engineType || '');
              submissionStore.updateListingDraft('engineMake', specs.engineMake || '');
              submissionStore.updateListingDraft('engineHorsepower', specs.engineHorsepower || null);
              submissionStore.updateListingDraft('engineHours', specs.engineHours || null);
              submissionStore.updateListingDraft('engineYear', specs.engineYear || null);
              submissionStore.updateListingDraft('hullMaterial', specs.hullMaterial || '');
              submissionStore.updateListingDraft('hullConfiguration', specs.hullConfiguration || '');
              submissionStore.updateListingDraft('rigType', specs.rigType || '');
              submissionStore.updateListingDraft('keelType', specs.keelType || '');
              submissionStore.updateListingDraft('berths', specs.berths || null);
              submissionStore.updateListingDraft('heads', specs.heads || null);
              submissionStore.updateListingDraft('cabins', specs.cabins || null);
              submissionStore.updateListingDraft('fuelCapacity', specs.fuelCapacity || null);
              submissionStore.updateListingDraft('waterCapacity', specs.waterCapacity || null);
              submissionStore.updateListingDraft('holdingTankCapacity', specs.holdingTankCapacity || null);
            }}
            matchedBoat={submissionStore.listingMatchedBoat}
          />
        {/if}

        <!-- Step 4: Location -->
        {#if currentStep === 4}
          <LocationSelector
            location={{
              city: draft.city,
              state: draft.state,
              country: draft.country,
              marinaId: draft.marinaId || undefined,
              marinaName: draft.marinaName || undefined
            }}
            onchange={(loc) => {
              submissionStore.updateListingDraft('city', loc.city);
              submissionStore.updateListingDraft('state', loc.state);
              submissionStore.updateListingDraft('country', loc.country);
              submissionStore.updateListingDraft('marinaId', loc.marinaId || null);
              submissionStore.updateListingDraft('marinaName', loc.marinaName || '');
            }}
          />
        {/if}

        <!-- Step 5: Photos -->
        {#if currentStep === 5}
          <div class="space-y-4">
            <p class="text-sm text-muted-foreground">
              Add photos of your boat. High-quality photos help your listing stand out and attract more buyers.
            </p>
            <ImageUploader
              {images}
              onimageschange={handleImagesChange}
            />
          </div>
        {/if}

        <!-- Step 6: Contact Info -->
        {#if currentStep === 6}
          <SellerInfoPanel
            seller={{
              sellerType: draft.sellerType,
              contactName: draft.contactName,
              contactEmail: draft.contactEmail,
              contactPhone: draft.contactPhone || undefined,
              showContactPublicly: draft.showContactPublicly
            }}
            onchange={(seller) => {
              submissionStore.updateListingDraft('sellerType', seller.sellerType);
              submissionStore.updateListingDraft('contactName', seller.contactName);
              submissionStore.updateListingDraft('contactEmail', seller.contactEmail);
              submissionStore.updateListingDraft('contactPhone', seller.contactPhone || '');
              submissionStore.updateListingDraft('showContactPublicly', seller.showContactPublicly);
            }}
          />
        {/if}

        {#if currentStep === 7}
          <Step7Review
            {submitError}
            {apiValidationErrors}
            {hasApiErrors}
          />
        {/if}
      </Card.Content>
    </Card.Root>

    <!-- Navigation Buttons -->
    <div class="flex items-center justify-between">
      <Button.Root
        data-testid="submit-listing-prev"
        variant="outline"
        onclick={goPrev}
        disabled={isFirstStep || isSubmitting}
        class="gap-2 active:scale-[0.97] transition-transform duration-150"
      >
        <ChevronLeft class="w-4 h-4" />
        Previous
      </Button.Root>

      <div class="flex gap-3">
        {#if !isLastStep}
          <Button.Root data-testid="submit-listing-next" onclick={goNext} class="gap-2 active:scale-[0.97] transition-transform duration-150">
            Next
            <ChevronRight class="w-4 h-4" />
          </Button.Root>
        {:else}
          <Button.Root
            data-testid="submit-listing-submit"
            onclick={handleSubmit}
            disabled={isSubmitting}
            class="gap-2 min-w-[140px] active:scale-[0.97] transition-transform duration-150"
          >
            {#if isSubmitting}
              <Loader2 class="w-4 h-4 animate-spin" />
              {isEditMode ? 'Updating...' : 'Submitting...'}
            {:else}
              <Check class="w-4 h-4" />
              {isEditMode ? 'Update Listing' : 'Submit Listing'}
            {/if}
          </Button.Root>
        {/if}
      </div>
    </div>

    <!-- Draft Auto-save Notice -->
    <p class="text-center text-xs text-muted-foreground mt-4">
      Your progress is automatically saved. You can leave and come back anytime.
    </p>
    {/if}
  </div>
</div>

<!-- Success Modal -->
{#if showSuccessModal && successResult}
  <SubmissionSuccess
    entityType="listing"
    entityId={successResult.entityId || 0}
    status={successResult.status?.status === 'Approved' ? 'Approved' : 'Pending'}
    title={draft.title}
    onClose={handleSuccessClose}
  />
{/if}
