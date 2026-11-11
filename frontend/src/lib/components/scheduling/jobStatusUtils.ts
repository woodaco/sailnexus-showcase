import { Activity, CheckCircle, Clock, StopCircle, XCircle } from '@lucide/svelte';
import { formatDistanceToNow } from 'date-fns';
import type { JobPriority, JobStatus } from '$lib/types/scheduling';

/**
 * Normalize execution status to handle both numeric enums and string enum values from the API.
 * Returns the numeric enum value, or -1 for an unrecognized status.
 */
export function normalizeStatus(status: JobStatus | string | number): number {
	if (typeof status === 'number') return status;
	if (typeof status === 'string') {
		const map: Record<string, number> = {
			Draft: 0, draft: 0,
			Pending: 1, pending: 1,
			Scheduled: 2, scheduled: 2,
			Running: 3, running: 3,
			Completed: 4, completed: 4,
			Failed: 5, failed: 5,
			Cancelled: 6, cancelled: 6,
			Paused: 7, paused: 7,
			Retrying: 8, retrying: 8
		};
		return map[status] ?? -1;
	}
	return -1;
}

export function getExecutionStatusIcon(status: JobStatus | string | number) {
	switch (normalizeStatus(status)) {
		case 3: return Activity;
		case 4: return CheckCircle;
		case 5: return XCircle;
		case 6: return StopCircle;
		default: return Clock;
	}
}

export function getExecutionStatusColor(status: JobStatus | string | number): string {
	switch (normalizeStatus(status)) {
		case 3: return 'text-blue-400';
		case 4: return 'text-green-400';
		case 5: return 'text-red-400';
		case 6: return 'text-gray-400';
		default: return 'text-yellow-400';
	}
}

export function getStatusBadgeVariant(
	status: JobStatus | string | number
): 'default' | 'secondary' | 'destructive' | 'outline' {
	switch (normalizeStatus(status)) {
		case 4: return 'default';
		case 3: return 'default';
		case 5: return 'destructive';
		case 6: return 'secondary';
		default: return 'outline';
	}
}

export function getStatusText(status: JobStatus | string | number): string {
	const map: Record<number, string> = {
		0: 'Draft', 1: 'Pending', 2: 'Scheduled', 3: 'Running',
		4: 'Completed', 5: 'Failed', 6: 'Cancelled', 7: 'Paused', 8: 'Retrying'
	};
	return map[normalizeStatus(status)] ?? 'Unknown';
}

export function getPriorityColor(priority: JobPriority): string {
	switch (priority) {
		case 1: return 'text-gray-400';
		case 2: return 'text-blue-400';
		case 3: return 'text-yellow-400';
		case 4: return 'text-orange-400';
		case 5: return 'text-red-400';
		default: return 'text-cyan-400';
	}
}

export function getPriorityText(priority: JobPriority): string {
	const map: Record<number, string> = {
		1: 'Low', 2: 'Normal', 3: 'High', 4: 'Critical', 5: 'Emergency'
	};
	return map[priority as number] ?? 'Normal';
}

export function canStart(status: JobStatus | string | number): boolean {
	return [1, 2, 7].includes(normalizeStatus(status));
}

export function canPause(status: JobStatus | string | number): boolean {
	return normalizeStatus(status) === 3;
}

export function canCancel(status: JobStatus | string | number): boolean {
	return [1, 2, 3, 7, 8].includes(normalizeStatus(status));
}

export function canRetry(status: JobStatus | string | number): boolean {
	return normalizeStatus(status) === 5;
}

export function formatDuration(seconds?: number): string {
	if (!seconds) return '-';
	if (seconds < 60) return `${seconds.toFixed(2)}s`;
	if (seconds < 3600) return `${Math.floor(seconds / 60)}m ${Math.floor(seconds % 60)}s`;
	const hours = Math.floor(seconds / 3600);
	const mins = Math.floor((seconds % 3600) / 60);
	return `${hours}h ${mins}m`;
}

export function formatHistoricalTime(dateString?: string | null): string {
	if (!dateString) return 'Unknown';
	try {
		const date = new Date(dateString);
		if (isNaN(date.getTime())) return 'Invalid date';
		const now = new Date();
		if (date > now) {
			const diffMs = date.getTime() - now.getTime();
			if (diffMs < 5000) return 'Just now';
			return date.toLocaleString();
		}
		return formatDistanceToNow(date, { addSuffix: true });
	} catch {
		return 'Invalid date';
	}
}

export function isValidPastDate(dateString?: string | null): boolean {
	if (!dateString) return false;
	try {
		const date = new Date(dateString);
		return !isNaN(date.getTime()) && date <= new Date();
	} catch {
		return false;
	}
}
