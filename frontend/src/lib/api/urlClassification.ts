import { apiService } from '$lib/services/apiService';

export interface UrlClassificationPatternDto {
	id: number;
	domain: string;
	template: string;
	templateHash: string;
	category: string;
	scoreEma: number;
	confidence: number;
	supportCount: number;
	positiveOutcomes: number;
	negativeOutcomes: number;
	isBlacklisted: boolean;
	isUserOverride: boolean;
	createdAt: string;
	updatedAt: string;
	lastObservedAt: string | null;
	staleAfter: string | null;
}

export async function fetchPatterns() {
	return apiService.get<UrlClassificationPatternDto[]>('/api/url-classification/patterns');
}
