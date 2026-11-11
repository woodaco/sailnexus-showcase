import {
	listFeatureFlags,
	setFeatureFlag as apiSet,
	resetFeatureFlag as apiReset,
	getFeatureFlagHistory as apiHistory,
	type FeatureFlagSnapshot,
	type FeatureFlagAuditEntryDto
} from '$lib/services/featureFlagService';
import type { FeatureFlagKey, FeatureFlagValue } from '$lib/featureFlags/keys';
import { signalrService } from '$lib/services/signalrService.svelte';
import { logger } from '$lib/utils/logger';

const SIGNALR_EVENT = 'FeatureFlagChanged';

class FeatureFlagStore {
	flags = $state<Record<string, FeatureFlagSnapshot>>({});
	loading = $state(false);
	error = $state<string | null>(null);

	private signalRBound = false;
	private boundHandler: ((snapshot: FeatureFlagSnapshot) => void) | null = null;

	get list(): FeatureFlagSnapshot[] {
		return Object.values(this.flags).sort((a, b) => {
			if (a.category === b.category) return a.name.localeCompare(b.name);
			return a.category.localeCompare(b.category);
		});
	}

	byKey(key: FeatureFlagKey): FeatureFlagSnapshot | undefined {
		return this.flags[key];
	}

	isEnabled(key: FeatureFlagKey): boolean {
		const snap = this.flags[key];
		return snap ? snap.currentValue === true : false;
	}

	async load(): Promise<void> {
		this.loading = true;
		this.error = null;
		try {
			const all = await listFeatureFlags();
			const next: Record<string, FeatureFlagSnapshot> = {};
			for (const snap of all) next[snap.name] = snap;
			this.flags = next;
			this.bindSignalR();
		} catch (err) {
			this.error = err instanceof Error ? err.message : 'Failed to load feature flags';
			logger.error('Feature flag load failed', err);
		} finally {
			this.loading = false;
		}
	}

	apply(snapshot: FeatureFlagSnapshot): void {
		this.flags = { ...this.flags, [snapshot.name]: snapshot };
	}

	async set(
		name: FeatureFlagKey,
		value: FeatureFlagValue,
		reason?: string | null
	): Promise<FeatureFlagSnapshot> {
		const snap = await apiSet(name, value, reason);
		this.apply(snap);
		return snap;
	}

	async reset(name: FeatureFlagKey, reason?: string | null): Promise<FeatureFlagSnapshot> {
		const snap = await apiReset(name, reason);
		this.apply(snap);
		return snap;
	}

	async history(name: FeatureFlagKey, skip = 0, take = 50): Promise<FeatureFlagAuditEntryDto[]> {
		return apiHistory(name, skip, take);
	}

	dispose(): void {
		if (this.signalRBound && this.boundHandler) {
			const conn = signalrService.notificationConnection;
			if (conn) {
				try {
					conn.off(SIGNALR_EVENT, this.boundHandler);
				} catch (err) {
					logger.warn('Failed to remove FeatureFlagChanged handler', {
						error: err instanceof Error ? err.message : String(err)
					});
				}
			}
			this.signalRBound = false;
			this.boundHandler = null;
		}
	}

	private bindSignalR(): void {
		if (this.signalRBound) return;
		const conn = signalrService.notificationConnection;
		if (!conn) return;
		const handler = (snapshot: FeatureFlagSnapshot) => {
			if (!snapshot || typeof snapshot !== 'object') return;
			this.apply(snapshot);
		};
		conn.on(SIGNALR_EVENT, handler);
		this.signalRBound = true;
		this.boundHandler = handler;
	}
}

export const featureFlagStore = new FeatureFlagStore();
