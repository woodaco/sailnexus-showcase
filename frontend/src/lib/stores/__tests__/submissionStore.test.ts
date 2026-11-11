// Tests for submissionStore

import { submissionStore } from '../submissionStore.svelte';

// Mock apiService
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    submitListing: vi.fn(),
    submitBoatModel: vi.fn(),
    uploadListingImages: vi.fn(),
    uploadBoatModelImages: vi.fn()
  }
}));

import { apiService } from '$lib/services/apiService';

const mockedApi = vi.mocked(apiService);

describe('submissionStore', () => {
  beforeEach(() => {
    submissionStore.clearListingDraft();
    submissionStore.clearModelDraft();
  });

  describe('initial listing state', () => {
    it('has default listing draft', () => {
      expect(submissionStore.listingDraft.title).toBe('');
      expect(submissionStore.listingDraft.condition).toBe('Good');
      expect(submissionStore.listingDraft.country).toBe('United States');
      expect(submissionStore.listingDraft.sellerType).toBe('Owner');
      expect(submissionStore.listingDraft.showContactPublicly).toBe(true);
    });

    it('has step 1 as current', () => {
      expect(submissionStore.listingCurrentStep).toBe(1);
    });

    it('has no matched boat', () => {
      expect(submissionStore.listingMatchedBoat).toBeNull();
    });

    it('has empty images', () => {
      expect(submissionStore.listingImages).toEqual([]);
    });

    it('is not submitting', () => {
      expect(submissionStore.listingIsSubmitting).toBe(false);
    });

    it('has no error', () => {
      expect(submissionStore.listingError).toBeNull();
    });

    it('has no result', () => {
      expect(submissionStore.listingResult).toBeNull();
    });

    it('has 7 listing steps defined', () => {
      expect(submissionStore.listingSteps).toHaveLength(7);
    });
  });

  describe('initial model state', () => {
    it('has default model draft', () => {
      expect(submissionStore.modelDraft.make).toBe('');
      expect(submissionStore.modelDraft.model).toBe('');
      expect(submissionStore.modelDraft.hullType).toBe('Monohull');
    });

    it('is not submitting', () => {
      expect(submissionStore.modelIsSubmitting).toBe(false);
    });

    it('has no error', () => {
      expect(submissionStore.modelError).toBeNull();
    });
  });

  describe('step navigation', () => {
    it('setListingStep changes step within valid range', () => {
      submissionStore.setListingStep(3);
      expect(submissionStore.listingCurrentStep).toBe(3);
    });

    it('setListingStep ignores out-of-range values (too high)', () => {
      submissionStore.setListingStep(3);
      submissionStore.setListingStep(99);
      expect(submissionStore.listingCurrentStep).toBe(3);
    });

    it('setListingStep ignores out-of-range values (zero)', () => {
      submissionStore.setListingStep(3);
      submissionStore.setListingStep(0);
      expect(submissionStore.listingCurrentStep).toBe(3);
    });

    it('nextListingStep increments step', () => {
      expect(submissionStore.listingCurrentStep).toBe(1);
      submissionStore.nextListingStep();
      expect(submissionStore.listingCurrentStep).toBe(2);
    });

    it('nextListingStep does not exceed max step', () => {
      submissionStore.setListingStep(7);
      submissionStore.nextListingStep();
      expect(submissionStore.listingCurrentStep).toBe(7);
    });

    it('prevListingStep decrements step', () => {
      submissionStore.setListingStep(3);
      submissionStore.prevListingStep();
      expect(submissionStore.listingCurrentStep).toBe(2);
    });

    it('prevListingStep does not go below 1', () => {
      submissionStore.prevListingStep();
      expect(submissionStore.listingCurrentStep).toBe(1);
    });
  });

  describe('updateListingDraft', () => {
    it('updates a single field', () => {
      submissionStore.updateListingDraft('title', 'Beautiful Sailboat');
      expect(submissionStore.listingDraft.title).toBe('Beautiful Sailboat');
    });

    it('updates numeric fields', () => {
      submissionStore.updateListingDraft('price', 50000);
      expect(submissionStore.listingDraft.price).toBe(50000);
    });
  });

  describe('updateModelDraft', () => {
    it('updates a model field', () => {
      submissionStore.updateModelDraft('make', 'Beneteau');
      expect(submissionStore.modelDraft.make).toBe('Beneteau');
    });
  });

  describe('setMatchedBoat', () => {
    it('sets matched boat and updates draft fields', () => {
      const boat = {
        boatId: 42,
        make: 'Catalina',
        model: '30',
        fullName: 'Catalina 30',
        confidenceScore: 0.95,
        matchMethod: 'exact',
        lengthOverall: 30,
        rigType: 'Sloop'
      };
      submissionStore.setMatchedBoat(boat as any);

      expect(submissionStore.listingMatchedBoat).toEqual(boat);
      expect(submissionStore.listingDraft.matchedBoatId).toBe(42);
      expect(submissionStore.listingDraft.make).toBe('Catalina');
      expect(submissionStore.listingDraft.model).toBe('30');
      expect(submissionStore.listingDraft.createNewModel).toBe(false);
      expect(submissionStore.listingDraft.lengthOverall).toBe(30);
      expect(submissionStore.listingDraft.rigType).toBe('Sloop');
    });

    it('does not overwrite existing specs from matched boat', () => {
      submissionStore.updateListingDraft('lengthOverall', 32);
      submissionStore.updateListingDraft('rigType', 'Ketch');

      const boat = {
        boatId: 42,
        make: 'Catalina',
        model: '30',
        fullName: 'Catalina 30',
        confidenceScore: 0.95,
        matchMethod: 'exact',
        lengthOverall: 30,
        rigType: 'Sloop'
      };
      submissionStore.setMatchedBoat(boat as any);

      expect(submissionStore.listingDraft.lengthOverall).toBe(32);
      expect(submissionStore.listingDraft.rigType).toBe('Ketch');
    });

    it('clears matched boat when passed null', () => {
      submissionStore.setMatchedBoat({ boatId: 1, make: 'X', model: 'Y' } as any);
      submissionStore.setMatchedBoat(null);

      expect(submissionStore.listingMatchedBoat).toBeNull();
      expect(submissionStore.listingDraft.matchedBoatId).toBeNull();
    });
  });

  describe('clearMatchedBoat', () => {
    it('clears matched boat and matchedBoatId from draft', () => {
      submissionStore.setMatchedBoat({ boatId: 10, make: 'A', model: 'B' } as any);
      submissionStore.clearMatchedBoat();

      expect(submissionStore.listingMatchedBoat).toBeNull();
      expect(submissionStore.listingDraft.matchedBoatId).toBeNull();
    });
  });

  describe('image management - listing', () => {
    it('addListingImages adds images', () => {
      const images = [
        { id: 'img1', url: 'http://img1.jpg', isPrimary: true, isUploading: false },
        { id: 'img2', url: 'http://img2.jpg', isPrimary: false, isUploading: false }
      ];
      submissionStore.addListingImages(images as any);
      expect(submissionStore.listingImages).toHaveLength(2);
    });

    it('removeListingImage removes by id', () => {
      submissionStore.addListingImages([
        { id: 'img1', url: 'http://img1.jpg', isPrimary: true, isUploading: false },
        { id: 'img2', url: 'http://img2.jpg', isPrimary: false, isUploading: false }
      ] as any);

      submissionStore.removeListingImage('img1');

      expect(submissionStore.listingImages).toHaveLength(1);
      expect(submissionStore.listingImages[0].id).toBe('img2');
    });

    it('setListingPrimaryImage changes primary flag', () => {
      submissionStore.addListingImages([
        { id: 'img1', url: 'http://img1.jpg', isPrimary: true, isUploading: false },
        { id: 'img2', url: 'http://img2.jpg', isPrimary: false, isUploading: false }
      ] as any);

      submissionStore.setListingPrimaryImage('img2');

      expect(submissionStore.listingImages.find(i => i.id === 'img1')!.isPrimary).toBe(false);
      expect(submissionStore.listingImages.find(i => i.id === 'img2')!.isPrimary).toBe(true);
    });

    it('reorderListingImages moves images', () => {
      submissionStore.addListingImages([
        { id: 'a', url: 'a', isPrimary: false, isUploading: false },
        { id: 'b', url: 'b', isPrimary: false, isUploading: false },
        { id: 'c', url: 'c', isPrimary: false, isUploading: false }
      ] as any);

      submissionStore.reorderListingImages(2, 0);

      expect(submissionStore.listingImages[0].id).toBe('c');
      expect(submissionStore.listingImages[1].id).toBe('a');
      expect(submissionStore.listingImages[2].id).toBe('b');
    });
  });

  describe('image management - model', () => {
    it('addModelImages adds images', () => {
      submissionStore.addModelImages([
        { id: 'mimg1', url: 'http://mimg1.jpg', isPrimary: false, isUploading: false }
      ] as any);
      expect(submissionStore.modelImages).toHaveLength(1);
    });

    it('removeModelImage removes by id', () => {
      submissionStore.addModelImages([
        { id: 'mimg1', url: 'http://mimg1.jpg', isPrimary: false, isUploading: false },
        { id: 'mimg2', url: 'http://mimg2.jpg', isPrimary: false, isUploading: false }
      ] as any);

      submissionStore.removeModelImage('mimg1');

      expect(submissionStore.modelImages).toHaveLength(1);
      expect(submissionStore.modelImages[0].id).toBe('mimg2');
    });
  });

  describe('validateListingStep', () => {
    it('step 1: fails when title is too short', () => {
      submissionStore.updateListingDraft('title', 'Hi');
      submissionStore.updateListingDraft('description', 'A long enough description here more than twenty chars');
      submissionStore.updateListingDraft('price', 10000);

      const result = submissionStore.validateListingStep(1);
      expect(result.valid).toBe(false);
      expect(result.errors).toContain('Title must be at least 5 characters');
    });

    it('step 1: passes with valid data', () => {
      submissionStore.updateListingDraft('title', 'Beautiful Sailboat For Sale');
      submissionStore.updateListingDraft('description', 'This is a wonderful boat with amazing features and great condition');
      submissionStore.updateListingDraft('price', 50000);

      const result = submissionStore.validateListingStep(1);
      expect(result.valid).toBe(true);
      expect(result.errors).toHaveLength(0);
    });

    it('step 2: fails without make/model/year', () => {
      const result = submissionStore.validateListingStep(2);
      expect(result.valid).toBe(false);
      expect(result.errors.length).toBeGreaterThan(0);
    });

    it('step 3: fails without valid length', () => {
      const result = submissionStore.validateListingStep(3);
      expect(result.valid).toBe(false);
      expect(result.errors).toContain('Length Overall is required (10-300 feet)');
    });

    it('step 4: fails without location', () => {
      const result = submissionStore.validateListingStep(4);
      expect(result.valid).toBe(false);
      expect(result.errors).toContain('City is required');
    });

    it('step 5: always passes (photos optional)', () => {
      const result = submissionStore.validateListingStep(5);
      expect(result.valid).toBe(true);
    });

    it('step 6: fails without contact info', () => {
      const result = submissionStore.validateListingStep(6);
      expect(result.valid).toBe(false);
      expect(result.errors).toContain('Contact name is required');
      expect(result.errors).toContain('Valid email is required');
    });

    it('step 6: fails with invalid email', () => {
      submissionStore.updateListingDraft('contactName', 'John');
      submissionStore.updateListingDraft('contactEmail', 'notanemail');

      const result = submissionStore.validateListingStep(6);
      expect(result.valid).toBe(false);
      expect(result.errors).toContain('Valid email is required');
    });

    it('step 6: passes with valid contact info', () => {
      submissionStore.updateListingDraft('contactName', 'John Doe');
      submissionStore.updateListingDraft('contactEmail', 'john@example.com');

      const result = submissionStore.validateListingStep(6);
      expect(result.valid).toBe(true);
    });
  });

  describe('submitListing', () => {
    it('submits listing and clears draft on success', async () => {
      submissionStore.updateListingDraft('title', 'Test Boat');
      submissionStore.updateListingDraft('make', 'Catalina');
      submissionStore.updateListingDraft('model', '30');

      mockedApi.submitListing.mockResolvedValue({
        success: true,
        data: { success: true, entityId: 100, message: 'Created' }
      } as any);

      const result = await submissionStore.submitListing();

      expect(result.success).toBe(true);
      expect(result.entityId).toBe(100);
      expect(submissionStore.listingDraft.title).toBe('');
    });

    it('sets submitting state correctly', async () => {
      mockedApi.submitListing.mockResolvedValue({
        success: true,
        data: { success: true, message: 'OK' }
      } as any);

      const promise = submissionStore.submitListing();
      expect(submissionStore.listingIsSubmitting).toBe(true);
      await promise;
      expect(submissionStore.listingIsSubmitting).toBe(false);
    });

    it('throws and sets error on API failure response', async () => {
      mockedApi.submitListing.mockResolvedValue({
        success: false,
        error: 'Validation failed'
      } as any);

      await expect(submissionStore.submitListing()).rejects.toThrow('Validation failed');
      expect(submissionStore.listingError).toBe('Validation failed');
    });

    it('throws and sets error on API exception', async () => {
      mockedApi.submitListing.mockRejectedValue(new Error('Network error'));

      await expect(submissionStore.submitListing()).rejects.toThrow('Network error');
      expect(submissionStore.listingError).toBe('Network error');
    });
  });

  describe('submitBoatModel', () => {
    it('submits boat model and clears draft on success', async () => {
      submissionStore.updateModelDraft('make', 'Hallberg-Rassy');
      submissionStore.updateModelDraft('model', '40');

      mockedApi.submitBoatModel.mockResolvedValue({
        success: true,
        data: { success: true, entityId: 200, message: 'Created' }
      } as any);

      const result = await submissionStore.submitBoatModel();

      expect(result.success).toBe(true);
      expect(result.entityId).toBe(200);
      expect(submissionStore.modelDraft.make).toBe('');
    });

    it('throws and sets error on failure', async () => {
      mockedApi.submitBoatModel.mockResolvedValue({
        success: false,
        error: 'Duplicate model'
      } as any);

      await expect(submissionStore.submitBoatModel()).rejects.toThrow('Duplicate model');
      expect(submissionStore.modelError).toBe('Duplicate model');
    });
  });

  describe('clearListingDraft', () => {
    it('resets all listing state', () => {
      submissionStore.updateListingDraft('title', 'Test');
      submissionStore.setListingStep(5);
      submissionStore.addListingImages([{ id: 'x', url: 'x', isPrimary: false, isUploading: false }] as any);

      submissionStore.clearListingDraft();

      expect(submissionStore.listingDraft.title).toBe('');
      expect(submissionStore.listingCurrentStep).toBe(1);
      expect(submissionStore.listingImages).toEqual([]);
      expect(submissionStore.listingMatchedBoat).toBeNull();
    });
  });

  describe('clearModelDraft', () => {
    it('resets all model state', () => {
      submissionStore.updateModelDraft('make', 'Test');
      submissionStore.addModelImages([{ id: 'x', url: 'x', isPrimary: false, isUploading: false }] as any);

      submissionStore.clearModelDraft();

      expect(submissionStore.modelDraft.make).toBe('');
      expect(submissionStore.modelImages).toEqual([]);
    });
  });

  describe('localStorage persistence', () => {
    it('saveListingDraft persists to localStorage', () => {
      submissionStore.updateListingDraft('title', 'Saved Boat');
      submissionStore.saveListingDraft();

      expect(localStorage.setItem).toHaveBeenCalled();
    });

    it('loadListingDraft restores from localStorage', () => {
      const savedData = JSON.stringify({
        draft: { title: 'Restored Boat', description: '', price: 25000, condition: 'Good' },
        step: 3
      });
      vi.mocked(localStorage.getItem).mockReturnValue(savedData);

      submissionStore.loadListingDraft();

      expect(submissionStore.listingDraft.title).toBe('Restored Boat');
      expect(submissionStore.listingCurrentStep).toBe(3);
    });
  });
});
