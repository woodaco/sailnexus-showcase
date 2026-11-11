/**
 * Shared formatters for LLM request logs.
 * Extracted from LlmRequestLogsPanel.svelte for reuse across sub-components.
 */

export function formatTimestamp(timestamp: string): string {
	if (!timestamp) return 'N/A';
	return new Date(timestamp).toLocaleString('en-US', {
		month: 'short',
		day: 'numeric',
		hour: '2-digit',
		minute: '2-digit',
		second: '2-digit'
	});
}

export function formatRelativeTime(timestamp: string): string {
	if (!timestamp) return 'N/A';
	let dateString = timestamp;
	if (!timestamp.endsWith('Z') && !timestamp.includes('+') && !timestamp.includes('-', 10)) {
		dateString = timestamp + 'Z';
	}
	const date = new Date(dateString);
	const now = new Date();
	const diffMs = now.getTime() - date.getTime();

	if (diffMs < 0) {
		return 'just now';
	}

	const diffSeconds = Math.floor(diffMs / 1000);
	const diffMinutes = Math.floor(diffSeconds / 60);
	const diffHours = Math.floor(diffMinutes / 60);
	const diffDays = Math.floor(diffHours / 24);

	if (diffSeconds < 60) return `${diffSeconds}s ago`;
	if (diffMinutes < 60) return `${diffMinutes}m ago`;
	if (diffHours < 24) return `${diffHours}h ago`;
	if (diffDays < 7) return `${diffDays}d ago`;
	return formatTimestamp(timestamp);
}

export function formatDuration(ms?: number): string {
	if (ms === undefined || ms === null) return '-';
	if (ms < 1000) return `${ms.toFixed(0)}ms`;
	if (ms < 60000) return `${(ms / 1000).toFixed(2)}s`;
	return `${(ms / 60000).toFixed(2)}m`;
}

export function formatNumber(num?: number): string {
	if (num === undefined || num === null) return '-';
	return num.toLocaleString();
}

export function formatPercentDirect(num?: number): string {
	if (num === undefined || num === null) return '-';
	return `${num.toFixed(1)}%`;
}

export function truncateUrl(url?: string, maxLength = 30): string {
	if (!url) return '-';
	const display = url.replace(/^https?:\/\//, '');
	if (display.length <= maxLength) return display;
	return display.substring(0, maxLength) + '...';
}
