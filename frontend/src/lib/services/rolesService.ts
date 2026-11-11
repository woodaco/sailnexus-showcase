import { apiService } from '$lib/services/apiService';

export interface RoleSummary {
	name: string;
	description: string;
	seeded: boolean;
	memberCount: number;
	isAdminPanelRole: boolean;
}

export interface PermissionsMatrixRow {
	controller: string;
	action: string;
	verbs: string[];
	allowedRoles: string[];
	isAnonymous: boolean;
	classRoles: string[];
}

export interface PermissionsMatrix {
	roles: string[];
	rows: PermissionsMatrixRow[];
}

const BASE = '/api/admin/roles';

export async function listRoles(): Promise<RoleSummary[]> {
	const response = await apiService.get<RoleSummary[]>(BASE);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to list roles');
	}
	return response.data;
}

export async function getPermissionsMatrix(): Promise<PermissionsMatrix> {
	const response = await apiService.get<PermissionsMatrix>(`${BASE}/permissions-matrix`);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load permissions matrix');
	}
	return response.data;
}
