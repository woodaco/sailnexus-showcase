import { apiService } from '$lib/services/apiService';

/**
 * Wire shape of DTOs/Configuration/QualityThresholdsConfigurationDto.cs.
 *
 * Floats land as `number` over JSON. Decimals (`Min/MaxPrice`, `Min/MaxLength`)
 * also serialize as `number`. `RequiredFields` is a JSON-encoded string on the
 * server — we surface it as-is so the editor can parse / pretty-print.
 */
export interface QualityThresholdsConfiguration {
	id: number;
	sailboatQualityThreshold: number;
	generalQualityThreshold: number;
	boatListingThreshold: number;
	yachtListingThreshold: number;
	minConfidenceScore: number;
	confidenceValidityThreshold: number;
	successRateThreshold: number;
	fieldSuccessRateThreshold: number;
	extractionAutoApprovalThreshold: number;
	extractionReviewThreshold: number;
	extractionRejectionThreshold: number;
	minimumYear: number;
	maximumYear: number;
	minPrice: number;
	maxPrice: number;
	minLength: number;
	maxLength: number;
	requiredFields: string;
	createdAt?: string;
	updatedAt?: string;
}

/** Matches DTOs/Configuration/QualityThresholdsConfigurationDto.cs::UpdateQualityThresholdsConfigurationRequest. */
export type UpdateQualityThresholdsRequest = Partial<
	Omit<QualityThresholdsConfiguration, 'id' | 'createdAt' | 'updatedAt'>
>;

const API_PATH = '/api/QualityThresholdsConfiguration';

export async function getQualityThresholds(): Promise<QualityThresholdsConfiguration> {
	const response = await apiService.get<QualityThresholdsConfiguration>(API_PATH);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load quality thresholds');
	}
	return response.data;
}

export async function updateQualityThresholds(
	payload: UpdateQualityThresholdsRequest
): Promise<QualityThresholdsConfiguration> {
	const response = await apiService.put<QualityThresholdsConfiguration>(API_PATH, payload);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to save quality thresholds');
	}
	return response.data;
}

export async function resetQualityThresholds(): Promise<QualityThresholdsConfiguration> {
	const response = await apiService.post<QualityThresholdsConfiguration>(`${API_PATH}/reset`, {});
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to reset quality thresholds');
	}
	return response.data;
}
