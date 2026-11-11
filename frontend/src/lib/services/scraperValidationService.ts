import { apiService, extractResponseData } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import type { ScraperTestResult } from '$lib/types/scraper';

const log = logger.scoped('ScraperValidationService');

// Validation request interface
export interface ValidateConfigurationRequest {
	targetUrl: string;
	configurationJson?: string;
	maxTestPages?: number;
	maxTestListings?: number;
	timeoutSeconds?: number;
}

// Validation response interface
export interface ValidateConfigurationResponse {
	isValid: boolean;
	message: string;
	errors?: string[];
	warnings?: string[];
	suggestedFixes?: string[];
}

export interface PythonValidationResult {
	isValid: boolean;
	errors: string[];
	warnings: string[];
}

export interface ServiceResult<T> {
	data: T | null;
	error: string | null;
}

function ok<T>(data: T | null): ServiceResult<T> {
	return { data, error: null };
}

function fail<T>(error: string): ServiceResult<T> {
	return { data: null, error };
}

export const scraperValidationService = {
	async validateConfiguration(
		request: ValidateConfigurationRequest
	): Promise<ServiceResult<ValidateConfigurationResponse>> {
		try {
			const response = await apiService.post('/api/scrapers/validate', request, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				return ok(response.data as ValidateConfigurationResponse);
			}
			return fail(response.error || 'Failed to validate configuration');
		} catch (error) {
			log.error('Error validating configuration:', error);
			return fail('Network error occurred');
		}
	},

	async validatePythonConfiguration(
		configData: Record<string, unknown>
	): Promise<ServiceResult<PythonValidationResult>> {
		try {
			const response = await apiService.post('/api/scrapers/python-validate', configData, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				return ok(extractResponseData<PythonValidationResult>(response));
			}
			return fail(response.error || 'Failed to validate configuration');
		} catch (error) {
			log.error('Error validating Python configuration:', error);
			return fail('Network error occurred');
		}
	},

	async testScraper(id: number, testUrl?: string): Promise<ServiceResult<ScraperTestResult>> {
		try {
			const response = await apiService.post(
				`/api/scrapers/${id}/test`,
				testUrl ? { testUrl } : {},
				{
					headers: apiService.getAuthHeaders()
				}
			);

			if (response.success) {
				return ok(extractResponseData<ScraperTestResult>(response));
			}
			return fail(response.error || 'Failed to test scraper');
		} catch (error) {
			log.error('Error testing scraper:', error);
			return fail('Network error occurred');
		}
	},

};
