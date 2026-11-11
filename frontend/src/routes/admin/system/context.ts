import type { SystemAlert, SystemMetrics } from './components/types';

/**
 * Shared state between the system-status layout shell and its four tab pages.
 * The layout owns the data fetch + SignalR subscriptions and pushes a live
 * reactive accessor down through context so each tab reads off the same source.
 */
export const ADMIN_SYSTEM_CONTEXT = Symbol('admin-system-context');

export interface AdminSystemContext {
	readonly loading: boolean;
	readonly systemMetrics: SystemMetrics | null;
	readonly connected: boolean;
	readonly alerts: SystemAlert[];
	dismissAlert(id: string): void;
	clearAlerts(): void;
	refresh(): Promise<void>;
}
