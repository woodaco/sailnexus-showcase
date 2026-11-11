// Tests for extractionReviewStore

import * as reviewStore from '../extractionReviewStore.svelte';

// Mock the review service
vi.mock('$lib/services/extractionReviewService', () => ({
  getPendingReviews: vi.fn(),
  getReviews: vi.fn(),
  getReviewById: vi.fn(),
  getDomReplay: vi.fn(),
  getReviewStats: vi.fn(),
  approveReview: vi.fn(),
  rejectReview: vi.fn(),
  editReviewFields: vi.fn(),
  bulkApprove: vi.fn(),
  bulkReject: vi.fn()
}));

import * as reviewService from '$lib/services/extractionReviewService';

const mockedService = vi.mocked(reviewService);

function resetStoreState() {
  reviewStore.clearError();
  reviewStore.clearSelectedReview();
  reviewStore.clearSelection();
}

describe('extractionReviewStore', () => {
  beforeEach(() => {
    resetStoreState();
  });

  describe('initial state', () => {
    it('has empty reviews array', () => {
      expect(reviewStore.getReviews()).toEqual([]);
    });

    it('has no selected review', () => {
      expect(reviewStore.getSelectedReview()).toBeNull();
    });

    it('has no DOM replay', () => {
      expect(reviewStore.getDomReplay()).toBeNull();
    });

    it('has no stats', () => {
      expect(reviewStore.getStats()).toBeNull();
    });

    it('is not loading', () => {
      expect(reviewStore.isLoading()).toBe(false);
    });

    it('has no error', () => {
      expect(reviewStore.getError()).toBeNull();
    });

    it('has empty selected IDs', () => {
      expect(reviewStore.getSelectedIds().size).toBe(0);
    });
  });

  describe('loadReviews', () => {
    it('loads reviews and updates state', async () => {
      const mockResult = {
        items: [{ id: 1, status: 'Pending' }, { id: 2, status: 'Approved' }],
        totalCount: 2,
        page: 1,
        pageSize: 20
      };
      mockedService.getReviews.mockResolvedValue(mockResult as any);

      await reviewStore.loadReviews();

      expect(reviewStore.getReviews()).toEqual(mockResult.items);
      expect(reviewStore.getTotalCount()).toBe(2);
      expect(reviewStore.isLoading()).toBe(false);
    });

    it('passes filter to service', async () => {
      mockedService.getReviews.mockResolvedValue({
        items: [], totalCount: 0, page: 1, pageSize: 20
      } as any);

      await reviewStore.loadReviews({ status: 'Approved', domain: 'boats.com' });

      expect(mockedService.getReviews).toHaveBeenCalledWith(
        expect.objectContaining({ status: 'Approved', domain: 'boats.com' })
      );
    });

    it('handles errors and clears reviews', async () => {
      mockedService.getReviews.mockRejectedValue(new Error('Server error'));

      await reviewStore.loadReviews();

      expect(reviewStore.getError()).toBe('Server error');
      expect(reviewStore.getReviews()).toEqual([]);
    });

    it('handles non-Error rejection with fallback message', async () => {
      mockedService.getReviews.mockRejectedValue('unexpected');

      await reviewStore.loadReviews();

      expect(reviewStore.getError()).toBe('Failed to load reviews');
    });
  });

  describe('loadPendingReviews', () => {
    it('loads pending reviews with status filter', async () => {
      mockedService.getPendingReviews.mockResolvedValue({
        items: [{ id: 1, status: 'Pending' }],
        totalCount: 1,
        page: 1,
        pageSize: 20
      } as any);

      await reviewStore.loadPendingReviews();

      expect(reviewStore.getReviews()).toHaveLength(1);
      expect(mockedService.getPendingReviews).toHaveBeenCalled();
    });

    it('handles null response gracefully', async () => {
      mockedService.getPendingReviews.mockResolvedValue(null as any);

      await reviewStore.loadPendingReviews();

      expect(reviewStore.getReviews()).toEqual([]);
      expect(reviewStore.getTotalCount()).toBe(0);
    });
  });

  describe('loadReviewById', () => {
    it('loads a review without loading DOM replay', async () => {
      const mockReview = { id: 10, extractionCaptureId: 5, status: 'Pending' };
      mockedService.getReviewById.mockResolvedValue(mockReview as any);

      await reviewStore.loadReviewById(10);

      expect(reviewStore.getSelectedReview()).toEqual(mockReview);
      expect(reviewStore.getDomReplay()).toBeNull();
      expect(mockedService.getDomReplay).not.toHaveBeenCalled();
    });

    it('sets error when review load fails', async () => {
      mockedService.getReviewById.mockRejectedValue(new Error('Not found'));

      await reviewStore.loadReviewById(999);

      expect(reviewStore.getError()).toBe('Not found');
      expect(reviewStore.getSelectedReview()).toBeNull();
    });
  });

  describe('loadStats', () => {
    it('loads review statistics', async () => {
      const mockStats = { pending: 10, approved: 50, rejected: 5 };
      mockedService.getReviewStats.mockResolvedValue(mockStats as any);

      await reviewStore.loadStats();

      expect(reviewStore.getStats()).toEqual(mockStats);
    });

    it('handles errors', async () => {
      mockedService.getReviewStats.mockRejectedValue(new Error('Stats error'));

      await reviewStore.loadStats();

      expect(reviewStore.getError()).toBe('Stats error');
      expect(reviewStore.getStats()).toBeNull();
    });
  });

  describe('approveReview', () => {
    it('approves a review and refreshes the list', async () => {
      const approved = { id: 1, status: 'Approved' };
      mockedService.approveReview.mockResolvedValue(approved as any);
      mockedService.getReviews.mockResolvedValue({
        items: [], totalCount: 0, page: 1, pageSize: 20
      } as any);

      await reviewStore.approveReview(1, { reviewNotes: 'Looks good' });

      expect(mockedService.approveReview).toHaveBeenCalledWith(1, { reviewNotes: 'Looks good' });
      expect(reviewStore.getSelectedReview()).toEqual(approved);
      expect(mockedService.getReviews).toHaveBeenCalled();
    });

    it('re-throws error on failure', async () => {
      mockedService.approveReview.mockRejectedValue(new Error('Approve failed'));

      await expect(reviewStore.approveReview(1)).rejects.toThrow('Approve failed');
      expect(reviewStore.getError()).toBe('Approve failed');
    });
  });

  describe('rejectReview', () => {
    it('rejects a review and refreshes the list', async () => {
      const rejected = { id: 1, status: 'Rejected' };
      mockedService.rejectReview.mockResolvedValue(rejected as any);
      mockedService.getReviews.mockResolvedValue({
        items: [], totalCount: 0, page: 1, pageSize: 20
      } as any);

      await reviewStore.rejectReview(1, { reviewNotes: 'Bad data' });

      expect(mockedService.rejectReview).toHaveBeenCalledWith(1, { reviewNotes: 'Bad data' });
      expect(reviewStore.getSelectedReview()).toEqual(rejected);
    });

    it('re-throws error on failure', async () => {
      mockedService.rejectReview.mockRejectedValue(new Error('Reject failed'));

      await expect(reviewStore.rejectReview(1, { reviewNotes: 'test' })).rejects.toThrow('Reject failed');
      expect(reviewStore.getError()).toBe('Reject failed');
    });
  });

  describe('editFields', () => {
    it('edits review fields and updates selectedReview', async () => {
      const edited = { id: 1, status: 'Pending', editedFields: { price: 50000 } };
      mockedService.editReviewFields.mockResolvedValue(edited as any);

      await reviewStore.editFields(1, { fields: { price: 50000 } } as any);

      expect(reviewStore.getSelectedReview()).toEqual(edited);
    });

    it('re-throws error on failure', async () => {
      mockedService.editReviewFields.mockRejectedValue(new Error('Edit failed'));

      await expect(reviewStore.editFields(1, {} as any)).rejects.toThrow('Edit failed');
      expect(reviewStore.getError()).toBe('Edit failed');
    });
  });

  describe('bulkApprove', () => {
    it('returns 0 when no items selected', async () => {
      const result = await reviewStore.bulkApprove('notes');
      expect(result).toBe(0);
      expect(mockedService.bulkApprove).not.toHaveBeenCalled();
    });

    it('bulk approves selected items and clears selection', async () => {
      // First load reviews to have items to select
      mockedService.getReviews.mockResolvedValue({
        items: [{ id: 1 }, { id: 2 }, { id: 3 }],
        totalCount: 3,
        page: 1,
        pageSize: 20
      } as any);
      await reviewStore.loadReviews();

      reviewStore.toggleSelection(1);
      reviewStore.toggleSelection(2);

      mockedService.bulkApprove.mockResolvedValue({ affectedCount: 2 });
      mockedService.getReviews.mockResolvedValue({
        items: [{ id: 3 }], totalCount: 1, page: 1, pageSize: 20
      } as any);

      const result = await reviewStore.bulkApprove('Approved in bulk');

      expect(result).toBe(2);
      expect(mockedService.bulkApprove).toHaveBeenCalledWith([1, 2], 'Approved in bulk');
      expect(reviewStore.getSelectedIds().size).toBe(0);
    });
  });

  describe('bulkReject', () => {
    it('returns 0 when no items selected', async () => {
      const result = await reviewStore.bulkReject('reason');
      expect(result).toBe(0);
      expect(mockedService.bulkReject).not.toHaveBeenCalled();
    });

    it('bulk rejects selected items', async () => {
      reviewStore.toggleSelection(5);
      mockedService.bulkReject.mockResolvedValue({ affectedCount: 1 });
      mockedService.getReviews.mockResolvedValue({
        items: [], totalCount: 0, page: 1, pageSize: 20
      } as any);

      const result = await reviewStore.bulkReject('Bad data');

      expect(result).toBe(1);
      expect(reviewStore.getSelectedIds().size).toBe(0);
    });
  });

  describe('selection management', () => {
    it('toggleSelection adds and removes IDs', () => {
      reviewStore.toggleSelection(1);
      expect(reviewStore.isSelected(1)).toBe(true);

      reviewStore.toggleSelection(1);
      expect(reviewStore.isSelected(1)).toBe(false);
    });

    it('selectAll selects all loaded reviews', async () => {
      mockedService.getReviews.mockResolvedValue({
        items: [{ id: 1 }, { id: 2 }, { id: 3 }],
        totalCount: 3,
        page: 1,
        pageSize: 20
      } as any);
      await reviewStore.loadReviews();

      reviewStore.selectAll();

      expect(reviewStore.getSelectedIds().size).toBe(3);
      expect(reviewStore.isSelected(1)).toBe(true);
      expect(reviewStore.isSelected(2)).toBe(true);
      expect(reviewStore.isSelected(3)).toBe(true);
    });

    it('clearSelection empties selected IDs', () => {
      reviewStore.toggleSelection(1);
      reviewStore.toggleSelection(2);

      reviewStore.clearSelection();

      expect(reviewStore.getSelectedIds().size).toBe(0);
    });
  });

  describe('clearSelectedReview', () => {
    it('clears both selectedReview and domReplay', async () => {
      mockedService.getReviewById.mockResolvedValue({ id: 1, extractionCaptureId: 5 } as any);
      mockedService.getDomReplay.mockResolvedValue({ captureId: 5 } as any);
      await reviewStore.loadReviewById(1);

      reviewStore.clearSelectedReview();

      expect(reviewStore.getSelectedReview()).toBeNull();
      expect(reviewStore.getDomReplay()).toBeNull();
    });
  });

  describe('getTotalPages', () => {
    it('returns correct page count', async () => {
      mockedService.getReviews.mockResolvedValue({
        items: [],
        totalCount: 55,
        page: 1,
        pageSize: 20
      } as any);

      await reviewStore.loadReviews();

      expect(reviewStore.getTotalPages()).toBe(3);
    });
  });
});
