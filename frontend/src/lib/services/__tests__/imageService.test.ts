// Tests for imageService — verifies the three raw fetch() calls migrated to apiService.

import { describe, it, expect, beforeEach, vi, afterEach } from 'vitest';
import { imageService } from '$lib/services/imageService';
import type {
    ListingImagesResponse,
    ImageProcessingStatus
} from '$lib/services/imageService';

vi.mock('$lib/services/apiService', () => ({
    apiService: {
        get: vi.fn(),
        post: vi.fn(),
        getCsrfHeaders: vi.fn()
    }
}));

vi.mock('$lib/utils/logger', () => ({
    logger: {
        info: vi.fn(),
        warn: vi.fn(),
        error: vi.fn(),
        debug: vi.fn(),
        scoped: vi.fn(() => ({
            info: vi.fn(),
            warn: vi.fn(),
            error: vi.fn(),
            debug: vi.fn()
        }))
    }
}));

vi.mock('$lib/config', () => ({
    config: {
        imageServiceUrl: ''
    }
}));

import { apiService } from '$lib/services/apiService';

const mockedApi = vi.mocked(apiService);

function makeListingImagesResponse(overrides: Partial<ListingImagesResponse> = {}): ListingImagesResponse {
    return {
        listingId: 1,
        images: [],
        totalImages: 0,
        ...overrides
    };
}

function makeImageProcessingStatus(overrides: Partial<ImageProcessingStatus> = {}): ImageProcessingStatus {
    return {
        listingId: 1,
        totalImages: 0,
        downloadedImages: 0,
        processedImages: 0,
        isFullyProcessed: false,
        processingProgress: 0,
        ...overrides
    };
}

describe('imageService', () => {
    beforeEach(() => {
        imageService.clearCache();
        vi.clearAllMocks();
    });

    afterEach(() => {
        // Restore original implementation after each test
        vi.restoreAllMocks();
    });

    describe('getListingImages()', () => {
        it('calls apiService.get with the correct endpoint', async () => {
            mockedApi.get.mockResolvedValueOnce({
                success: true,
                data: makeListingImagesResponse({ listingId: 42, totalImages: 5 })
            });

            const result = await imageService.getListingImages(42);

            expect(mockedApi.get).toHaveBeenCalledTimes(1);
            expect(mockedApi.get).toHaveBeenCalledWith(
                '/api/images/listing/42'
            );
            expect(result).toEqual({
                listingId: 42,
                images: [],
                totalImages: 5
            });
        });

        it('returns empty images array when apiService.get resolves success:false', async () => {
            mockedApi.get.mockResolvedValueOnce({
                success: false,
                message: 'not found'
            } as never);

            const result = await imageService.getListingImages(99);

            expect(result.images).toEqual([]);
            expect(result.totalImages).toBe(0);
            expect(result.listingId).toBe(99);
        });

        it('returns empty images array when apiService.get throws', async () => {
            mockedApi.get.mockRejectedValueOnce(new Error('network error'));

            const result = await imageService.getListingImages(1);

            expect(result.images).toEqual([]);
            expect(result.totalImages).toBe(0);
        });
    });

    describe('getImageProcessingStatus()', () => {
        it('calls apiService.get with the correct endpoint', async () => {
            mockedApi.get.mockResolvedValueOnce({
                success: true,
                data: makeImageProcessingStatus({ isFullyProcessed: true, processingProgress: 100 })
            });

            const result = await imageService.getImageProcessingStatus(7);

            expect(mockedApi.get).toHaveBeenCalledTimes(1);
            expect(mockedApi.get).toHaveBeenCalledWith(
                '/api/images/listing/7/status'
            );
            expect(result.isFullyProcessed).toBe(true);
            expect(result.processingProgress).toBe(100);
        });

        it('returns default status when apiService.get resolves success:false', async () => {
            mockedApi.get.mockResolvedValueOnce({
                success: false,
                message: 'no status'
            } as never);

            const result = await imageService.getImageProcessingStatus(3);

            expect(result.isFullyProcessed).toBe(false);
            expect(result.processingProgress).toBe(0);
            expect(result.totalImages).toBe(0);
        });

        it('returns default status when apiService.get throws', async () => {
            mockedApi.get.mockRejectedValueOnce(new Error('timeout'));

            const result = await imageService.getImageProcessingStatus(3);

            expect(result.isFullyProcessed).toBe(false);
            expect(result.processingProgress).toBe(0);
        });
    });

    describe('processListingImages()', () => {
        it('calls apiService.post with the correct endpoint', async () => {
            mockedApi.post.mockResolvedValueOnce({
                success: true,
                data: undefined
            });

            const result = await imageService.processListingImages(12);

            expect(mockedApi.post).toHaveBeenCalledTimes(1);
            expect(mockedApi.post).toHaveBeenCalledWith(
                '/api/images/listing/12/process'
            );
            expect(result).toBe(true);
        });

        it('returns false when apiService.post resolves success:false', async () => {
            mockedApi.post.mockResolvedValueOnce({
                success: false,
                message: 'processing failed'
            } as never);

            const result = await imageService.processListingImages(5);

            expect(result).toBe(false);
        });

        it('returns false when apiService.post throws', async () => {
            mockedApi.post.mockRejectedValueOnce(new Error('server error'));

            const result = await imageService.processListingImages(5);

            expect(result).toBe(false);
        });
    });
});
