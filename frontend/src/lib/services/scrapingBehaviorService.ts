import { apiService } from '$lib/services/apiService';

/** Wire shape of DTOs/Configuration/ScrapingBehaviorConfigurationDto.cs. */
export interface ScrapingBehaviorConfiguration {
	id: number;
	defaultPageTimeoutMs: number;
	boatDataPageTimeoutMs: number;
	discoveryPageTimeoutMs: number;
	listingPageTimeoutMs: number;
	shortPageTimeoutMs: number;
	minRequestDelayMs: number;
	maxRequestDelayMs: number;
	pageNavigationDelayMs: number;
	shortDelayMs: number;
	discoveryDelayMs: number;
	templateMaxPages: number;
	templateMinDelayMs: number;
	templateMaxDelayMs: number;
	sessionRotationInterval: number;
	defaultRequestsPerMinute: number;
	defaultItemsPerMinute: number;
	defaultScrapeTimeSeconds: number;
	minValidYear: number;
	maxValidLength: number;
	qualityFlagMissingFieldCount: number;
	qualityFlagMinScore: number;
	maxConcurrentImageDownloads: number;
	maxImageSizeBytes: number;
	createdAt?: string;
	updatedAt?: string;
}

export type UpdateScrapingBehaviorRequest = Partial<
	Omit<ScrapingBehaviorConfiguration, 'id' | 'createdAt' | 'updatedAt'>
>;

const API_PATH = '/api/ScrapingBehaviorConfiguration';

export async function getScrapingBehavior(): Promise<ScrapingBehaviorConfiguration> {
	const response = await apiService.get<ScrapingBehaviorConfiguration>(API_PATH);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load scraping behavior config');
	}
	return response.data;
}

export async function updateScrapingBehavior(
	payload: UpdateScrapingBehaviorRequest
): Promise<ScrapingBehaviorConfiguration> {
	const response = await apiService.put<ScrapingBehaviorConfiguration>(API_PATH, payload);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to save scraping behavior config');
	}
	return response.data;
}

export async function resetScrapingBehavior(): Promise<ScrapingBehaviorConfiguration> {
	const response = await apiService.post<ScrapingBehaviorConfiguration>(`${API_PATH}/reset`, {});
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to reset scraping behavior config');
	}
	return response.data;
}
