/**
 * Reactive store for enum definitions loaded from the C# backend.
 * Provides type-safe access to shared enum values.
 *
 * Backed by `createSwr` (wave 29 T-0297) with a 24h TTL — matches the
 * server-side cache headers on /api/enummetadata (wave 26 T-0306). Enum
 * metadata never changes mid-session, so the SWR layer dedupes concurrent
 * loads and short-circuits repeat calls within the TTL window.
 */
import { apiService } from '$lib/services/apiService';
import { createSwr } from '$lib/utils/swr';
import { logger } from '$lib/utils/logger';

export interface EnumValueDefinition {
	name: string;
	intValue: number;
	serializedName: string;
}

export interface EnumDefinition {
	name: string;
	values: EnumValueDefinition[];
}

const ENUM_TTL_MS = 24 * 60 * 60 * 1000;

class EnumStore {
	definitions = $state<EnumDefinition[]>([]);
	loaded = $state(false);
	loading = $state(false);
	error = $state<string | null>(null);

	private swr = createSwr<EnumDefinition[]>(
		async () => {
			const response = await apiService.getEnumMetadata();
			if (response.success && response.data) {
				return response.data;
			}
			throw new Error(response.error || 'Failed to load enum metadata');
		},
		{
			ttlMs: ENUM_TTL_MS,
			onError: (err) => logger.error('Failed to load enum metadata', err),
		}
	);

	async loadEnums(): Promise<void> {
		if (this.loaded || this.loading) return;
		this.loading = true;
		this.error = null;

		try {
			const data = await this.swr.refresh();
			this.definitions = data;
			this.loaded = true;
		} catch (e) {
			this.error = e instanceof Error ? e.message : 'Failed to load enum metadata';
		} finally {
			this.loading = false;
		}
	}

	getValues(enumName: string): string[] {
		const def = this.definitions.find((d) => d.name === enumName);
		return def ? def.values.map((v) => v.serializedName) : [];
	}

	getOptions(enumName: string): { value: string; label: string }[] {
		const def = this.definitions.find((d) => d.name === enumName);
		return def
			? def.values.map((v) => ({ value: v.serializedName, label: v.name }))
			: [];
	}

	getLabel(enumName: string, value: string): string {
		const def = this.definitions.find((d) => d.name === enumName);
		if (!def) return value;
		const match = def.values.find((v) => v.serializedName === value);
		return match ? match.name : value;
	}
}

export const enumStore = new EnumStore();
