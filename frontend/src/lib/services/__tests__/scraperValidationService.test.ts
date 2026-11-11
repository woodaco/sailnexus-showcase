import { describe, it, expect, vi, beforeEach } from 'vitest';
import { scraperValidationService } from '../scraperValidationService';

vi.mock('$lib/services/apiService', () => ({
	apiService: {
		get: vi.fn(),
		post: vi.fn(),
		getAuthHeaders: vi.fn(() => ({ Authorization: 'Bearer test' }))
	},
	extractResponseData: vi.fn((r: { success: boolean; data?: unknown }) =>
		r?.success && r.data ? r.data : null
	)
}));

vi.mock('$lib/utils/logger', () => ({
	logger: { scoped: () => ({ error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() }) }
}));

import { apiService } from '$lib/services/apiService';
const mockedGet = apiService.get as ReturnType<typeof vi.fn>;
const mockedPost = apiService.post as ReturnType<typeof vi.fn>;

beforeEach(() => {
	mockedGet.mockReset();
	mockedPost.mockReset();
});

describe('scraperValidationService', () => {
	describe('validateConfiguration', () => {
		it('POSTs /api/scrapers/validate with auth headers and returns ok(data)', async () => {
			mockedPost.mockResolvedValue({
				success: true,
				data: { isValid: true, message: 'OK' }
			});
			const result = await scraperValidationService.validateConfiguration({
				targetUrl: 'https://x.com'
			});
			expect(mockedPost).toHaveBeenCalledWith(
				'/api/scrapers/validate',
				{ targetUrl: 'https://x.com' },
				expect.objectContaining({
					headers: { Authorization: 'Bearer test' }
				})
			);
			expect(result.data).toEqual({ isValid: true, message: 'OK' });
			expect(result.error).toBeNull();
		});

		it('returns fail() with backend error message', async () => {
			mockedPost.mockResolvedValue({ success: false, error: 'invalid url' });
			const result = await scraperValidationService.validateConfiguration({
				targetUrl: 'bogus'
			});
			expect(result.data).toBeNull();
			expect(result.error).toBe('invalid url');
		});

		it('returns fail() with default message when backend omits error', async () => {
			mockedPost.mockResolvedValue({ success: false });
			const result = await scraperValidationService.validateConfiguration({
				targetUrl: 'x'
			});
			expect(result.error).toBe('Failed to validate configuration');
		});

		it('catches network errors and returns "Network error occurred"', async () => {
			mockedPost.mockRejectedValue(new Error('connection refused'));
			const result = await scraperValidationService.validateConfiguration({
				targetUrl: 'x'
			});
			expect(result.data).toBeNull();
			expect(result.error).toBe('Network error occurred');
		});
	});

	describe('validatePythonConfiguration', () => {
		it('POSTs /api/scrapers/python-validate', async () => {
			mockedPost.mockResolvedValue({
				success: true,
				data: { isValid: true, errors: [], warnings: [] }
			});
			const result = await scraperValidationService.validatePythonConfiguration({
				selector: '.boat'
			});
			expect(mockedPost).toHaveBeenCalledWith(
				'/api/scrapers/python-validate',
				{ selector: '.boat' },
				expect.any(Object)
			);
			expect(result.data?.isValid).toBe(true);
		});
	});

	describe('testScraper', () => {
		it('POSTs /api/scrapers/{id}/test with empty body when no testUrl', async () => {
			mockedPost.mockResolvedValue({ success: true, data: { ok: true } });
			await scraperValidationService.testScraper(42);
			expect(mockedPost).toHaveBeenCalledWith(
				'/api/scrapers/42/test',
				{},
				expect.any(Object)
			);
		});

		it('POSTs with testUrl in body when provided', async () => {
			mockedPost.mockResolvedValue({ success: true, data: { ok: true } });
			await scraperValidationService.testScraper(42, 'https://probe.example/');
			expect(mockedPost).toHaveBeenCalledWith(
				'/api/scrapers/42/test',
				{ testUrl: 'https://probe.example/' },
				expect.any(Object)
			);
		});
	});

});
