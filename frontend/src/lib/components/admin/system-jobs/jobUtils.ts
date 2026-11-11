export interface SystemJobDto {
	jobId: string;
	jobType: string;
	method: string;
	status: string;
	failureCount: number;
	createdAt?: string;
	scheduledFor?: string;
	startedAt?: string;
	completedAt?: string;
	exceptionType?: string;
	exceptionMessage?: string;
	queue?: string;
}

export interface SystemRecurringJobDto {
	id: string;
	method: string;
	cronExpression: string;
	timeZone?: string;
	lastExecution?: string;
	nextExecution?: string;
	lastJobStatus?: string;
	totalExecutions: number;
	successfulExecutions: number;
	failedExecutions: number;
	queue?: string;
}

export interface SystemJobsSummaryDto {
	enqueued: number;
	processing: number;
	scheduled: number;
	succeeded: number;
	failed: number;
	recentJobs: SystemJobDto[];
	recurringJobs: SystemRecurringJobDto[];
}

export function isFailedStatus(status: string): boolean {
	const s = status?.toLowerCase();
	return s === 'failed' || s === 'errored';
}

export function getStatusColor(status: string): string {
	switch (status?.toLowerCase()) {
		case 'enqueued':
		case 'scheduled':
			return 'text-blue-400';
		case 'processing':
			return 'text-yellow-400';
		case 'succeeded':
			return 'text-green-400';
		case 'failed':
			return 'text-red-400';
		default:
			return 'text-gray-400';
	}
}

export function getStatusBg(status: string): string {
	switch (status?.toLowerCase()) {
		case 'enqueued':
		case 'scheduled':
			return 'bg-blue-500/20 border-blue-500/30';
		case 'processing':
			return 'bg-yellow-500/20 border-yellow-500/30';
		case 'succeeded':
			return 'bg-green-500/20 border-green-500/30';
		case 'failed':
			return 'bg-red-500/20 border-red-500/30';
		default:
			return 'bg-gray-500/20 border-gray-500/30';
	}
}

export function formatDate(dateStr?: string): string {
	if (!dateStr) return 'N/A';
	try {
		const date = new Date(dateStr);
		return date.toLocaleString();
	} catch {
		return dateStr;
	}
}

export function formatRelativeTime(dateStr?: string): string {
	if (!dateStr) return 'Never';
	try {
		const date = new Date(dateStr);
		const now = new Date();
		const seconds = Math.floor((now.getTime() - date.getTime()) / 1000);

		if (seconds < 60) return `${seconds}s ago`;
		if (seconds < 3600) return `${Math.floor(seconds / 60)}m ago`;
		if (seconds < 86400) return `${Math.floor(seconds / 3600)}h ago`;
		return `${Math.floor(seconds / 86400)}d ago`;
	} catch {
		return 'Unknown';
	}
}
