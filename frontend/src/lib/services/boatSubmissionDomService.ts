// Boat submission DOM service — backs extraction comparison and DOM replay
// views. Targets /api/submissions (submission review), unrelated to the
// new enrichment jobs subsystem.

import { apiService } from './apiService';
import { config } from '$lib/config';
import type { ExtractedElement } from '$lib/types/extractionReview';

const SUBMISSIONS_API_PATH = '/api/submissions';

// The backend returns elements as a `PagedResult<ExtractedElement>` shape.
// The DOM replay viewer needs every element for highlighting, so request a
// large page size and unwrap `.items`.
const ELEMENTS_PAGE_SIZE = 10000;

export async function getBoatExtractedElements(boatId: number): Promise<ExtractedElement[]> {
	try {
		const result = await apiService.getPaged<ExtractedElement>(
			`${SUBMISSIONS_API_PATH}/admin/boats/${boatId}/elements`,
			{ page: 1, pageSize: ELEMENTS_PAGE_SIZE }
		);
		return result.items ?? [];
	} catch {
		return [];
	}
}

export async function getBoatDecompressedHtml(boatId: number): Promise<string> {
	const response = await fetch(`${config.apiUrl}${SUBMISSIONS_API_PATH}/admin/boats/${boatId}/html`, {
		credentials: 'include',
		headers: {
			...apiService.getAuthHeaders(),
			Accept: 'text/html'
		}
	});
	if (!response.ok) {
		throw new Error(`Failed to fetch HTML: ${response.status}`);
	}
	return response.text();
}
