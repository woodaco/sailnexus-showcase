import { apiService } from '$lib/services/apiService';
import type { FeatureFlagKey, FeatureFlagKind, FeatureFlagValue } from '$lib/featureFlags/keys';

export interface FeatureFlagSnapshot {
	name: FeatureFlagKey;
	category: string;
	kind: FeatureFlagKind;
	currentValue: FeatureFlagValue;
	defaultValue: FeatureFlagValue;
	isOverridden: boolean;
	description: string;
	requiresFlag: FeatureFlagKey | null;
	updatedAtUtc: string | null;
	updatedByUserName: string | null;
}

export interface FeatureFlagAuditEntryDto {
	id: number;
	flagName: string;
	oldValue: string | null;
	newValue: string;
	changedAtUtc: string;
	changedByUserId: string | null;
	changedByUserName: string | null;
	reason: string | null;
}

function unwrap<T>(payload: { data?: T } | T | null | undefined, label: string): T {
	if (payload && typeof payload === 'object' && 'data' in payload && payload.data !== undefined) {
		return payload.data as T;
	}
	if (payload !== null && payload !== undefined) {
		return payload as T;
	}
	throw new Error(`Empty response for ${label}`);
}

export async function listFeatureFlags(): Promise<FeatureFlagSnapshot[]> {
	const response = await apiService.get<FeatureFlagSnapshot[]>('/api/admin/feature-flags');
	return unwrap(response, 'listFeatureFlags') ?? [];
}

export async function getFeatureFlag(name: FeatureFlagKey): Promise<FeatureFlagSnapshot> {
	const response = await apiService.get<FeatureFlagSnapshot>(
		`/api/admin/feature-flags/${encodeURIComponent(name)}`
	);
	return unwrap(response, 'getFeatureFlag');
}

export async function setFeatureFlag(
	name: FeatureFlagKey,
	value: FeatureFlagValue,
	reason?: string | null
): Promise<FeatureFlagSnapshot> {
	const response = await apiService.put<FeatureFlagSnapshot>(
		`/api/admin/feature-flags/${encodeURIComponent(name)}`,
		{ value, reason: reason ?? null }
	);
	return unwrap(response, 'setFeatureFlag');
}

export async function resetFeatureFlag(
	name: FeatureFlagKey,
	reason?: string | null
): Promise<FeatureFlagSnapshot> {
	const response = await apiService.delete<FeatureFlagSnapshot>(
		`/api/admin/feature-flags/${encodeURIComponent(name)}`,
		{ body: JSON.stringify({ reason: reason ?? null }) } as RequestInit
	);
	return unwrap(response, 'resetFeatureFlag');
}

export async function getFeatureFlagHistory(
	name: FeatureFlagKey,
	skip = 0,
	take = 50
): Promise<FeatureFlagAuditEntryDto[]> {
	const response = await apiService.get<FeatureFlagAuditEntryDto[]>(
		`/api/admin/feature-flags/${encodeURIComponent(name)}/history?skip=${skip}&take=${take}`
	);
	return unwrap(response, 'getFeatureFlagHistory') ?? [];
}

export async function getFeatureFlagAudit(
	skip = 0,
	take = 100
): Promise<FeatureFlagAuditEntryDto[]> {
	const response = await apiService.get<FeatureFlagAuditEntryDto[]>(
		`/api/admin/feature-flags/audit?skip=${skip}&take=${take}`
	);
	return unwrap(response, 'getFeatureFlagAudit') ?? [];
}
