import type {
  UserSubmittedBoatModelRequest,
  SubmissionResultDto
} from '$lib/services/apiService';
import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import { LocalStorageKeys } from '$lib/constants/localStorage';

const log = logger.scoped('BoatModelDraftStore');

type LooseBoatModelDto = Record<string, unknown> & {
  success?: boolean;
  message?: string;
  entityId?: number;
  validationErrors?: Record<string, string[]>;
};

interface LooseModelImage {
  id?: string | number;
  contentUrl?: string;
  url?: string;
  isPrimary?: boolean;
}

// Types
export interface UploadedImage {
  id: string;
  file?: File;
  url: string;
  isPrimary: boolean;
  isUploading: boolean;
  error?: string;
  /** True when this image was loaded from the server (existing record being edited) rather than freshly uploaded by the user. */
  isExisting?: boolean;
}

export interface BoatModelDraft {
  make: string;
  model: string;
  yearIntroduced: number | null;
  yearDiscontinued: number | null;
  lengthOverall: number | null;
  lengthWaterline: number | null;
  beam: number | null;
  draft: number | null;
  draftMinimum: number | null;
  draftMaximum: number | null;
  displacement: number | null;
  ballast: number | null;
  ballastType: string;
  hullType: string;
  hullMaterial: string;
  hullConfiguration: string;
  keelType: string;
  keelOptions: string;
  rigType: string;
  riggingTypeDetailed: string;
  sailAreaMain: number | null;
  sailAreaJib: number | null;
  sailAreaTotal: number | null;
  sailAreaSpinnaker: number | null;
  mastHeight: number | null;
  engineStandard: string;
  engineMakeModel: string;
  engineHorsepowerStandard: number | null;
  engineFuelType: string;
  berths: number | null;
  cabins: number | null;
  heads: number | null;
  showers: number | null;
  fuelCapacity: number | null;
  waterCapacity: number | null;
  holdingTankCapacity: number | null;
  maxSpeed: number | null;
  cruisingSpeed: number | null;
  phrfRating: number | null;
  designer: string;
  designerFull: string;
  builder: string;
  buildQuality: string;
  unitsBuilt: number | null;
  category: string;
  boatType: string;
  intendedUse: string;
  ceCategory: string;
  sailboatDataUrl: string;
  wikipediaUrl: string;
  officialWebsite: string;
  historicalNotes: string;
  notes: string;
}

export function getDefaultBoatModelDraft(): BoatModelDraft {
  return {
    make: '',
    model: '',
    yearIntroduced: null,
    yearDiscontinued: null,
    lengthOverall: null,
    lengthWaterline: null,
    beam: null,
    draft: null,
    draftMinimum: null,
    draftMaximum: null,
    displacement: null,
    ballast: null,
    ballastType: '',
    hullType: 'Monohull',
    hullMaterial: '',
    hullConfiguration: '',
    keelType: '',
    keelOptions: '',
    rigType: '',
    riggingTypeDetailed: '',
    sailAreaMain: null,
    sailAreaJib: null,
    sailAreaTotal: null,
    sailAreaSpinnaker: null,
    mastHeight: null,
    engineStandard: '',
    engineMakeModel: '',
    engineHorsepowerStandard: null,
    engineFuelType: '',
    berths: null,
    cabins: null,
    heads: null,
    showers: null,
    fuelCapacity: null,
    waterCapacity: null,
    holdingTankCapacity: null,
    maxSpeed: null,
    cruisingSpeed: null,
    phrfRating: null,
    designer: '',
    designerFull: '',
    builder: '',
    buildQuality: '',
    unitsBuilt: null,
    category: '',
    boatType: '',
    intendedUse: '',
    ceCategory: '',
    sailboatDataUrl: '',
    wikipediaUrl: '',
    officialWebsite: '',
    historicalNotes: '',
    notes: ''
  };
}

const MODEL_DRAFT_KEY = LocalStorageKeys.ModelDraft;

function createBoatModelDraftStore() {
  let modelDraft = $state<BoatModelDraft>(getDefaultBoatModelDraft());
  let modelImages = $state<UploadedImage[]>([]);
  let modelIsSubmitting = $state(false);
  let modelError = $state<string | null>(null);
  let modelResult = $state<SubmissionResultDto | null>(null);
  let modelValidationErrors = $state<Record<string, string[]>>({});
  let editingModelId = $state<number | null>(null);

  function loadModelDraft(): void {
    if (typeof window !== 'undefined') {
      try {
        const saved = localStorage.getItem(MODEL_DRAFT_KEY);
        if (saved) {
          const parsed = JSON.parse(saved);
          modelDraft = { ...getDefaultBoatModelDraft(), ...parsed };
        }
      } catch (e) {
        log.error('Failed to load model draft from localStorage', e);
      }
    }
  }

  function saveModelDraft(): void {
    if (editingModelId) return;
    if (typeof window !== 'undefined') {
      try {
        localStorage.setItem(MODEL_DRAFT_KEY, JSON.stringify(modelDraft));
      } catch (e) {
        log.error('Failed to save model draft to localStorage', e);
      }
    }
  }

  function clearModelDraft(): void {
    modelDraft = getDefaultBoatModelDraft();
    modelImages = [];
    modelError = null;
    modelResult = null;
    modelValidationErrors = {};
    if (typeof window !== 'undefined') {
      localStorage.removeItem(MODEL_DRAFT_KEY);
    }
  }

  async function loadModelForEdit(id: number): Promise<boolean> {
    editingModelId = id;
    modelError = null;
    modelValidationErrors = {};

    try {
      const response = await apiService.getMyBoatModelById(id);
      if (response.success && response.data) {
        const data = response.data;
        if (typeof window !== 'undefined') {
          localStorage.removeItem(MODEL_DRAFT_KEY);
        }

        modelDraft = {
          make: data.make || '',
          model: data.model || '',
          yearIntroduced: data.yearIntroduced ?? null,
          yearDiscontinued: data.yearDiscontinued ?? null,
          lengthOverall: data.lengthOverall ?? null,
          lengthWaterline: data.lengthWaterline ?? null,
          beam: data.beam ?? null,
          draft: data.draft ?? null,
          draftMinimum: data.draftMinimum ?? null,
          draftMaximum: data.draftMaximum ?? null,
          displacement: data.displacement ?? null,
          ballast: data.ballast ?? null,
          ballastType: data.ballastType || '',
          hullType: data.hullType || data.hullTypeDetailed || 'Monohull',
          hullMaterial: data.hullMaterial || '',
          hullConfiguration: data.hullConfiguration || '',
          keelType: data.keelType || '',
          keelOptions: data.keelOptions || '',
          rigType: data.rigType || '',
          riggingTypeDetailed: data.riggingTypeDetailed || '',
          sailAreaMain: data.sailAreaMain ?? null,
          sailAreaJib: data.sailAreaJib ?? null,
          sailAreaTotal: data.sailAreaTotal ?? null,
          sailAreaSpinnaker: data.sailAreaSpinnaker ?? null,
          mastHeight: data.mastHeight ?? null,
          engineStandard: data.engineStandard || '',
          engineMakeModel: data.engineMakeModel || '',
          engineHorsepowerStandard: data.engineHorsepowerStandard ?? null,
          engineFuelType: data.engineFuelType || '',
          berths: data.berths ?? null,
          cabins: data.cabins ?? null,
          heads: data.heads ?? null,
          showers: data.showers ?? null,
          fuelCapacity: data.fuelCapacity ?? null,
          waterCapacity: data.waterCapacity ?? null,
          holdingTankCapacity: data.holdingTankCapacity ?? null,
          maxSpeed: data.maxSpeed ?? null,
          cruisingSpeed: data.cruisingSpeed ?? null,
          phrfRating: data.phrfRating ?? null,
          designer: data.designer || '',
          designerFull: data.designerFull || '',
          builder: data.builder || '',
          buildQuality: data.buildQuality || '',
          unitsBuilt: data.unitsBuilt ?? null,
          category: data.category || '',
          boatType: data.boatType || '',
          intendedUse: data.intendedUse || '',
          ceCategory: data.ceCategory || '',
          sailboatDataUrl: data.sailboatDataUrl || '',
          wikipediaUrl: data.wikipediaUrl || '',
          officialWebsite: data.officialWebsite || '',
          historicalNotes: data.historicalNotes || '',
          notes: data.notes || ''
        };

        const images = data.images || [];
        modelImages = images.map((img) => ({
          id: `existing-${img.id}`,
          url: img.url || '',
          isPrimary: img.isPrimary ?? false,
          isUploading: false,
          isExisting: true
        }));

        return true;
      }
      modelError = response.error || 'Failed to load boat model';
      return false;
    } catch (err) {
      modelError = err instanceof Error ? err.message : 'Failed to load boat model';
      return false;
    }
  }

  function addModelImages(newImages: UploadedImage[]): void {
    modelImages = [...modelImages, ...newImages];
  }

  function removeModelImage(id: string): void {
    const image = modelImages.find(img => img.id === id);
    if (image?.url && image.file) {
      URL.revokeObjectURL(image.url);
    }
    modelImages = modelImages.filter(img => img.id !== id);
  }

  function updateModelDraft<K extends keyof BoatModelDraft>(field: K, value: BoatModelDraft[K]): void {
    modelDraft[field] = value;
    saveModelDraft();
  }

  async function submitBoatModel(): Promise<SubmissionResultDto> {
    modelIsSubmitting = true;
    modelError = null;
    modelValidationErrors = {};

    try {
      const request: UserSubmittedBoatModelRequest = {
        make: modelDraft.make,
        model: modelDraft.model,
        lengthOverall: modelDraft.lengthOverall || 0,
        yearIntroduced: modelDraft.yearIntroduced || undefined,
        yearDiscontinued: modelDraft.yearDiscontinued || undefined,
        lengthWaterline: modelDraft.lengthWaterline || undefined,
        beam: modelDraft.beam || undefined,
        draft: modelDraft.draft || undefined,
        draftMinimum: modelDraft.draftMinimum || undefined,
        draftMaximum: modelDraft.draftMaximum || undefined,
        displacement: modelDraft.displacement || undefined,
        ballast: modelDraft.ballast || undefined,
        ballastType: modelDraft.ballastType || undefined,
        hullType: modelDraft.hullType || undefined,
        hullMaterial: modelDraft.hullMaterial || undefined,
        hullConfiguration: modelDraft.hullConfiguration || undefined,
        keelType: modelDraft.keelType || undefined,
        keelOptions: modelDraft.keelOptions || undefined,
        rigType: modelDraft.rigType || undefined,
        riggingTypeDetailed: modelDraft.riggingTypeDetailed || undefined,
        sailAreaMain: modelDraft.sailAreaMain || undefined,
        sailAreaJib: modelDraft.sailAreaJib || undefined,
        sailAreaTotal: modelDraft.sailAreaTotal || undefined,
        sailAreaSpinnaker: modelDraft.sailAreaSpinnaker || undefined,
        mastHeight: modelDraft.mastHeight || undefined,
        engineStandard: modelDraft.engineStandard || undefined,
        engineMakeModel: modelDraft.engineMakeModel || undefined,
        engineHorsepowerStandard: modelDraft.engineHorsepowerStandard || undefined,
        engineFuelType: modelDraft.engineFuelType || undefined,
        berths: modelDraft.berths || undefined,
        cabins: modelDraft.cabins || undefined,
        heads: modelDraft.heads || undefined,
        showers: modelDraft.showers || undefined,
        fuelCapacity: modelDraft.fuelCapacity || undefined,
        waterCapacity: modelDraft.waterCapacity || undefined,
        holdingTankCapacity: modelDraft.holdingTankCapacity || undefined,
        maxSpeed: modelDraft.maxSpeed || undefined,
        cruisingSpeed: modelDraft.cruisingSpeed || undefined,
        phrfRating: modelDraft.phrfRating || undefined,
        designer: modelDraft.designer || undefined,
        designerFull: modelDraft.designerFull || undefined,
        builder: modelDraft.builder || undefined,
        buildQuality: modelDraft.buildQuality || undefined,
        unitsBuilt: modelDraft.unitsBuilt || undefined,
        category: modelDraft.category || undefined,
        boatType: modelDraft.boatType || undefined,
        intendedUse: modelDraft.intendedUse || undefined,
        ceCategory: modelDraft.ceCategory || undefined,
        sailboatDataUrl: modelDraft.sailboatDataUrl || undefined,
        wikipediaUrl: modelDraft.wikipediaUrl || undefined,
        officialWebsite: modelDraft.officialWebsite || undefined,
        historicalNotes: modelDraft.historicalNotes || undefined,
        notes: modelDraft.notes || undefined
      };

      const response = editingModelId
        ? await apiService.updateMyBoatModel(editingModelId, request)
        : await apiService.submitBoatModel(request);

      if (response.success && response.data) {
        const data = response.data as unknown as LooseBoatModelDto;
        if (data.success === false) {
          const msg = data.message || 'Submission failed';
          modelError = msg;
          if (data.validationErrors && Object.keys(data.validationErrors).length > 0) {
            modelValidationErrors = data.validationErrors;
          }
          throw new Error(msg);
        }

        modelResult = data as unknown as SubmissionResultDto;

        const entityId = data.entityId || editingModelId;
        if (entityId && modelImages.length > 0) {
          const imagesToUpload = modelImages.filter(img => img.file && !img.error && !img.isExisting);
          if (imagesToUpload.length > 0) {
            const files = imagesToUpload.map(img => img.file!);
            await apiService.uploadBoatModelImages(entityId, files);
          }
        }

        clearModelDraft();

        return data as unknown as SubmissionResultDto;
      } else {
        const responseData = response.data as LooseBoatModelDto | undefined;
        if (responseData?.validationErrors && Object.keys(responseData.validationErrors).length > 0) {
          modelValidationErrors = responseData.validationErrors;
        }
        const error = response.error || 'Failed to submit boat model';
        modelError = error;
        throw new Error(error);
      }
    } catch (err) {
      const error = err instanceof Error ? err.message : 'Unknown error occurred';
      modelError = error;
      throw err;
    } finally {
      modelIsSubmitting = false;
    }
  }

  function clearEditMode(): void {
    editingModelId = null;
  }

  function reset(): void {
    modelDraft = getDefaultBoatModelDraft();
    modelImages = [];
    modelIsSubmitting = false;
    modelError = null;
    modelResult = null;
    modelValidationErrors = {};
    editingModelId = null;
    if (typeof window !== 'undefined') {
      try {
        localStorage.removeItem(MODEL_DRAFT_KEY);
      } catch {
        // ignore
      }
    }
  }

  return {
    get modelDraft() { return modelDraft; },
    get modelImages() { return modelImages; },
    set modelImages(images: UploadedImage[]) { modelImages = images; },
    get modelIsSubmitting() { return modelIsSubmitting; },
    get modelError() { return modelError; },
    get modelResult() { return modelResult; },
    get modelValidationErrors() { return modelValidationErrors; },
    get editingModelId() { return editingModelId; },

    loadModelDraft,
    saveModelDraft,
    clearModelDraft,
    loadModelForEdit,
    addModelImages,
    removeModelImage,
    updateModelDraft,
    submitBoatModel,
    clearEditMode,
    reset
  };
}

export const boatModelDraftStore = createBoatModelDraftStore();
