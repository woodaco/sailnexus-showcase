import { apiService } from '$lib/services/apiService';

export type IncidentSeverity = 'Info' | 'Warning' | 'Critical';

export interface Incident {
	id: string;
	type: string;
	severity: IncidentSeverity;
	title: string;
	description: string;
	openedAt: string;
	source: string;
	detailUrl?: string | null;
}

export interface IncidentSeverityCounts {
	critical: number;
	warning: number;
	info: number;
}

export interface IncidentsResponse {
	incidents: Incident[];
	totalCount: number;
	counts: IncidentSeverityCounts;
	generatedAt: string;
}

const BASE = '/api/admin/incidents';

export async function listIncidents(opts?: {
	severity?: IncidentSeverity[];
	limit?: number;
}): Promise<IncidentsResponse> {
	const query = new URLSearchParams();
	if (opts?.severity && opts.severity.length > 0) {
		query.set('severity', opts.severity.join(','));
	}
	if (opts?.limit) query.set('limit', String(opts.limit));
	const url = query.toString() ? `${BASE}?${query.toString()}` : BASE;
	const response = await apiService.get<IncidentsResponse>(url);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load incidents');
	}
	return response.data;
}
