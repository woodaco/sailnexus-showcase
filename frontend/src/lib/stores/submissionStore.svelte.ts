import type {
  BoatModelSuggestionDto,
  UserSubmittedListingRequest,
  SubmissionResultDto
} from '$lib/services/apiService';
import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import { LocalStorageKeys } from '$lib/constants/localStorage';
import {
  boatModelDraftStore,
  type UploadedImage,
  type BoatModelDraft
} from './boatModelDraftStore.svelte';

const log = logger.scoped('SubmissionStore');

export type { UploadedImage, BoatModelDraft };

type LooseSubmissionResult = Record<string, unknown> & {
  success?: boolean;
  message?: string;
  entityId?: number;
  validationErrors?: Record<string, string[]>;
};

/**
 * Split a user-typed text area value into an array of short feature strings.
 * Splits on commas, semicolons, and newlines; trims and drops empties.
 */
function splitFeatureInput(value: string): string[] | undefined {
  if (!value || !value.trim()) return undefined;
  const items = value
    .split(/[,;\n]/)
    .map(item => item.trim())
    .filter(Boolean);
  return items.length > 0 ? items : undefined;
}

/**
 * Join an API-returned string[] (or legacy string) back into a comma-separated
 * text area value for editing in the submission form.
 */
function joinFeatureList(value: unknown): string {
  if (!value) return '';
  if (Array.isArray(value)) return value.join(', ');
  if (typeof value === 'string') return value;
  return '';
}

interface ListingDraft {
  // Step 1: Basic Info
  title: string;
  description: string;
  price: number | null;
  condition: string;

  // Step 2: Boat Identification
  make: string;
  model: string;
  year: number | null;
  matchedBoatId: number | null;
  createNewModel: boolean;
  newBoatModel: {
    make: string;
    model: string;
    lengthOverall: number | null;
    beam: number | null;
    draft: number | null;
    displacement: number | null;
    designer: string;
    yearIntroduced: number | null;
    yearDiscontinued: number | null;
    hullMaterial: string;
    hullType: string;
    rigType: string;
    keelType: string;
    berths: number | null;
    cabins: number | null;
    heads: number | null;
  } | null;

  // Step 3: Specifications
  lengthOverall: number | null;
  beam: number | null;
  draft: number | null;
  displacement: number | null;
  engineType: string;
  engineMake: string;
  engineHorsepower: number | null;
  engineHours: number | null;
  engineYear: number | null;
  hullMaterial: string;
  hullConfiguration: string;
  rigType: string;
  keelType: string;
  berths: number | null;
  heads: number | null;
  cabins: number | null;
  fuelCapacity: number | null;
  waterCapacity: number | null;
  holdingTankCapacity: number | null;

  // Step 4: Location
  city: string;
  state: string;
  country: string;
  marinaId: number | null;
  marinaName: string;

  // Step 5: Contact Info
  sellerType: string;
  contactName: string;
  contactEmail: string;
  contactPhone: string;
  showContactPublicly: boolean;

  // Additional
  equipment: string;
  electronics: string;
  safety: string;
}

function getDefaultListingDraft(): ListingDraft {
  return {
    title: '',
    description: '',
    price: null,
    condition: 'Good',
    make: '',
    model: '',
    year: null,
    matchedBoatId: null,
    createNewModel: false,
    newBoatModel: null,
    lengthOverall: null,
    beam: null,
    draft: null,
    displacement: null,
    engineType: '',
    engineMake: '',
    engineHorsepower: null,
    engineHours: null,
    engineYear: null,
    hullMaterial: '',
    hullConfiguration: 'Monohull',
    rigType: '',
    keelType: '',
    berths: null,
    heads: null,
    cabins: null,
    fuelCapacity: null,
    waterCapacity: null,
    holdingTankCapacity: null,
    city: '',
    state: '',
    country: 'United States',
    marinaId: null,
    marinaName: '',
    sellerType: 'Owner',
    contactName: '',
    contactEmail: '',
    contactPhone: '',
    showContactPublicly: true,
    equipment: '',
    electronics: '',
    safety: ''
  };
}

const LISTING_DRAFT_KEY = LocalStorageKeys.ListingDraft;

function createSubmissionStore() {
  // Listing submission state
  let listingDraft = $state<ListingDraft>(getDefaultListingDraft());
  let listingCurrentStep = $state(1);
  let listingMatchedBoat = $state<BoatModelSuggestionDto | null>(null);
  let listingImages = $state<UploadedImage[]>([]);
  let listingIsSubmitting = $state(false);
  let listingError = $state<string | null>(null);
  let listingResult = $state<SubmissionResultDto | null>(null);
  let listingValidationErrors = $state<Record<string, string[]>>({});

  // Edit mode state (listing only — model edit lives in boatModelDraftStore)
  let editingListingId = $state<number | null>(null);

  const listingSteps = [
    { step: 1, title: 'Basic Info', description: 'Title, price, and description' },
    { step: 2, title: 'Boat Model', description: 'Identify your boat' },
    { step: 3, title: 'Specifications', description: 'Dimensions and details' },
    { step: 4, title: 'Location', description: 'Where is the boat?' },
    { step: 5, title: 'Photos', description: 'Add images' },
    { step: 6, title: 'Contact', description: 'Seller information' },
    { step: 7, title: 'Review', description: 'Confirm and submit' }
  ];

  function loadListingDraft(): void {
    if (typeof window !== 'undefined') {
      try {
        const saved = localStorage.getItem(LISTING_DRAFT_KEY);
        if (saved) {
          const parsed = JSON.parse(saved);
          listingDraft = { ...getDefaultListingDraft(), ...parsed.draft };
          listingCurrentStep = parsed.step || 1;
        }
      } catch (e) {
        log.error('Failed to load listing draft from localStorage', e);
      }
    }
  }

  function saveListingDraft(): void {
    if (editingListingId) return;
    if (typeof window !== 'undefined') {
      try {
        localStorage.setItem(LISTING_DRAFT_KEY, JSON.stringify({
          draft: listingDraft,
          step: listingCurrentStep,
          savedAt: new Date().toISOString()
        }));
      } catch (e) {
        log.error('Failed to save listing draft to localStorage', e);
      }
    }
  }

  function clearListingDraft(): void {
    listingDraft = getDefaultListingDraft();
    listingCurrentStep = 1;
    listingMatchedBoat = null;
    listingImages = [];
    listingError = null;
    listingResult = null;
    if (typeof window !== 'undefined') {
      localStorage.removeItem(LISTING_DRAFT_KEY);
    }
  }

  async function loadListingForEdit(id: number): Promise<boolean> {
    editingListingId = id;
    listingError = null;
    listingValidationErrors = {};

    try {
      const response = await apiService.getMyListingById(id);
      if (response.success && response.data) {
        const data = response.data as unknown as Record<string, unknown>;
        if (typeof window !== 'undefined') {
          localStorage.removeItem(LISTING_DRAFT_KEY);
        }

        listingDraft = {
          title: (data.title as string) || '',
          description: (data.description as string) || '',
          price: (data.price as number | null) ?? null,
          condition: (data.condition as string) || 'Good',
          make: (data.make as string) || '',
          model: (data.model as string) || '',
          year: (data.year as number | null) ?? null,
          matchedBoatId: (data.boatId as number | null) ?? null,
          createNewModel: false,
          newBoatModel: null,
          lengthOverall: (data.lengthOverall as number | null) ?? null,
          beam: (data.beam as number | null) ?? null,
          draft: (data.draft as number | null) ?? null,
          displacement: (data.displacement as number | null) ?? null,
          engineType: (data.engineType as string) || '',
          engineMake: (data.engineMake as string) || '',
          engineHorsepower: (data.engineHorsepower as number | null) ?? null,
          engineHours: (data.engineHours as number | null) ?? null,
          engineYear: (data.engineYear as number | null) ?? null,
          hullMaterial: (data.hullMaterial as string) || '',
          hullConfiguration: (data.hullConfiguration as string) || 'Monohull',
          rigType: (data.rigType as string) || '',
          keelType: (data.keelType as string) || '',
          berths: (data.berths as number | null) ?? null,
          heads: (data.heads as number | null) ?? null,
          cabins: (data.cabins as number | null) ?? null,
          fuelCapacity: (data.fuelCapacity as number | null) ?? null,
          waterCapacity: (data.waterCapacity as number | null) ?? null,
          holdingTankCapacity: (data.holdingTankCapacity as number | null) ?? null,
          city: (data.city as string) || '',
          state: (data.state as string) || '',
          country: (data.country as string) || 'United States',
          marinaId: (data.marinaId as number | null) ?? null,
          marinaName: '',
          sellerType: (data.sellerType as string) || 'Owner',
          contactName: (data.contactName as string) || '',
          contactEmail: (data.contactEmail as string) || '',
          contactPhone: (data.contactPhone as string) || '',
          showContactPublicly: (data.showContactPublicly as boolean | undefined) ?? true,
          equipment: joinFeatureList(data.equipment),
          electronics: joinFeatureList(data.electronics),
          safety: joinFeatureList(data.safety)
        };

        const images = ((data.images || []) as Record<string, unknown>[]);
        listingImages = images.map((img) => ({
          id: `existing-${img.id}`,
          url: ((img.contentUrl || img.url || '') as string),
          isPrimary: ((img.isPrimary ?? false) as boolean),
          isUploading: false,
          isExisting: true
        }));

        const boatId = (data.boatId as number | null) ?? null;
        if (boatId) {
          listingMatchedBoat = {
            boatId,
            make: (data.make as string) || '',
            model: (data.model as string) || '',
            fullName: `${(data.make as string) || ''} ${(data.model as string) || ''}`.trim(),
            confidenceScore: 1.0,
            matchMethod: 'edit',
            lengthOverall: (data.lengthOverall as number | undefined) ?? undefined,
            yearIntroduced: (data.yearIntroduced as number | undefined) ?? undefined
          };
        } else {
          listingMatchedBoat = null;
        }

        listingCurrentStep = 1;
        return true;
      }
      listingError = response.error || 'Failed to load listing';
      return false;
    } catch (err) {
      listingError = err instanceof Error ? err.message : 'Failed to load listing';
      return false;
    }
  }

  function clearEditMode(): void {
    editingListingId = null;
    boatModelDraftStore.clearEditMode();
  }

  function setListingStep(step: number): void {
    if (step >= 1 && step <= listingSteps.length) {
      listingCurrentStep = step;
      saveListingDraft();
    }
  }

  function nextListingStep(): void {
    if (listingCurrentStep < listingSteps.length) {
      listingCurrentStep++;
      saveListingDraft();
    }
  }

  function prevListingStep(): void {
    if (listingCurrentStep > 1) {
      listingCurrentStep--;
      saveListingDraft();
    }
  }

  function setMatchedBoat(boat: BoatModelSuggestionDto | null): void {
    listingMatchedBoat = boat;
    if (boat) {
      listingDraft.matchedBoatId = boat.boatId;
      listingDraft.make = boat.make;
      listingDraft.model = boat.model;
      listingDraft.createNewModel = false;
      listingDraft.newBoatModel = null;

      if (boat.lengthOverall && !listingDraft.lengthOverall) {
        listingDraft.lengthOverall = boat.lengthOverall;
      }
      if (boat.rigType && !listingDraft.rigType) {
        listingDraft.rigType = boat.rigType;
      }
    } else {
      listingDraft.matchedBoatId = null;
    }
    saveListingDraft();
  }

  function clearMatchedBoat(): void {
    listingMatchedBoat = null;
    listingDraft.matchedBoatId = null;
    saveListingDraft();
  }

  function addListingImages(newImages: UploadedImage[]): void {
    listingImages = [...listingImages, ...newImages];
  }

  function removeListingImage(id: string): void {
    const image = listingImages.find(img => img.id === id);
    if (image?.url && image.file) {
      URL.revokeObjectURL(image.url);
    }
    listingImages = listingImages.filter(img => img.id !== id);

    if (image?.isPrimary && listingImages.length > 0) {
      listingImages[0].isPrimary = true;
    }
  }

  function setListingPrimaryImage(id: string): void {
    listingImages = listingImages.map(img => ({
      ...img,
      isPrimary: img.id === id
    }));
  }

  function reorderListingImages(from: number, to: number): void {
    const newImages = [...listingImages];
    const [moved] = newImages.splice(from, 1);
    newImages.splice(to, 0, moved);
    listingImages = newImages;
  }

  function updateListingDraft<K extends keyof ListingDraft>(field: K, value: ListingDraft[K]): void {
    listingDraft[field] = value;
    saveListingDraft();
  }

  function validateListingStep(step: number): { valid: boolean; errors: string[]; fieldErrors: Record<string, string> } {
    const errors: string[] = [];
    const fieldErrors: Record<string, string> = {};
    const addFieldError = (field: string, message: string) => {
      errors.push(message);
      if (!fieldErrors[field]) fieldErrors[field] = message;
    };

    switch (step) {
      case 1:
        if (!listingDraft.title || listingDraft.title.length < 5) {
          addFieldError('title', 'Title must be at least 5 characters');
        }
        if (!listingDraft.description || listingDraft.description.length < 20) {
          addFieldError('description', 'Description must be at least 20 characters');
        }
        if (!listingDraft.price || listingDraft.price <= 0) {
          addFieldError('price', 'Price is required and must be greater than 0');
        }
        break;

      case 2:
        {
          const make = listingDraft.make || listingDraft.newBoatModel?.make || '';
          const model = listingDraft.model || listingDraft.newBoatModel?.model || '';
          if (!make || make.length < 2) {
            addFieldError('make', 'Make is required');
          }
          if (!model) {
            addFieldError('model', 'Model is required');
          }
          if (!listingDraft.year || listingDraft.year < 1900 || listingDraft.year > new Date().getFullYear() + 1) {
            addFieldError('year', 'Valid year is required');
          }
          const hasMatchedBoat = listingDraft.matchedBoatId != null;
          const hasInlineModel = listingDraft.createNewModel &&
            listingDraft.newBoatModel != null &&
            listingDraft.newBoatModel.lengthOverall != null &&
            listingDraft.newBoatModel.lengthOverall >= 10;
          if (!hasMatchedBoat && !hasInlineModel) {
            addFieldError('boatModel', 'Please select an existing boat model from suggestions OR create a new boat model with at least the length specified');
          }
        }
        break;

      case 3:
        if (!listingDraft.lengthOverall || listingDraft.lengthOverall < 10 || listingDraft.lengthOverall > 300) {
          addFieldError('lengthOverall', 'Length Overall is required (10-300 feet)');
        }
        break;

      case 4:
        if (!listingDraft.city) {
          addFieldError('city', 'City is required');
        }
        if (!listingDraft.state) {
          addFieldError('state', 'State is required');
        }
        if (!listingDraft.country) {
          addFieldError('country', 'Country is required');
        }
        break;

      case 5:
        break;

      case 6:
        if (!listingDraft.contactName) {
          addFieldError('contactName', 'Contact name is required');
        }
        if (!listingDraft.contactEmail || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(listingDraft.contactEmail)) {
          addFieldError('contactEmail', 'Valid email is required');
        }
        break;
    }

    return { valid: errors.length === 0, errors, fieldErrors };
  }

  async function submitListing(): Promise<SubmissionResultDto> {
    listingIsSubmitting = true;
    listingError = null;
    listingValidationErrors = {};

    try {
      const request: UserSubmittedListingRequest = {
        title: listingDraft.title,
        description: listingDraft.description,
        price: listingDraft.price || 0,
        condition: listingDraft.condition || undefined,
        make: listingDraft.make,
        model: listingDraft.model,
        year: listingDraft.year || new Date().getFullYear(),
        matchedBoatId: listingDraft.matchedBoatId || undefined,
        createNewModel: listingDraft.createNewModel,
        newBoatModel: listingDraft.createNewModel && listingDraft.newBoatModel ? {
          make: listingDraft.newBoatModel.make,
          model: listingDraft.newBoatModel.model,
          lengthOverall: listingDraft.newBoatModel.lengthOverall || 0,
          beam: listingDraft.newBoatModel.beam || undefined,
          draft: listingDraft.newBoatModel.draft || undefined,
          displacement: listingDraft.newBoatModel.displacement || undefined,
          designer: listingDraft.newBoatModel.designer || undefined,
          yearIntroduced: listingDraft.newBoatModel.yearIntroduced || undefined,
          yearDiscontinued: listingDraft.newBoatModel.yearDiscontinued || undefined,
          hullMaterial: listingDraft.newBoatModel.hullMaterial || undefined,
          hullType: listingDraft.newBoatModel.hullType || undefined,
          rigType: listingDraft.newBoatModel.rigType || undefined,
          keelType: listingDraft.newBoatModel.keelType || undefined,
          berths: listingDraft.newBoatModel.berths || undefined,
          cabins: listingDraft.newBoatModel.cabins || undefined,
          heads: listingDraft.newBoatModel.heads || undefined
        } : undefined,
        lengthOverall: listingDraft.lengthOverall || 0,
        beam: listingDraft.beam || undefined,
        draft: listingDraft.draft || undefined,
        displacement: listingDraft.displacement || undefined,
        engineType: listingDraft.engineType || undefined,
        engineMake: listingDraft.engineMake || undefined,
        engineHorsepower: listingDraft.engineHorsepower || undefined,
        engineHours: listingDraft.engineHours || undefined,
        engineYear: listingDraft.engineYear || undefined,
        hullMaterial: listingDraft.hullMaterial || undefined,
        hullConfiguration: listingDraft.hullConfiguration || undefined,
        rigType: listingDraft.rigType || undefined,
        keelType: listingDraft.keelType || undefined,
        berths: listingDraft.berths || undefined,
        heads: listingDraft.heads || undefined,
        cabins: listingDraft.cabins || undefined,
        fuelCapacity: listingDraft.fuelCapacity || undefined,
        waterCapacity: listingDraft.waterCapacity || undefined,
        holdingTankCapacity: listingDraft.holdingTankCapacity || undefined,
        city: listingDraft.city,
        state: listingDraft.state,
        country: listingDraft.country,
        marinaId: listingDraft.marinaId || undefined,
        sellerType: listingDraft.sellerType,
        contactName: listingDraft.contactName,
        contactEmail: listingDraft.contactEmail,
        contactPhone: listingDraft.contactPhone || undefined,
        showContactPublicly: listingDraft.showContactPublicly,
        equipment: splitFeatureInput(listingDraft.equipment),
        electronics: splitFeatureInput(listingDraft.electronics),
        safety: splitFeatureInput(listingDraft.safety)
      };

      const response = editingListingId
        ? await apiService.updateMyListing(editingListingId, request)
        : await apiService.submitListing(request);

      if (response.success && response.data) {
        const data = response.data as unknown as LooseSubmissionResult;
        if (data.success === false) {
          const msg = data.message || 'Submission failed';
          listingError = msg;
          if (data.validationErrors && Object.keys(data.validationErrors).length > 0) {
            listingValidationErrors = data.validationErrors;
          }
          throw new Error(msg);
        }

        listingResult = data as unknown as SubmissionResultDto;

        const entityId = data.entityId || editingListingId;
        if (entityId && listingImages.length > 0) {
          const imagesToUpload = listingImages.filter(img => img.file && !img.error && !img.isExisting);
          if (imagesToUpload.length > 0) {
            const files = imagesToUpload.map(img => img.file!);
            await apiService.uploadListingImages(entityId, files);
          }
        }

        clearListingDraft();

        return data as unknown as SubmissionResultDto;
      } else {
        const responseData = response.data as LooseSubmissionResult | undefined;
        if (responseData?.validationErrors && Object.keys(responseData.validationErrors).length > 0) {
          listingValidationErrors = responseData.validationErrors;
        }
        const error = response.error || 'Failed to submit listing';
        listingError = error;
        throw new Error(error);
      }
    } catch (err) {
      const error = err instanceof Error ? err.message : 'Unknown error occurred';
      listingError = error;
      throw err;
    } finally {
      listingIsSubmitting = false;
    }
  }

  return {
    // Listing state
    get listingDraft() { return listingDraft; },
    get listingCurrentStep() { return listingCurrentStep; },
    get listingMatchedBoat() { return listingMatchedBoat; },
    get listingImages() { return listingImages; },
    set listingImages(images: UploadedImage[]) { listingImages = images; },
    get listingIsSubmitting() { return listingIsSubmitting; },
    get listingError() { return listingError; },
    get listingResult() { return listingResult; },
    get listingSteps() { return listingSteps; },
    get listingValidationErrors() { return listingValidationErrors; },
    get editingListingId() { return editingListingId; },

    // Model state — facade re-exports from boatModelDraftStore
    get modelDraft() { return boatModelDraftStore.modelDraft; },
    get modelImages() { return boatModelDraftStore.modelImages; },
    set modelImages(images: UploadedImage[]) { boatModelDraftStore.modelImages = images; },
    get modelIsSubmitting() { return boatModelDraftStore.modelIsSubmitting; },
    get modelError() { return boatModelDraftStore.modelError; },
    get modelResult() { return boatModelDraftStore.modelResult; },
    get modelValidationErrors() { return boatModelDraftStore.modelValidationErrors; },
    get editingModelId() { return boatModelDraftStore.editingModelId; },

    // Listing methods
    loadListingDraft,
    saveListingDraft,
    clearListingDraft,
    setListingStep,
    nextListingStep,
    prevListingStep,
    setMatchedBoat,
    clearMatchedBoat,
    addListingImages,
    removeListingImage,
    setListingPrimaryImage,
    reorderListingImages,
    updateListingDraft,
    validateListingStep,
    submitListing,
    loadListingForEdit,
    clearEditMode,

    // Model methods — facade
    loadModelDraft: boatModelDraftStore.loadModelDraft,
    saveModelDraft: boatModelDraftStore.saveModelDraft,
    clearModelDraft: boatModelDraftStore.clearModelDraft,
    addModelImages: boatModelDraftStore.addModelImages,
    removeModelImage: boatModelDraftStore.removeModelImage,
    updateModelDraft: boatModelDraftStore.updateModelDraft,
    submitBoatModel: boatModelDraftStore.submitBoatModel,
    loadModelForEdit: boatModelDraftStore.loadModelForEdit,

    /**
     * Reset all submission/draft state. Idempotent — safe to call when
     * state is already empty. Used on logout to prevent the previous
     * user's drafts from leaking into the next session. Also wipes
     * persisted drafts in localStorage.
     */
    reset() {
      listingDraft = getDefaultListingDraft();
      listingCurrentStep = 1;
      listingMatchedBoat = null;
      listingImages = [];
      listingIsSubmitting = false;
      listingError = null;
      listingResult = null;
      listingValidationErrors = {};
      editingListingId = null;
      if (typeof window !== 'undefined') {
        try {
          localStorage.removeItem(LISTING_DRAFT_KEY);
        } catch {
          // ignore
        }
      }
      boatModelDraftStore.reset();
    }
  };
}

export const submissionStore = createSubmissionStore();
