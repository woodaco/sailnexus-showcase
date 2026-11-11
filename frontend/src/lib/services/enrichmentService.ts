// Boat enrichment API client. Mirrors /api/boatenrichment on the .NET
// controller, which returns bare DTOs / bare PagedResult on the wire (no
// ApiResponse<> envelope). apiService normalizes every response into
// ApiResponse<T> for callers.

import { apiService, type ApiResponse } from './apiService';
import type {
	ApproveEnrichmentMatchRequest,
	BoatEnrichmentJobDto,
	EnrichmentJobFilter,
	EnrichmentStatsDto,
	PagedResult,
	RejectEnrichmentJobRequest,
	StartEnrichmentRunRequest
} from '$lib/types/enrichment';

const BASE = '/api/boatenrichment';

function buildJobsQuery(filter: EnrichmentJobFilter): string {
	const params = new URLSearchParams();
	if (filter.scope !== undefined) params.append('scope', String(filter.scope));
	if (filter.status !== undefined) params.append('status', String(filter.status));
	if (filter.moderation !== undefined) params.append('moderation', String(filter.moderation));
	if (filter.boatId !== undefined) params.append('boatId', String(filter.boatId));
	if (filter.boatListingId !== undefined) params.append('boatListingId', String(filter.boatListingId));
	if (filter.from) params.append('from', filter.from);
	if (filter.to) params.append('to', filter.to);
	params.append('page', String(filter.page));
	params.append('pageSize', String(filter.pageSize));
	return params.toString();
}

export function startEnrichment(
	req: StartEnrichmentRunRequest
): Promise<ApiResponse<BoatEnrichmentJobDto>> {
	return apiService.post<BoatEnrichmentJobDto>(`${BASE}/jobs`, req);
}

export function listJobs(
	filter: EnrichmentJobFilter
): Promise<ApiResponse<PagedResult<BoatEnrichmentJobDto>>> {
	return apiService.get<PagedResult<BoatEnrichmentJobDto>>(
		`${BASE}/jobs?${buildJobsQuery(filter)}`
	);
}

export function getJob(id: number): Promise<ApiResponse<BoatEnrichmentJobDto>> {
	return apiService.get<BoatEnrichmentJobDto>(`${BASE}/jobs/${id}`);
}

export function approveJob(
	id: number,
	body: ApproveEnrichmentMatchRequest
): Promise<ApiResponse<BoatEnrichmentJobDto>> {
	return apiService.post<BoatEnrichmentJobDto>(`${BASE}/jobs/${id}/approve`, body);
}

export function rejectJob(
	id: number,
	body: RejectEnrichmentJobRequest
): Promise<ApiResponse<BoatEnrichmentJobDto>> {
	return apiService.post<BoatEnrichmentJobDto>(`${BASE}/jobs/${id}/reject`, body);
}

export function cancelJob(id: number): Promise<ApiResponse<BoatEnrichmentJobDto>> {
	return apiService.post<BoatEnrichmentJobDto>(`${BASE}/jobs/${id}/cancel`);
}

export function retryJob(id: number): Promise<ApiResponse<BoatEnrichmentJobDto>> {
	return apiService.post<BoatEnrichmentJobDto>(`${BASE}/jobs/${id}/retry`);
}

export function getStats(
	from?: string,
	to?: string
): Promise<ApiResponse<EnrichmentStatsDto>> {
	const params = new URLSearchParams();
	if (from) params.append('from', from);
	if (to) params.append('to', to);
	const qs = params.toString();
	return apiService.get<EnrichmentStatsDto>(`${BASE}/stats${qs ? `?${qs}` : ''}`);
}

