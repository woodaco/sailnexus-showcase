import { apiService } from '$lib/services/apiService';

/** Wire shape of Controllers/Admin/SystemContainersController.SystemContainerSummary. */
export interface SystemContainerSummary {
	name: string;
	id: string;
	image?: string | null;
	state: string;
	status: string;
	project?: string | null;
	service?: string | null;
	createdUnix: number;
	isSelf: boolean;
	isManaged: boolean;
}

const BASE = '/api/admin/system/containers';

export async function listSystemContainers(): Promise<SystemContainerSummary[]> {
	const response = await apiService.get<SystemContainerSummary[]>(BASE);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to list containers');
	}
	return response.data;
}

export async function startContainer(name: string): Promise<void> {
	const response = await apiService.post<unknown>(`${BASE}/${encodeURIComponent(name)}/start`, {});
	if (!response.success) throw new Error(response.error || 'Start failed');
}

export async function stopContainer(name: string): Promise<void> {
	const response = await apiService.post<unknown>(`${BASE}/${encodeURIComponent(name)}/stop`, {});
	if (!response.success) throw new Error(response.error || 'Stop failed');
}

export async function restartContainer(name: string): Promise<void> {
	const response = await apiService.post<unknown>(`${BASE}/${encodeURIComponent(name)}/restart`, {});
	if (!response.success) throw new Error(response.error || 'Restart failed');
}
