import { apiService, ApiError } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import type { UserKpisDto } from './types';

function createKpiStore() {
	let kpis = $state<UserKpisDto | null>(null);
	let loading = $state(false);
	let error = $state<string | null>(null);

	async function load() {
		loading = true;
		error = null;
		try {
			const response = await apiService.get<UserKpisDto>('/api/analytics/user-kpis');
			if (!response.success) {
				throw ApiError.fromResponse(response);
			}
			kpis = response.data ?? null;
		} catch (e) {
			error = e instanceof Error ? e.message : 'Failed to load KPIs';
			logger.error('kpiStore.load failed', e);
		} finally {
			loading = false;
		}
	}

	return {
		get kpis() {
			return kpis;
		},
		get loading() {
			return loading;
		},
		get error() {
			return error;
		},
		load
	};
}

export const kpiStore = createKpiStore();
