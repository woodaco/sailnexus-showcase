/**
 * Shared state between the schedule layout shell and its tab pages.
 * The layout owns init + SignalR + auto-refresh + filter / job-wizard chrome;
 * each tab page reads + writes through this context.
 */
export const ADMIN_SCHEDULE_CONTEXT = Symbol('admin-schedule-context');

export interface AdminScheduleContext {
	openJobWizard(): void;
}
